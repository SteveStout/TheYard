using JobHunt.Application.Features.Campaign;
using JobHunt.Application.Shared.Mail;
using JobHunt.Domain.Features.Campaign;
using JobHunt.Domain.Features.Card;
using JobHunt.Domain.Shared.Mail;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// COLDFOLLOWUP: a cold first message with no reply for 7 to 13
/// days gets ONE follow-up in his exact text, sent without his tap. Pat Lee at Acme Dental: invited Wed 12/16, emailed Fri
/// 12/18 (Template A v2), follow-up due Fri 12/25 through Thu 12/31. Every person and address here is invented.
/// </summary>
public sealed class ColdFollowUpTests
{
    private static readonly DateOnly Emailed = new(2026, 12, 18);
    private static readonly DateTimeOffset Eight = new(2026, 12, 29, 14, 0, 5, TimeSpan.Zero);
    private const string Code = "abc123";
    private const string Link = "https://theyard.stevenstout.biz/?view=review&r=abc123";
    private const string Header = "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n";
    private const string Invite = "4001,Pat Lee,Acme Dental,LinkedIn,12/16/2026,,\"CONNECTION REQUEST SENT by Claude 6:40 AM CST. Verified on the sent page.\"\r\n";
    private const string EmailRow = "4002,Pat Lee,Acme Dental,Email,12/18/2026,pat@acmedental.com,\"CAMPAIGN EMAIL SENT 8:00 AM CST, Template A v2. Verified in Sent.\"\r\n";

    private static readonly ColdBlanks Both = new(new ProvenBlank(".NET on Azure", "https://example.com/posting"), new ProvenBlank("moving services to the cloud", "https://example.com/posting"));

    [Fact]
    public void The_role_text_with_both_blanks_is_his_layout_exactly()
    {
        Assert.Equal(
            "Pat,\n\nFollowing up on the Staff Software Engineer role. Have you already filled it?\n\n"
            + $"We both work with .NET on Azure. TheYard shows how I build with it: {Link}\n\n"
            + "It appears you need help with moving services to the cloud.\n\nThanks,\nSteve",
            ColdFollowUp.Text("Pat", "Staff Software Engineer", Both, Code));
    }

    [Fact]
    public void No_role_takes_the_stay_in_contact_question()
    {
        Assert.Equal(
            "Pat,\n\nFollowing up on my note from last week. Is it a bad idea to stay in contact?\n\n"
            + $"We both work with .NET on Azure. TheYard shows how I build with it: {Link}\n\n"
            + "It appears you need help with moving services to the cloud.\n\nThanks,\nSteve",
            ColdFollowUp.Text("Pat", null, Both, Code));
    }

    [Fact]
    public void No_proven_blank_leaves_the_short_line_and_no_need_line()
    {
        Assert.Equal(
            $"Pat,\n\nFollowing up on the Staff Software Engineer role. Have you already filled it?\n\nTheYard shows how I build: {Link}\n\nThanks,\nSteve",
            ColdFollowUp.Text("Pat", "Staff Software Engineer", ColdBlanks.None, Code));
        Assert.Equal(
            $"Pat,\n\nFollowing up on my note from last week. Is it a bad idea to stay in contact?\n\nTheYard shows how I build: {Link}\n\nThanks,\nSteve",
            ColdFollowUp.Text("Pat", "", ColdBlanks.None, Code));
    }

    [Fact]
    public void Each_blank_goes_alone_when_only_it_is_proven()
    {
        string common = ColdFollowUp.Text("Pat", null, Both with { Need = null }, Code);
        string need = ColdFollowUp.Text("Pat", null, Both with { Common = null }, Code);

        Assert.Contains("We both work with .NET on Azure.", common, StringComparison.Ordinal);
        Assert.DoesNotContain("It appears", common, StringComparison.Ordinal);
        Assert.Contains($"TheYard shows how I build: {Link}", need, StringComparison.Ordinal);
        Assert.Contains("It appears you need help with moving services to the cloud.", need, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Every_filled_text_passes_its_checks_and_carries_one_tagged_link(bool role, bool blanks)
    {
        string text = ColdFollowUp.Text("Pat", role ? "Staff Software Engineer" : null, blanks ? Both : ColdBlanks.None, Code);

        Assert.Empty(ColdFollowUp.Problems(text, Code));
        Assert.Contains(Portfolio.Anchor(Code), ColdFollowUp.Html("Pat", role ? "Staff Software Engineer" : null, blanks ? Both : ColdBlanks.None, Code), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("I'm following up. " + Link, "contraction")]
    [InlineData("Following up \u2014 " + Link, "dash")]
    [InlineData("Following up. " + Link + " and https://example.com/x", "links")]
    [InlineData("Following up. https://theyard.stevenstout.biz/", "links")]
    [InlineData("Following up on {RoleTitle}. " + Link, "blank")]
    public void A_text_that_breaks_a_rule_is_refused(string text, string problem)
    {
        Assert.Contains(problem, ColdFollowUp.Problems(text, Code));
    }

    [Theory]
    [InlineData("Pat", "Pat Lee", "Pat")]
    [InlineData("Mary-Kate", "Mary-Kate Olsen", "Mary-Kate")]
    [InlineData("", "Pat Lee", null)]
    [InlineData("P.", "P. Lee", null)]
    [InlineData("Pat", "Patricia Lee", null)]
    [InlineData("J", "J Lee", null)]
    public void A_missing_or_doubtful_first_name_sends_nothing(string first, string full, string? expected)
    {
        Assert.Equal(expected, ColdFollowUp.First(first, full));
    }

    [Fact]
    public void The_switch_reads_off_when_missing_and_cold_mail_goes_every_day_unless_told_off()
    {
        Assert.Equal("off", ColdFollowUp.Mode(""));
        Assert.Equal("off", ColdFollowUp.Mode("FOLLOWUP7: on\n"));
        Assert.Equal("shadow", ColdFollowUp.Mode("COLDFOLLOWUP: shadow\n"));
        Assert.Equal("on", ColdFollowUp.Mode("FOLLOWUP7: on\nCOLDFOLLOWUP: on\n"));
        Assert.True(ColdFollowUp.EveryDay(""));
        Assert.False(ColdFollowUp.EveryDay("COLD_EVERY_DAY: off"));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    [InlineData(13, true)]
    [InlineData(14, false)]
    public void The_window_is_7_to_13_days_after_the_first_message(int days, bool due)
    {
        Assert.Equal(due, ColdFollowUp.InWindow(Emailed, Emailed.AddDays(days)));
        var answer = Sequence.NextCold(Facts(), Emailed.AddDays(days));
        Assert.Equal(due ? Sequence.Email : Sequence.None, answer.Due);
        Assert.Equal(days > 13 ? Sequence.WindowPassed : days < 7 ? Sequence.NotDue : null, answer.Reason);
    }

    [Fact]
    public void One_per_silence_anyone_who_ever_replied_and_three_touches_stop_it()
    {
        var day = Emailed.AddDays(8);

        Assert.Equal(Sequence.Quiet, Sequence.NextCold(Facts() with { Touches = [.. Facts().Touches, new SequenceStep(Emailed.AddDays(7), Sequence.Email, true)] }, day).Reason);
        Assert.Equal(Sequence.Replied, Sequence.NextCold(Facts() with { Inbound = [Emailed.AddDays(-40)] }, day).Reason);
        Assert.Equal(Sequence.ThreeTouches, Sequence.NextCold(Facts() with { Touches = [new(day.AddDays(-3), Sequence.LinkedIn), new(day.AddDays(-2), Sequence.Email), new(day.AddDays(-1), Sequence.LinkedIn)] }, day).Reason);
        Assert.Equal(Sequence.Bounced, Sequence.NextCold(Facts() with { Bounced = true }, day).Reason);
        Assert.Equal(Sequence.Email, Sequence.NextCold(Facts() with { NamedRole = false }, day).Due);
    }

    [Fact]
    public void An_accepted_invite_with_no_email_is_due_on_linkedin_and_an_open_invite_gets_nothing()
    {
        var invite = new SequenceFacts { Touches = [new(Emailed, Sequence.LinkedIn)], NamedRole = true };

        Assert.Equal(Sequence.None, Sequence.NextCold(invite, Emailed.AddDays(8)).Due);
        Assert.Equal(Sequence.LinkedIn, Sequence.NextCold(invite with { Accepted = true }, Emailed.AddDays(8)).Due);
    }

    [Fact]
    public void The_email_check_renders_the_role_text_with_a_new_code()
    {
        var (lead, logged) = Emailed1();
        var (verdict, email) = ColdCheck.Check(lead, Context(logged), [], Master(Invite + EmailRow), new DateOnly(2026, 12, 29));

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.Equal(ColdFollowUp.Text("Pat", "Staff Software Engineer", ColdBlanks.None, Code), email!.Text);
        Assert.Equal(Code, email.Code);
        Assert.Equal("v2", email.Template!.Version);
        Assert.Equal("Re: Remote Staff Software Engineer at Acme Dental", email.Subject);
    }

    [Fact]
    public void A_no_role_first_email_gets_the_no_role_text()
    {
        var (lead, logged) = Emailed1(template: "B", track: 'B');
        var (verdict, email) = ColdCheck.Check(lead, Context(logged), [], Master(Invite + EmailRow), new DateOnly(2026, 12, 29));

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.StartsWith("Pat,\n\n" + ColdFollowUp.NoRoleLine, email!.Text, StringComparison.Ordinal);
        Assert.Equal("v3", email.Template!.Version);
    }

    [Fact]
    public void A_due_follow_up_that_waits_says_so_with_the_held_prefix()
    {
        var (lead, logged) = Emailed1();
        var day = new DateOnly(2026, 12, 29);

        Assert.Equal(ColdFollowUp.HeldPrefix + "FOLLOWUP_SEND is off", ColdCheck.Check(lead, Context(logged) with { Mode = CampaignMode.Off }, [], Master(Invite + EmailRow), day).Verdict.Reason);
        Assert.Equal(ColdFollowUp.HeldPrefix + "no link code", ColdCheck.Check(lead, Context(logged) with { Mint = null }, [], Master(Invite + EmailRow), day).Verdict.Reason);
        var doubtful = CampaignSendTests.Lead(track: 'A', edit: b => { b.Touches = 1; b.FirstName = "P."; });
        Assert.StartsWith(ColdFollowUp.HeldPrefix, ColdCheck.Check(doubtful, Context(Emailed1(doubtful).Logged), [], Master(Invite + EmailRow), day).Verdict.Reason, StringComparison.Ordinal);
        Assert.Equal(SecondTouch.NotDue, ColdCheck.Check(lead, Context(logged), [], Master(Invite + EmailRow), Emailed.AddDays(6)).Verdict.Reason);
    }

    [Fact]
    public void A_person_who_wrote_in_gets_none()
    {
        var (lead, logged) = Emailed1();
        string inbound = "4003,Pat Lee,Acme Dental,Email,12/19/2026,pat@acmedental.com,\"INBOUND reply, thanks\"\r\n";

        Assert.Equal(SecondTouch.Prefix + Sequence.Replied, ColdCheck.Check(lead, Context(logged), [], Master(Invite + EmailRow + inbound), new DateOnly(2026, 12, 29)).Verdict.Reason);
    }

    [Fact]
    public void An_earlier_email_or_inmail_of_ours_means_the_first_email_was_not_our_first_message()
    {
        var (lead, logged) = Emailed1();
        string earlier = "3200,Pat Lee,Acme Dental,Email,10/28/2026,pat@acmedental.com,\"CAMPAIGN EMAIL SENT 8:01 AM CDT, Template B v1.\"\r\n";
        string inmail = "3600,Pat Lee,Acme Dental,LinkedIn,11/16/2026,,\"INMAIL SENT 9:51 AM CST 11/16\"\r\n";
        string invite = "700,Pat Lee,Acme Dental,LinkedIn,8/4/2026,,\"Connection request sent with note\"\r\n";
        var day = new DateOnly(2026, 12, 29);

        Assert.Equal(ColdFollowUp.HeldPrefix + "not our first message: an earlier touch went (Count 3200)", ColdCheck.Check(lead, Context(logged), [], Master(earlier + Invite + EmailRow), day).Verdict.Reason);
        Assert.Equal(ColdFollowUp.HeldPrefix + "not our first message: an earlier touch went (Count 3600)", ColdCheck.Check(lead, Context(logged), [], Master(inmail + Invite + EmailRow), day).Verdict.Reason);
        Assert.True(ColdCheck.Check(lead, Context(logged), [], Master(invite + Invite + EmailRow), day).Verdict.Allowed);
    }

    [Theory]
    [InlineData("REJECTION WITH A REASON, 10/22/2026")]
    [InlineData("STATUS: CLOSED, no reply")]
    [InlineData("WITHDRAWN by Steve")]
    public void A_company_that_ever_rejected_closed_or_withdrew_gets_none(string notes)
    {
        var (lead, logged) = Emailed1();
        string row = $"3023,NA,Acme Dental,Email,10/22/2026,,\"{notes}\"\r\n";

        Assert.Equal(ColdFollowUp.HeldPrefix + "the company rejected, closed or withdrew (Count 3023)", ColdCheck.Check(lead, Context(logged), [], Master(row + Invite + EmailRow), new DateOnly(2026, 12, 29)).Verdict.Reason);
    }

    [Fact]
    public void Off_keeps_the_day_7_one_liner_path()
    {
        var (lead, logged) = Emailed1();
        var (verdict, email) = DaySeven.Check(lead, Context(logged) with { Cold = "off" }, [], Master(Invite + EmailRow), new DateOnly(2026, 12, 29), Eight);

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.Equal("Pat, following up on the Staff Software Engineer role. Have you already filled it?\n\nSteve\n", email!.Text);
        Assert.Null(email.Code);
    }

    [Theory]
    [InlineData(1, 0, 0, null)]
    [InlineData(1, 1, 0, "someone wrote in the thread")]
    [InlineData(1, 0, 1, "a draft waits in the thread")]
    [InlineData(2, 0, 0, "the thread holds more than our first email")]
    public void The_thread_read_holds_a_draft_a_reply_or_a_second_message(int ours, int theirs, int drafts, string? hold)
    {
        Assert.Equal(hold, new MailThreadState(ours, theirs, drafts).Hold);
    }

    [Fact]
    public void The_card_line_counts_sent_and_held_once_a_person_and_says_dark_when_none_went()
    {
        string ledger = ColdFollowUp.LedgerHeader + "\n"
            + ColdFollowUp.LedgerLine(Emailed, "email", "held", "Pat Lee", "Acme Dental", ColdFollowUp.HeldPrefix + "a draft waits in the thread", "t", "", "") + "\n"
            + ColdFollowUp.LedgerLine(Emailed, "email", "held", "Pat Lee", "Acme Dental", ColdFollowUp.HeldPrefix + "a draft waits in the thread", "t", "", "") + "\n"
            + ColdFollowUp.LedgerLine(Emailed, "email", "sent", "Sam Roe", "Bolt Dental", "", "t2", "xyz789", "") + "\n";

        Assert.Equal("cold follow-ups sent 1, held 1 (1 a draft waits in the thread)", ColdCard.Line(ledger));
        Assert.StartsWith("**DARK** cold follow-ups sent 0", ColdCard.Line(ledger.Replace("\tsent\t", "\theld\t", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Null(ColdCard.Line(null));
        Assert.Contains("12/18: cold follow-ups sent 1", ColdCard.Section(ledger, []), StringComparison.Ordinal);
    }

    [Fact]
    public void The_blanks_file_counts_a_value_only_with_its_source()
    {
        var blanks = ColdFollowUp.Blanks("PersonKey\tCommon\tCommonSource\tNeed\tNeedSource\nacmedental.com/pat lee\t.NET\thttps://example.com/p\tcloud moves\t\n");

        Assert.Equal(".NET", blanks["acmedental.com/pat lee"].Common!.Value);
        Assert.Null(blanks["acmedental.com/pat lee"].Need);
    }

    private static SequenceFacts Facts() => new()
    {
        Touches = [new(Emailed.AddDays(-2), Sequence.LinkedIn), new(Emailed, Sequence.Email)],
        NamedRole = true,
        EmailDay = Emailed,
        HasThread = true,
    };

    private static FollowUps Context(IReadOnlyList<LoggedEmail> logged) => new(CampaignMode.On, logged, logged) { Cold = "on", Mint = () => Code };

    private static (LeadRecord Lead, IReadOnlyList<LoggedEmail> Logged) Emailed1(LeadRecord? given = null, string template = "A", char track = 'A')
    {
        var lead = given ?? CampaignSendTests.Lead(track: track, edit: b => b.Touches = 1);
        var first = new LoggedEmail(lead.Id, lead.Company.Key, lead.Company.ParentKey, lead.CompanyName, Emailed, false)
        {
            To = lead.ContactEmail, Touch = 1, Template = template + "-v" + (template == "A" ? "2" : "1"), Subject = $"Remote {lead.RoleTitle} at {lead.CompanyName}",
            ThreadId = "t-first", RfcMessageId = "<first@mail.example.com>", SentAt = new DateTimeOffset(Emailed.ToDateTime(new TimeOnly(14, 0)), TimeSpan.Zero),
        };
        return (lead, [first]);
    }

    private static IReadOnlyList<string[]> Master(string rows) =>
        [.. TrackerCsvText.Parse(Header + rows).Where(row => row.Length >= 7 && int.TryParse(row[0], out _))];
}
