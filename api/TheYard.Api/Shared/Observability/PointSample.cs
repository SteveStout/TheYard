// The sample the Cosmos DB card's latency line judges: the newest hundred point operations this site made
// (ADR-102, the addendum "a red is earned", on Cosmos latency, and its addendum on one sample of a hundred). The
// store ring holds two hundred operations of every kind, a few dozen of them point operations, and a roll empties
// it; this holds the point operations alone, fed by the ring as they run and seeded once per process from the kept
// store log, so the line reads the same hundred calls across a roll.
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;

namespace TheYard.Api.Shared.Observability;

/// <summary>The newest point operations this site made, held in this process and seeded from the kept log once.</summary>
/// <param name="store">The kept log, read once a process for the point operations made before it started.</param>
/// <param name="site">The site the kept store ring is filed under, this process's default store.</param>
/// <param name="clock">The clock the seed's window is read against.</param>
public sealed class PointSample(ILogStore store, string site, TimeProvider clock)
{
    /// <summary>
    /// Where the seed says what it read and what that cost, set by the host once there is an application, as the
    /// store's own recorder is: the sample is made before the container that makes loggers. Silent until then.
    /// </summary>
    public ILogger Logger { get; set; } = NullLogger.Instance;

    /// <summary>How many point operations the line judges, and the most this holds.</summary>
    public const int Size = 100;

    /// <summary>
    /// How many of the newest kept entries the seed reads. A kept window holds every kind of operation, and about half
    /// of the site's are point operations (about eight hundred kept entries a day), so five hundred carry a hundred
    /// with room; the store's own limit on one read is five hundred.
    /// </summary>
    public const int SeedEntries = 500;

    /// <summary>How far back the seed reads: two days of the kept log's day partitions, which hold hundreds of point operations.</summary>
    private static readonly TimeSpan SeedWindow = TimeSpan.FromDays(2);

    /// <summary>The lock every read and write of the sample takes.</summary>
    private readonly object _gate = new();

    /// <summary>The point operations, oldest first; the oldest leaves when a new one would pass the size.</summary>
    private readonly LinkedList<StoreOperation> _points = new();

    /// <summary>Whether the kept log has answered with entries in this process; it is not read again once it has.</summary>
    private bool _seeded;

    /// <summary>Whether an operation is one the line judges: a point read, write or delete.</summary>
    public static bool IsPoint(StoreOperation operation) =>
        operation.Kind is StoreOperationKind.PointRead or StoreOperationKind.PointWrite or StoreOperationKind.PointDelete;

    /// <summary>Takes a point operation the ring kept, and leaves every other kind out.</summary>
    public void Take(StoreOperation operation)
    {
        if (!IsPoint(operation))
        {
            return;
        }

        lock (_gate)
        {
            _points.AddLast(operation);
            while (_points.Count > Size)
            {
                _points.RemoveFirst();
            }
        }
    }

    /// <summary>
    /// The newest point operations, newest first, at most <see cref="Size"/>. Read when the card's hour is recorded:
    /// while this process holds fewer than a hundred and the kept log has not answered, it reads the kept log first.
    /// </summary>
    public async Task<IReadOnlyList<StoreOperation>> NewestAsync(CancellationToken cancellation)
    {
        if (!_seeded && Held().Count < Size)
        {
            try
            {
                await SeedAsync(cancellation);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The card's hour is still recorded with what this process holds; the next hour asks the kept log again.
                Logger.LogWarning(ex, "The Cosmos DB latency sample could not read the kept store log");
            }
        }

        return Held();
    }

    /// <summary>The held point operations, newest first.</summary>
    private List<StoreOperation> Held()
    {
        lock (_gate)
        {
            return [.. _points.Reverse()];
        }
    }

    /// <summary>
    /// Puts the kept point operations older than the oldest held behind it, newest kept first, until the sample is full.
    /// Older than the oldest held, because the collector drains this process's own operations to the kept log too, and
    /// one call is counted once.
    /// </summary>
    private async Task SeedAsync(CancellationToken cancellation)
    {
        var page = await store.RingAsync(KeptRings.Store, site, clock.GetUtcNow() - SeedWindow, SeedEntries, cancellation);
        var kept = page.Entries.Select(Read).OfType<StoreOperation>().Where(IsPoint).ToList();
        int added = 0;
        lock (_gate)
        {
            DateTimeOffset? oldest = _points.First?.Value.At;
            foreach (var operation in kept.Where(operation => oldest is null || operation.At < oldest).OrderByDescending(operation => operation.At))
            {
                if (_points.Count >= Size)
                {
                    break;
                }

                _points.AddFirst(operation);
                added++;
            }

            _seeded = page.Entries.Count > 0;
        }

        Logger.LogInformation(
            "Seeded the Cosmos DB latency sample from the kept store log: {Added} point operations of {Points} in the newest {Entries} kept entries, {Charge} RU",
            added, kept.Count, page.Entries.Count, page.Charge);
    }

    /// <summary>A kept store entry read back as the operation the ring took; null when it is not one.</summary>
    /// <param name="json">The entry as the kept ring wrote it, in the ring's own wire shape.</param>
    public static StoreOperation? Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<StoreOperation>(json, KeptRingWriter.Wire);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
