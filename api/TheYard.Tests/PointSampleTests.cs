using System.Text.Json;
using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The sample the Cosmos DB latency line judges (ADR-102, the addendum "a red is earned", on Cosmos latency, and its
/// addendum on one sample of a hundred): the newest hundred point operations this site made, fed by the store ring as
/// they run and seeded once per process from the kept store log, so a roll does not empty it. A kept window holds every
/// kind of operation, so the seed takes the point operations out of it before it counts a hundred.
/// </summary>
public class PointSampleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 15, 0, 0, TimeSpan.Zero);

    /// <summary>A fixed clock, so the seed's window is the same every run.</summary>
    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>The kept log in a list, as the document store would answer it, counting its reads.</summary>
    private sealed class ListStore : ILogStore
    {
        public readonly List<LogEvent> Written = [];
        public int Reads;
        public int Asked;
        public bool Throws;

        public Task<LogAvailability> AvailabilityAsync(CancellationToken cancellation) => Task.FromResult(new LogAvailability(true, "a list"));

        public Task AppendAsync(IReadOnlyList<LogEvent> events, CancellationToken cancellation)
        {
            Written.AddRange(events);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<LogEvent>> QueryAsync(LogQuery query, CancellationToken cancellation) => Task.FromResult<IReadOnlyList<LogEvent>>([]);

        public Task<IReadOnlyList<LogCount>> CountAsync(DateTimeOffset since, CancellationToken cancellation) => Task.FromResult<IReadOnlyList<LogCount>>([]);

        public Task<KeptRingPage> RingAsync(string kind, string site, DateTimeOffset since, int take, CancellationToken cancellation)
        {
            Reads++;
            Asked = take;
            if (Throws)
            {
                throw new InvalidOperationException("the store is not answering");
            }

            var held = Written.Where(e => e.Kind == kind && e.Store == site && e.At >= since && e.Entry is not null).OrderByDescending(e => e.At).ToList();
            return Task.FromResult(new KeptRingPage(held.Take(take).Select(e => e.Entry!).ToList(), held.Count, 4.5));
        }
    }

    private static StoreOperation Op(string kind, int minutesAgo, long ms = 40) =>
        new(Now.AddMinutes(-minutesAgo), "catalogue", kind, "ReadMany: 1 ReadItem", [], "pinned to the make", 1, 1, ms, "200", "GET /api/vehicles/x", null);

    /// <summary>One process: a ring, a sample and a writer to the kept log, wired as the host wires them.</summary>
    private static (StoreRingBuffer Ring, PointSample Sample, LogCollector Collector) Process(ListStore store)
    {
        var collector = new LogCollector(store);
        var writer = new KeptRingWriter(collector, "sql");
        var sample = new PointSample(store, "sql", new Fixed(Now));
        var ring = new StoreRingBuffer(200) { Kept = operation => { writer.Keep(KeptRings.Store, operation.At, operation); sample.Take(operation); } };
        return (ring, sample, collector);
    }

    // #region point-sample-tests
    [Fact]
    public async Task The_sample_keeps_the_newest_hundred_point_operations_and_leaves_every_other_kind_out()
    {
        var (ring, sample, _) = Process(new ListStore());
        for (int i = 150; i > 0; i--)
        {
            ring.Record(Op(i % 3 == 0 ? StoreOperationKind.Query : i % 3 == 1 ? StoreOperationKind.PointRead : StoreOperationKind.PointWrite, i));
        }
        ring.Record(Op(StoreOperationKind.PointDelete, 0));
        ring.Record(Op(StoreOperationKind.Batch, 0));

        var points = await sample.NewestAsync(CancellationToken.None);

        Assert.Equal(PointSample.Size, points.Count);
        Assert.Equal(100, PointSample.Size);
        Assert.All(points, p => Assert.True(PointSample.IsPoint(p), p.Kind));
        // Newest first: the delete a moment ago leads, and the oldest point operations left first.
        Assert.Equal(StoreOperationKind.PointDelete, points[0].Kind);
        Assert.True(points.Zip(points.Skip(1)).All(pair => pair.First.At >= pair.Second.At));
    }

    [Fact]
    public async Task A_restart_does_not_empty_the_sample()
    {
        var store = new ListStore();
        var (before, _, collector) = Process(store);
        for (int i = 300; i > 0; i--)
        {
            // Two queries to every point operation: the kept window's newest two hundred hold fewer than a hundred points.
            before.Record(Op(i % 3 == 0 ? StoreOperationKind.PointRead : StoreOperationKind.Query, i + 10));
        }
        await collector.DrainAsync(CancellationToken.None);

        // The roll: a new process with an empty ring, which has made two point reads of its own since it started.
        var (after, sample, _) = Process(store);
        after.Record(Op(StoreOperationKind.PointRead, 2, 300));
        after.Record(Op(StoreOperationKind.PointRead, 1, 301));
        var points = await sample.NewestAsync(CancellationToken.None);

        Assert.Equal(100, points.Count);
        Assert.Equal([301L, 300L], points.Take(2).Select(p => p.DurationMs));
        Assert.Equal(98, points.Skip(2).Count(p => p.At < Now.AddMinutes(-10)));
        // Read once a process: the next hour's record reads the ring alone, and asks the kept log for nothing.
        await sample.NewestAsync(CancellationToken.None);
        Assert.Equal(1, store.Reads);
        Assert.Equal(PointSample.SeedEntries, store.Asked);
    }

    [Fact]
    public async Task A_kept_entry_the_new_process_already_holds_is_not_counted_twice()
    {
        var store = new ListStore();
        var (ring, sample, collector) = Process(store);
        for (int i = 50; i > 0; i--)
        {
            ring.Record(Op(StoreOperationKind.PointRead, i));
        }
        // The collector drains before the first hour is recorded, so the kept log already holds this process's own fifty.
        await collector.DrainAsync(CancellationToken.None);

        var points = await sample.NewestAsync(CancellationToken.None);

        Assert.Equal(50, points.Count);
    }

    [Fact]
    public async Task An_empty_kept_log_is_asked_again_at_the_next_record_and_a_full_ring_never_asks()
    {
        var store = new ListStore();
        var (_, sample, _) = Process(store);
        Assert.Empty(await sample.NewestAsync(CancellationToken.None));
        Assert.Empty(await sample.NewestAsync(CancellationToken.None));
        Assert.Equal(2, store.Reads);

        // A kept log that throws leaves the hour to what the process holds, and is asked again at the next record.
        var broken = new ListStore { Throws = true };
        var (live, unread, _) = Process(broken);
        live.Record(Op(StoreOperationKind.PointRead, 1));
        Assert.Single(await unread.NewestAsync(CancellationToken.None));
        Assert.Single(await unread.NewestAsync(CancellationToken.None));
        Assert.Equal(2, broken.Reads);

        var full = new ListStore();
        var (ring, busy, _) = Process(full);
        for (int i = 100; i > 0; i--)
        {
            ring.Record(Op(StoreOperationKind.PointRead, i));
        }
        Assert.Equal(100, (await busy.NewestAsync(CancellationToken.None)).Count);
        Assert.Equal(0, full.Reads);
    }

    [Fact]
    public async Task The_hourly_facts_judge_the_sample_and_the_four_twenty_nines_still_read_the_ring()
    {
        var store = new ListStore();
        var (ring, sample, _) = Process(store);
        for (int i = 99; i > 0; i--)
        {
            ring.Record(Op(StoreOperationKind.PointRead, i));
        }
        ring.Record(Op(StoreOperationKind.Query, 0) with { Outcome = "failed: TooManyRequests" });

        var facts = CosmosStoreFacts.StoreFacts(ring.Snapshot(), await sample.NewestAsync(CancellationToken.None));

        Assert.Equal(("100", "1", "99", null), (facts["store_operations"], facts["gave_up_429"], facts["point_sample"], facts["point_p95_ms"]));
        ring.Record(Op(StoreOperationKind.PointRead, 0, 70));
        facts = CosmosStoreFacts.StoreFacts(ring.Snapshot(), await sample.NewestAsync(CancellationToken.None));
        Assert.Equal(("100", "40"), (facts["point_sample"], facts["point_p95_ms"]));
    }

    [Fact]
    public void A_kept_entry_reads_back_as_the_operation_the_ring_took()
    {
        var operation = Op(StoreOperationKind.PointRead, 3, 412) with { Diagnosis = new StoreAttempts(3, 2, [41, 160, 38], true) };
        string kept = JsonSerializer.Serialize(operation, KeptRingWriter.Wire);

        var read = PointSample.Read(kept);

        Assert.NotNull(read);
        Assert.Equal((operation.At, operation.Kind, operation.DurationMs, operation.Request), (read.At, read.Kind, read.DurationMs, read.Request));
        Assert.Equal([41L, 160L, 38L], read.Diagnosis!.AttemptMs);
        Assert.Null(PointSample.Read("not json"));
    }
    // #endregion point-sample-tests
}
