namespace JobHunt.Server.Tests;

/// <summary>
/// A down browser never writes the day's LinkedIn-closed mark (BrowserStop, LaneStops, RunLanes). On 12/17 a 12-minute
/// DNS drop on the box at 01:50 CST cut an invites run short, the feed read after it met browser_down, and the mark it
/// wrote held every LinkedIn lane of the 06:00 run hours after the browser was back. A down browser holds the rest of its
/// own run, as before, and writes nothing, so the next run behind a browser that answers does the day's work. A stop
/// LinkedIn put on the page (a checkpoint, a CAPTCHA, a sign-in, a restriction, the weekly limit) still writes it. The CLI
/// is scripted; nothing opens LinkedIn.
/// </summary>
public sealed class BrowserDownNeverClosesTests
{
    private const string Closed = "nightly/2026-11-03/0600-linkedin-closed.md";
    private const string InvitesDone = "nightly/2026-11-03/0600-invites-sonnet-5-5/DONE.md";

    private static string Answer(string stop) =>
        $$"""{"rows":[],"live_invite_count":null,"stop_condition":"{{stop}}","stop_detail":null,"stop_screenshot":null}""";

    private static bool IsFeedRead(ClaudeRequest request) => request.StreamFile.EndsWith("/feedread.jsonl", StringComparison.Ordinal);

    private static bool IsLane(ClaudeRequest request, Lane lane) => request.Arguments[1].Contains(RunSlot.Doc(lane), StringComparison.Ordinal);

    private static bool IsInvites(ClaudeRequest request) => IsLane(request, Lane.Invites) && !request.Arguments[1].Contains("section Recount", StringComparison.Ordinal);

    /// <summary>A morning with a follow-up waiting for the messages lane, whose invites run answers <paramref name="invites"/> and whose feed read answers <paramref name="feed"/>.</summary>
    private static Morning With(ClaudeRun invites, ClaudeRun feed) => With(() => invites, feed);

    private static Morning With(Func<ClaudeRun> invites, ClaudeRun feed)
    {
        string tracker = Fixture.Read("tracker.csv").TrimEnd() + "\n2999,Ann Example,AccuLynx,LinkedIn,10/27/2026,,\"SCOPED CONNECTION REQUEST SENT by Claude. Profile linkedin.com/in/annexample75\"\n";
        var morning = new Morning(request => IsFeedRead(request) ? feed : IsInvites(request) ? invites() : new ClaudeRun(0, false, ResultLine.Empty), tracker);
        morning.Share.Files["nightly/2026-10-27/0400-reply-opus-5-5/drafts/li-followup-acculynx.txt"] = "Ann,\n\nThanks for connecting. My work: theyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to take a look?\n\nThanks,\nSteve\n";
        return morning;
    }

    [Fact]
    public async Task An_invites_run_cut_short_whose_feed_read_meets_browser_down_holds_its_run_and_writes_no_mark()
    {
        Morning morning = With(new ClaudeRun(1, false, null), new ClaudeRun(0, false, ResultLine.With(Answer("browser_down"))));
        (_, string output) = await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, null), default);

        Assert.DoesNotContain(Closed, morning.Share.Files.Keys);
        Assert.DoesNotContain(morning.Claude.Requests, request => IsLane(request, Lane.Messages));
        Assert.Contains("messages: held, invites lane did not finish clean, read its DONE note; the feed read met browser_down", output, StringComparison.Ordinal);
        Assert.Contains("the feed read met browser_down; the rest of this run is held, and LinkedIn is not closed for the day", morning.Share.Files[InvitesDone], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_lane_that_answers_browser_down_with_rows_missing_holds_its_run_and_writes_no_mark()
    {
        Morning morning = With(new ClaudeRun(0, false, ResultLine.With(Answer("browser_down"))), new ClaudeRun(0, false, ResultLine.With(Answer("none"))));
        (_, string output) = await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, null), default);

        Assert.DoesNotContain(Closed, morning.Share.Files.Keys);
        Assert.DoesNotContain(morning.Claude.Requests, IsFeedRead);
        Assert.DoesNotContain(morning.Claude.Requests, request => IsLane(request, Lane.Messages));
        Assert.Contains("messages: held, invites lane met browser_down and named nothing else", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_next_run_the_same_day_is_not_held_by_a_down_browser_before_it()
    {
        Morning morning = With(new ClaudeRun(1, false, null), new ClaudeRun(0, false, ResultLine.With(Answer("browser_down"))));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Invites), default);
        Assert.Equal(1, morning.Claude.Requests.Count(IsInvites));
        Assert.DoesNotContain(Closed, morning.Share.Files.Keys);

        morning.Time.Now += TimeSpan.FromMinutes(30);
        (_, string output) = await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, Lane.Messages), default);

        Assert.Contains(morning.Claude.Requests, request => IsLane(request, Lane.Messages));
        Assert.DoesNotContain("messages: held", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("checkpoint")]
    [InlineData("captcha")]
    [InlineData("sign_in")]
    [InlineData("restriction")]
    [InlineData("weekly_limit")]
    public async Task A_stop_LinkedIn_put_on_the_page_still_closes_the_day(string stop)
    {
        Morning morning = With(new ClaudeRun(0, false, ResultLine.With(Answer(stop))), new ClaudeRun(0, false, ResultLine.With(Answer("none"))));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, null), default);
        Assert.Equal("invites lane did not finish clean, read its DONE note\n", morning.Share.Files[Closed]);
    }

    [Fact]
    public async Task A_feed_read_that_met_a_checkpoint_still_closes_the_day()
    {
        Morning morning = With(new ClaudeRun(1, false, null), new ClaudeRun(0, false, ResultLine.With(Answer("checkpoint"))));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, null), default);
        Assert.Equal("invites lane did not finish clean, read its DONE note; the feed read met checkpoint\n", morning.Share.Files[Closed]);
    }

    [Theory]
    [InlineData("browser_down")]
    [InlineData("clean")]
    [InlineData("no result")]
    public async Task A_send_off_the_list_closes_the_day_whatever_the_feed_read_met(string feed)
    {
        // No result, and progress.tsv names a row the worklist never held: nobody knows what that run did on LinkedIn.
        ClaudeRun read = feed switch
        {
            "clean" => new ClaudeRun(0, false, ResultLine.With("""{"rows":[],"live_invite_count":null,"stop_condition":"none","stop_detail":"the LinkedIn feed, posts from people","stop_screenshot":null}""")),
            "no result" => new ClaudeRun(1, false, null),
            _ => new ClaudeRun(0, false, ResultLine.With(Answer("browser_down"))),
        };
        Morning morning = null!;
        morning = With(() => Progress(morning, "77\tsent\tJo Stranger\n", new ClaudeRun(1, false, null)), read);
        (_, string output) = await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, null), default);

        Assert.Equal("invites lane did not finish clean, read its DONE note\n", morning.Share.Files[Closed]);
        Assert.DoesNotContain(morning.Claude.Requests, request => IsLane(request, Lane.Messages));
        Assert.DoesNotContain(FeedCheck.Clean, output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_row_the_model_called_blocked_closes_the_day_though_progress_holds_a_send_on_it()
    {
        const string blocked = """{"rows":[{"row":1,"outcome":"blocked","reason":"a restriction notice","person":null,"title":null,"profile_url":null,"evidence":null}],"live_invite_count":null,"stop_condition":"browser_down","stop_detail":null,"stop_screenshot":null}""";
        Morning morning = null!;
        morning = With(() => Progress(morning, "1\tsent\tJo Example\n", new ClaudeRun(0, false, ResultLine.With(blocked))), new ClaudeRun(0, false, ResultLine.With(Answer("none"))));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, null), default);

        Assert.Equal("invites lane did not finish clean, read its DONE note\n", morning.Share.Files[Closed]);
    }

    private static ClaudeRun Progress(Morning morning, string lines, ClaudeRun run)
    {
        morning.Share.Files[InvitesDone.Replace("DONE.md", "progress.tsv", StringComparison.Ordinal)] = lines;
        return run;
    }

    [Theory]
    [InlineData("stop condition browser_down on the recount", true)]
    [InlineData("invites lane froze and the browser probe after it failed: no Linux browser", true)]
    [InlineData("invites lane did not finish clean, read its DONE note; the feed read met browser_down", true)]
    [InlineData("messages lane met browser_down and named nothing else", true)]
    [InlineData("invites lane did not finish clean, read its DONE note; the feed read gave no result", false)]
    [InlineData("invites lane did not finish clean, read its DONE note; the feed read met checkpoint", false)]
    [InlineData("the feed lane met checkpoint: Let's do a quick security check", false)]
    [InlineData("network lane met checkpoint: the page says it met browser_down and named nothing else", false)]
    [InlineData("the feed lane met checkpoint: verify; the feed read met browser_down", false)]
    [InlineData("network lane met restriction: it froze and the browser probe after it failed", false)]
    [InlineData(null, false)]
    public void Only_the_browser_s_own_stops_are_browser_stops(string? stop, bool browser) => Assert.Equal(browser, BrowserStop.Is(stop));
}
