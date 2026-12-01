namespace JobHunt.Server.Tests;

/// <summary>
/// The breaker's hold before each lane and the canary: a held lane is skipped with its reason
/// and the rest of the morning runs; a canary is a dry run of one lane on one row, four minutes at most, that answers
/// whether the lane reached its target and never starts from 05:28.
/// </summary>
public sealed class CanaryTests
{
    private const string Hold = "Lane: server6am messages\nHeld: 2026-11-19 14:02 CST\nSource: check_empty_runs.py\nReason: 8 empty runs in a row since 11/12\n";

    private static ClaudeRun Quiet(ClaudeRequest request) => new(0, false, ResultLine.Empty);

    private static ClaudeRun Answered(ClaudeRequest request) =>
        new(0, false, ResultLine.With("""{"rows":[],"live_invite_count":17,"stop_condition":"none","stop_detail":null,"stop_screenshot":null}"""));

    private static bool IsLane(ClaudeRequest request, Lane lane) => request.Arguments[1].Contains(RunSlot.Doc(lane), StringComparison.Ordinal);

    [Fact]
    public async Task A_lane_the_breaker_holds_is_skipped_with_its_reason_and_the_rest_of_the_morning_runs()
    {
        var morning = new Morning(Quiet);
        morning.Share.Files[RunSlot.BreakerHold(Lane.Messages)] = Hold;

        (_, string output) = await morning.Lanes().ExecuteAsync(new RunOptions(false, null), default);

        Assert.DoesNotContain(morning.Claude.Requests, request => IsLane(request, Lane.Messages));
        Assert.Contains(morning.Claude.Requests, request => IsLane(request, Lane.Invites));
        Assert.Contains(morning.Claude.Requests, request => IsLane(request, Lane.Apply));
        Assert.Contains("messages: held, held by the breaker (J:\\dispatch\\held\\server6am-messages.hold): 8 empty runs in a row since 11/12", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Canary_takes_one_lane_and_is_dry_by_construction()
    {
        Assert.Equal(new RunOptions(true, Lane.Invites, RunSlot.Canary, null, true), RunOptions.Parse(["run", "--canary", "--lane", "invites"]));
        Assert.Null(RunOptions.Parse(["run", "--canary"]));
        Assert.Null(RunOptions.Parse(["run", "--canary", "--lane", "apply", "--slot", "pounce-123456", "--role", "nightly/pounce/x.json"]));

        var config = new ServerConfig { DryRun = false, DryRows = 2 };
        config.Lanes["apply"] = new LaneConfig { TimeoutMinutes = 40 };
        CanaryRun.Fit(config, Lane.Apply);
        CanaryRun.Fit(config, Lane.Invites);
        Assert.Equal((true, 1, 4, 4), (config.DryRun, config.DryRows, config.For(Lane.Apply).TimeoutMinutes, config.For(Lane.Invites).TimeoutMinutes));
    }

    [Fact]
    public async Task A_canary_runs_its_one_lane_dry_on_one_row_and_passes_when_the_lane_answers()
    {
        var morning = new Morning(Answered);
        morning.Time.Now = Morning.At.AddHours(4);
        morning.Share.Files[RunSlot.BreakerHold(Lane.Invites)] = Hold;
        CanaryRun.Fit(morning.Config, Lane.Invites);

        (int exit, string output) = await morning.Lanes().ExecuteAsync(RunOptions.Parse(["run", "--canary", "--lane", "invites"])!, default);

        Assert.Equal(CanaryRun.Passed, exit);
        Assert.Contains("DRY RUN", output, StringComparison.Ordinal);
        Assert.All(morning.Claude.Requests.Where(request => !request.Arguments[1].Contains("section Recount", StringComparison.Ordinal)), request => Assert.True(IsLane(request, Lane.Invites)));
        Assert.Empty(morning.TrackerRows());
        string list = morning.Share.Files["nightly/2026-11-03/canary-invites-sonnet-5-5-dry/worklist.tsv"];
        Assert.Equal(2, list.TrimEnd().Split('\n').Length);
    }

    // The CLI's own result line on 11/25 when its sign-in had expired (nightly/2026-11-25/0600-feed-opus-5-5/stream.jsonl, trimmed).
    private static ClaudeRun SignedOut(ClaudeRequest request) =>
        new(1, false, """{"type":"result","subtype":"success","is_error":true,"duration_ms":100,"num_turns":1,"result":"Failed to authenticate: OAuth session expired and could not be refreshed","total_cost_usd":0}""");

    [Theory]
    [InlineData("invites")]
    [InlineData("apply")]
    public async Task A_canary_that_meets_an_expired_sign_in_is_not_run_never_failed(string lane)
    {
        var morning = new Morning(SignedOut);
        morning.Time.Now = Morning.At.AddHours(4);
        CanaryRun.Fit(morning.Config, lane == "apply" ? Lane.Apply : Lane.Invites);

        (int exit, string output) = await morning.Lanes().ExecuteAsync(RunOptions.Parse(["run", "--canary", "--lane", lane])!, default);

        Assert.Equal(CanaryRun.NotRun, exit);
        Assert.Contains($"{lane}: not run, sign-in expired", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_canary_whose_lane_gives_no_answer_fails()
    {
        var morning = new Morning(_ => new ClaudeRun(1, false, null));
        morning.Time.Now = Morning.At.AddHours(4);
        CanaryRun.Fit(morning.Config, Lane.Invites);

        (int exit, _) = await morning.Lanes().ExecuteAsync(RunOptions.Parse(["run", "--canary", "--lane", "invites"])!, default);

        Assert.Equal(CanaryRun.Failed, exit);
    }

    [Fact]
    public async Task A_canary_whose_lane_has_nothing_on_its_worklist_is_not_run()
    {
        var morning = new Morning(Answered);
        morning.Time.Now = Morning.At.AddHours(4);
        CanaryRun.Fit(morning.Config, Lane.Messages);
        foreach (string path in morning.Share.Files.Keys.Where(path => path.Contains("queue", StringComparison.OrdinalIgnoreCase)).ToList())
        {
            morning.Share.Files.Remove(path);
        }

        (int exit, _) = await morning.Lanes().ExecuteAsync(RunOptions.Parse(["run", "--canary", "--lane", "messages"])!, default);

        Assert.Equal(CanaryRun.NotRun, exit);
    }

    private static Func<ClaudeRequest, ClaudeRun> Row(string outcome, string stop = "none") => request =>
        request.Arguments[1].Contains("section Recount", StringComparison.Ordinal) ? Answered(request)
        : new(0, false, ResultLine.With($$"""{"rows":[{"row":1,"outcome":"{{outcome}}","reason":"canary","person":null,"title":null,"profile_url":null,"evidence":null}],"live_invite_count":null,"stop_condition":"{{stop}}","stop_detail":null,"stop_screenshot":null}"""));

    private static async Task<(int Exit, Morning Morning)> InvitesCanary(Func<ClaudeRequest, ClaudeRun> answer)
    {
        var morning = new Morning(answer);
        morning.Time.Now = Morning.At.AddHours(4);
        CanaryRun.Fit(morning.Config, Lane.Invites);
        (int exit, _) = await morning.Lanes().ExecuteAsync(RunOptions.Parse(["run", "--canary", "--lane", "invites"])!, default);
        return (exit, morning);
    }

    private static ClaudeRequest LaneRequest(Morning morning) =>
        morning.Claude.Requests.Single(request => IsLane(request, Lane.Invites) && !request.Arguments[1].Contains("section Recount", StringComparison.Ordinal));

    // 11/28: the 05:15 canary read one profile and passed, and the 06:00 run froze twice on Add a note. The canary now opens
    // that dialog and closes it, so the freeze holds the lane at 05:15 instead.
    [Fact]
    public async Task The_invites_canary_opens_add_a_note_with_computer_and_no_form_tool_and_passes_when_it_closed()
    {
        (int exit, Morning morning) = await InvitesCanary(Row("skipped"));

        Assert.Equal(CanaryRun.Passed, exit);
        var arguments = LaneRequest(morning).Arguments;
        Assert.Contains("mcp__claude-in-chrome__computer", arguments);
        Assert.DoesNotContain("mcp__claude-in-chrome__form_input", arguments);
        Assert.Contains("click Add a note", arguments[1], StringComparison.Ordinal);
        Assert.Contains("Never type a character, never click Send", arguments[1], StringComparison.Ordinal);
        Assert.DoesNotContain("your tool list holds no click", arguments[1], StringComparison.Ordinal);
        Assert.Empty(morning.TrackerRows());
    }

    [Fact]
    public async Task The_invites_canary_finds_and_clicks_by_reference_and_takes_its_screenshot_only_after_the_dialog_closed()
    {
        (_, Morning morning) = await InvitesCanary(Row("skipped"));

        string prompt = LaneRequest(morning).Arguments[1];
        Assert.Contains("Find Connect with `find`", prompt, StringComparison.Ordinal);
        Assert.Contains("click it by its reference", prompt, StringComparison.Ordinal);
        Assert.Contains("call `read_page` once", prompt, StringComparison.Ordinal);
        Assert.Contains("Take no screenshot while a menu or a dialog is open.", prompt, StringComparison.Ordinal);
        int closed = prompt.IndexOf("until `find` sees no dialog", StringComparison.Ordinal);
        Assert.True(closed > 0);
        int ruleAt = prompt.IndexOf("Take no screenshot while", StringComparison.Ordinal);
        for (int at = prompt.IndexOf("screenshot", StringComparison.Ordinal); at >= 0; at = prompt.IndexOf("screenshot", at + 1, StringComparison.Ordinal))
        {
            Assert.True(at == ruleAt + "Take no ".Length || at > closed, $"a screenshot is named before the dialog closed, at {at}");
        }
        Assert.Contains("canary: SENT WITHOUT A NOTE to", prompt, StringComparison.Ordinal);
        Assert.Contains("both missed", prompt, StringComparison.Ordinal);
    }

    // 12/1 05:16 and 05:17: `find` listed Connect twice, the scroll bar's copy ("in \"Sameer Chowdhury More Message Invite
    // Sameer Chowd…\"") first and the profile card's ("in \"Message More\"") below it. Both tries clicked the bar's, which
    // opened a Campaign Manager tab and no dialog, so the canary failed twice and held a lane whose card Connect works (the
    // 11/30 06:00 run met the same new tab on Anna Salonga, clicked the card's copy and sent 14).
    [Fact]
    public async Task The_invites_canary_clicks_the_profile_card_s_Connect_and_a_click_that_opened_a_new_tab_is_closed_and_tries_the_card_s_once()
    {
        (_, Morning morning) = await InvitesCanary(Row("skipped"));

        string prompt = LaneRequest(morning).Arguments[1];
        Assert.Contains("click the one `find` names in \"Message More\"", prompt, StringComparison.Ordinal);
        Assert.Contains("never the bar's copy", prompt, StringComparison.Ordinal);
        Assert.Contains("opened a new tab and no dialog, close that new tab with `tabs_close_mcp`", prompt, StringComparison.Ordinal);
        Assert.Contains("click the card's copy by its reference once", prompt, StringComparison.Ordinal);
        int retry = prompt.IndexOf("close that new tab", StringComparison.Ordinal);
        Assert.True(prompt.IndexOf("SENT WITHOUT A NOTE", StringComparison.Ordinal) > 0 && prompt.IndexOf("read the profile once with `get_page_text`", StringComparison.Ordinal) < retry, "the profile is read for Pending before the card's copy is clicked");
        Assert.Contains("a second click that opens no dialog", prompt, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void No_lane_s_tool_list_holds_a_page_script_or_a_batch(bool dry)
    {
        foreach (Lane lane in new[] { Lane.Invites, Lane.Messages, Lane.Apply, Lane.Feed, Lane.Network, Lane.Commentline })
        {
            var allowed = ClaudeArguments.Allowed(lane, "/mnt/j", "/mnt/j/run", dry, canary: true);
            Assert.DoesNotContain("mcp__claude-in-chrome__javascript_tool", allowed);
            Assert.DoesNotContain("mcp__claude-in-chrome__browser_batch", allowed);
        }
        var canary = ClaudeArguments.Allowed(Lane.Invites, "/mnt/j", "/mnt/j/run", dry: true, canary: true);
        Assert.Contains("mcp__claude-in-chrome__find", canary);
        Assert.Contains("mcp__claude-in-chrome__read_page", canary);
        Assert.Contains("mcp__claude-in-chrome__computer", canary);
        Assert.DoesNotContain("mcp__claude-in-chrome__form_input", canary);
    }

    [Theory]
    [InlineData("failed", "none")]
    [InlineData("skipped", "browser_down")]
    [InlineData("failed", "browser_down")]
    public async Task An_invites_canary_whose_note_dialog_froze_or_did_not_open_fails(string outcome, string stop)
    {
        (int exit, _) = await InvitesCanary(Row(outcome, stop));

        Assert.Equal(CanaryRun.Failed, exit);
    }

    [Fact]
    public async Task An_invites_canary_that_reports_a_send_fails_on_its_defect_line()
    {
        (int exit, _) = await InvitesCanary(Row("sent"));

        Assert.Equal(CanaryRun.Failed, exit);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Only_the_invites_canary_gains_a_click_and_every_other_run_is_as_it_was(bool dry)
    {
        foreach (Lane lane in new[] { Lane.Invites, Lane.Messages, Lane.Apply, Lane.Feed, Lane.Network, Lane.Commentline })
        {
            var before = ClaudeArguments.For(new LaneConfig(), lane, "/mnt/j", "/mnt/j/run", dry);
            var canary = ClaudeArguments.For(new LaneConfig(), lane, "/mnt/j", "/mnt/j/run", dry, canary: true);
            if (ClaudeArguments.DialogCanary(lane, dry, canary: true))
            {
                Assert.Equal(before.Count + 1, canary.Count);
                continue;
            }
            Assert.Equal(before, canary);
        }
        Assert.True(ClaudeArguments.DialogCanary(Lane.Invites, dry: true, canary: true));
        Assert.False(ClaudeArguments.DialogCanary(Lane.Invites, dry: false, canary: true));
        Assert.False(ClaudeArguments.DialogCanary(Lane.Invites, dry: true, canary: false));
    }

    [Fact]
    public async Task The_mornings_own_dry_run_of_invites_keeps_its_reading_list_and_no_click()
    {
        var morning = new Morning(Answered);
        morning.Config.DryRun = true;

        await morning.Lanes().ExecuteAsync(new RunOptions(true, Lane.Invites), default);

        var arguments = LaneRequest(morning).Arguments;
        Assert.DoesNotContain("mcp__claude-in-chrome__computer", arguments);
        Assert.Contains("your tool list holds no click", arguments[1], StringComparison.Ordinal);
        Assert.DoesNotContain("Add a note", arguments[1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_canary_from_05_28_to_07_00_is_not_run_and_says_so()
    {
        Assert.Contains("the apply canary was not run", CanaryRun.NotStarted(Morning.At.AddMinutes(-32), Lane.Apply), StringComparison.Ordinal);
        Assert.NotNull(CanaryRun.NotStarted(Morning.At.AddMinutes(59), Lane.Apply));
        Assert.Null(CanaryRun.NotStarted(Morning.At.AddMinutes(-33), Lane.Apply));
        Assert.Null(CanaryRun.NotStarted(Morning.At.AddHours(4), Lane.Apply));
        Assert.Equal(4, CanaryRun.NotRun);
    }
}
