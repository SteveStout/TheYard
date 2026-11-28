using JobHunt.Domain.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// <see cref="HealCount"/>, the one count of a day's code heals the ladder and W18 share: the item's name read from an
/// open line, a shadow line and a withdrawal line alike, a withdrawn open that is no heal and no attempt, and W18 reading
/// the ladder's number. Fixtures are HEALED.md's lines as the share held them.
/// </summary>
public sealed class HealCountTests
{
    /// <summary>HEALED.md line 11, a heal opened in shadow mode.</summary>
    private const string Shadow = """
        - 2026-11-20 07:10 CST | server6am invites | 3 empty runs in a row since 11/19, top reasons already invited (35), over the day's room, stays queued (19) | 4 heal item (code) | heal-shadow (heal_mode shadow)\30-heal-server6am-invites-20261120.md; sig=empty:server6am-invites
        """;

    /// <summary>HEALED.md line 111, an open.</summary>
    private const string Open = """
        - 2026-11-28 07:15 CST | server6am invites | the invites canary failed twice (exit 3: invites: held, invites lane did not finish clean, read its DONE note) | 4 heal item (code) | ready\30-heal-server6am-invites-20261128.md; sig=canary:server6am-invites
        """;

    /// <summary>HEALED.md line 114, the same item withdrawn by hand.</summary>
    private const string Withdrawn = """
        - 2026-11-28 07:17 CST | server6am invites | opened by bgaudit1128-build's by-hand invites canary at 07:15, which read the day's LinkedIn-closed mark (0600-linkedin-closed.md), not the lane; canary.py now reads that as not run | 4 heal item (code) | withdrawn before it started: J:\dispatch\done\2026-11-28\30-heal-server6am-invites-20261128.withdrawn-bgaudit1128.md
        """;

    /// <summary>A line whose cell names no item, as the watch's older fixtures write it (WatchTests).</summary>
    private const string Bare = "- 2026-11-20 06:10 CST | server6am apply | x | 4 heal item (code) | ready";

    [Fact]
    public void An_open_a_shadow_open_and_a_withdrawal_name_their_item_and_a_bare_cell_names_none()
    {
        Assert.Equal("30-heal-server6am-invites-20261120", HealCount.Stem(Shadow));
        Assert.Equal("30-heal-server6am-invites-20261128", HealCount.Stem(Open));
        Assert.Equal("30-heal-server6am-invites-20261128", HealCount.Stem(Withdrawn));
        Assert.Null(HealCount.Stem(Bare));
        Assert.Null(HealCount.Stem("- 2026-11-28 07:28 CST | W8 canary invites | failed (J:\\dispatch\\canary.log) | 2 retry | the next tick, 15 minutes on; sig=watch:w8-canary-invites"));
        Assert.True(HealCount.Withdrawal(Withdrawn));
        Assert.True(HealCount.Withdrawal(Withdrawn.Replace("withdrawn before", "Withdrawn: before", StringComparison.Ordinal)));
        Assert.False(HealCount.Withdrawal(Open));
    }

    [Fact]
    public void A_withdrawn_open_is_no_heal_and_no_attempt_and_an_item_opened_again_counts_again()
    {
        Assert.Equal(1, HealCount.CodeHealsToday([Open], "2026-11-28"));
        Assert.Equal(0, HealCount.CodeHealsToday([Open, Withdrawn], "2026-11-28"));
        Assert.Equal(1, HealCount.CodeHealsToday([Open, Withdrawn, Open], "2026-11-28"));
        Assert.Equal(2, HealCount.CodeHealsToday([Bare, Bare], "2026-11-20"));
        Assert.Equal(0, HealCount.CodeHealsToday([Withdrawn], "2026-11-28"));

        static int Tries(IEnumerable<string> lines) => HealCount.Standing(lines).Count(l => l.EndsWith("sig=canary:server6am-invites", StringComparison.Ordinal)
            && (l.Contains("| 4 heal item", StringComparison.Ordinal) || l.Contains("| 4 refused", StringComparison.Ordinal)));
        Assert.Equal(1, Tries([Open]));
        Assert.Equal(0, Tries([Open, Withdrawn]));
    }

    [Fact]
    public void W18_reads_the_number_the_ladder_counts()
    {
        foreach (string[] lines in new[] { new[] { Open }, new[] { Open, Withdrawn }, new[] { Open, Withdrawn, Open } })
        {
            Assert.Equal($"{HealCount.CodeHealsToday(lines, "2026-11-28")} code heals today", WatchJudge.HealBudget(string.Join('\n', lines), new DateOnly(2026, 11, 28)).Number);
        }
    }
}
