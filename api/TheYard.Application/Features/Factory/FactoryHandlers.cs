// The factory slice's two handlers (ADR: The software factory is a page of its own), a command and a query by rule 7
// of ADR: The onion cut into vertical slices. The box's reading is admitted lane by lane by the Domain's rules and
// kept; the page's reading is built by the Domain's board from what is kept and what the gate's files hold. Both
// share one keeper, which reads the log back once at start, so a release does not blank the page, and holds the
// newest copy after, so a visitor's read every 30 seconds never reaches the store.
using TheYard.Application.Shared;
using TheYard.Domain.Features.Factory;

namespace TheYard.Application.Features.Factory;

/// <summary>The page's side of the keeper: the newest reading and every kept lane, read and never written.</summary>
public interface IFactoryReader
{
    /// <summary>The newest reading and every kept lane.</summary>
    /// <param name="now">This process's clock: the year read back ends here.</param>
    /// <param name="cancellation">Stops the read.</param>
    Task<(FactoryReading? Reading, IReadOnlyList<FactoryLane> Lanes)> CurrentAsync(DateTimeOffset now, CancellationToken cancellation);
}

/// <summary>The newest reading and every kept lane, read back from the log once and kept current by every post.</summary>
/// <param name="log">Where the lanes are kept.</param>
public sealed class FactoryKeeper(IFactoryLog log) : IFactoryReader
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, FactoryLane> _lanes = new(StringComparer.Ordinal);
    private FactoryReading? _reading;
    private bool _loaded;

    /// <summary>The newest reading and every kept lane, read from the log the first time it is asked.</summary>
    /// <param name="now">This process's clock: the year read back ends here.</param>
    /// <param name="cancellation">Stops the read.</param>
    public async Task<(FactoryReading? Reading, IReadOnlyList<FactoryLane> Lanes)> CurrentAsync(DateTimeOffset now, CancellationToken cancellation)
    {
        await _gate.WaitAsync(cancellation);
        try
        {
            await LoadAsync(now, cancellation);
            return (_reading, [.. _lanes.Values]);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Keeps a reading: every lane that changed since it was kept is written, and the reading always.</summary>
    /// <param name="lanes">The admitted lanes.</param>
    /// <param name="reading">The reading.</param>
    /// <param name="cancellation">Stops the write.</param>
    public async Task KeepAsync(IReadOnlyList<FactoryLane> lanes, FactoryReading reading, CancellationToken cancellation)
    {
        await _gate.WaitAsync(cancellation);
        try
        {
            await LoadAsync(reading.At, cancellation);
            // A version already kept is never replaced by null: the agent may not have asked the cop about it yet.
            var merged = lanes.Select(lane => _lanes.TryGetValue(lane.Key, out var kept) ? FactoryRules.Merge(kept, lane) : lane).ToList();
            var changed = merged.Where(lane => !_lanes.TryGetValue(lane.Key, out var kept) || !Same(kept, lane)).ToList();
            await log.KeepAsync(changed, reading, cancellation);
            foreach (var lane in merged)
            {
                _lanes[lane.Key] = lane;
            }
            _reading = reading;
            MemoryFactoryLog.Trim(_lanes, reading.At);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>True when two copies of a lane differ only in when they were seen.</summary>
    /// <param name="a">One copy.</param>
    /// <param name="b">The other.</param>
    public static bool Same(FactoryLane a, FactoryLane b) =>
        a with { SeenAt = default, GateRuns = [], Versions = null } == b with { SeenAt = default, GateRuns = [], Versions = null }
        && a.GateRuns.SequenceEqual(b.GateRuns) && a.ShippedVersions().SequenceEqual(b.ShippedVersions());

    /// <summary>Reads the log back once.</summary>
    private async Task LoadAsync(DateTimeOffset now, CancellationToken cancellation)
    {
        if (_loaded || !(await log.AvailabilityAsync(cancellation)).Available)
        {
            return;
        }
        var (reading, lanes) = await log.ReadAsync(now - FactoryRules.Kept, cancellation);
        foreach (var lane in lanes.OrderBy(lane => lane.SeenAt))
        {
            _lanes[lane.Key] = lane;
        }
        _reading ??= reading;
        _loaded = true;
    }
}

/// <summary>Keeps one reading of the box.</summary>
/// <param name="keeper">The keeper the page reads.</param>
/// <param name="clock">This process's clock, the reading's time.</param>
public sealed class KeepFactoryReadingHandler(FactoryKeeper keeper, TimeProvider clock) : ICommandHandler<KeepFactoryReadingCommand, FactoryKept>
{
    /// <summary>Admits each posted lane by the Domain's rules, keeps the ones admitted and the reading, and says how many of each.</summary>
    /// <param name="command">The posted lanes and the private count.</param>
    /// <param name="cancellation">Stops the write.</param>
    public async Task<FactoryKept> HandleAsync(KeepFactoryReadingCommand command, CancellationToken cancellation)
    {
        var now = clock.GetUtcNow();
        var admitted = new List<FactoryLane>();
        var dropped = new List<string>();
        foreach (var post in command.Lanes.Take(FactoryRules.MostLanes))
        {
            var (lane, wrong) = FactoryRules.Admit(post, now);
            if (lane is not null)
            {
                admitted.Add(lane);
            }
            else
            {
                dropped.Add(wrong!);
            }
        }
        int over = Math.Max(0, command.Lanes.Count - FactoryRules.MostLanes);
        var reading = new FactoryReading(now, Math.Clamp(command.PrivateRunning, 0, 999), [.. admitted.Where(lane => lane.Running).Select(lane => lane.Key)],
            command.TheyardRunning is { } site ? Math.Clamp(site, 0, 999) : null);
        await keeper.KeepAsync(admitted, reading, cancellation);
        return new FactoryKept(now, admitted.Count, dropped.Count + over, dropped.FirstOrDefault());
    }
}

/// <summary>One reading of the box: its public lanes as posted, how many private lanes were running, and how many lanes building this site.</summary>
/// <param name="Lanes">The public lanes.</param>
/// <param name="PrivateRunning">The private lanes running.</param>
/// <param name="TheyardRunning">The lanes building this site running, public or private; null from an agent that does not count them.</param>
public sealed record KeepFactoryReadingCommand(IReadOnlyList<FactoryLanePost> Lanes, int PrivateRunning, int? TheyardRunning = null);

/// <summary>What became of a reading.</summary>
/// <param name="At">The reading's time.</param>
/// <param name="Kept">Lanes kept.</param>
/// <param name="Dropped">Lanes dropped, by the rules or past the most a reading may carry.</param>
/// <param name="FirstWrong">The sentence that dropped the first lane dropped; null when none was.</param>
public sealed record FactoryKept(DateTimeOffset At, int Kept, int Dropped, string? FirstWrong);

/// <summary>Builds the page's reading, and one lane when it is asked for.</summary>
/// <param name="keeper">The kept lanes and reading, read only.</param>
/// <param name="ledger">The gate's files.</param>
/// <param name="clock">This process's clock.</param>
public sealed class ReadFactoryHandler(IFactoryReader keeper, IFactoryLedger ledger, TimeProvider clock) : IQueryHandler<ReadFactoryQuery, FactoryAnswer>
{
    /// <summary>The page's reading over the window, and the lane the query names or null.</summary>
    /// <param name="query">The window and the lane.</param>
    /// <param name="cancellation">Stops the read.</param>
    public async Task<FactoryAnswer> HandleAsync(ReadFactoryQuery query, CancellationToken cancellation)
    {
        var now = clock.GetUtcNow();
        var (reading, lanes) = await keeper.CurrentAsync(now, cancellation);
        var (ships, reds, seeds) = ledger.Read();
        var input = new FactoryInput(reading, lanes, ships, reds, seeds);
        var view = FactoryBoard.Build(input, query.Window ?? "7d", now);
        // The In progress tag's read carries the count, the clock and the strip's words, never the history's cards and days.
        return new FactoryAnswer(query.Busy ? view with { Cards = [], Days = [] } : view, query.Lane is null ? null : FactoryBoard.Lane(input, query.Lane, now));
    }
}

/// <summary>The page's read.</summary>
/// <param name="Window">7d, 30d or all; anything else reads 7d.</param>
/// <param name="Lane">A lane's key or a listed version; null for none.</param>
/// <param name="Busy">True for the In progress tag's read: the reading with no cards and no days, which only the factory page draws.</param>
public sealed record ReadFactoryQuery(string? Window, string? Lane, bool Busy = false);

/// <summary>The page's reading and the lane asked for.</summary>
/// <param name="View">The reading.</param>
/// <param name="Lane">The lane; null when none was asked for or nothing public has its key.</param>
public sealed record FactoryAnswer(FactoryView View, FactoryEntry? Lane);
