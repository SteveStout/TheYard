using System.Text.Json;
using TheYard.Api.Features.Factory;
using TheYard.Application.Features.Factory;
using TheYard.Domain.Features.Factory;

namespace TheYard.Tests;

/// <summary>
/// The software factory's reading (ADR: The software factory is a page of its own, and ADR: A lane is private until it is
/// marked public): what a posted lane may hold, which versions are listed and which are only counted, the four figures
/// on Central days, a stopped run shown only for a public lane, a lane page by key or by a listed version, the gate's
/// files read without their lane names, and the store read back once so a release does not blank the page. Every name
/// here is made up.
/// </summary>
public sealed class FactoryBoardTests
{
    /// <summary>Tuesday 29 December 2026, 2:58 PM Central.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 20, 58, 0, TimeSpan.Zero);

    private static DateTimeOffset Central(int day, int hour, int minute) => new(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(-6));

    private static FactoryShip Ship(string version, DateTimeOffset at, FactoryReview review = FactoryReview.Reviewed, int? tests = 8417, int? live = 900) =>
        new(version, at, review, tests, 40, live);

    private static readonly FactorySeed[] Seeds =
    [
        new("1.0.5.24", "f7e000a", "Every check waits", "Tests", null, null),
        new("1.0.5.22", "1239619", "A route under budget", "Speed", "It loads faster.", new FactoryMetric("bytes", 153_336, 143_475)),
    ];

    private static readonly FactoryShip[] Ships =
    [
        Ship("1.0.5.24", Central(29, 14, 56), tests: null, live: null),
        Ship("1.0.5.23", Central(29, 10, 34)),
        Ship("1.0.5.22", Central(29, 9, 6), FactoryReview.NotReviewed),
        Ship("1.0.5.21", Central(28, 23, 40)),
        Ship("1.0.5.20", Central(20, 8, 0), FactoryReview.RateLimited),
    ];

    private static FactoryLane Lane(string key, string title, string state, string? version = null, IReadOnlyList<long>? runs = null, DateTimeOffset? started = null) =>
        new(key, title, "Search", null, "Claude Opus 5.5", state, null, started ?? Central(29, 13, 6), state is FactoryRules.Live ? Central(29, 10, 40) : null, 2, 6, 1, version, null, runs ?? [], Now.AddSeconds(-30));

    private static FactoryInput Input(FactoryReading? reading = null, IReadOnlyList<FactoryLane>? lanes = null, IReadOnlyList<FactoryRed>? reds = null) =>
        new(reading, lanes ?? [], Ships, reds ?? [], Seeds);

    [Fact]
    public void A_post_is_held_to_the_fields_the_rule_names_and_a_bad_key_or_long_title_drops_the_lane()
    {
        var post = new FactoryLanePost("9f2c1a", "  Search   indexing ", "searching", new string('x', 201), "Claude Opus 5.5", "building", null, Now.AddHours(-2), null, 2, 6, 1, "not-a-version", "ZZZ", [5, 5, -1]);
        var (lane, wrong) = FactoryRules.Admit(post, Now);
        Assert.Null(wrong);
        Assert.Equal(("Search indexing", "Other", (string?)null, (string?)null, (string?)null), (lane!.Title, lane.Area, lane.Note, lane.Version, lane.Commit));
        Assert.Equal([5L], lane.GateRuns);
        Assert.True(lane.Running);
        Assert.Null(FactoryRules.Admit(post with { Title = new string('t', 61) }, Now).Lane);
        Assert.Null(FactoryRules.Admit(post with { Key = "example1230" }, Now).Lane);
        Assert.Null(FactoryRules.Admit(post with { Title = "<script>" }, Now).Lane);
        Assert.Equal("Docs", FactoryRules.AreaOf("docs"));
        Assert.Null(FactoryRules.Admit(post with { StartedAt = Now.AddHours(1) }, Now).Lane!.StartedAt);
    }

    [Fact]
    public void Only_listed_versions_are_cards_and_the_rest_are_counted_in_their_day()
    {
        var view = FactoryBoard.Build(Input(), "7d", Now);
        Assert.Equal(["1.0.5.24", "1.0.5.22"], view.Cards.Select(card => card.Version));
        Assert.Equal("1.0.5.22", view.Cards[1].Key);
        Assert.Equal(new FactoryMetric("bytes", 153_336, 143_475), view.Cards[1].Metric);
        Assert.Equal(4, view.Versions);
        Assert.Equal(1, view.UnlistedToday);
        Assert.Equal(new FactoryFigures(3, 4, 8417, 0), view.Figures);
        Assert.Equal(["2026-12-29", "2026-12-28"], view.Days.Select(day => day.Date));
        Assert.Equal("Tuesday 29 December", view.Days[0].Label);
        Assert.Equal((3, 2, 1), (view.Days[0].Shipped, view.Days[0].Rows.Count, view.Days[0].Unlisted));
        Assert.Empty(view.Days[1].Rows);
        Assert.Equal("1.0.5.24", view.LastListed!.Version);
        Assert.Equal(5, FactoryBoard.Build(Input(), "all", Now).Versions);
        Assert.Equal("7d", FactoryBoard.WindowOf("1y"));
    }

    [Fact]
    public void A_stopped_run_is_a_row_only_when_a_public_lane_owns_it_and_every_stop_counts()
    {
        var reds = new[] { new FactoryRed(111, Central(29, 12, 0), ["browser 1 of 2"]), new FactoryRed(222, Central(29, 11, 0), ["dotnet"]), new FactoryRed(333, Central(10, 11, 0), ["dotnet"]) };
        var lane = Lane("9f2c1a", "Search indexing", FactoryRules.Stopped, runs: [111]);
        var view = FactoryBoard.Build(Input(new FactoryReading(Now.AddSeconds(-30), 2, ["9f2c1a"]), [lane], reds), "7d", Now);
        var stop = Assert.Single(view.Days[0].Rows, row => row.Version is null);
        Assert.Equal(("Search indexing", "browser 1 of 2"), (stop.Title, stop.Failed.Single()));
        Assert.Equal((1, 2), (view.Days[0].StoppedUnlisted, view.Days[0].Stopped));
        Assert.Equal(2, view.Figures.Stopped);
        var running = Assert.Single(view.Running);
        Assert.Equal(["browser 1 of 2"], running.Failed);
        Assert.Equal((false, 2), (view.Quiet, view.PrivateRunning));
    }

    [Fact]
    public void The_server_is_quiet_after_three_minutes_and_running_lanes_come_newest_first()
    {
        var older = Lane("aaaaaa", "Older lane", FactoryRules.Building, started: Central(29, 9, 0));
        var newer = Lane("bbbbbb", "Newer lane", FactoryRules.Gate, started: Central(29, 13, 0));
        var view = FactoryBoard.Build(Input(new FactoryReading(Now.AddMinutes(-4), 0, ["aaaaaa", "bbbbbb"]), [older, newer]), "7d", Now);
        Assert.True(view.Quiet);
        Assert.Equal(["Newer lane", "Older lane"], view.Running.Select(entry => entry.Title));
        Assert.True(FactoryBoard.Build(Input(), "7d", Now).Quiet);
    }

    [Fact]
    public void A_lane_page_opens_by_key_or_by_a_listed_version_and_never_for_an_unlisted_one()
    {
        var shipped = Lane("cccccc", "Docs search", FactoryRules.Live, version: "1.0.5.23");
        var input = Input(lanes: [shipped]);
        var byKey = FactoryBoard.Lane(input, "cccccc", Now)!;
        Assert.Equal(("1.0.5.23", FactoryRules.Live, "Claude Opus 5.5", 8417), (byKey.Version, byKey.State, byKey.Model, byKey.Tests));
        Assert.Equal("cccccc", FactoryBoard.Build(input, "7d", Now).Cards.Single(card => card.Version == "1.0.5.23").Key);
        Assert.Equal("A route under budget", FactoryBoard.Lane(input, "1.0.5.22", Now)!.Title);
        Assert.Null(FactoryBoard.Lane(input, "1.0.5.21", Now));
        Assert.Null(FactoryBoard.Lane(input, "example1230", Now));
    }

    [Fact]
    public void The_gate_files_are_read_without_the_lane_a_stopped_run_named()
    {
        using var findings = JsonDocument.Parse("""{"rows":[{"version":"1.0.5.21","at":"2026-12-28T05:00:00Z","reviewed":"full"},{"version":"1.0.5.22","at":"2026-12-29T15:00:00Z","reviewed":"rate limited"},{"version":"1.0.5.23","at":"2026-12-29T16:00:00Z","reviewed":"not reviewed, no completed review inside the ceiling"}]}""");
        using var tests = JsonDocument.Parse("""{"version":"1.0.5.23","ranAt":"2026-12-29T16:10:00Z","changedLines":12,"suites":[{"passed":10},{"passed":5}],"reds":[{"run":9,"lane":"example1230-exampleco","at":"2026-12-29T15:30:00Z","failed":["gate"]}],"history":[{"version":"1.0.5.22","ranAt":"2026-12-29T15:06:00Z","passed":14,"changedLines":483,"liveSeconds":2535}]}""");
        using var reds = JsonDocument.Parse("""{"rows":[{"run":8,"version":"1.0.5.21","lane":"example1230","at":"2026-12-28T04:00:00Z","failed":["dotnet"]}]}""");
        using var listed = JsonDocument.Parse("""{"versions":[{"version":"1.0.5.22","title":"A route under budget","area":"Speed"},{"version":"1.0.5.23","title":"<b>bad</b>","area":"Docs"}]}""");
        var (ships, stops, seeds) = FactoryLedgerFile.Parse(findings.RootElement, tests.RootElement, reds.RootElement, listed.RootElement);
        Assert.Equal(new FactoryShip("1.0.5.22", new DateTimeOffset(2026, 12, 29, 15, 6, 0, TimeSpan.Zero), FactoryReview.RateLimited, 14, 483, 2535), ships.Single(ship => ship.Version == "1.0.5.22"));
        Assert.Equal((15, 12, (int?)null, FactoryReview.NotReviewed), ships.Single(ship => ship.Version == "1.0.5.23") is var s ? (s.Tests!.Value, s.Lines!.Value, s.LiveSeconds, s.Review) : default);
        Assert.Equal([8L, 9L], stops.Select(stop => stop.Run).Order());
        Assert.Single(seeds);
        string all = JsonSerializer.Serialize(new { ships, stops, seeds });
        Assert.DoesNotContain("example", all, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(FactoryLedgerFile.Parse(null, null, null, null).Ships);
    }

    [Fact]
    public async Task A_release_reads_the_lanes_back_and_only_a_changed_lane_is_written_again()
    {
        var log = new CountingLog();
        var lane = Lane("dddddd", "Search indexing", FactoryRules.Building);
        await new FactoryKeeper(log).KeepAsync([lane], new FactoryReading(Now, 1, ["dddddd"]), CancellationToken.None);
        var fresh = new FactoryKeeper(log);
        var (reading, lanes) = await fresh.CurrentAsync(Now, CancellationToken.None);
        Assert.Equal((1, "Search indexing"), (reading!.PrivateRunning, lanes.Single().Title));
        await fresh.KeepAsync([lane with { SeenAt = Now.AddMinutes(1) }], new FactoryReading(Now.AddMinutes(1), 0, ["dddddd"]), CancellationToken.None);
        await fresh.KeepAsync([lane with { Step = 3, SeenAt = Now.AddMinutes(2) }], new FactoryReading(Now.AddMinutes(2), 0, ["dddddd"]), CancellationToken.None);
        Assert.Equal([1, 0, 1], log.Written);
    }

    [Fact]
    public void The_memory_log_keeps_a_year_and_no_more_than_its_cap()
    {
        var lanes = Enumerable.Range(0, MemoryFactoryLog.MostLanes + 3)
            .Select(i => Lane(i.ToString("x6", System.Globalization.CultureInfo.InvariantCulture), "Lane", FactoryRules.Ended) with { SeenAt = Now.AddMinutes(-i) })
            .Append(Lane("eeeeee", "Old", FactoryRules.Ended) with { SeenAt = Now.AddDays(-400) })
            .ToDictionary(lane => lane.Key);
        MemoryFactoryLog.Trim(lanes, Now);
        Assert.Equal(MemoryFactoryLog.MostLanes, lanes.Count);
        Assert.DoesNotContain("eeeeee", lanes.Keys);
    }

    /// <summary>A memory log that counts the lanes each keep writes.</summary>
    private sealed class CountingLog : IFactoryLog
    {
        private readonly MemoryFactoryLog _inner = new("kept in the test");

        /// <summary>The lanes written by each keep, in order.</summary>
        public List<int> Written { get; } = [];

        public Task<TheYard.Application.Shared.History.PlanHistoryAvailability> AvailabilityAsync(CancellationToken cancellation) => _inner.AvailabilityAsync(cancellation);

        public Task KeepAsync(IReadOnlyList<FactoryLane> lanes, FactoryReading reading, CancellationToken cancellation)
        {
            Written.Add(lanes.Count);
            return _inner.KeepAsync(lanes, reading, cancellation);
        }

        public Task<(FactoryReading? Reading, IReadOnlyList<FactoryLane> Lanes)> ReadAsync(DateTimeOffset since, CancellationToken cancellation) => _inner.ReadAsync(since, cancellation);
    }
}
