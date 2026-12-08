using JobHunt.Application.Features.Watch;
using JobHunt.Domain.Features.Card;
using JobHunt.Domain.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The alarm board tells the truth: a refused repair is never a try, the day's last repair is kept for a lane that sends
/// until noon, a run whose sends landed and were not read back is a send for the dark count, the board sweep's count line
/// stays under the title, and the card says what is fixed and waiting on a run. Fixtures are J:\dispatch\HEALED.md,
/// NOT-WORKING.md and state.md as they stood 15:14 CST 12/8, trimmed; nothing touches the share.
/// </summary>
public sealed class BoardTrueTests
{
    private static readonly WatchResult Merger = new("W12", "Merger", false, "no run in 31 min", "/api/admin/cloud/nightly/runs/Merger");
    private static readonly WatchResult Site = new("W9", "TheYard up", false, "theyard b1a0597, CI running", "/api/version on both names");
    private static readonly HashSet<string> None = [];
    private static readonly TimeOnly Noon = new(12, 0);

    private static DateTimeOffset Central(int day, int hour, int minute) => new(2026, 12, day, hour, minute, 0, TimeSpan.FromHours(-6));

    private static string FailedAt(string hhmm, WatchResult r) => $"{hhmm}\t{r.Test}\t{r.Name}\tFAIL\t{r.Number}\n";

    private static string Opened(int day, string hhmm, string sig) => $"- 2026-12-{day:00} {hhmm} CST | x | r | 4 heal item (code) | ready\\30-heal-{sig.Replace(':', '-')}.md; sig={sig}\n";

    [Fact]
    public void A_refused_repair_is_never_a_try_and_two_real_ones_still_stop_it()
    {
        const string Refused = "- 2026-12-07 14:13 CST | W12 Merger | x | 4 refused | past the budget of 2 code heals today; sig=watch:w12-merger\n"
            + "- 2026-12-08 13:58 CST | W12 Merger | x | 4 refused | past the budget of 2 code heals today; sig=watch:w12-merger\n";
        Assert.Equal(0, HealCount.Tries(Refused.Split('\n'), "watch:w12-merger"));
        var tick = HealLadder.Plan([Merger], FailedAt("08:13", Merger), Refused, string.Empty, None, true, Central(9, 8, 43));
        Assert.Equal("30-heal-w12-merger-20261209.md", Assert.Single(tick.Items).Name);

        string twice = Opened(5, "09:00", "watch:w12-merger") + Refused + Opened(8, "09:00", "watch:w12-merger");
        var spent = HealLadder.Plan([Merger], FailedAt("08:13", Merger), twice, string.Empty, None, true, Central(9, 8, 43));
        Assert.Empty(spent.Items);
        Assert.Equal("NOT WORKING: W12 Merger since 12/9 08:13. Tried: 2 repairs ran (watch:w12-merger) and it still fails. Needs you: nothing.", Assert.Single(spent.NotWorking));
    }

    [Fact]
    public void A_refusal_for_the_budget_says_nothing_was_tried_yet()
    {
        string two = Opened(8, "07:11", "dark:campaign") + Opened(8, "07:12", "dark:paired");
        var spent = HealLadder.Plan([Merger], FailedAt("13:16", Merger), two, string.Empty, None, true, Central(8, 13, 58));
        Assert.EndsWith("| 4 refused | past the budget of 2 code heals today; sig=watch:w12-merger", spent.Healed[^1], StringComparison.Ordinal);
        Assert.Equal("NOT WORKING: W12 Merger since 12/8 13:16. Tried: nothing yet, today's 2 repairs were already used; it is tried again at the next check. Needs you: nothing.",
            Assert.Single(spent.NotWorking));
    }

    [Fact]
    public void The_last_repair_is_kept_for_a_sending_lane_until_noon_and_W9_may_take_it()
    {
        string one = Opened(8, "01:00", "watch:w14-what-reached-him");
        var kept = HealLadder.Plan([Merger], FailedAt("08:13", Merger), one, string.Empty, None, true, Central(8, 8, 43), Noon);
        Assert.Empty(kept.Items);
        Assert.EndsWith("| 4 refused | the day's last repair is kept for a sending lane until 12:00 CST; sig=watch:w12-merger", kept.Healed[^1], StringComparison.Ordinal);
        Assert.Contains("Tried: nothing yet, today's last repair is kept for a sending lane until 12:00; it is tried again at the next check.", Assert.Single(kept.NotWorking), StringComparison.Ordinal);

        Assert.Single(HealLadder.Plan([Site], FailedAt("08:13", Site), one, string.Empty, None, true, Central(8, 8, 43), Noon).Items);
        Assert.Single(HealLadder.Plan([Merger], FailedAt("11:43", Merger), one, string.Empty, None, true, Central(8, 12, 13), Noon).Items);
        Assert.Single(HealLadder.Plan([Merger], FailedAt("08:13", Merger), one, string.Empty, None, true, Central(8, 8, 43)).Items);
        string sending = Opened(8, "07:11", "empty:server6am-invites");
        Assert.True(HealCount.SendingOpened(sending.Split('\n'), "2026-12-08"));
        Assert.Single(HealLadder.Plan([Merger], FailedAt("08:13", Merger), sending, string.Empty, None, true, Central(8, 8, 43), Noon).Items);
    }

    [Fact]
    public void Sent_and_not_read_back_is_a_send_for_the_dark_count()
    {
        const string Row1208 = "## LANE: server6am1208-0600 CLOSED 06:23 Central Tue 12/8. server6am Tue 12/8: apply: 2 sent verified of 6, 10 left out "
            + "invites: 0 sent verified of 10, 57 invites in 7 days, 10 left out messages: 0 sent verified of 4, 4 UNVERIFIED, read the page, 62 left out  | CLOSED |\n"
            + "<!-- AID:20261208-122359Z-server6am-close -->\n\n";
        Assert.Equal("done", DarkLanes.Verdict("0 sent verified of 4, 4 UNVERIFIED, read the page, 62 left out", outbound: true));
        Assert.Equal("empty", DarkLanes.Verdict("0 sent verified of 4, 4 UNVERIFIED, 4 failed", outbound: true));
        var day = new DateOnly(2026, 12, 8);
        var run = Assert.Single(DarkLanes.Runs(Row1208, new Dictionary<string, string>(), day), r => r.Lane == "server6am messages");
        Assert.StartsWith("sent, not read back: 0 sent verified of 4, 4 UNVERIFIED", run.Words, StringComparison.Ordinal);
        var reads = new DarkReads(Row1208, new Dictionary<string, string>(), [], string.Empty, string.Empty, string.Empty, None, None);
        Assert.Null(DarkLanes.Line(DarkLanes.Lanes[0], reads, day));
    }

    [Fact]
    public void The_sweeps_count_line_stays_directly_under_the_title()
    {
        const string Board = "> RULES FIRST: read systemRules.md before acting on this file (MASTER RULE: if stuck or a tech glitch happens, retry, then reread the .md rules).\n\n"
            + "# NOT WORKING: one line a failure the heal ladder could not fix (the source of the card's first lines)\n\n"
            + "Read by code Tue 12/08 15:39 CST: 5 broken, 2 fixed and waiting on a run, 0 not checked by code.\n\n"
            + "DARK: LinkedIn messages (6 AM): 0 sent in 21 days. Why: x. Fix: not yet found.\n\n"
            + "NOT WORKING: paired dark since 12/8 07:11. Tried: x. Needs you: nothing.\n";
        string after = WatchDark.Render(Board, ["DARK: LinkedIn invites (6 AM): 0 sent in 2 days. Why: y. Fix: not yet found."]);
        string[] lines = [.. after.Split('\n').Where(l => l.Length > 0)];
        Assert.StartsWith("Read by code Tue 12/08 15:39 CST:", lines[2], StringComparison.Ordinal);
        Assert.StartsWith("DARK: LinkedIn invites (6 AM)", lines[3], StringComparison.Ordinal);
        Assert.Single(lines, l => l.StartsWith("Read by code", StringComparison.Ordinal));
        Assert.Equal(after, WatchDark.Render(after, ["DARK: LinkedIn invites (6 AM): 0 sent in 2 days. Why: y. Fix: not yet found."]));
    }

    [Fact]
    public void The_card_says_what_is_broken_then_what_is_fixed_and_waiting_on_a_run()
    {
        const string Waiting = "# waiting\n\nWAITING: server6am invites. Fix: heal-server6am-invites-20261208 landed 2026-12-08. Proof: Wed 12/09 06:00 CST server6am invites. Was: x\n"
            + "WAITING: campaign. Fix: heal-campaign-dark-20261208 landed 2026-12-08. Proof: Wed 12/09 08:00 CST campaign. Was: y\n";
        Assert.Equal("Fixed, waiting on a run: server6am invites (Wed 12/09 06:00 CST), campaign (Wed 12/09 08:00 CST)", TodayCard.WaitingLine(Waiting));
        Assert.Null(TodayCard.WaitingLine(string.Empty));
        var inputs = new TodayInputs(new DateTime(2026, 12, 9, 7, 30, 0), null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(),
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, []);
        const string Broken = "NOT WORKING: paired dark since 12/8 07:11. Tried: x. Needs you: nothing.";
        string card = TodayCard.Render(inputs with { NotWorking = [Broken], Waiting = TodayCard.WaitingLine(Waiting) });
        int broken = card.IndexOf("- " + Broken, StringComparison.Ordinal);
        int fixedAt = card.IndexOf("Fixed, waiting on a run: server6am invites (Wed 12/09 06:00 CST)", StringComparison.Ordinal);
        Assert.True(broken > 0 && fixedAt > broken, card);
        Assert.Contains("Fixed, waiting on a run:", TodayCard.Render(inputs with { Waiting = TodayCard.WaitingLine(Waiting) }), StringComparison.Ordinal);
        Assert.DoesNotContain("Fixed, waiting", TodayCard.Render(inputs), StringComparison.Ordinal);
    }

    [Fact]
    public void The_watch_reads_the_kept_hour_from_policy()
    {
        Assert.Equal(Noon, WatchHeal.KeptUntil("{\"heal_mode\": \"on\", \"sending_heal_until\": \"12:00\"}"));
        Assert.Null(WatchHeal.KeptUntil("{\"heal_mode\": \"on\"}"));
        Assert.Null(WatchHeal.KeptUntil("not json"));
    }
    [Fact]
    public void Each_refusal_reads_in_plain_words_and_the_kept_hour_needs_one_repair_left()
    {
        Assert.Equal("nothing yet, today's 2 repairs were already used; it is tried again at the next check",
            HealCount.TriedWords("past the budget of 2 code heals today", HealLadder.CodeHealsADay));
        Assert.Equal("nothing yet, today's last repair is kept for a sending lane until 12:00; it is tried again at the next check",
            HealCount.TriedWords($"{HealCount.KeptWords}12:00 CST", HealLadder.CodeHealsADay));
        Assert.Equal("a heal lane's own failure is never healed", HealCount.TriedWords("a heal lane's own failure is never healed", HealLadder.CodeHealsADay));

        var morning = new DateTime(2026, 12, 8, 8, 43, 0);
        string[] none = [];
        Assert.Equal("12:00", HealCount.Kept(Noon, morning, 1, 2, "watch:w12-merger", none));
        Assert.Null(HealCount.Kept(Noon, morning, 0, 2, "watch:w12-merger", none));
        Assert.Null(HealCount.Kept(Noon, morning, 2, 2, "watch:w12-merger", none));
        Assert.Null(HealCount.Kept(null, morning, 1, 2, "watch:w12-merger", none));
        Assert.Null(HealCount.Kept(Noon, morning, 1, 2, "dark:server6am-invites", none));
        Assert.Null(HealCount.Kept(Noon, morning, 1, 2, "watch:w9-theyard-up", none));
        Assert.Null(HealCount.Kept(Noon, new DateTime(2026, 12, 8, 12, 0, 0), 1, 2, "watch:w12-merger", none));

        Assert.True(HealCount.Sending("dropped:server6am-messages"));
        Assert.False(HealCount.Sending("canary:server6am-invites"));
        Assert.False(HealCount.SendingOpened([Opened(7, "07:11", "dark:campaign")], "2026-12-08"));
        Assert.False(HealCount.SendingOpened([Opened(8, "07:11", "watch:w14-what-reached-him")], "2026-12-08"));
    }

    [Fact]
    public void A_waiting_file_with_no_proof_time_names_nothing()
    {
        Assert.Null(TodayCard.WaitingLine("WAITING: leaders. Fix: R7 landed 2026-11-27. Proof: the next run.\n"));
        Assert.Null(TodayCard.WaitingLine("# NOT WORKING, waiting\n\nnot a waiting line\n"));
        Assert.Equal("Fixed, waiting on a run: leaders (Sat 11/28 06:50 CST)",
            TodayCard.WaitingLine("WAITING: leaders. Fix: R7 landed 2026-11-27. Proof: Sat 11/28 06:50 CST leaders. Not run 11/28.\r\n"));
    }
}
