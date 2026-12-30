using TheYard.Application.Features.Factory;
using TheYard.Domain.Features.Factory;

namespace TheYard.Tests;

/// <summary>
/// The factory slice's two handlers built with no host (ADR: The software factory is a page of its own, and ADR: A request
/// is a query or a command): <see cref="KeepFactoryReadingHandler"/> admits a box's posted lanes one by one and says
/// what it kept and dropped, and <see cref="ReadFactoryHandler"/> builds the page from what was kept and what the gate's
/// files hold. Every field rule of <see cref="FactoryRules"/> is held here case by case. Every name is made up.
/// </summary>
public sealed class FactoryHandlerTests
{
    /// <summary>Tuesday 29 December 2026, 2:58 PM Central.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 29, 20, 58, 0, TimeSpan.Zero);

    private static FactoryLanePost Post(string key = "abc123", string title = "Example search page", string? state = "building", string? version = null, string? area = "search") =>
        new(key, title, area, "One plain sentence.", "Claude Opus 5.5", state, null, Now.AddHours(-1), null, 2, 6, 1, version, null, [7]);

    private static (KeepFactoryReadingHandler Keep, ReadFactoryHandler Read, FakeLedger Ledger) Handlers(DateTimeOffset? at = null)
    {
        var clock = new FixedClock(at ?? Now);
        var keeper = new FactoryKeeper(new MemoryFactoryLog("kept in the test"));
        var ledger = new FakeLedger();
        return (new KeepFactoryReadingHandler(keeper, clock), new ReadFactoryHandler(keeper, ledger, clock), ledger);
    }

    [Fact]
    public async Task A_reading_keeps_the_good_lanes_drops_the_bad_and_names_the_first_wrong_one()
    {
        var (keep, read, _) = Handlers();
        var kept = await keep.HandleAsync(new KeepFactoryReadingCommand([Post(), Post(key: "NOT-HEX"), Post(key: "def456", title: "")], 2), CancellationToken.None);
        Assert.Equal((Now, 1, 2), (kept.At, kept.Kept, kept.Dropped));
        Assert.StartsWith("key is 6 to 40", kept.FirstWrong, StringComparison.Ordinal);
        var answer = await read.HandleAsync(new ReadFactoryQuery("7d", null), CancellationToken.None);
        Assert.Equal((Now, 2, false), (answer.View.ReadingAt!.Value, answer.View.PrivateRunning, answer.View.Quiet));
        Assert.Equal(["abc123"], answer.View.Running.Select(lane => lane.Key));
        Assert.Equal("Search", answer.View.Running[0].Area);
        Assert.Null(answer.Lane);
    }

    [Fact]
    public async Task A_post_past_the_cap_is_counted_as_dropped_and_never_kept()
    {
        var (keep, read, _) = Handlers();
        var posts = Enumerable.Range(0, FactoryRules.MostLanes + 4).Select(i => Post(key: $"{i + 0x100000:x6}")).ToList();
        var kept = await keep.HandleAsync(new KeepFactoryReadingCommand(posts, 0), CancellationToken.None);
        Assert.Equal((FactoryRules.MostLanes, 4, (string?)null), (kept.Kept, kept.Dropped, kept.FirstWrong));
        var answer = await read.HandleAsync(new ReadFactoryQuery(null, null), CancellationToken.None);
        Assert.Equal(FactoryRules.MostLanes, answer.View.Running.Count);
        Assert.Equal("7d", answer.View.Window);
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(0, 0)]
    [InlineData(3, 3)]
    [InlineData(999, 999)]
    [InlineData(5000, 999)]
    public async Task The_private_count_is_held_between_none_and_nine_hundred_and_ninety_nine(int posted, int shown)
    {
        var (keep, read, _) = Handlers();
        await keep.HandleAsync(new KeepFactoryReadingCommand([], posted), CancellationToken.None);
        var answer = await read.HandleAsync(new ReadFactoryQuery("7d", null), CancellationToken.None);
        Assert.Equal(shown, answer.View.PrivateRunning);
        Assert.Empty(answer.View.Running);
    }

    [Theory]
    [InlineData("queued", true)]
    [InlineData("building", true)]
    [InlineData("gate", true)]
    [InlineData("stopped", true)]
    [InlineData("live", false)]
    [InlineData("ended", false)]
    [InlineData("dancing", true)]
    [InlineData(null, true)]
    public async Task A_lane_at_work_or_stopped_and_fixing_is_running_and_an_unknown_state_reads_as_building(string? state, bool running)
    {
        var (keep, read, _) = Handlers();
        await keep.HandleAsync(new KeepFactoryReadingCommand([Post(state: state)], 0), CancellationToken.None);
        var answer = await read.HandleAsync(new ReadFactoryQuery("7d", "abc123"), CancellationToken.None);
        Assert.Equal(running, answer.View.Running.Count == 1);
        Assert.Equal(FactoryRules.States.Contains(state ?? "") ? state : FactoryRules.Building, answer.Lane!.State);
    }

    [Fact]
    public async Task A_stopped_lane_that_has_finished_is_no_longer_running()
    {
        var (keep, read, _) = Handlers();
        await keep.HandleAsync(new KeepFactoryReadingCommand([Post(state: "stopped") with { FinishedAt = Now.AddMinutes(-2) }], 0), CancellationToken.None);
        var answer = await read.HandleAsync(new ReadFactoryQuery("7d", "abc123"), CancellationToken.None);
        Assert.Empty(answer.View.Running);
        Assert.Equal((FactoryRules.Stopped, Now.AddMinutes(-2)), (answer.Lane!.State, answer.Lane.FinishedAt!.Value));
    }

    [Fact]
    public async Task A_lane_opens_by_its_key_and_a_listed_version_by_its_number()
    {
        var (keep, read, ledger) = Handlers();
        ledger.Ships = [new FactoryShip("9.0.0.2", Now.AddHours(-2), FactoryReview.Reviewed, 120, 40, 600)];
        ledger.Seeds = [new FactorySeed("9.0.0.1", "abcdef1", "An example tidy", "Tests", null, null)];
        await keep.HandleAsync(new KeepFactoryReadingCommand([Post(state: "live", version: "9.0.0.2")], 0), CancellationToken.None);
        var byKey = (await read.HandleAsync(new ReadFactoryQuery("7d", "abc123"), CancellationToken.None)).Lane!;
        Assert.Equal(("9.0.0.2", 120, FactoryReview.Reviewed, "Example search page"), (byKey.Version, byKey.Tests, byKey.Review, byKey.Title));
        Assert.Null((await read.HandleAsync(new ReadFactoryQuery("7d", "9.0.0.1"), CancellationToken.None)).Lane);
        Assert.Null((await read.HandleAsync(new ReadFactoryQuery("7d", "fedcba"), CancellationToken.None)).Lane);
        var view = (await read.HandleAsync(new ReadFactoryQuery("all", null), CancellationToken.None)).View;
        Assert.Equal(["9.0.0.2"], view.Cards.Select(card => card.Version));
        Assert.Equal(1, view.Versions);
    }

    [Fact]
    public async Task The_page_is_quiet_when_the_last_reading_is_over_three_minutes_old()
    {
        var keeper = new FactoryKeeper(new MemoryFactoryLog("kept in the test"));
        await new KeepFactoryReadingHandler(keeper, new FixedClock(Now)).HandleAsync(new KeepFactoryReadingCommand([Post()], 0), CancellationToken.None);
        var ledger = new FakeLedger();
        var soon = await new ReadFactoryHandler(keeper, ledger, new FixedClock(Now.AddMinutes(2))).HandleAsync(new ReadFactoryQuery("7d", null), CancellationToken.None);
        var late = await new ReadFactoryHandler(keeper, ledger, new FixedClock(Now.AddMinutes(4))).HandleAsync(new ReadFactoryQuery("7d", null), CancellationToken.None);
        Assert.False(soon.View.Quiet);
        Assert.True(late.View.Quiet);
        Assert.Equal(Now.AddMinutes(4), late.View.AsOf);
    }

    [Fact]
    public async Task Before_any_reading_the_page_is_quiet_with_nothing_running()
    {
        var (_, read, _) = Handlers();
        var answer = await read.HandleAsync(new ReadFactoryQuery("30d", null), CancellationToken.None);
        Assert.True(answer.View.Quiet);
        Assert.Null(answer.View.ReadingAt);
        Assert.Equal(("30d", 0, 0), (answer.View.Window, answer.View.Running.Count, answer.View.Versions));
        Assert.Empty(answer.View.Days);
        Assert.Null(answer.View.LastListed);
    }

    [Theory]
    [InlineData("abc123", true)]
    [InlineData("0123456789abcdef0123456789abcdef01234567", true)]
    [InlineData("abc12", false)]
    [InlineData("0123456789abcdef0123456789abcdef012345678", false)]
    [InlineData("ABC123", false)]
    [InlineData("example1230", false)]
    [InlineData("abc 123", false)]
    [InlineData("", false)]
    public void A_key_is_six_to_forty_lower_case_hex_digits(string key, bool admitted) =>
        Assert.Equal(admitted, FactoryRules.Admit(Post(key: key), Now).Lane is not null);

    [Theory]
    [InlineData("Example search page", "Example search page")]
    [InlineData("  folded\t\tspaces  ", "folded spaces")]
    [InlineData("Docs: what & why (part 2)?", "Docs: what & why (part 2)?")]
    [InlineData("<b>bold</b>", null)]
    [InlineData("a@b", null)]
    [InlineData("   ", null)]
    [InlineData("line\nbreak", "line break")]
    public void A_title_is_plain_words_with_its_spaces_folded(string posted, string? kept) =>
        Assert.Equal(kept, FactoryRules.Admit(Post(title: posted), Now).Lane?.Title);

    [Theory]
    [InlineData(60, true)]
    [InlineData(61, false)]
    [InlineData(1, true)]
    public void A_title_is_sixty_characters_at_most(int length, bool admitted) =>
        Assert.Equal(admitted, FactoryRules.Admit(Post(title: new string('t', length)), Now).Lane is not null);

    [Theory]
    [InlineData("search", "Search")]
    [InlineData(" BLOG ", "Blog")]
    [InlineData("Speed", "Speed")]
    [InlineData("design", "Design")]
    [InlineData("docs", "Docs")]
    [InlineData("tests", "Tests")]
    [InlineData("admin", "Admin")]
    [InlineData("payroll", "Other")]
    [InlineData(null, "Other")]
    [InlineData("", "Other")]
    public void An_area_is_one_the_page_draws_else_other(string? posted, string area) =>
        Assert.Equal(area, FactoryRules.Admit(Post(area: posted), Now).Lane!.Area);

    [Theory]
    [InlineData("1.0.5.427", "1.0.5.427")]
    [InlineData("9.0.0.1", "9.0.0.1")]
    [InlineData("1.0.5", null)]
    [InlineData("v1.0.5.4", null)]
    [InlineData("1.0.5.12345", null)]
    [InlineData("9.0.0.x", null)]
    public void A_version_is_kept_only_as_the_changelog_writes_one(string posted, string? kept)
    {
        Assert.Equal(kept, FactoryRules.Admit(Post(version: posted), Now).Lane!.Version);
        Assert.Equal(kept is not null, FactoryRules.IsVersion(posted));
    }

    [Theory]
    [InlineData(-400, false)]
    [InlineData(-300, true)]
    [InlineData(0, true)]
    public void A_time_older_than_a_year_is_left_out_and_the_lane_kept(int days, bool kept)
    {
        var lane = FactoryRules.Admit(Post() with { StartedAt = Now.AddDays(days) }, Now).Lane!;
        Assert.Equal(kept, lane.StartedAt is not null);
        Assert.Equal(kept, FactoryRules.Time(Now.AddDays(days), Now) is not null);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(6, false)]
    public void A_time_ahead_of_the_clock_is_allowed_five_minutes_of_skew(int minutes, bool kept) =>
        Assert.Equal(kept, FactoryRules.Time(Now.AddMinutes(minutes), Now) is not null);

    [Fact]
    public void A_time_is_kept_in_utc()
    {
        var central = new DateTimeOffset(2026, 12, 29, 14, 0, 0, TimeSpan.FromHours(-6));
        Assert.Equal(TimeSpan.Zero, FactoryRules.Time(central, Now)!.Value.Offset);
        Assert.Equal(central, FactoryRules.Time(central, Now));
    }

    [Theory]
    [InlineData(2, 6, 2, 6)]
    [InlineData(7, 6, null, 6)]
    [InlineData(0, 999, 0, 999)]
    [InlineData(-1, 0, null, null)]
    [InlineData(3, 1000, 3, null)]
    public void A_step_is_kept_only_inside_its_plan(int step, int steps, int? keptStep, int? keptSteps)
    {
        var lane = FactoryRules.Admit(Post() with { Step = step, Steps = steps }, Now).Lane!;
        Assert.Equal((keptStep, keptSteps), (lane.Step, lane.Steps));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(99, 99)]
    [InlineData(100, 1)]
    [InlineData(0, 1)]
    public void An_attempt_is_one_to_ninety_nine_and_one_when_wrong(int posted, int kept) =>
        Assert.Equal(kept, FactoryRules.Admit(Post() with { Attempt = posted }, Now).Lane!.Attempt);

    [Theory]
    [InlineData("Claude Opus 5.5", "Claude Opus 5.5")]
    [InlineData("Claude-Sonnet 5.6", "Claude-Sonnet 5.6")]
    [InlineData("a model named <x>", null)]
    [InlineData("a model whose name is much longer than forty letters", null)]
    public void A_model_is_plain_words_of_forty_letters_at_most(string posted, string? kept) =>
        Assert.Equal(kept, FactoryRules.Admit(Post() with { Model = posted }, Now).Lane!.Model);

    [Theory]
    [InlineData("abcdef1", "abcdef1")]
    [InlineData("0123456789abcdef0123456789abcdef01234567", "0123456789abcdef0123456789abcdef01234567")]
    [InlineData("abcde1", null)]
    [InlineData("ABCDEF1", null)]
    public void A_commit_is_seven_to_forty_lower_case_hex_digits(string posted, string? kept) =>
        Assert.Equal(kept, FactoryRules.Admit(Post() with { Commit = posted }, Now).Lane!.Commit);

    [Fact]
    public void Gate_runs_are_positive_distinct_and_twenty_at_most()
    {
        var runs = Enumerable.Range(-3, 40).Select(run => (long)run).Concat([5, 5, 5]).ToList();
        var lane = FactoryRules.Admit(Post() with { GateRuns = runs }, Now).Lane!;
        Assert.Equal(FactoryRules.MostGateRuns, lane.GateRuns.Count);
        Assert.All(lane.GateRuns, run => Assert.True(run > 0));
        Assert.Equal(lane.GateRuns.Count, lane.GateRuns.Distinct().Count());
        Assert.Empty(FactoryRules.Admit(Post() with { GateRuns = null }, Now).Lane!.GateRuns);
    }

    [Fact]
    public void A_note_is_two_hundred_plain_characters_or_left_out()
    {
        Assert.Equal("One plain sentence.", FactoryRules.Admit(Post(), Now).Lane!.Note);
        Assert.Null(FactoryRules.Admit(Post() with { Note = new string('n', 201) }, Now).Lane!.Note);
        Assert.Equal(new string('n', 200), FactoryRules.Admit(Post() with { Note = new string('n', 200) }, Now).Lane!.Note);
        Assert.Null(FactoryRules.Admit(Post() with { Note = "see https://example.com/<x>" }, Now).Lane!.Note);
        Assert.Null(FactoryRules.Admit(Post() with { Note = null }, Now).Lane!.Note);
    }

    [Fact]
    public void The_seen_time_is_the_servers_clock_not_the_boxes()
    {
        var lane = FactoryRules.Admit(Post() with { FinishedAt = Now.AddMinutes(-1) }, Now).Lane!;
        Assert.Equal(Now, lane.SeenAt);
        Assert.Equal(Now.AddMinutes(-1), lane.FinishedAt);
        Assert.Null(lane.QueuedAt);
    }

    [Fact]
    public void A_lane_is_the_same_when_only_its_seen_time_differs_and_different_when_a_gate_run_is_added()
    {
        var lane = FactoryRules.Admit(Post(), Now).Lane!;
        Assert.True(FactoryKeeper.Same(lane, lane with { SeenAt = Now.AddMinutes(5) }));
        Assert.True(FactoryKeeper.Same(lane, lane with { GateRuns = [.. lane.GateRuns] }));
        Assert.False(FactoryKeeper.Same(lane, lane with { GateRuns = [.. lane.GateRuns, 8] }));
        Assert.False(FactoryKeeper.Same(lane, lane with { Step = 3 }));
        Assert.False(FactoryKeeper.Same(lane, lane with { State = FactoryRules.Gate }));
    }

    [Fact]
    public async Task A_lane_posted_again_is_one_lane_with_its_newest_fields()
    {
        var (keep, read, _) = Handlers();
        await keep.HandleAsync(new KeepFactoryReadingCommand([Post()], 0), CancellationToken.None);
        await keep.HandleAsync(new KeepFactoryReadingCommand([Post(state: "gate") with { Step = 5 }], 0), CancellationToken.None);
        var answer = await read.HandleAsync(new ReadFactoryQuery("7d", "abc123"), CancellationToken.None);
        Assert.Single(answer.View.Running);
        Assert.Equal((FactoryRules.Gate, 5), (answer.Lane!.State, answer.Lane.Step!.Value));
    }

    [Fact]
    public async Task A_lane_that_left_the_reading_is_no_longer_running_but_still_opens()
    {
        var (keep, read, _) = Handlers();
        await keep.HandleAsync(new KeepFactoryReadingCommand([Post()], 0), CancellationToken.None);
        await keep.HandleAsync(new KeepFactoryReadingCommand([], 1), CancellationToken.None);
        var answer = await read.HandleAsync(new ReadFactoryQuery("7d", "abc123"), CancellationToken.None);
        Assert.Empty(answer.View.Running);
        Assert.Equal(1, answer.View.PrivateRunning);
        Assert.Equal("Example search page", answer.Lane!.Title);
    }

    private sealed class FakeLedger : IFactoryLedger
    {
        public IReadOnlyList<FactoryShip> Ships { get; set; } = [];

        public IReadOnlyList<FactorySeed> Seeds { get; set; } = [];

        public (IReadOnlyList<FactoryShip> Ships, IReadOnlyList<FactoryRed> Reds, IReadOnlyList<FactorySeed> Seeds) Read() => (Ships, [], Seeds);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
