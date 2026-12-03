using System.Text.Json;
using JobHunt.Domain.Features.Outcomes;
using JobHunt.Infrastructure.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// RULE 87 item 5 in the outcomes pass (answer A8): the plan writes MatchScore, MatchTier, OutreachArm, PairedAt, PairedTrackerCount,
/// PairedLate and BumpDue for every opportunity with an application, reads them again each pass for the days a touch can still
/// come, counts the campaign's real email as a paired touch the same way, leaves the arm null with no application, and the
/// Sheet shows the words at the end of the Opportunities tab. Rows from the third of December; no database (RULE 79).
/// </summary>
public sealed class OutreachTagPassTests
{
    private static readonly DateOnly Day = new(2026, 12, 3);

    private static readonly string[] Pomelo = ["4161", "NA", "Pomelo Care", "Ashby", "12/3/2026", "", "APPLICATION SUBMITTED by Claude (server6am) 06:52 Central. Verified. Page https://jobs.ashbyhq.com/pomelo-care/2943fd54. | MATCH:9 T1"];

    private static readonly string[] Invite = ["4170", "Kevin Hobson", "Pomelo Care", "LinkedIn", "12/3/2026", "", "CONNECTION REQUEST SENT by Claude (server6am) 07:01 Central. Verified on the sent page (name and Pending). | PAIRED:jobs.ashbyhq.com/pomelo-care/2943fd54 | MATCH:9 T1"];

    private static readonly string[] CampaignRow = ["4190", "Kevin Hobson", "Pomelo Care", "Email", "12/3/2026", "kevin@pomelocare.com", "CAMPAIGN EMAIL SENT 8:00 AM CST 12/3 from Steve's Gmail. Links tagged r=ab12cd. [TID:x]"];

    private static OpportunityDraft Only(OutcomePlan plan, string company) => plan.Touched.Single(o => o.Company == company);

    [Fact]
    public void An_application_is_tagged_in_the_plan_and_an_opportunity_with_none_keeps_a_null_arm()
    {
        string[][] rows = [Pomelo, ["4162", "Lee Park", "Zentrix", "Email", "12/3/2026", "", "INBOUND 9:00 AM: a phone screen request for the Staff Engineer role."]];

        var plan = new OutcomePlanner([], [], [], CompanyHints.None, "tag").Plan(rows, 0, 1000, Day);

        var pomelo = Only(plan, "Pomelo Care");
        Assert.Equal((9, 1, OutreachArms.Only, null, false, new DateOnly(2026, 12, 10)), (pomelo.MatchScore, pomelo.MatchTier, pomelo.OutreachArm, pomelo.PairedAt, pomelo.PairedLate, pomelo.BumpDue));
        var zentrix = Only(plan, "Zentrix");
        Assert.Equal((null, null, null), (zentrix.MatchScore, zentrix.OutreachArm, zentrix.BumpDue));
    }

    [Fact]
    public void A_verified_same_day_invite_makes_the_arm_applied_plus_manager_with_its_Count()
    {
        var plan = new OutcomePlanner([], [], [], CompanyHints.None, "tag").Plan([Pomelo, Invite], 0, 1000, Day);

        var pomelo = Only(plan, "Pomelo Care");
        Assert.Equal((OutreachArms.Plus, 4170, false), (pomelo.OutreachArm, pomelo.PairedTrackerCount, pomelo.PairedLate));
        Assert.Equal(new DateTimeOffset(2026, 12, 3, 7, 1, 0, TimeSpan.FromHours(-6)), pomelo.PairedAt);
    }

    [Fact]
    public void A_touch_that_lands_after_the_first_pass_is_read_again_inside_the_window_and_not_after_it()
    {
        var first = new OutcomePlanner([], [], [], CompanyHints.None, "one").Plan([Pomelo], 0, 1000, Day);
        Assert.Equal(OutreachArms.Only, Only(first, "Pomelo Care").OutreachArm);

        var next = new OutcomePlanner(first.Touched, first.Events, first.Reasons, CompanyHints.None, "two").Plan([Pomelo, Invite], first.PlannedThrough, 1000, Day);
        Assert.Equal(OutreachArms.Plus, Only(next, "Pomelo Care").OutreachArm);

        var late = new OutcomePlanner(first.Touched, first.Events, first.Reasons, CompanyHints.None, "three").Plan([Pomelo, Invite], first.PlannedThrough, 1000, Day.AddDays(OutreachTagging.RetagDays + 1));
        Assert.DoesNotContain(late.Touched, o => o.Company == "Pomelo Care");
    }

    [Fact]
    public void A_campaign_email_sent_for_real_the_same_day_counts_once_its_tracker_row_is_there()
    {
        var emails = new[] { new PairedEmail(4161, "ab12cd", new DateTimeOffset(2026, 12, 3, 14, 0, 3, TimeSpan.Zero), Day) };

        var waiting = new OutcomePlanner([], [], [], CompanyHints.None, "w", emails).Plan([Pomelo], 0, 1000, Day);
        var counted = new OutcomePlanner([], [], [], CompanyHints.None, "c", emails).Plan([Pomelo, CampaignRow], 0, 1000, Day);

        Assert.Equal(OutreachArms.Only, Only(waiting, "Pomelo Care").OutreachArm);
        var pomelo = Only(counted, "Pomelo Care");
        Assert.Equal((OutreachArms.Plus, 4190, emails[0].SentAt), (pomelo.OutreachArm, pomelo.PairedTrackerCount, pomelo.PairedAt));
    }

    [Theory]
    [InlineData(4999, "ab12cd", 0)]
    [InlineData(4161, "zz99zz", 0)]
    [InlineData(4161, "ab12cd", 1)]
    public void An_email_for_another_application_or_code_or_a_later_day_is_not_a_same_day_paired_touch(int applied, string code, int daysLater)
    {
        var email = new PairedEmail(applied, code, new DateTimeOffset(2026, 12, 3, 14, 0, 3, TimeSpan.Zero).AddDays(daysLater), Day.AddDays(daysLater));
        string[] row = [.. CampaignRow];
        row[4] = $"12/{3 + daysLater}/2026";

        OutreachTag tag = OutreachArms.Derive(Pomelo, [Pomelo, row], [email]);

        Assert.Equal((OutreachArms.Only, daysLater > 0 && applied == 4161 && code == "ab12cd"), (tag.OutreachArm, tag.PairedLate));
    }

    [Fact]
    public void A_shadow_or_bounced_email_never_reaches_the_pass_because_the_read_refuses_both()
    {
        string sql = OutreachSqlText();

        Assert.Contains("e.[Shadow] = 0", sql, StringComparison.Ordinal);
        Assert.Contains("e.[Bounced] = 0", sql, StringComparison.Ordinal);
        Assert.Contains("e.[Touch] = 1", sql, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\b(INSERT|UPDATE|DELETE|MERGE|DROP|TRUNCATE)\b", sql);
    }

    [Fact]
    public void The_merge_writes_the_seven_columns_and_the_JSON_carries_them()
    {
        string merge = (string)typeof(SqlOutcomeStore).Assembly.GetType("JobHunt.Infrastructure.Features.Outcomes.OutcomeSql", throwOnError: true)!.GetField("MergeOpportunities")!.GetValue(null)!;
        foreach (string column in new[] { "MatchScore", "MatchTier", "OutreachArm", "PairedAt", "PairedTrackerCount", "PairedLate", "BumpDue" })
        {
            Assert.Contains($"t.[{column}] = s.[{column}]", merge, StringComparison.Ordinal);
            Assert.Contains($"[{column}]", merge[merge.IndexOf("WHEN NOT MATCHED", StringComparison.Ordinal)..], StringComparison.Ordinal);
        }
        var opp = new OpportunityDraft { Key = "pomelo|req:1", Company = "Pomelo Care", CompanyKey = "pomelo", FirstContact = Day, BatchId = "x", MatchScore = 9, MatchTier = 1, OutreachArm = OutreachArms.Plus, PairedTrackerCount = 4170, PairedLate = false, BumpDue = new DateOnly(2026, 12, 10) };

        using var json = JsonDocument.Parse(SqlOutcomeStore.OpportunityJson([opp]));

        var element = json.RootElement[0];
        Assert.Equal((9, 1, "applied_plus_manager", 4170, false, "2026-12-10"), (element.GetProperty("match_score").GetInt32(), element.GetProperty("match_tier").GetInt32(), element.GetProperty("outreach_arm").GetString(), element.GetProperty("paired_count").GetInt32(), element.GetProperty("paired_late").GetBoolean(), element.GetProperty("bump_due").GetString()));
    }

    [Fact]
    public void The_Opportunities_tab_ends_with_the_seven_columns_in_RULE_87_s_words()
    {
        var view = new OpportunityView
        {
            Company = "Pomelo Care", FirstContact = Day, Stage = "Applied", OutcomeCode = "OPEN", Outcome = "Open", MatchScore = 9, MatchTier = 1, OutreachArm = OutreachArms.Plus,
            PairedAt = new DateTimeOffset(2026, 12, 3, 13, 1, 0, TimeSpan.Zero), PairedTrackerCount = 4170, BumpDue = new DateOnly(2026, 12, 10),
        };
        var report = new OutcomeReport([view, view with { Company = "Oldco", OutreachArm = OutreachArms.Only, MatchScore = null, MatchTier = null, PairedAt = null, PairedTrackerCount = null, BumpDue = null, PairedLate = true }, view with { Company = "Inbound", OutreachArm = null }], [], [], [], 0, null, null);

        var grid = OutcomeTabs.Opportunities(report);

        Assert.Equal(["Tracker Counts", "Match score", "Match tier", "Outreach arm", "Paired at", "Paired tracker Count", "Paired late", "Bump due"], OutcomeTabs.OpportunityHeader.Skip(18));
        Assert.Equal(26, grid[0].Count);
        Assert.Equal(["9", "1", "applied plus manager message", "2026-12-03 07:01", "4170", "", "2026-12-10"], grid.Single(r => r[0] == "Pomelo Care").Skip(19));
        Assert.Equal(["", "", "applied only", "", "", "yes", ""], grid.Single(r => r[0] == "Oldco").Skip(19));
        Assert.Equal("", grid.Single(r => r[0] == "Inbound")[21]);
    }

    private static string OutreachSqlText() =>
        (string)typeof(SqlOutcomeStore).Assembly.GetType("JobHunt.Infrastructure.Features.Outcomes.OutreachSql", throwOnError: true)!.GetField("PairedEmails")!.GetValue(null)!;
}
