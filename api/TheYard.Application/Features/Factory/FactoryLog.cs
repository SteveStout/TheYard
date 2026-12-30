// Where the factory page's lanes are kept (ADR: The software factory is a page of its own): one document per public
// lane attempt under its opaque key, and the newest reading of the box, so a release reads the page back instead of
// blanking it. The port is here; the document store's adapter is in Infrastructure.Cosmos, in the plan container
// beside the usage documents, and this process's memory stands in where there is no document store.
using TheYard.Application.Shared.History;
using TheYard.Domain.Features.Factory;

namespace TheYard.Application.Features.Factory;

// #region factory-port
/// <summary>Port: where the public lanes and the newest reading of the box are kept.</summary>
public interface IFactoryLog
{
    /// <summary>Whether the log can be written and read now, and one sentence about it.</summary>
    /// <param name="cancellation">Stops the ask.</param>
    Task<PlanHistoryAvailability> AvailabilityAsync(CancellationToken cancellation);

    /// <summary>Keeps each lane under its key, replacing the copy kept before, and the reading as the newest.</summary>
    /// <param name="lanes">The lanes that changed since they were last kept.</param>
    /// <param name="reading">The reading they came in.</param>
    /// <param name="cancellation">Stops the write.</param>
    Task KeepAsync(IReadOnlyList<FactoryLane> lanes, FactoryReading reading, CancellationToken cancellation);

    /// <summary>The newest reading, and every lane seen at or after <paramref name="since"/>.</summary>
    /// <param name="since">The oldest seen time read.</param>
    /// <param name="cancellation">Stops the read.</param>
    Task<(FactoryReading? Reading, IReadOnlyList<FactoryLane> Lanes)> ReadAsync(DateTimeOffset since, CancellationToken cancellation);
}
// #endregion factory-port

/// <summary>Port: what the gate's checked-in files say, read fresh by the slice that owns the disk.</summary>
public interface IFactoryLedger
{
    /// <summary>Every shipped version, every stopped gate run without its lane, and the listed versions.</summary>
    (IReadOnlyList<FactoryShip> Ships, IReadOnlyList<FactoryRed> Reds, IReadOnlyList<FactorySeed> Seeds) Read();
}

/// <summary>The factory log in this process's memory: the tests, and a run with no document store. It keeps a year and at most <see cref="MostLanes"/> lanes.</summary>
/// <param name="reason">The sentence its availability says.</param>
public sealed class MemoryFactoryLog(string reason) : IFactoryLog
{
    /// <summary>The most lane attempts kept; the oldest seen go first.</summary>
    public const int MostLanes = 5000;

    private readonly object _gate = new();
    private readonly Dictionary<string, FactoryLane> _lanes = new(StringComparer.Ordinal);
    private FactoryReading? _reading;

    /// <inheritdoc/>
    public Task<PlanHistoryAvailability> AvailabilityAsync(CancellationToken cancellation) => Task.FromResult(new PlanHistoryAvailability(true, reason));

    /// <inheritdoc/>
    public Task KeepAsync(IReadOnlyList<FactoryLane> lanes, FactoryReading reading, CancellationToken cancellation)
    {
        lock (_gate)
        {
            foreach (var lane in lanes)
            {
                _lanes[lane.Key] = lane;
            }
            _reading = reading;
            Trim(_lanes, reading.At);
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public Task<(FactoryReading? Reading, IReadOnlyList<FactoryLane> Lanes)> ReadAsync(DateTimeOffset since, CancellationToken cancellation)
    {
        lock (_gate)
        {
            IReadOnlyList<FactoryLane> lanes = [.. _lanes.Values.Where(lane => lane.SeenAt >= since)];
            return Task.FromResult((_reading, lanes));
        }
    }

    /// <summary>Drops every lane seen over a year before <paramref name="now"/>, then the oldest seen past <see cref="MostLanes"/>.</summary>
    /// <param name="lanes">The lanes by key.</param>
    /// <param name="now">The newest reading's time.</param>
    public static void Trim(Dictionary<string, FactoryLane> lanes, DateTimeOffset now)
    {
        var drop = lanes.Values.Where(lane => lane.SeenAt < now - FactoryRules.Kept)
            .Concat(lanes.Values.OrderByDescending(lane => lane.SeenAt).Skip(MostLanes))
            .Select(lane => lane.Key).Distinct().ToList();
        foreach (string key in drop)
        {
            lanes.Remove(key);
        }
    }
}
