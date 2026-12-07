namespace JobHunt.Server.Tests;

/// <summary>
/// The feed read after a live invites run that ended with no result (FeedCheck, LaneStops): a clean read of
/// linkedin.com/feed lets the messages lane run, anything else closes LinkedIn for the day as before, and the read can
/// click, type or send nothing. The CLI is scripted; nothing opens LinkedIn.
/// </summary>
public sealed class FeedCheckTests
{
    private const string Closed = "nightly/2026-11-03/0600-linkedin-closed.md";
    private const string InvitesDone = "nightly/2026-11-03/0600-invites-sonnet-5-5/DONE.md";
    private const string MessagesDone = "nightly/2026-11-03/0600-messages-sonnet-5-5/DONE.md";
    private const string CleanFeed = "Feed | LinkedIn. Skip to main content Home My Network Jobs Messaging Notifications Me Start a post Media Event Write article Sort by: Top";

    private static string Feed(string stop, string? detail) =>
        $$"""{"rows":[],"live_invite_count":null,"stop_condition":"{{stop}}","stop_detail":{{(detail is null ? "null" : $"\"{detail}\"")}},"stop_screenshot":null}""";

    private static bool IsFeedRead(ClaudeRequest request) => request.StreamFile.EndsWith("/feedread.jsonl", StringComparison.Ordinal);

    private static bool IsLane(ClaudeRequest request, Lane lane) => request.Arguments[1].Contains(RunSlot.Doc(lane), StringComparison.Ordinal);

    /// <summary>A morning whose invites run ends with no result line, with one follow-up waiting for the messages lane, and the feed read answering <paramref name="feed"/>.</summary>
    private static Morning NoResultInvites(ClaudeRun feed)
    {
        string tracker = Fixture.Read("tracker.csv").TrimEnd() + "\n2999,Ann Example,AccuLynx,LinkedIn,10/27/2026,,\"SCOPED CONNECTION REQUEST SENT by Claude. Profile linkedin.com/in/annexample75\"\n";
        var morning = new Morning(
            request => IsFeedRead(request) ? feed
                : IsLane(request, Lane.Invites) && !request.Arguments[1].Contains("section Recount", StringComparison.Ordinal) ? new ClaudeRun(1, false, null)
                : new ClaudeRun(0, false, ResultLine.Empty),
            tracker);
        morning.Share.Files["nightly/2026-10-27/0400-reply-opus-5-5/drafts/li-followup-acculynx.txt"] = "Ann,\n\nThanks for connecting. My work: theyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to take a look?\n\nThanks,\nSteve\n";
        return morning;
    }

    [Fact]
    public async Task An_invites_run_with_no_result_and_a_clean_feed_read_lets_messages_run()
    {
        Morning morning = NoResultInvites(new ClaudeRun(0, false, ResultLine.With(Feed("none", CleanFeed))));
        (_, string output) = await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, null), default);

        // The messages lane ran; its own scripted empty answer is what closes the day after it, never the invites run.
        Assert.Contains(morning.Claude.Requests, request => IsLane(request, Lane.Messages));
        Assert.StartsWith("messages lane did not finish clean", morning.Share.Files[Closed], StringComparison.Ordinal);
        Assert.DoesNotContain("\nHELD: ", morning.Share.Files[MessagesDone], StringComparison.Ordinal);
        Assert.Contains(FeedCheck.Clean, output, StringComparison.Ordinal);
        Assert.Contains("Feed read after the run (feedread.jsonl): clean, so LinkedIn stays open and the messages lane runs.", morning.Share.Files[InvitesDone], StringComparison.Ordinal);
        Assert.Equal("nightly/2026-11-03/0600-invites-sonnet-5-5", Assert.Single(morning.Claude.Requests, IsFeedRead).WorkingFolder[(morning.Share.Root.Length + 1)..]);
    }

    [Theory]
    [InlineData("checkpoint", "Let's do a quick security check", "the feed read met checkpoint")]
    [InlineData("none", "Sign In | LinkedIn. Sign in to see the feed", "the feed read carried \"sign in\"")]
    [InlineData("browser_down", null, "the feed read met browser_down")]
    public async Task Any_other_feed_read_closes_the_day_as_before(string stop, string? detail, string problem)
    {
        Morning morning = NoResultInvites(new ClaudeRun(0, false, ResultLine.With(Feed(stop, detail))));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, null), default);

        Assert.Equal($"invites lane did not finish clean, read its DONE note; {problem}\n", morning.Share.Files[Closed]);
        Assert.DoesNotContain(morning.Claude.Requests, request => IsLane(request, Lane.Messages));
        Assert.Contains("LinkedIn is closed for the day as before.", morning.Share.Files[InvitesDone], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_feed_read_with_no_result_closes_the_day()
    {
        Morning morning = NoResultInvites(new ClaudeRun(1, true, null));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, null), default);
        Assert.Equal("invites lane did not finish clean, read its DONE note; the feed read gave no result\n", morning.Share.Files[Closed]);
    }

    [Fact]
    public async Task With_no_feed_read_bound_or_on_a_dry_run_the_run_closes_as_it_always_did_and_never_reads_the_feed()
    {
        Morning live = NoResultInvites(new ClaudeRun(0, false, ResultLine.With(Feed("none", CleanFeed))));
        await live.Lanes().ExecuteAsync(new RunOptions(false, null), default);
        Assert.Equal("invites lane did not finish clean, read its DONE note\n", live.Share.Files[Closed]);

        Morning dry = NoResultInvites(new ClaudeRun(0, false, ResultLine.With(Feed("none", CleanFeed))));
        await dry.Lanes(feedRead: true).ExecuteAsync(new RunOptions(true, null), default);
        Assert.DoesNotContain(dry.Claude.Requests, IsFeedRead);
    }

    [Fact]
    public async Task A_stop_the_invites_run_named_itself_never_reads_the_feed()
    {
        Morning morning = null!;
        morning = new Morning(request => IsFeedRead(request) ? new ClaudeRun(0, false, ResultLine.With(Feed("none", CleanFeed)))
            : IsLane(request, Lane.Invites) && !request.Arguments[1].Contains("section Recount", StringComparison.Ordinal) ? new ClaudeRun(0, false, ResultLine.With(Feed("checkpoint", "checkpoint")))
            : new ClaudeRun(0, false, ResultLine.Empty));
        await morning.Lanes(feedRead: true).ExecuteAsync(new RunOptions(false, null), default);
        Assert.DoesNotContain(morning.Claude.Requests, IsFeedRead);
        Assert.Equal("invites lane did not finish clean, read its DONE note\n", morning.Share.Files[Closed]);
    }

    [Theory]
    [InlineData(null, null, "the feed read gave no result")]
    [InlineData("captcha", "x", "the feed read met captcha")]
    [InlineData("none", "Messaging | LinkedIn", "the feed read did not answer the feed")]
    [InlineData("none", "Feed | LinkedIn. Your account is temporarily restricted", "the feed read carried \"restrict\"")]
    [InlineData("none", CleanFeed, null)]
    public void The_read_is_clean_only_on_the_feed_with_no_stop_words(string? stop, string? detail, string? problem)
    {
        LaneResult? answer = stop is null ? null : new LaneResult([], null, stop, detail, null);
        Assert.Equal(problem, FeedCheck.Problem(answer));
    }

    [Fact]
    public void The_read_holds_no_tool_that_clicks_types_or_sends()
    {
        var arguments = FeedCheck.Arguments(new LaneConfig(), "/mnt/j").ToList();
        var allowed = arguments.Skip(arguments.IndexOf("--allowedTools") + 1).TakeWhile(argument => argument != "--disallowedTools").ToList();
        Assert.Contains("mcp__claude-in-chrome__get_page_text", allowed);
        Assert.Contains("Read(//mnt/j/systemRules.md)", allowed);
        Assert.DoesNotContain(allowed, tool => tool.EndsWith("computer", StringComparison.Ordinal) || tool.EndsWith("form_input", StringComparison.Ordinal) || tool is "Bash" or "Write" or "Edit");
        Assert.Contains("https://www.linkedin.com/feed/", arguments[1], StringComparison.Ordinal);
        Assert.Contains("--json-schema", arguments);
    }
}
