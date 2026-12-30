using System.Text.Json;
using TheYard.Api.Features.Factory;
using TheYard.Application.Features.Factory;
using TheYard.Domain.Features.Factory;

namespace TheYard.Tests;

/// <summary>
/// Every version a lane ships, and what the page may say of a lane once its reading moves on (ADR: The software factory is
/// a page of its own, the addendum on every version and the count; ADR: A lane is private until it is marked public): a
/// version already kept is never replaced by null, a lane keeps twenty versions with their commits, a version's own
/// listed entry names its card, an older document with one version still reads, a stored lane a fresh reading no longer
/// lists reads ended, and the count of site lanes at work is a number and nothing else. Every name here is made up.
/// </summary>
public sealed class FactoryVersionsTests
{
    /// <summary>Tuesday 29 December 2026, 2:58 PM Central.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 20, 58, 0, TimeSpan.Zero);

    private static FactoryLanePost Post(string? version = null, string? state = "building", IReadOnlyList<FactoryShippedPost>? versions = null, DateTimeOffset? finished = null) =>
        new("abc123", "Example lane title", "Design", "Example lane sentence.", "Claude Opus 5.5", state, null, Now.AddHours(-2), finished, 2, 6, 1, version, null, [7], versions);

    private static (KeepFactoryReadingHandler Keep, ReadFactoryHandler Read, Ledger Ledger, Clock Clock) Handlers()
    {
        var clock = new Clock { Now = Now };
        var keeper = new FactoryKeeper(new MemoryFactoryLog("kept in the test"));
        var ledger = new Ledger();
        return (new KeepFactoryReadingHandler(keeper, clock), new ReadFactoryHandler(keeper, ledger, clock), ledger, clock);
    }

    private static FactoryShip Ship(string version, int minutesAgo) => new(version, Now.AddMinutes(-minutesAgo), FactoryReview.Reviewed, 8417, 40, 900);

    [Fact]
    public async Task A_version_already_kept_is_never_replaced_by_null_and_a_finished_lane_with_one_reads_live()
    {
        var (keep, read, ledger, _) = Handlers();
        ledger.Ships = [Ship("1.0.5.30", 30)];
        await keep.HandleAsync(new KeepFactoryReadingCommand([Post("1.0.5.30") with { Commit = "abcdef1" }], 0), CancellationToken.None);
        await keep.HandleAsync(new KeepFactoryReadingCommand([Post(state: "ended", finished: Now.AddMinutes(-1))], 0), CancellationToken.None);
        var answer = await read.HandleAsync(new ReadFactoryQuery("7d", "abc123"), CancellationToken.None);
        Assert.Equal((FactoryRules.Live, "1.0.5.30", "abcdef1"), (answer.Lane!.State, answer.Lane.Version, answer.Lane.Commit));
        Assert.Equal(["1.0.5.30"], answer.Lane.Versions.Select(shipped => shipped.Version));
        Assert.Equal(["1.0.5.30"], answer.View.Cards.Select(card => card.Version));
    }

    [Fact]
    public async Task The_tags_read_carries_the_count_the_clock_and_the_strips_words_and_no_cards_or_days()
    {
        var (keep, read, ledger, _) = Handlers();
        ledger.Ships = [Ship("1.0.5.30", 90), Ship("1.0.5.31", 30)];
        ledger.Seeds = [new FactorySeed("1.0.5.31", "abcdef2", "Example version title", "Docs", "Example version sentence.", null)];
        await keep.HandleAsync(new KeepFactoryReadingCommand([Post()], 1, 2), CancellationToken.None);
        var whole = (await read.HandleAsync(new ReadFactoryQuery("7d", null), CancellationToken.None)).View;
        var busy = (await read.HandleAsync(new ReadFactoryQuery("7d", null, Busy: true), CancellationToken.None)).View;

        Assert.NotEmpty(whole.Cards);
        Assert.NotEmpty(whole.Days);
        Assert.Equal((0, 0), (busy.Cards.Count, busy.Days.Count));
        Assert.Equal((whole.TheyardRunning, whole.Quiet, whole.ReadingAt, whole.Running.Count, whole.LastListed), (busy.TheyardRunning, busy.Quiet, busy.ReadingAt, busy.Running.Count, busy.LastListed));
    }

    [Fact]
    public void A_lane_keeps_every_version_it_shipped_with_its_commit_twenty_at_most_and_the_newest_is_its_version()
    {
        var posted = Enumerable.Range(1, 25).Select(n => new FactoryShippedPost($"1.0.5.{n}", $"{n:x7}")).Append(new FactoryShippedPost("not-a-version", "abcdef1")).ToList();
        var (lane, _) = FactoryRules.Admit(Post(versions: posted), Now);
        Assert.Equal(FactoryRules.MostVersions, lane!.ShippedVersions().Count);
        Assert.Equal(("1.0.5.6", "0000006"), (lane.ShippedVersions()[0].Version, lane.ShippedVersions()[0].Commit));
        Assert.Equal(("1.0.5.25", "0000019"), (lane.Version, lane.Commit));
        var merged = FactoryRules.Merge(lane, lane with { Version = null, Commit = null, Versions = [] });
        Assert.Equal(20, merged.ShippedVersions().Count);
        Assert.Equal("1.0.5.25", merged.Version);
    }

    [Fact]
    public async Task Every_version_of_a_lane_is_a_card_and_a_versions_own_listed_entry_names_it()
    {
        var (keep, read, ledger, _) = Handlers();
        ledger.Ships = [Ship("1.0.5.30", 90), Ship("1.0.5.31", 60), Ship("1.0.5.32", 30)];
        ledger.Seeds = [new FactorySeed("1.0.5.31", "abcdef2", "Example version title", "Docs", "Example version sentence.", null)];
        var versions = new[] { new FactoryShippedPost("1.0.5.30", "abcdef1"), new FactoryShippedPost("1.0.5.31", null), new FactoryShippedPost("1.0.5.32", "abcdef3") };
        await keep.HandleAsync(new KeepFactoryReadingCommand([Post("1.0.5.32", "ended", versions, Now.AddMinutes(-5))], 0), CancellationToken.None);
        var answer = await read.HandleAsync(new ReadFactoryQuery("7d", "abc123"), CancellationToken.None);
        Assert.Equal(["1.0.5.32", "1.0.5.31", "1.0.5.30"], answer.View.Cards.Select(card => card.Version));
        Assert.Equal(("Example version title", "Example version sentence.", "abcdef2"), (answer.View.Cards[1].Title, answer.View.Cards[1].Note, answer.View.Cards[1].Commit));
        Assert.Equal(("Example lane title", "Example lane sentence."), (answer.View.Cards[0].Title, answer.View.Cards[0].Note));
        Assert.Equal(0, answer.View.UnlistedToday);
        Assert.Equal("Example lane title", answer.Lane!.Title);
        Assert.Equal(["1.0.5.32", "1.0.5.31", "1.0.5.30"], answer.Lane.Versions.Select(shipped => shipped.Version));
        Assert.Equal("Example version title", answer.Lane.Versions[1].Title);
        Assert.Equal(Now.AddMinutes(-60), answer.Lane.Versions[1].LandedAt);
    }

    [Fact]
    public void An_older_stored_lane_with_one_version_and_no_list_still_reads()
    {
        const string stored = """{"key":"abc123","title":"Example lane title","area":"Design","note":null,"model":null,"state":"live","queued_at":null,"started_at":"2026-12-29T18:00:00+00:00","finished_at":"2026-12-29T20:00:00+00:00","step":null,"steps":null,"attempt":1,"version":"1.0.5.30","commit":"abcdef1","gate_runs":[5],"seen_at":"2026-12-29T20:50:00+00:00"}""";
        var lane = JsonSerializer.Deserialize<FactoryLane>(stored, CosmosStore.Json)!;
        Assert.Equal([new FactoryShipped("1.0.5.30", "abcdef1")], lane.ShippedVersions());
        var view = FactoryBoard.Build(new FactoryInput(null, [lane], [Ship("1.0.5.30", 60)], [], []), "7d", Now);
        Assert.Equal(["1.0.5.30"], view.Cards.Select(card => card.Version));
    }

    [Fact]
    public void A_stored_lane_a_fresh_reading_does_not_list_reads_ended_with_no_clock_and_a_stale_reading_leaves_it()
    {
        var (lane, _) = FactoryRules.Admit(Post(), Now.AddMinutes(-10));
        var fresh = new FactoryInput(new FactoryReading(Now.AddMinutes(-1), 0, [], 0), [lane!], [], [], []);
        var ended = FactoryBoard.Lane(fresh, "abc123", Now)!;
        Assert.Equal((FactoryRules.Ended, Now.AddMinutes(-10)), (ended.State, ended.FinishedAt));
        var stale = fresh with { Reading = new FactoryReading(Now.AddMinutes(-4), 0, [], 0) };
        Assert.Equal((FactoryRules.Building, (DateTimeOffset?)null), (FactoryBoard.Lane(stale, "abc123", Now)!.State, FactoryBoard.Lane(stale, "abc123", Now)!.FinishedAt));
        var listed = fresh with { Reading = new FactoryReading(Now.AddMinutes(-1), 0, ["abc123"], 1) };
        Assert.Equal(FactoryRules.Building, FactoryBoard.Lane(listed, "abc123", Now)!.State);
    }

    [Fact]
    public async Task The_count_of_site_lanes_at_work_is_a_number_held_to_its_range_and_none_when_the_reading_is_stale()
    {
        var (keep, read, _, clock) = Handlers();
        await keep.HandleAsync(new KeepFactoryReadingCommand([], 1, 3), CancellationToken.None);
        Assert.Equal(3, (await read.HandleAsync(new ReadFactoryQuery("7d", null), CancellationToken.None)).View.TheyardRunning);
        await keep.HandleAsync(new KeepFactoryReadingCommand([], 0, 5000), CancellationToken.None);
        Assert.Equal(999, (await read.HandleAsync(new ReadFactoryQuery("7d", null), CancellationToken.None)).View.TheyardRunning);
        await keep.HandleAsync(new KeepFactoryReadingCommand([], 0), CancellationToken.None);
        Assert.Equal(0, (await read.HandleAsync(new ReadFactoryQuery("7d", null), CancellationToken.None)).View.TheyardRunning);
        await keep.HandleAsync(new KeepFactoryReadingCommand([], 0, 2), CancellationToken.None);
        clock.Now = Now.AddMinutes(4);
        var stale = (await read.HandleAsync(new ReadFactoryQuery("7d", null), CancellationToken.None)).View;
        Assert.Equal((true, 0), (stale.Quiet, stale.TheyardRunning));
    }

    [Fact]
    public void The_wire_carries_each_version_with_its_commit_and_the_count_as_snake_case()
    {
        const string body = """{"lanes":[{"key":"abc123","title":"Example lane title","versions":[{"version":"1.0.5.30","commit":"abcdef1"}]}],"private_running":1,"theyard_running":2}""";
        var wire = JsonSerializer.Deserialize<FactoryEndpoints.SnapshotWire>(body, FactoryEndpoints.WireFormat)!;
        Assert.Equal((1, 2), (wire.PrivateRunning, wire.TheyardRunning));
        Assert.Equal([new FactoryShippedPost("1.0.5.30", "abcdef1")], wire.Lanes![0].Versions!);
        var view = FactoryBoard.Build(new FactoryInput(new FactoryReading(Now, 0, [], 2), [], [], [], []), "7d", Now);
        string json = JsonSerializer.Serialize(view, FactoryEndpoints.WireFormat);
        Assert.Contains("\"theyard_running\":2", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_version_the_checked_in_list_names_has_its_own_title_a_note_that_is_not_the_title_and_a_changelog_line()
    {
        using var listed = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo.Root(), "data", "factory-public.json")));
        var (_, _, seeds) = FactoryLedgerFile.Parse(null, null, null, listed.RootElement);
        string changelog = File.ReadAllText(Path.Combine(Repo.Root(), "docs", "CHANGELOG.md"));
        Assert.Equal(listed.RootElement.GetProperty("versions").GetArrayLength(), seeds.Count);
        Assert.All(seeds, seed => Assert.Contains($"**{seed.Version}**", changelog, StringComparison.Ordinal));
        Assert.Equal(seeds.Count, seeds.Select(seed => seed.Title).Distinct(StringComparer.Ordinal).Count());
        Assert.All(seeds.Where(seed => seed.Note is not null), seed => Assert.False(seed.Note!.TrimEnd('.').Equals(seed.Title, StringComparison.OrdinalIgnoreCase), seed.Version));
        Assert.All(["1.0.5.427", "1.0.5.429", "1.0.5.430", "1.0.5.431"], version => Assert.NotNull(seeds.Single(seed => seed.Version == version).Note));
    }

    private sealed class Ledger : IFactoryLedger
    {
        public IReadOnlyList<FactoryShip> Ships { get; set; } = [];

        public IReadOnlyList<FactorySeed> Seeds { get; set; } = [];

        public (IReadOnlyList<FactoryShip> Ships, IReadOnlyList<FactoryRed> Reds, IReadOnlyList<FactorySeed> Seeds) Read() => (Ships, [], Seeds);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
