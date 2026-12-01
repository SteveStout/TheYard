using Microsoft.EntityFrameworkCore;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure;
using TheYard.Infrastructure.Features.Admin.Foreman;

namespace TheYard.Tests;

/// <summary>
/// Schema foreman through EF Core (ADR: The Foreman gets a model) on a SQLite file born and thrown away with the test:
/// a fake cannot prove the lease, which is the store's own key refusing a second insert and its conditional update
/// refusing a second retake (RULE 79, the throwaway case).
/// </summary>
public sealed class EfForemanStoreTests : IDisposable
{
    private static readonly DateOnly Night = new(2026, 11, 30);
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"theyard-foreman-{Guid.NewGuid():N}.db");

    public EfForemanStoreTests()
    {
        using var db = new YardDbContext(Connection.Options());
        db.Database.Migrate();
    }

    private YardConnection Connection => new(YardProvider.Sqlite, $"Data Source={_file};Pooling=False");

    private EfForemanStore Store() => new(() => new PlainFactory(Connection));

    private static ForemanRun Running(int attempt, long startedMs) =>
        new(Night, attempt, "running", startedMs, null, "1.0.5.223", 0, 0, 0, 0, 0, ForemanPrices.Known, null, null, null);

    [Fact]
    public async Task The_nights_row_is_its_lease_a_second_insert_does_nothing()
    {
        var store = Store();
        Assert.True(await store.StartAsync(Running(1, 1000), CancellationToken.None));
        Assert.False(await Store().StartAsync(Running(1, 2000), CancellationToken.None));
        Assert.Equal(1000, (await store.RunAsync(Night, CancellationToken.None))!.StartedMs);
    }

    [Fact]
    public async Task A_retake_takes_the_next_attempt_once_and_a_second_retake_of_the_same_attempt_fails()
    {
        var store = Store();
        await store.StartAsync(Running(1, 1000), CancellationToken.None);
        Assert.True(await store.RetakeAsync(Running(2, 5000), CancellationToken.None));
        Assert.False(await Store().RetakeAsync(Running(2, 6000), CancellationToken.None));
        var kept = await store.RunAsync(Night, CancellationToken.None);
        Assert.Equal((2, 5000L, "running"), (kept!.Attempt, kept.StartedMs, kept.Status));
    }

    [Fact]
    public async Task A_finished_run_keeps_its_tokens_prices_page_and_sentences_and_reads_back_its_cost()
    {
        var store = Store();
        await store.StartAsync(Running(1, 1000), CancellationToken.None);
        var finished = Running(1, 1000) with { Status = "done", FinishedMs = 42_000, TokensIn = 18_240, TokensCached = 6_000, TokensOut = 2_410, ToolCalls = 6, Retries = 1, TraceId = "7c1e52a0", PageJson = "{}" };
        await store.FinishAsync(finished, [new ForemanFinding(0, 1, "kept", "[]", true), new ForemanFinding(0, 2, "dropped", "[]", false)], CancellationToken.None);

        var read = Assert.Single(await store.RecentAsync(5, CancellationToken.None));
        Assert.Equal((6, 1, "7c1e52a0", "{}"), (read.ToolCalls, read.Retries, read.TraceId, read.PageJson));
        Assert.Equal(41.0, read.Seconds);
        Assert.Equal((12_240 * 0.25m + 6_000 * 0.025m + 2_410 * 2.00m) / 1_000_000m, read.Cost);
        var findings = await store.FindingsAsync(Night, CancellationToken.None);
        Assert.Equal([(1, "kept", true), (2, "dropped", false)], findings.Select(finding => (finding.Ordinal, finding.Text, finding.Kept)));
        Assert.True(findings[0].Id > 0);
    }

    [Fact]
    public async Task A_retaken_night_replaces_its_sentences_unless_a_person_graded_one()
    {
        var store = Store();
        await store.StartAsync(Running(1, 1000), CancellationToken.None);
        await store.FinishAsync(Running(1, 1000) with { Status = "done" }, [new ForemanFinding(0, 1, "first", "[]", true)], CancellationToken.None);
        await store.FinishAsync(Running(2, 2000) with { Status = "done" }, [new ForemanFinding(0, 1, "second", "[]", true)], CancellationToken.None);
        Assert.Equal("second", Assert.Single(await store.FindingsAsync(Night, CancellationToken.None)).Text);

        await using (var db = new YardDbContext(Connection.Options()))
        {
            int id = (await db.Set<ForemanFindingRow>().SingleAsync()).Id;
            db.Add(new ForemanGradeRow { FindingId = id, Verdict = "agree", AtMs = 3000 });
            await db.SaveChangesAsync();
        }
        await store.FinishAsync(Running(3, 3000) with { Status = "done" }, [new ForemanFinding(0, 1, "third", "[]", true)], CancellationToken.None);
        Assert.Equal("second", Assert.Single(await store.FindingsAsync(Night, CancellationToken.None)).Text);
    }

    [Fact]
    public async Task The_price_row_is_one_row_replaced_by_each_good_read()
    {
        var store = Store();
        Assert.Null(await store.PricesAsync(CancellationToken.None));
        await store.KeepPricesAsync(new ForemanPrices(0.25m, 0.025m, 2m, 100), CancellationToken.None);
        await store.KeepPricesAsync(new ForemanPrices(0.30m, 0.030m, 2.4m, 200), CancellationToken.None);
        Assert.Equal(new ForemanPrices(0.30m, 0.030m, 2.4m, 200), await store.PricesAsync(CancellationToken.None));
    }

    [Fact]
    public async Task A_store_not_attached_says_so()
    {
        var store = new EfForemanStore(() => null);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RecentAsync(1, CancellationToken.None));
    }

    [Fact]
    public async Task Recent_nights_come_newest_first_and_a_long_note_or_version_is_cut_to_its_column()
    {
        var store = Store();
        foreach (int day in new[] { 28, 30, 29 })
        {
            var run = Running(1, day) with { Night = new DateOnly(2026, 11, day) };
            await store.StartAsync(run, CancellationToken.None);
            await store.FinishAsync(run with { Status = "failed", Note = new string('n', 500), Version = new string('v', 50) }, [], CancellationToken.None);
        }
        var recent = await store.RecentAsync(2, CancellationToken.None);
        Assert.Equal([new DateOnly(2026, 11, 30), new DateOnly(2026, 11, 29)], recent.Select(run => run.Night));
        Assert.Equal((400, 40), (recent[0].Note!.Length, recent[0].Version.Length));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }

    private sealed class PlainFactory(YardConnection connection) : IDbContextFactory<YardDbContext>
    {
        public YardDbContext CreateDbContext() => new(connection.Options());
    }
}
