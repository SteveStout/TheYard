using JobHunt.Application.Features.Watch;
using JobHunt.Application.Shared.Mail;
using JobHunt.Domain.Features.Card;
using JobHunt.Domain.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// What reaches him (the year-end plan's 7c): a failure the ladder could not fix is one NOT
/// WORKING line, the first lines of the card and of TODAY.md, and one mail to his own address a failure a day; the line
/// leaves when its test passes twice. A fake sender and a throwaway folder, never Gmail or the share (RULE 79).
/// </summary>
public sealed class NotWorkingTests
{
    private static readonly DateTimeOffset NineThirteen = new(2026, 11, 20, 15, 13, 0, TimeSpan.Zero);
    private static readonly DateTime Local = new(2026, 11, 20, 9, 13, 0);
    private static readonly WatchResult Pounce = new("W2", "pounce mode after go-live", false, "dry", "POUNCE_RUN");

    private sealed class Mail : IMailSender
    {
        public List<OutgoingMail> Sent { get; } = [];

        public bool Fail { get; set; }

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            if (Fail)
            {
                throw new HttpRequestException("Gmail answered 503");
            }
            Sent.Add(mail);
            return Task.FromResult(new SentMail("m-" + Sent.Count, "t-" + Sent.Count, null));
        }
    }

    [Fact]
    public void The_card_prints_the_open_lines_first_and_nothing_when_there_are_none()
    {
        var inputs = new TodayInputs(Local, null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(),
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, []);
        string line = "NOT WORKING: W2 pounce mode after go-live since 11/20 08:43. Tried: nothing: outside self-heal (e). Needs you: nothing.";
        string card = TodayCard.Render(inputs with { NotWorking = [line] });
        // A line that needs nothing is information, under the card's reading; a line that needs him leads it.
        int at = card.IndexOf(TodayDraw.Informational + "\n\n- " + line + "\n", StringComparison.Ordinal);
        Assert.True(at > card.IndexOf("## CRITICAL sends", StringComparison.Ordinal));
        string needs = line.Replace("Needs you: nothing.", "Needs you: sign in once.", StringComparison.Ordinal);
        string led = TodayCard.Render(inputs with { NotWorking = [needs] });
        int first = led.IndexOf("## NOT WORKING (dispatch/NOT-WORKING.md)\n\n- " + needs + "\n", StringComparison.Ordinal);
        Assert.True(first > 0 && first == led.IndexOf("## ", led.IndexOf("# TODAY", StringComparison.Ordinal) + 2, StringComparison.Ordinal));
        Assert.DoesNotContain("NOT WORKING", TodayCard.Render(inputs), StringComparison.Ordinal);
    }

    [Fact]
    public void The_dark_lane_alarm_s_lines_stay_above_the_NOT_WORKING_section_and_each_prints_once()
    {
        var inputs = new TodayInputs(Local, null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(),
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, []);
        string dark = "DARK: LinkedIn messages (6 AM): 0 sent in 3 days. Why: x. Fix: not yet found.";
        string line = "NOT WORKING: W2 pounce since 11/20 08:00. Tried: nothing. Needs you: nothing.";
        string file = $"# NOT WORKING: the title\n{dark}\n{line}\n";
        string card = TodayCard.Render(inputs with { Dark = TodayCard.DarkLines(file), NotWorking = [line] });
        int title = card.IndexOf("# TODAY", StringComparison.Ordinal);
        int darkAt = card.IndexOf(dark, StringComparison.Ordinal);
        int section = card.IndexOf(TodayDraw.Informational, StringComparison.Ordinal);
        Assert.True(title < darkAt && darkAt < section && section < card.IndexOf("- " + line, StringComparison.Ordinal));
        Assert.Equal(darkAt, card.LastIndexOf(dark, StringComparison.Ordinal));
        Assert.Equal(card.IndexOf(line, StringComparison.Ordinal), card.LastIndexOf(line, StringComparison.Ordinal));
    }

    [Fact]
    public void A_line_clears_only_once_its_test_has_passed_on_two_ticks_and_a_lane_line_is_never_the_watch_s()
    {
        const string File = "> RULES FIRST\n\n# NOT WORKING\n\nNOT WORKING: W12 Merger since 11/20 07:13. Tried: 2 heals (watch:w12-merger). Needs you: nothing.\nNOT WORKING: leaders since 11/19 06:50. Tried: x. Needs you: nothing.\n";
        var merger = new WatchResult("W12", "Merger", true, "ran 09:12", "card");
        Assert.Single(HealLadder.Cleared(File, [merger], "08:58\tW12\tMerger\tpass\tran\n", Local));
        Assert.Empty(HealLadder.Cleared(File, [merger], "08:58\tW12\tMerger\tFAIL\tx\n09:13\tW12\tMerger\tpass\tran\n", Local));
        Assert.Empty(HealLadder.Cleared(File, [merger with { Pass = false }], "08:58\tW12\tMerger\tpass\tran\n", Local));
        Assert.Empty(HealLadder.Cleared(File, [merger with { Pass = null }], "08:58\tW12\tMerger\tpass\tran\n", Local));
    }

    private const string CallWatch = "NOT WORKING: W13 CALL_WATCH since 12/1 01:58. Tried: nothing: outside self-heal (e). Needs you: nothing.";

    private const string CallWatchLog = "00:13\tW13\tswitches and secrets\tpass\t38 lines match\n01:58\tW13\tCALL_WATCH\tFAIL\tlive not set, file unset,\n";

    private static readonly WatchResult AllMatch = new("W13", "switches and secrets", true, "39 lines match", "SWITCHES.md");

    [Fact]
    public void A_W13_setting_s_line_clears_on_the_aggregate_pass_15_minutes_after_its_fail_and_not_while_any_W13_still_fails()
    {
        Assert.Equal([CallWatch], HealLadder.Cleared(CallWatch + "\n", [AllMatch], CallWatchLog, new DateTime(2026, 12, 1, 5, 13, 0)));
        Assert.Empty(HealLadder.Cleared(CallWatch + "\n", [AllMatch], CallWatchLog, new DateTime(2026, 12, 1, 2, 5, 0)));
        Assert.Empty(HealLadder.Cleared(CallWatch + "\n", [AllMatch with { Name = "OUTCOMES", Pass = false }], CallWatchLog, new DateTime(2026, 12, 1, 5, 13, 0)));
        Assert.Empty(HealLadder.Cleared(CallWatch + "\n", [AllMatch with { Name = "CALL_WATCH", Pass = false }], CallWatchLog, new DateTime(2026, 12, 1, 5, 13, 0)));
        Assert.Empty(HealLadder.Cleared(CallWatch + "\n", [new WatchResult("W12", "Merger", true, "ran", "card")], CallWatchLog, new DateTime(2026, 12, 1, 5, 13, 0)));
    }

    [Fact]
    public void A_W13_line_held_from_an_earlier_day_clears_on_the_aggregate_pass_by_the_since_in_its_own_text()
    {
        // The change log is a day's: past midnight it holds no FAIL for the setting, so the line's own since dates it.
        Assert.Equal([CallWatch], HealLadder.Cleared(CallWatch + "\n", [AllMatch], "00:13\tW13\tswitches and secrets\tpass\t39 lines match\n", new DateTime(2026, 12, 2, 0, 13, 0)));
    }

    [Fact]
    public void W13_an_unset_switch_cell_wants_no_value_as_not_set_does()
    {
        const string File = "## Switches\n\n| Name | Live |\n|---|---|\n| CALL_WATCH | unset (callwatch1130 sets it) | yes |\n| OUTCOMES | Not set | yes |\n";
        var match = Assert.Single(WatchJudge.Switches(new Dictionary<string, string?> { ["CALL_WATCH"] = null }, File, new DateOnly(2026, 12, 1)));
        Assert.Equal(("switches and secrets", true), (match.Name, match.Pass));
        Assert.Equal("live on, file not set", Assert.Single(WatchJudge.Switches(new Dictionary<string, string?> { ["CALL_WATCH"] = "on" }, File, new DateOnly(2026, 12, 1))).Number);
    }

    [Fact]
    public void A_new_line_goes_under_TODAY_md_s_title_once()
    {
        const string Today = "> RULES FIRST: x\n\n# TODAY, Friday 11/20\n\nWritten 07:30 Central.\n";
        string line = "NOT WORKING: W2 pounce since 11/20 08:43. Tried: x. Needs you: nothing.";
        string once = HealLadder.OnTheCard(Today, [line]);
        Assert.Equal("> RULES FIRST: x\n\n# TODAY, Friday 11/20\n\n" + line + "\n\nWritten 07:30 Central.\n", once);
        Assert.Equal(once, HealLadder.OnTheCard(once, [line]));
        Assert.Equal("no title here\n", HealLadder.OnTheCard("no title here\n", [line]));
    }

    [Fact]
    public async Task One_mail_to_his_own_address_a_failure_a_day_and_a_cleared_line_moves_out_with_its_HEALED_line()
    {
        using var s = new Scratch();
        s.Write("TODAY.md", "> RULES FIRST: x\n\n# TODAY, Friday 11/20\n\nWritten 07:30 Central.\n");
        var mail = new Mail();
        var heal = new WatchHeal(s.Store, mail);
        Assert.Equal(TodayMail.To, WatchHeal.Own);

        var first = await heal.RunAsync([Pounce], string.Empty, NineThirteen, default);
        OutgoingMail sent = Assert.Single(mail.Sent);
        Assert.Equal((TodayMail.To, "NOT WORKING: W2 pounce mode after go-live"), (sent.To, sent.Subject));
        Assert.StartsWith(Assert.Single(first.NotWorking), sent.Text, StringComparison.Ordinal);
        Assert.Contains("\n\nNOT WORKING: W2 pounce mode after go-live since 11/20 09:13.", s.Text("TODAY.md"), StringComparison.Ordinal);

        s.Write("dispatch/NOT-WORKING.md", string.Empty);
        s.Write("dispatch/HEALED.md", string.Empty);
        await heal.RunAsync([Pounce with { Number = "dry again" }], string.Empty, NineThirteen.AddMinutes(1), default);
        Assert.Single(mail.Sent);

        s.Write("dispatch/NOT-WORKING.md", "NOT WORKING: W12 Merger since 11/20 07:13. Tried: 2 heals. Needs you: nothing.\nNOT WORKING: leaders since 11/19. Tried: x. Needs you: nothing.\n");
        await heal.RunAsync([new WatchResult("W12", "Merger", true, "ran", "card")], "08:43\tW12\tMerger\tpass\tran\n", NineThirteen, default);
        Assert.Equal("NOT WORKING: leaders since 11/19. Tried: x. Needs you: nothing.\n", s.Text("dispatch/NOT-WORKING.md"));
        Assert.Contains("NOT WORKING: W12 Merger since 11/20 07:13. Tried: 2 heals. Needs you: nothing. Cleared 2026-11-20 09:13 CST.", s.Text("dispatch/NOT-WORKING-cleared.md"), StringComparison.Ordinal);
        Assert.Contains("| W12 Merger | its test passed twice | 5 cleared |", s.Text("dispatch/HEALED.md"), StringComparison.Ordinal);

        mail.Fail = true;
        var failed = await heal.RunAsync([Pounce with { Test = "W16", Name = "no-email day" }], string.Empty, NineThirteen, default);
        Assert.Single(failed.NotWorking);
        Assert.DoesNotContain("W16", s.Text("dispatch/watch/not-working-mailed.tsv"), StringComparison.Ordinal);
    }

    private static readonly HashSet<string> NoneOpen = [];

    private static readonly WatchResult Heartbeat = new("W17", "the dispatcher's heartbeat", false, "24 min", "J:\\dispatch\\HEARTBEAT");

    /// <summary>The change log with the heartbeat turned FAIL at a Central time.</summary>
    private static string HeartbeatFailedAt(string hhmm) => $"06:13\tW17\t{Heartbeat.Name}\tpass\t3 min\n{hhmm}\tW17\t{Heartbeat.Name}\tFAIL\t24 min\n";

    [Fact]
    public void A_dead_dispatcher_opens_no_heal_item_and_is_said_at_its_second_failing_tick_then_asks_for_the_box()
    {
        // A heal item goes to dispatch/ready, and only the dispatcher starts what is there: a dead one would be healed
        // into the queue nobody runs. The box snapshot is the same kind of reading.
        var first = HealLadder.Plan([Heartbeat], HeartbeatFailedAt("09:13"), string.Empty, string.Empty, NoneOpen, true, NineThirteen);
        Assert.Empty(first.Items);
        Assert.Empty(first.NotWorking);
        Assert.Contains("| 2 retry | no heal item: only the dispatcher starts one", Assert.Single(first.Healed), StringComparison.Ordinal);

        var second = HealLadder.Plan([Heartbeat], HeartbeatFailedAt("08:58"), string.Empty, string.Empty, NoneOpen, true, NineThirteen);
        Assert.Empty(second.Items);
        Assert.Equal("NOT WORKING: W17 the dispatcher's heartbeat since 11/20 08:58. Tried: no heal item (it would wait in the stopped queue); systemd's restart. Needs you: nothing yet, systemd's restart is given 10 more minutes.",
            Assert.Single(second.NotWorking));

        var later = HealLadder.Plan([Heartbeat], HeartbeatFailedAt("08:28"), string.Empty, string.Empty, NoneOpen, true, NineThirteen);
        Assert.Empty(later.Items);
        Assert.EndsWith("Needs you: the box.", Assert.Single(later.NotWorking), StringComparison.Ordinal);

        var snapshot = Heartbeat with { Name = "the box card's snapshot", Source = "/api/admin/cloud/box" };
        Assert.Empty(HealLadder.Plan([snapshot], $"08:28\tW17\t{snapshot.Name}\tFAIL\t40 min\n", string.Empty, string.Empty, NoneOpen, true, NineThirteen).Items);
        var tick = Heartbeat with { Name = "the watch's last tick" };
        Assert.Single(HealLadder.Plan([tick], $"08:28\tW17\t{tick.Name}\tFAIL\t40 min\n", string.Empty, string.Empty, NoneOpen, true, NineThirteen).Items);
    }

    [Fact]
    public void The_box_lines_on_the_whole_card_pass_W14()
    {
        // The card of Sun 12/6 07:30 (heal-w14-what-reached-him-20261207): both W17 box readings said "the box", and the
        // Tried words "the queue it would go to" read as a "queue it" twice.
        var snapshot = Heartbeat with { Name = "the box card's snapshot", Source = "/api/admin/cloud/box" };
        string log = HeartbeatFailedAt("08:28") + $"08:28\tW17\t{snapshot.Name}\tFAIL\t40 min\n";
        var plan = HealLadder.Plan([Heartbeat, snapshot], log, string.Empty, string.Empty, NoneOpen, true, NineThirteen);
        Assert.Equal(2, plan.NotWorking.Count);
        var inputs = new TodayInputs(Local, null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(),
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, []);
        string card = TodayCard.Render(inputs with { NotWorking = [.. plan.NotWorking] });

        Assert.Contains("- " + plan.NotWorking[0] + "\n", card, StringComparison.Ordinal);
        Assert.Equal("0 lines outside his two jobs", WatchJudge.Reached(card).Number);
    }

    [Fact]
    public async Task The_nothing_yet_line_is_replaced_by_the_box_line_and_each_is_mailed_once()
    {
        using var s = new Scratch();
        s.Write("dispatch/policy.json", "{\"heal_mode\": \"on\"}");
        var mail = new Mail();
        var heal = new WatchHeal(s.Store, mail);

        var second = await heal.RunAsync([Heartbeat], HeartbeatFailedAt("08:58"), NineThirteen, default);
        Assert.Empty(second.Items);
        Assert.False(Directory.Exists(Path.Combine(s.Root, "dispatch", "ready")));
        Assert.Contains("Needs you: nothing yet", s.Text("dispatch/NOT-WORKING.md"), StringComparison.Ordinal);
        Assert.Equal("NOT WORKING: W17 the dispatcher's heartbeat", Assert.Single(mail.Sent).Subject);

        var third = await heal.RunAsync([Heartbeat], HeartbeatFailedAt("08:58"), NineThirteen.AddMinutes(15), default);
        Assert.EndsWith("Needs you: the box.", Assert.Single(third.NotWorking), StringComparison.Ordinal);
        string file = s.Text("dispatch/NOT-WORKING.md");
        Assert.Equal(1, file.Split('\n').Count(l => l.StartsWith("NOT WORKING: W17 ", StringComparison.Ordinal)));
        Assert.DoesNotContain("nothing yet", file, StringComparison.Ordinal);
        Assert.Equal(["NOT WORKING: W17 the dispatcher's heartbeat", "NOT WORKING: W17 the dispatcher's heartbeat (the box)"], mail.Sent.Select(m => m.Subject));

        await heal.RunAsync([Heartbeat], HeartbeatFailedAt("08:58"), NineThirteen.AddMinutes(30), default);
        Assert.Equal(2, mail.Sent.Count);
        Assert.False(Directory.Exists(Path.Combine(s.Root, "dispatch", "ready")));
    }

    /// <summary>A Central time on a winter night as the tick's UTC instant (CST is UTC-6).</summary>
    private static DateTimeOffset Dec28(int hour, int minute) => new DateTimeOffset(2026, 12, 28, hour, minute, 0, TimeSpan.Zero).AddHours(6);

    private static readonly IReadOnlyList<string> Router = ["01:41-02:26", "02:38-03:26"];

    [Fact]
    public void A_box_reading_that_fails_inside_a_router_window_says_nothing_until_20_minutes_after_it()
    {
        // HEALED.md: the snapshot or the heartbeat FAILs at 01:58 and 02:58 every night, inside policy.json's
        // router_windows, when the router restarts; a night with two failing ticks in a row mailed him four times.
        var first = HealLadder.Plan([Heartbeat], HeartbeatFailedAt("01:58"), string.Empty, string.Empty, NoneOpen, true, Dec28(1, 58), routerWindows: Router);
        Assert.Contains("held inside router window 01:41-02:26", Assert.Single(first.Healed), StringComparison.Ordinal);
        Assert.Empty(HealLadder.Plan([Heartbeat], HeartbeatFailedAt("01:58"), string.Empty, string.Empty, NoneOpen, true, Dec28(2, 13), routerWindows: Router).NotWorking);

        // Started at 02:50 and still dark: the two windows join (02:26 + 20 minutes is past 02:38), so it holds to 03:46.
        foreach (int minutes in new[] { 15, 30, 45 })
        {
            Assert.Empty(HealLadder.Plan([Heartbeat], HeartbeatFailedAt("02:50"), string.Empty, string.Empty, NoneOpen, true, Dec28(2, 50).AddMinutes(minutes), routerWindows: Router).NotWorking);
        }
        var after = HealLadder.Plan([Heartbeat], HeartbeatFailedAt("02:50"), string.Empty, string.Empty, NoneOpen, true, Dec28(3, 50), routerWindows: Router);
        Assert.EndsWith("Needs you: the box.", Assert.Single(after.NotWorking), StringComparison.Ordinal);
        Assert.Empty(after.Items);

        // A box that went dark before the window is said as today, and so is one when policy.json lists no window.
        Assert.Single(HealLadder.Plan([Heartbeat], HeartbeatFailedAt("01:13"), string.Empty, string.Empty, NoneOpen, true, Dec28(1, 43), routerWindows: Router).NotWorking);
        Assert.Single(HealLadder.Plan([Heartbeat], HeartbeatFailedAt("01:58"), string.Empty, string.Empty, NoneOpen, true, Dec28(2, 13), routerWindows: []).NotWorking);
        // Only the box readings are held: the watch's own tick climbs the ladder as before.
        var tick = Heartbeat with { Name = "the watch's last tick" };
        Assert.Single(HealLadder.Plan([tick], $"01:58\tW17\t{tick.Name}\tFAIL\t40 min\n", string.Empty, string.Empty, NoneOpen, true, Dec28(2, 28), routerWindows: Router).Items);
    }

    [Theory]
    [InlineData("{\"heal_mode\": \"on\", \"router_windows\": [\"01:41-02:26\", \"02:38-03:26\"]}", 0)]
    [InlineData("{\"heal_mode\": \"on\"}", 0)]
    [InlineData("{\"heal_mode\": \"on\", \"router_windows\": [\"04:00-04:30\"]}", 1)]
    public async Task The_router_windows_are_read_from_policy_json_with_the_two_measured_ones_when_it_names_none(string policy, int mailed)
    {
        using var s = new Scratch();
        s.Write("dispatch/policy.json", policy);
        var mail = new Mail();
        var heal = new WatchHeal(s.Store, mail);

        var plan = await heal.RunAsync([Heartbeat], HeartbeatFailedAt("02:58"), Dec28(3, 13), default);

        Assert.Equal(mailed, plan.NotWorking.Count);
        Assert.Equal(mailed, mail.Sent.Count);
        Assert.Equal(mailed == 1, File.Exists(Path.Combine(s.Root, "dispatch", "NOT-WORKING.md")));
    }

    [Theory]
    [InlineData("{\"router_windows\": [\"01:41-02:26\"]}", new[] { "01:41-02:26" })]
    [InlineData("{\"router_windows\": []}", new string[0])]
    [InlineData("{}", new[] { "01:41-02:26", "02:38-03:26" })]
    [InlineData("not json", new[] { "01:41-02:26", "02:38-03:26" })]
    [InlineData("", new[] { "01:41-02:26", "02:38-03:26" })]
    public void RouterWindows_reads_the_dispatchers_list_and_falls_back_to_the_two_measured(string policy, string[] want) =>
        Assert.Equal(want, WatchHeal.RouterWindows(policy));

    [Theory]
    [InlineData("23:50-00:20", 2026, 12, 28, 0, 5, 0, 30, true)]
    [InlineData("23:50-00:20", 2026, 12, 27, 23, 55, 0, 40, false)]
    [InlineData("bad", 2026, 12, 28, 1, 58, 2, 13, false)]
    public void Held_reads_a_window_across_midnight_and_ignores_a_span_it_cannot_read(string span, int y, int mo, int d, int h, int mi, int nowH, int nowMi, bool held)
    {
        var since = new DateTime(y, mo, d, h, mi, 0);
        var now = new DateTime(2026, 12, 28, nowH, nowMi, 0);
        Assert.Equal(held, BoxReadings.HeldFor(since, now, [span]) is not null);
    }
}
