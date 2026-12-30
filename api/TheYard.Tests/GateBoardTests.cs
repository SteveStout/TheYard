using TheYard.Api.Features.Factory;
using TheYard.Application.Features.Factory;
using TheYard.Domain.Features.Factory;

namespace TheYard.Tests;

/// <summary>
/// The releases route's board (ADR: The factory page leads with the gates) on made-up files: a square a release, a
/// failed record never drawn as a pass, a carried pass counted as carried and never as run, a page of cards newest first
/// with older ones before a version, the live release's commit filled in, the stops week by week with quiet weeks kept,
/// "what happened next" only when a release took the stop's number, and the ratchet's run counted from the last
/// release where a number got worse, a number that is better higher getting worse by falling.
/// </summary>
public sealed class GateBoardTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 18, 0, 0, TimeSpan.Zero);

    private static GateCard Card(string version, long? run = 1, int failed = 0, string? carried = null, bool record = true) =>
        new(version, null, run, Now, 600, record ? [new GateCheck("Prettier", true, 9)] : null,
            record ? [new GateSuite("vitest", 10, failed, 3, null), new GateSuite("xunit-cosmos", 30, 0, 9, carried)] : null,
            record ? "ab" : null, null, null, null, false);

    private static GateFiles Files(IReadOnlyList<GateCard> cards, IReadOnlyList<GateStop>? stops = null, IReadOnlyList<GateQualityRow>? quality = null) =>
        new([], cards, stops ?? [], [], quality ?? []);

    private static GateReleasesView Build(GateFiles files, GateQuery? query = null, string live = "9.0.0.5") =>
        GateBoard.Build(files, new GateLive(live, "abcdef1"), null, query ?? new GateQuery(null, null, null, null), Now);

    [Fact]
    public void Each_release_is_one_square_and_a_failed_record_is_its_own_whatever_its_run()
    {
        var cards = new[] { Card("9.0.0.1", run: null), Card("9.0.0.2", record: false, run: null), Card("9.0.0.3", failed: 1), Card("9.0.0.4") };

        var view = Build(Files(cards));

        Assert.Equal("onfr", view.Squares);
        Assert.Equal(cards.Length, view.Squares.Length);
        Assert.Equal(["9.0.0.3"], view.Counts.Failed);
        Assert.Equal(3, view.Counts.WithRecord);
        Assert.Equal(2, view.Counts.WithRun);
        Assert.Equal("9.0.0.3", view.Counts.FirstRun);
    }

    [Fact]
    public void A_carried_pass_is_counted_as_carried()
    {
        var view = Build(Files([Card("9.0.0.1"), Card("9.0.0.2", carried: "9.0.0.1"), Card("9.0.0.3", carried: "9.0.0.1")]));
        Assert.Equal(2, view.Counts.Carried);
        Assert.Equal("9.0.0.1", view.Rows[0].Suites![1].Carried);
    }

    [Fact]
    public void A_page_is_newest_first_and_older_cards_end_before_the_version_named()
    {
        var cards = Enumerable.Range(1, 30).Select(n => Card($"9.0.0.{n}")).ToList();

        var first = Build(Files(cards));
        Assert.Equal(GateBoard.Page, first.Rows.Count);
        Assert.Equal("9.0.0.30", first.Rows[0].Version);
        Assert.True(first.More);

        var older = Build(Files(cards), new GateQuery("9.0.0.23", GateBoard.Older, null, null));
        Assert.Equal(20, older.Rows.Count);
        Assert.Equal("9.0.0.22", older.Rows[0].Version);
        Assert.Equal("9.0.0.3", older.Rows[^1].Version);
        Assert.True(older.More);

        var last = Build(Files(cards), new GateQuery("9.0.0.3", 500, null, null));
        Assert.Equal(["9.0.0.2", "9.0.0.1"], last.Rows.Select(row => row.Version));
        Assert.False(last.More);
    }

    [Fact]
    public void The_live_release_reads_its_commit_from_the_build_and_no_other_card_is_given_one()
    {
        var view = Build(Files([Card("9.0.0.4"), Card("9.0.0.5")]), new GateQuery(null, null, "9.0.0.4", null));
        Assert.Equal("abcdef1", view.Rows[0].Commit);
        Assert.Null(view.Rows[1].Commit);
        Assert.Null(view.Release!.Commit);
    }

    [Fact]
    public void Stops_are_counted_by_job_and_week_with_quiet_weeks_kept_and_the_next_release_only_when_one_took_the_number()
    {
        var stops = new[]
        {
            new GateStop(4, "9.0.0.9", new DateTimeOffset(2026, 12, 29, 6, 0, 0, TimeSpan.Zero), ["browser 1 of 2", "browser 2 of 2"]),
            new GateStop(3, "9.0.0.9", new DateTimeOffset(2026, 12, 29, 5, 0, 0, TimeSpan.Zero), ["dotnet", "cosmos"]),
            new GateStop(2, "9.0.0.4", new DateTimeOffset(2026, 12, 15, 18, 0, 0, TimeSpan.Zero), ["dotnet"]),
            new GateStop(1, "9.0.0.2", new DateTimeOffset(2026, 12, 1, 18, 0, 0, TimeSpan.Zero), []),
        };
        var files = Files([Card("9.0.0.4")], stops);

        var view = Build(files, new GateQuery(null, null, null, 2));
        Assert.Equal(4, view.Stops.Count);
        Assert.Equal(2, view.Stops.ByJob["dotnet"]);
        Assert.Equal(1, view.Stops.ByJob["browser"]);
        Assert.Equal(["browser 1 of 2", "browser 2 of 2"], view.Stops.Latest[0].Failed);
        Assert.Equal(1, view.Stops.Unnamed);
        Assert.Equal(["2026-11-30", "2026-12-07", "2026-12-14", "2026-12-21", "2026-12-28"], view.Stops.Weeks.Select(week => week.Week));
        Assert.Equal([1, 0, 1, 0, 2], view.Stops.Weeks.Select(week => week.Count));
        Assert.Equal(2, view.Stop!.Run);
        Assert.Equal("9.0.0.4", view.Next);

        var unnumbered = Build(files, new GateQuery(null, null, null, 3));
        Assert.Null(unnumbered.Next);
        Assert.Null(Build(files, new GateQuery(null, null, null, 77)).Stop);
    }

    [Fact]
    public void The_ratchet_counts_the_releases_since_a_number_last_got_worse()
    {
        GateQualityRow Row(string version, double comments, double tests) =>
            new(version, "2026-12-01", new Dictionary<string, double> { ["history_or_name_comments"] = comments, ["dotnet_tests_higher_is_better"] = tests });
        var quality = new[] { Row("9.0.0.1", 5, 100), Row("9.0.0.2", 6, 110), Row("9.0.0.3", 4, 120), Row("9.0.0.4", 4, 119), Row("9.0.0.5", 3, 125), Row("9.0.0.6", 2, 125) };

        var ratchet = Build(Files([], quality: quality)).Ratchet;

        Assert.Equal(2, ratchet.InARow);
        Assert.Equal("9.0.0.1", ratchet.First);
        var comments = ratchet.Numbers.Single(number => number.Key == "history_or_name_comments");
        Assert.Equal((5, 2, 1, "9.0.0.2"), (comments.First, comments.Now, comments.Rises, comments.LastRise));
        var tests = ratchet.Numbers.Single(number => number.Key == "dotnet_tests_higher_is_better");
        Assert.Equal((1, "9.0.0.4"), (tests.Rises, tests.LastRise));
        Assert.Equal(6, tests.Line.Count);
    }

    private sealed class Ledger(GateFiles files) : IGateLedger
    {
        public GateFiles Read() => files;
    }

    private sealed class Pages(GatePages? last) : IPageCheck
    {
        public GatePages? Last() => last;
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task The_handler_hands_the_files_the_page_check_and_the_query_to_the_board()
    {
        var pages = new GatePages(252, 252, Now);
        var handler = new ReadReleasesHandler(new Ledger(Files([Card("9.0.0.4"), Card("9.0.0.5")])), new Pages(pages), new GateLive("9.0.0.5", "abcdef1"), new Clock());

        var view = await handler.HandleAsync(new ReadReleasesQuery(null, 1, "9.0.0.4", null), CancellationToken.None);

        Assert.Equal(Now, view.AsOf);
        Assert.Equal(pages, view.Pages);
        Assert.Equal(["9.0.0.5"], view.Rows.Select(row => row.Version));
        Assert.Equal("abcdef1", view.Rows[0].Commit);
        Assert.Equal("9.0.0.4", view.Release!.Version);
    }

    [Fact]
    public void No_sweep_yet_is_no_page_reading()
    {
        Assert.Null(new PageCheckReading(null).Last());
    }

    private static GateReviewRow Review(string version, DateTimeOffset at, string said, int critical = 0, int? fixedCount = null, int? wrong = null) =>
        new(version, at, said, critical, 1, 2, 3, fixedCount, wrong);

    [Fact]
    public void CodeRabbit_is_counted_week_by_week_with_its_misses_and_what_was_fixed_only_where_it_was_tracked()
    {
        var monday = new DateTimeOffset(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);
        var reviews = new[]
        {
            Review("9.0.0.1", monday, "reviewed", fixedCount: 4, wrong: 1),
            Review("9.0.0.2", monday.AddDays(1), "rate limited"),
            Review("9.0.0.3", monday.AddDays(14), "not reviewed"),
            Review("9.0.0.4", monday.AddDays(15), "reviewed", critical: 1, fixedCount: 2, wrong: 0),
        };

        var view = GateBoard.Review(reviews);

        Assert.Equal(["2026-12-07", "2026-12-14", "2026-12-21"], view.Weeks.Select(week => week.Week));
        Assert.Equal([(1, 1, 0), (0, 0, 0), (1, 0, 1)], view.Weeks.Select(week => (week.Reviewed, week.RateLimited, week.NotInTime)));
        Assert.Equal((2, 1, 1), (view.Reviewed, view.RateLimited, view.NotInTime));
        Assert.Equal((1, 4, 8, 12), (view.Critical, view.Major, view.Minor, view.Trivial));
        Assert.Equal((2, 6, 1), (view.Tracked, view.Fixed, view.Wrong));
        Assert.Equal(1, view.Held);
        Assert.Empty(GateBoard.Review([]).Weeks);
    }

    [Fact]
    public void The_counts_say_how_many_carry_each_proof_and_an_empty_file_counts_nothing()
    {
        var attested = Card("9.0.0.2") with { Attested = true };
        var counts = GateBoard.Counts([Card("9.0.0.1", run: null), attested, Card("9.0.0.3") with { Attested = null }]);
        Assert.Equal((3, "9.0.0.1", 3, 2, 1, "9.0.0.2"), (counts.Releases, counts.First, counts.WithRecord, counts.WithRun, counts.Attested, counts.FirstRun));
        Assert.Equal("9.0.0.2", counts.FirstSigned);
        Assert.Null(GateBoard.Counts([Card("9.0.0.1")]).FirstSigned);
        var empty = GateBoard.Counts([]);
        Assert.Equal((0, (string?)null, 0, (string?)null, (string?)null), (empty.Releases, empty.First, empty.Attested, empty.FirstRun, empty.FirstSigned));
        Assert.Equal(new GateRatchetView(null, null, null, 0, []), GateBoard.Ratchet([]) with { Numbers = [] });
    }

    [Theory]
    [InlineData("browser 1 of 2", "browser")]
    [InlineData("browser 2 of 2", "browser")]
    [InlineData("dotnet", "dotnet")]
    [InlineData("promote", "promote")]
    public void A_failed_job_is_its_gate_yml_job(string failed, string job) => Assert.Equal(job, GateBoard.JobOf(failed));

    [Theory]
    [InlineData("local")]
    [InlineData("abc")]
    public void A_build_with_no_real_commit_names_none(string commit)
    {
        var view = GateBoard.Build(Files([Card("9.0.0.5")]), new GateLive("9.0.0.5", commit), null, new GateQuery(null, null, null, null), Now);
        Assert.Null(view.Rows[0].Commit);
    }

    [Fact]
    public void A_page_asked_for_too_many_or_too_few_cards_is_held_to_one_to_twenty()
    {
        var cards = Enumerable.Range(1, 30).Select(n => Card($"9.0.0.{n}")).ToList();
        Assert.Equal(GateBoard.Older, Build(Files(cards), new GateQuery(null, 500, null, null)).Rows.Count);
        Assert.Single(Build(Files(cards), new GateQuery(null, 0, null, null)).Rows);
        Assert.Equal("9.0.0.30", Build(Files(cards), new GateQuery("9.9.9.9", 3, null, null)).Rows[0].Version);
    }

    [Fact]
    public void A_long_history_is_thinned_to_its_line_with_the_first_and_newest_kept()
    {
        var quality = Enumerable.Range(0, 200).Select(n => new GateQualityRow($"9.0.0.{n}", "2026-12-01", new Dictionary<string, double> { ["blocking_waits"] = n })).ToList();
        var line = Build(Files([], quality: quality)).Ratchet.Numbers.Single().Line;
        Assert.Equal(GateBoard.LinePoints, line.Count);
        Assert.Equal((0, 199), (line[0], line[^1]));
    }
}
