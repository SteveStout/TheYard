using JobHunt.Domain.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// RULE 87 item 5: OutreachArm reads applied_plus_manager only with a verified, same-day row
/// carrying PAIRED for the application's own posting, an invite only when seen Pending on the sent page, and the table's
/// CHECK refuses the value without the touch's time and Count. Rows from the second of December; no database (RULE 79).
/// </summary>
public sealed class OutreachArmsTests
{
    private static readonly string[] Pomelo = ["4161", "NA", "Pomelo Care", "Ashby", "12/3/2026", "", "APPLICATION SUBMITTED by Claude (server6am) 06:52 Central. Verified. Page https://jobs.ashbyhq.com/pomelo-care/2943fd54. | MATCH:9 T1"];

    private static string[] Touch(string day, string state, string head = "CONNECTION REQUEST SENT by Claude (server6am) 07:01 Central.", string posting = "jobs.ashbyhq.com/pomelo-care/2943fd54") =>
        ["4170", "Kevin Hobson", "Pomelo Care", "LinkedIn", day, "", $"{head} {state}. Text sent: Kevin. | PAIRED:{posting} | MATCH:9 T1"];

    [Fact]
    public void A_verified_same_day_touch_on_the_sent_page_is_applied_plus_manager()
    {
        OutreachTag tag = OutreachArms.Derive(Pomelo, [Pomelo, Touch("12/3/2026", "Verified on the sent page (name and Pending)")]);

        Assert.Equal((9, 1, OutreachArms.Plus, 4170, false), (tag.MatchScore, tag.MatchTier, tag.OutreachArm, tag.PairedTrackerCount, tag.PairedLate));
        Assert.Equal(new DateTimeOffset(2026, 12, 3, 7, 1, 0, TimeSpan.FromHours(-6)), tag.PairedAt);
        Assert.Equal(new DateOnly(2026, 12, 10), tag.BumpDue);
    }

    [Theory]
    [InlineData("12/3/2026", "Verified", "CONNECTION REQUEST SENT by Claude (server6am) 07:01 Central.", "jobs.ashbyhq.com/pomelo-care/2943fd54")]
    [InlineData("12/3/2026", "UNVERIFIED, read the page before any further touch", "CONNECTION REQUEST SENT by Claude (server6am) 07:01 Central.", "jobs.ashbyhq.com/pomelo-care/2943fd54")]
    [InlineData("12/3/2026", "Verified on the sent page", "CONNECTION REQUEST DRAFTED, NOT SENT 07:01 Central.", "jobs.ashbyhq.com/pomelo-care/2943fd54")]
    [InlineData("12/3/2026", "Verified on the sent page", "CONNECTION REQUEST SENT by Claude (server6am) 07:01 Central.", "jobs.ashbyhq.com/pomelo-care/other")]
    public void Anything_short_of_a_verified_same_day_touch_on_this_posting_is_applied_only(string day, string state, string head, string posting)
    {
        OutreachTag tag = OutreachArms.Derive(Pomelo, [Pomelo, Touch(day, state, head, posting)]);

        Assert.Equal((OutreachArms.Only, null, null, false), (tag.OutreachArm, tag.PairedAt, tag.PairedTrackerCount, tag.PairedLate));
    }

    [Fact]
    public void A_later_day_touch_is_late_and_stays_applied_only()
    {
        OutreachTag tag = OutreachArms.Derive(Pomelo, [Pomelo, Touch("12/4/2026", "Verified on the sent page (name and Pending)")]);

        Assert.Equal((OutreachArms.Only, true), (tag.OutreachArm, tag.PairedLate));
    }

    [Fact]
    public void A_row_from_before_the_markers_has_no_score_or_tier_and_no_bump()
    {
        string[] old = ["4100", "NA", "Oldco", "Ashby", "11/30/2026", "", "APPLICATION SUBMITTED by Claude (server6am) 06:50 Central. Verified."];
        OutreachTag tag = OutreachArms.Derive(old, [old]);

        Assert.Equal((null, null, OutreachArms.Only, null), (tag.MatchScore, tag.MatchTier, tag.OutreachArm, tag.BumpDue));
    }

    [Fact]
    public void The_table_s_CHECK_refuses_applied_plus_manager_without_the_touch()
    {
        string table = File.ReadAllText(Path.Combine(Repo(), "functions", "JobHunt.Database", "Tables", "Opportunity.sql"));

        Assert.Contains("CONSTRAINT [CK_Opportunity_Paired] CHECK ([OutreachArm] IS NULL OR [OutreachArm] <> 'applied_plus_manager' OR ([PairedAt] IS NOT NULL AND [PairedTrackerCount] IS NOT NULL))", table, StringComparison.Ordinal);
        Assert.Contains("CHECK ([OutreachArm] IS NULL OR [OutreachArm] IN ('applied_only', 'applied_plus_manager'))", table, StringComparison.Ordinal);
    }

    private static string Repo()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "functions", "JobHunt.Domain")))
            {
                return dir.FullName;
            }
        }
        throw new DirectoryNotFoundException("the repository root");
    }
}
