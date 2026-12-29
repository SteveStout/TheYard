using System.Text;
using JobHunt.Application.Features.Campaign;
using JobHunt.Domain.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The LinkedIn half of COLDFOLLOWUP outside the campaign: Dana Reyes at Northwind Health was invited by
/// the 6 AM program 12/15, accepted 12/16 and got its one verified message 12/18; on 12/26 she is 8 days quiet and due.
/// Every NEVER case of the prompt is a row here that takes her out. Every person and address is invented.
/// </summary>
public sealed class ColdLinkedInTests
{
    private static readonly DateOnly Today = new(2026, 12, 26);
    private const string Header = "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n";
    private const string Invite = "5001,Dana Reyes,Northwind Health,LinkedIn,12/15/2026,,\"CONNECTION REQUEST SENT by Claude (server6am) 06:10 Central. Verified on the sent page.\"\r\n";
    private const string Accept = "5002,Dana Reyes,Northwind Health,LinkedIn,12/16/2026,,\"INVITE ACCEPTED, read off LinkedIn's connections list.\"\r\n";
    private const string Message = "5003,Dana Reyes,Northwind Health (VP Engineering),LinkedIn,12/18/2026,,\"FOLLOW-UP MESSAGE SENT by Claude (server6am) 06:30 Central. Verified. Title as read: VP Engineering at Northwind Health. Page https://www.linkedin.com/in/dana-reyes-0001/. Confirmation: Sent bubble. Text sent: Dana, thanks for connecting. Your team hires remote engineers for .NET work.\"\r\n";

    private static IReadOnlyList<string[]> Master(string rows) =>
        [.. TrackerCsvText.Parse(Header + rows).Where(row => row.Length >= 7 && int.TryParse(row[0], out _))];

    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    [Fact]
    public void A_cold_accept_follow_up_quiet_8_days_is_due_with_the_no_role_text()
    {
        var due = ColdLinkedIn.Due(Master(Invite + Accept + Message), Today, None);

        var dana = Assert.Single(due);
        Assert.Equal("Northwind Health", dana.Company);
        Assert.Equal("Dana", dana.First);
        Assert.Null(dana.Role);
        Assert.Equal("https://www.linkedin.com/in/dana-reyes-0001/", dana.Profile);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(14)]
    public void Outside_7_to_13_days_nothing_is_due(int days)
    {
        Assert.Empty(ColdLinkedIn.Due(Master(Invite + Accept + Message), new DateOnly(2026, 12, 18).AddDays(days), None));
    }

    [Theory]
    [InlineData("5004,Dana Reyes,Northwind Health,LinkedIn,12/19/2026,,\"INBOUND LinkedIn message: thanks Steve\"\r\n")]
    [InlineData("5004,Dana Reyes,Northwind Health,LinkedIn,12/20/2026,,\"FOLLOW-UP MESSAGE SENT by Claude (server6am) 06:30. Verified. Text sent: Dana, following up on my note.\"\r\n")]
    [InlineData("4000,Dana Reyes,Northwind Health,Email,11/01/2026,dana@example.com,\"EMAIL SENT 9:00 AM, catching up\"\r\n")]
    [InlineData("5004,Pat Lee,Northwind Health,Email,12/20/2026,pat@example.com,\"REJECTION, generic\"\r\n")]
    public void Anyone_who_replied_a_second_message_an_earlier_conversation_or_a_rejection_takes_her_out(string row)
    {
        Assert.Empty(ColdLinkedIn.Due(Master(Invite + Accept + Message + row), Today, None));
    }

    [Fact]
    public void A_recruiter_a_never_name_or_a_former_employer_gets_none()
    {
        Assert.Empty(ColdLinkedIn.Due(Master(Invite + Accept + Message.Replace("VP Engineering at Northwind", "Senior Technical Recruiter at Northwind", StringComparison.Ordinal)), Today, None));
        Assert.Empty(ColdLinkedIn.Due(Master(Invite + Accept + Message), Today, new HashSet<string> { "northwind health" }));
        Assert.Empty(ColdLinkedIn.Due(Master(Invite + Accept + Message), Today, new HashSet<string> { "dana reyes" }));
        Assert.Empty(ColdLinkedIn.Due(Master((Invite + Accept + Message).Replace("Northwind Health", "Storee", StringComparison.Ordinal)), Today, None));
    }

    [Fact]
    public void An_unverified_message_a_message_that_was_already_a_follow_up_or_no_invite_first_gets_none()
    {
        Assert.Empty(ColdLinkedIn.Due(Master(Invite + Accept + Message.Replace("Verified. Title", "UNVERIFIED, read the page. Title", StringComparison.Ordinal)), Today, None));
        Assert.Empty(ColdLinkedIn.Due(Master(Invite + Accept + Message.Replace("thanks for connecting.", "following up on the Staff Engineer role. Have you already filled it?", StringComparison.Ordinal)), Today, None));
        Assert.Empty(ColdLinkedIn.Due(Master(Accept + Message), Today, None));
    }

    [Fact]
    public void A_message_that_named_a_role_keeps_it_for_the_role_text()
    {
        var due = ColdLinkedIn.Due(Master(Invite + Accept + Message.Replace("Your team hires", "I applied on the Staff Platform Engineer role. Your team hires", StringComparison.Ordinal)), Today, None);

        Assert.Equal("Staff Platform Engineer", Assert.Single(due).Role);
    }

    [Fact]
    public void The_never_names_read_never_tsv_and_the_blacklist()
    {
        var names = ColdLinkedIn.NeverNames("# comment\ncompany\tWork Truck Solutions\tSteve\nperson\tBrandon Runkel\tSteve\n",
            "| # | Name | Title | Company | Why |\n|---|---|---|---|---|\n| 2026-11-09 | ALL OF PetDesk | x | PetDesk, Petvisor | y |\n");

        Assert.Contains("work truck solutions", names);
        Assert.Contains("brandon runkel", names);
        Assert.Contains("petdesk", names);
    }

    [Fact]
    public async Task On_writes_the_text_and_a_spooled_code_shadow_holds_it_and_off_keeps_the_one_liner()
    {
        var campaign = new SequenceLine("acme.com/pat lee", "Pat Lee", "Acme", "Staff Engineer", 2, Today.AddDays(-8), new SequenceAnswer(Sequence.Open, Sequence.LinkedIn, Today, null), "https://www.linkedin.com/in/pat-lee-0001/");
        var master = Master(Invite + Accept + Message);

        var on = new MemoryShare();
        var (onLines, onNote) = await ColdLines.FillAsync(on, [campaign], master, Today, "on", DateTimeOffset.UnixEpoch, CancellationToken.None);
        Assert.Equal(2, onLines.Count(l => l.FollowUpText.Length > 0));
        Assert.Contains(onLines, l => l.FollowUpText.StartsWith("Pat,\n\nFollowing up on the Staff Engineer role.", StringComparison.Ordinal));
        Assert.Contains(onLines, l => l.FollowUpText.StartsWith("Dana,\n\n" + ColdFollowUp.NoRoleLine, StringComparison.Ordinal) && l.PersonKey == "linkedin/dana reyes");
        Assert.Equal(" | cold LinkedIn: 2 queued, 0 shadow, 0 held", onNote);
        Assert.Equal(2, on.Files.Keys.Count(k => k.StartsWith("inbox/link-tokens/", StringComparison.Ordinal) && k.Contains("ColdFollowUp", StringComparison.Ordinal)));
        Assert.Contains("\tqueued\tDana Reyes\t", on.Text(ColdFollowUp.LedgerPath(Today)), StringComparison.Ordinal);

        var shadow = new MemoryShare();
        var (shadowLines, _) = await ColdLines.FillAsync(shadow, [campaign], master, Today, "shadow", DateTimeOffset.UnixEpoch, CancellationToken.None);
        Assert.All(shadowLines, l => Assert.Equal(string.Empty, l.FollowUpText));
        Assert.All(shadowLines, l => Assert.Equal(Sequence.None, l.Answer.Due));
        Assert.DoesNotContain(shadow.Files.Keys, k => k.StartsWith("inbox/link-tokens/", StringComparison.Ordinal));
        Assert.Contains("Dana,", shadow.Text(ColdLines.ShadowPath(Today)), StringComparison.Ordinal);

        var off = new MemoryShare();
        var (offLines, offNote) = await ColdLines.FillAsync(off, [campaign], master, Today, "off", DateTimeOffset.UnixEpoch, CancellationToken.None);
        Assert.Equal("Pat, following up on the Staff Engineer role. Have you already filled it?\n\nSteve", Assert.Single(offLines).FollowUpText);
        Assert.Equal(string.Empty, offNote);
        Assert.Empty(off.Files);
    }

    [Fact]
    public async Task A_campaign_linkedin_row_with_an_earlier_message_or_a_rejected_company_is_held()
    {
        var campaign = new SequenceLine("acme.com/pat lee", "Pat Lee", "Acme", "Staff Engineer", 2, Today.AddDays(-8), new SequenceAnswer(Sequence.Open, Sequence.LinkedIn, Today, null), "https://www.linkedin.com/in/pat-lee-0001/");
        var earlier = Master("3600,Pat Lee,Acme,LinkedIn,11/16/2026,,\"INMAIL SENT 9:51 AM CST\"\r\n");
        var rejected = Master("3601,NA,Acme,Email,11/18/2026,,\"REJECTION, generic\"\r\n");

        var (one, _) = await ColdLines.FillAsync(new MemoryShare(), [campaign], earlier, Today, "on", DateTimeOffset.UnixEpoch, CancellationToken.None);
        var (two, _) = await ColdLines.FillAsync(new MemoryShare(), [campaign], rejected, Today, "on", DateTimeOffset.UnixEpoch, CancellationToken.None);

        Assert.Equal(ColdFollowUp.HeldPrefix + "not our first message: an earlier touch went (Count 3600)", Assert.Single(one).Answer.Reason);
        Assert.Equal(ColdFollowUp.HeldPrefix + "the company rejected, closed or withdrew (Count 3601)", Assert.Single(two).Answer.Reason);
        Assert.Equal(string.Empty, one[0].FollowUpText + two[0].FollowUpText);
    }

    [Fact]
    public void The_file_carries_the_text_on_one_line_with_its_breaks_written_as_backslash_n()
    {
        var line = new SequenceLine("linkedin/dana reyes", "Dana Reyes", "Northwind Health", "", 2, Today, new SequenceAnswer(Sequence.Open, Sequence.LinkedIn, Today, null), "p") { FollowUpText = "Dana,\n\nHi" };

        Assert.EndsWith("\tDana,\\n\\nHi\n", SequencePass.Text([line]), StringComparison.Ordinal);
        Assert.Equal(2, Encoding.UTF8.GetByteCount("\\n"));
    }
}
