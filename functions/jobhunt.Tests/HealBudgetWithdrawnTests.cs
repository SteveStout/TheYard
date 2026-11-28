using JobHunt.Domain.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The day's code-heal budget when a heal item was withdrawn before it ran: the ladder and W18 count an item once and a
/// withdrawn one not at all. The fixtures are HEALED.md's lines as the share held them (lines 102 to 121, and lines 60
/// and 65 for a day with two real opens); the ladder is pure, so nothing touches a store.
/// </summary>
public sealed class HealBudgetWithdrawnTests
{
    private static readonly WatchResult Merger = new("W12", "Merger", false, "no run in 31 min", "/api/admin/cloud/nightly/runs/Merger");
    private static readonly HashSet<string> None = [];

    /// <summary>HEALED.md lines 102 to 121: an invites heal opened at 07:15, withdrawn at 07:17, and a data heal at 10:43.</summary>
    private const string Today = """
        - 2026-11-28 00:13 CST | W11 review route conversion | 6 of 49 reached a second action (/api/admin/review) | 2 retry | the next tick, 15 minutes on; sig=watch:w11-review-route-conversion
        - 2026-11-28 00:43 CST | W11 review route conversion | 6 of 49 reached a second action (/api/admin/review) | 4 refused | a product reading, not a fault: product item, January; sig=watch:w11-review-route-conversion
        - 2026-11-28 01:28 CST | W14 what reached him | 0 lines outside his two jobs (J:\TODAY.md as written) | 5 fixed | the run of Sat 11/28 01:14 CST passed; sig=watch:w14-what-reached-him
        - 2026-11-28 02:58 CST | W17 the dispatcher's heartbeat | 12 min (J:\dispatch\HEARTBEAT) | 2 retry | the next tick, 15 minutes on; sig=watch:w17-the-dispatcher-s-heartbeat
        - 2026-11-28 02:58 CST | W17 the box card's snapshot | 8 min (/api/admin/cloud/box) | 2 retry | the next tick, 15 minutes on; sig=watch:w17-the-box-card-s-snapshot
        - 2026-11-28 07:10 CST | leaders | the proof run 2026-11-28 sent | 5 proof | moved to NOT-WORKING-cleared.md
        - 2026-11-28 07:10 CST | server6am invites | heal-w8 (1.0.5.173, hold lifted 07:02 CST 11/27) landed 2026-11-27; the proof run 2026-11-28 was empty, top reason already invited (25) | 5 proof | back as its DARK line at the alarm's next tick
        - 2026-11-28 07:10 CST | server6am messages | nightfix1127-build R6 (1.0.5.177) landed 2026-11-27; the proof run 2026-11-28 was empty, top reason held: invites lane did not finish clean (1) | 5 proof | back as its DARK line at the alarm's next tick
        - 2026-11-28 07:13 CST | W8 canary invites | passed (J:\dispatch\canary.log) | 5 fixed | the run of Sat 11/28 07:04 CST passed; sig=watch:w8-canary-invites
        - 2026-11-28 07:15 CST | server6am invites | the invites canary failed twice (exit 3: invites: held, invites lane did not finish clean, read its DONE note) | 4 heal item (code) | ready\30-heal-server6am-invites-20261128.md; sig=canary:server6am-invites
        - 2026-11-28 07:15 CST | server6am invites | the invites canary failed twice (exit 3: invites: held, invites lane did not finish clean, read its DONE note) | 3 breaker | held for the 06:00 run: J:\dispatch\held\server6am-invites.hold
        - 2026-11-28 07:17 CST | server6am invites | opened by bgaudit1128-build's by-hand invites canary at 07:15, which read the day's LinkedIn-closed mark (0600-linkedin-closed.md), not the lane; canary.py now reads that as not run | 3 breaker | hold lifted
        - 2026-11-28 07:17 CST | server6am invites | opened by bgaudit1128-build's by-hand invites canary at 07:15, which read the day's LinkedIn-closed mark (0600-linkedin-closed.md), not the lane; canary.py now reads that as not run | 4 heal item (code) | withdrawn before it started: J:\dispatch\done\2026-11-28\30-heal-server6am-invites-20261128.withdrawn-bgaudit1128.md
        - 2026-11-28 07:28 CST | W8 canary invites | failed (J:\dispatch\canary.log) | 2 retry | the next tick, 15 minutes on; sig=watch:w8-canary-invites
        - 2026-11-28 07:58 CST | W8 canary invites | failed (J:\dispatch\canary.log) | 4 refused | past the budget of 2 code heals today; sig=watch:w8-canary-invites
        - 2026-11-28 08:13 CST | W12 CampaignSend | success at 08:00 (/api/admin/cloud/nightly/runs/CampaignSend) | 5 fixed | the run of Sat 11/28 08:00 CST passed; sig=watch:w12-campaignsend
        - 2026-11-28 10:13 CST | W6 the 06:00 run | 10:12 (J:\nightly\<day>\0600-card.md) | 2 retry | the next tick, 15 minutes on; sig=watch:w6-the-06-00-run
        - 2026-11-28 10:43 CST | W6 the 06:00 run | 10:12 (J:\nightly\<day>\0600-card.md) | 4 heal item (data) | ready\30-heal-w6-the-06-00-run-20261128.md; sig=watch:w6-the-06-00-run
        - 2026-11-28 11:05 CST | w6-the-06-00-run | watch:w6-the-06-00-run | 4 heal lane | closed clean
        - 2026-11-28 11:05 CST | w6-the-06-00-run | watch:w6-the-06-00-run | 4 heal lane | landed, waiting on Sun 11/29 06:00 CST; sig=watch:w6-the-06-00-run
        """;

    /// <summary>HEALED.md lines 60 and 65: two code heals opened on one day, neither withdrawn.</summary>
    private const string TwoOpens = """
        - 2026-11-27 00:43 CST | W14 what reached him | 4 lines outside his two jobs (J:\TODAY.md as written) | 4 heal item (code) | ready\30-heal-w14-what-reached-him-20261127.md; sig=watch:w14-what-reached-him
        - 2026-11-27 06:13 CST | W8 canary invites | failed (J:\dispatch\canary.log) | 4 heal item (code) | ready\30-heal-w8-canary-invites-20261127.md; sig=watch:w8-canary-invites
        """;

    private static string FailedAt(string hhmm, WatchResult r) => $"06:13\t{r.Test}\t{r.Name}\tpass\tran\n{hhmm}\t{r.Test}\t{r.Name}\tFAIL\t{r.Number}\n";

    [Fact]
    public void A_withdrawn_heal_spends_none_of_the_budget_so_the_next_code_failure_gets_its_heal()
    {
        var plan = HealLadder.Plan([Merger], FailedAt("12:43", Merger), Today, string.Empty, None, true, new DateTimeOffset(2026, 11, 28, 19, 13, 0, TimeSpan.Zero));
        Assert.Equal("30-heal-w12-merger-20261128.md", Assert.Single(plan.Items).Name);
        Assert.EndsWith("| 4 heal item (code) | ready\\30-heal-w12-merger-20261128.md; sig=watch:w12-merger", plan.Healed[^1], StringComparison.Ordinal);
        Assert.Empty(plan.NotWorking);
        Assert.Equal("0 code heals today", WatchJudge.HealBudget(Today, new DateOnly(2026, 11, 28)).Number);
    }

    [Fact]
    public void Two_real_opens_spend_the_budget_and_a_third_failure_is_refused_as_before()
    {
        var plan = HealLadder.Plan([Merger], FailedAt("12:43", Merger), TwoOpens, string.Empty, None, true, new DateTimeOffset(2026, 11, 27, 19, 13, 0, TimeSpan.Zero));
        Assert.Empty(plan.Items);
        Assert.EndsWith("| 4 refused | past the budget of 2 code heals today; sig=watch:w12-merger", plan.Healed[^1], StringComparison.Ordinal);
        Assert.Equal("2 code heals today", WatchJudge.HealBudget(TwoOpens, new DateOnly(2026, 11, 27)).Number);
    }

    [Fact]
    public void An_open_its_withdrawal_and_a_new_open_count_one_and_a_second_failure_still_opens()
    {
        DateTimeOffset now = new(2026, 11, 28, 19, 13, 0, TimeSpan.Zero);
        string healed = Today + "\n" + string.Join('\n', HealLadder.Plan([Merger], FailedAt("12:43", Merger), Today, string.Empty, None, true, now).Healed);
        Assert.Equal("1 code heals today", WatchJudge.HealBudget(healed, new DateOnly(2026, 11, 28)).Number);

        var replies = Merger with { Name = "ReplyDraft" };
        var plan = HealLadder.Plan([replies], FailedAt("12:43", replies), healed, string.Empty, None, true, now);
        Assert.Equal("30-heal-w12-replydraft-20261128.md", Assert.Single(plan.Items).Name);
    }
}
