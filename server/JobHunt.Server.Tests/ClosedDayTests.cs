namespace JobHunt.Server.Tests;

/// <summary>
/// The day's LinkedIn-closed mark when the feed read behind it never reached LinkedIn (ClosedDay). The box lost DNS on
/// 12/17 from 01:50 to 02:02 CST in the middle of a slot's invites run; the feed read after it met browser_down, and the
/// mark held every LinkedIn lane of the 06:00 run hours after the browser was back. The CLI is scripted; nothing opens
/// LinkedIn.
/// </summary>
public sealed class ClosedDayTests
{
    private const string Closed = "nightly/2026-11-03/0600-linkedin-closed.md";
    private const string Unread = "invites lane did not finish clean, read its DONE note; the feed read met browser_down";
    private const string NoAnswer = "invites lane did not finish clean, read its DONE note; the feed read gave no result";
    private const string CleanFeed = "Feed | LinkedIn. Skip to main content Home My Network Jobs Messaging Notifications Me Start a post";

    private static ClaudeRun Feed(string stop, string? detail) => new(0, false, ResultLine.With(
        $$"""{"rows":[],"live_invite_count":null,"stop_condition":"{{stop}}","stop_detail":{{(detail is null ? "null" : $"\"{detail}\"")}},"stop_screenshot":null}"""));

    private static bool IsFeedRead(ClaudeRequest request) => request.Arguments[1].Contains("https://www.linkedin.com/feed/", StringComparison.Ordinal) && request.Arguments[1].Contains("get_page_text once", StringComparison.Ordinal);

    private static bool InvitesRan(ClaudeRequest request) => request.StreamFile.EndsWith("-invites-sonnet-5-5/stream.jsonl", StringComparison.Ordinal);

    private static Morning ClosedBy(string mark, ClaudeRun feed)
    {
        var morning = new Morning(request => IsFeedRead(request) ? feed : new ClaudeRun(0, false, ResultLine.Empty));
        morning.Share.Files[Closed] = mark + "\n";
        return morning;
    }

    [Theory]
    [InlineData(Unread)]
    [InlineData(NoAnswer)]
    public async Task A_mark_whose_feed_read_never_reached_LinkedIn_is_read_again_and_a_clean_feed_opens_the_day(string mark)
    {
        Morning morning = ClosedBy(mark, Feed("none", CleanFeed));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Invites), default);

        Assert.Single(morning.Claude.Requests, IsFeedRead);
        Assert.Contains(morning.Claude.Requests, InvitesRan);
        Assert.DoesNotContain("\nHELD: ", morning.Share.Files["nightly/2026-11-03/0600-invites-sonnet-5-5/DONE.md"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_opened_mark_keeps_its_first_reason_and_no_later_run_reads_the_feed_for_it_again()
    {
        Morning morning = ClosedBy(Unread, Feed("none", CleanFeed));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Network), default);
        Assert.Equal($"LinkedIn open again at 06:00: the feed read clean. Closed before by: {Unread}\n", morning.Share.Files[Closed]);

        morning.Time.Now += TimeSpan.FromMinutes(40);
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Invites), default);
        Assert.Single(morning.Claude.Requests, IsFeedRead);
        Assert.Contains(morning.Claude.Requests, InvitesRan);
    }

    [Fact]
    public async Task A_browser_still_down_holds_LinkedIn_and_leaves_the_mark_for_the_next_run_to_read()
    {
        Morning morning = ClosedBy(Unread, Feed("browser_down", null));
        (_, string output) = await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Invites), default);

        Assert.Contains("invites: held, " + Unread, output, StringComparison.Ordinal);
        Assert.Equal(Unread + "\n", morning.Share.Files[Closed]);
        Assert.DoesNotContain(morning.Claude.Requests, InvitesRan);
    }

    [Fact]
    public async Task A_checkpoint_on_the_second_read_closes_the_day_for_good()
    {
        Morning morning = ClosedBy(Unread, Feed("checkpoint", "Let's do a quick security check"));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Invites), default);
        Assert.Equal("invites lane did not finish clean, read its DONE note; the feed read met checkpoint\n", morning.Share.Files[Closed]);

        morning.Time.Now += TimeSpan.FromMinutes(40);
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Invites), default);
        Assert.Single(morning.Claude.Requests, IsFeedRead);
        Assert.DoesNotContain(morning.Claude.Requests, InvitesRan);
    }

    [Theory]
    [InlineData("invites lane did not finish clean, read its DONE note; the feed read met checkpoint")]
    [InlineData("invites lane did not finish clean, read its DONE note; the feed read carried \"restrict\"")]
    [InlineData("invites lane did not finish clean, read its DONE note")]
    [InlineData("stop condition checkpoint on the recount")]
    public async Task A_mark_that_LinkedIn_answered_or_nobody_read_stays_closed_and_is_never_read_again(string mark)
    {
        Morning morning = ClosedBy(mark, Feed("none", CleanFeed));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Invites), default);
        Assert.Empty(morning.Claude.Requests);
        Assert.Equal(mark + "\n", morning.Share.Files[Closed]);
    }

    [Fact]
    public async Task A_dry_run_and_a_run_with_no_feed_read_bound_hold_on_the_mark_as_before()
    {
        Morning dry = ClosedBy(Unread, Feed("none", CleanFeed));
        await dry.Lanes(feedRead: true).ExecuteAsync(new RunOptions(true, Lane.Invites), default);
        Assert.Empty(dry.Claude.Requests);

        Morning unbound = ClosedBy(Unread, Feed("none", CleanFeed));
        await unbound.Lanes().ExecuteAsync(new RunOptions(false, Lane.Invites), default);
        Assert.Empty(unbound.Claude.Requests);
    }

    [Fact]
    public async Task A_second_driver_or_a_browser_the_ladder_calls_down_holds_the_read_back_too()
    {
        Morning driven = ClosedBy(Unread, Feed("none", CleanFeed));
        driven.Share.Files["inbox/append-inbox/state.md/20261103-115500Z-reach1103-registry.md"] = "## LANE: reach1103 LIVE. Holds: chrome, linkedin. | IN PROGRESS |";
        await driven.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Invites), default);
        Assert.Empty(driven.Claude.Requests);
        Assert.Equal(Unread + "\n", driven.Share.Files[Closed]);

        Morning down = ClosedBy(Unread, Feed("none", CleanFeed));
        var ladder = new ScriptedLadder(new LadderStep(false, "down", Morning.At.AddHours(1)));
        await down.Lanes(ladder: ladder, feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Invites), default);
        Assert.Empty(down.Claude.Requests);
        Assert.Equal(Unread + "\n", down.Share.Files[Closed]);
    }

    [Fact]
    public async Task The_second_read_never_makes_a_DONE_note_for_a_slot_whose_invites_have_not_run()
    {
        // A DONE note with no HELD line reads as a lane that already ran, so the read keeps its own stream and no note.
        Morning morning = ClosedBy(Unread, Feed("none", CleanFeed));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Network), default);
        Assert.DoesNotContain("nightly/2026-11-03/0600-invites-sonnet-5-5/DONE.md", morning.Share.Files.Keys);
        Assert.EndsWith("/feedagain.jsonl", Assert.Single(morning.Claude.Requests, IsFeedRead).StreamFile, StringComparison.Ordinal);
    }
}
