using System.Text;
using JobHunt.Application.Features.Campaign;
using JobHunt.Domain.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The Day 7 follow-up by email (RULE 25 as amended 12/5; Steve's wording 17:30): Template F v1 byte for byte with no link,
/// a reply in the Day 2 email's thread, due five Central days after it, and never to a no-role lead, a shared box, after a
/// reply, past three touches or to a second person at one company. Pat Lee at Acme Dental: invited Sat 10/17, emailed
/// Mon 10/19 (Template A v2), follow-up due Sat 10/24 at 8 Central.
/// </summary>
public sealed class DaySevenTests
{
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 10, 24);

    private const string Header = "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n";
    private const string Invite = "4001,Pat Lee,Acme Dental,LinkedIn,10/17/2026,,\"CONNECTION REQUEST SENT by Claude 6:40 AM CST. Verified on the sent page.\"\r\n";
    private const string EmailRow = "4002,Pat Lee,Acme Dental,Email,10/19/2026,pat@acmedental.com,\"CAMPAIGN EMAIL SENT 8:00 AM CST, Template A v2. Verified in Sent.\"\r\n";

    private static LeadRecord Lead(Action<LeadRecordBuilder>? edit = null) => CampaignSendTests.Lead(track: 'A', edit: b =>
    {
        b.Touches = 1;
        b.AppliedAt = Eight.AddDays(-6);
        edit?.Invoke(b);
    });

    private static EmailRecord First(LeadRecord lead, string template = "A", string version = "v2", string? to = null) => new()
    {
        LeadId = lead.Id,
        Key = lead.Company.Key,
        Company = lead.CompanyName,
        To = to ?? lead.ContactEmail!,
        TemplateId = template,
        TemplateVersion = version,
        Subject = $"Remote {lead.RoleTitle} at {lead.CompanyName}",
        BodyText = "t",
        BodyHtml = "h",
        SentAt = Eight.AddDays(-5),
        CentralDay = Today.AddDays(-5),
        Touch = 1,
        Shadow = false,
        GmailMessageId = "m-first",
        GmailThreadId = "t-first",
        RfcMessageId = "<first@mail.gmail.com>",
    };

    private static LoggedEmail Logged(EmailRecord e) => new(e.LeadId, e.Key, e.ParentKey, e.Company, e.CentralDay, e.Shadow)
    {
        To = e.To, Touch = e.Touch, Template = e.TemplateId + "-" + e.TemplateVersion, Subject = e.Subject, ThreadId = e.GmailThreadId, RfcMessageId = e.RfcMessageId, SentAt = e.SentAt,
    };

    private static IReadOnlyList<string[]> Master(string rows) =>
        [.. TrackerCsvText.Parse(Header + rows).Where(row => row.Length >= 7 && int.TryParse(row[0], out _))];

    private static (CampaignVerdict Verdict, RenderedEmail? Email, bool Block) Check(LeadRecord lead, IEnumerable<EmailRecord> sent, string rows = Invite + EmailRow,
        CampaignMode mode = CampaignMode.On, DateTimeOffset? now = null)
    {
        var logged = sent.Select(Logged).ToList();
        var at = now ?? Eight;
        return CampaignSend.Check(lead, [], [], Master(rows), DateOnly.FromDateTime(CentralClock.Local(at)), at, new FollowUps(mode, logged, logged));
    }

    [Fact]
    public void F_v1_is_steves_wording_byte_for_byte_with_no_link()
    {
        var template = CampaignTemplate.FollowUp;

        Assert.Equal("{FirstName}, following up on the {RoleTitle} role. Have you already filled it?\n\nSteve\n", template.Text);
        Assert.Equal(Encoding.UTF8.GetBytes("{FirstName}, following up on the {RoleTitle} role. Have you already filled it?\n\nSteve\n"), Encoding.UTF8.GetBytes(template.Text));
        Assert.DoesNotContain("http", template.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("www.", template.Text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Subject:", template.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Remote", template.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void It_reads_word_for_word_like_the_day_7_card()
    {
        var values = new Dictionary<string, string?> { ["FirstName"] = "Dana", ["RoleTitle"] = "Staff Software Engineer, Platform" };

        var email = TemplateRender.Reply(CampaignTemplate.FollowUp, values, DaySeven.Subject("Remote Staff Software Engineer, Platform at Northwind Health"));

        Assert.Equal("Dana, following up on the Staff Software Engineer, Platform role. Have you already filled it?\n\nSteve\n", email.Text);
        Assert.Equal("Re: Remote Staff Software Engineer, Platform at Northwind Health", email.Subject);
        Assert.Equal(16, email.Text!.Split([' ', '\n'], StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.DoesNotContain("<a ", email.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void A_reply_never_becomes_re_re()
    {
        Assert.Equal("Re: Remote X at Y", DaySeven.Subject("Re: Remote X at Y"));
    }

    [Fact]
    public void Due_on_day_7_it_renders_as_a_reply_to_the_first_email()
    {
        var lead = Lead();

        var (verdict, email, block) = Check(lead, [First(lead)]);

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.False(block);
        Assert.Equal("Pat, following up on the Staff Software Engineer role. Have you already filled it?\n\nSteve\n", email!.Text);
        Assert.Equal("Re: Remote Staff Software Engineer at Acme Dental", email.Subject);
    }

    [Theory]
    [InlineData("A", "v8")]
    [InlineData("A", "v9")]
    [InlineData("P", "v7")]
    [InlineData("P", "v8")]
    public void A_first_email_with_no_Remote_word_still_gets_its_day_7_follow_up(string template, string version)
    {
        var lead = Lead();
        var first = First(lead, template, version) with { Subject = $"{lead.RoleTitle} at {lead.CompanyName}" };

        var (verdict, email, _) = Check(lead, [first]);

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.Equal("Pat, following up on the Staff Software Engineer role. Have you already filled it?\n\nSteve\n", email!.Text);
        Assert.Equal("Re: Staff Software Engineer at Acme Dental", email.Subject);
    }

    [Fact]
    public void The_day_before_it_is_held_not_due()
    {
        var lead = Lead();

        Assert.Equal(SecondTouch.NotDue, Check(lead, [First(lead)], now: Eight.AddDays(-1)).Verdict.Reason);
    }

    [Fact]
    public void No_follow_up_to_a_no_role_lead()
    {
        var b = CampaignSendTests.Lead(edit: x => x.Touches = 1);
        Assert.Equal(SecondTouch.NoRole, Check(b, [First(b, "B", "v1")]).Verdict.Reason);

        var oldA = Lead();
        Assert.Equal(SecondTouch.NoRole, Check(oldA, [First(oldA, "A", "v1")]).Verdict.Reason);
    }

    [Fact]
    public void No_follow_up_to_a_shared_box()
    {
        var lead = Lead(b => b.ContactEmail = "info@acmedental.com");

        Assert.Equal(SecondTouch.NoSharedBox, Check(lead, [First(lead)]).Verdict.Reason);
    }

    [Fact]
    public void No_follow_up_after_a_reply_on_either_channel()
    {
        var lead = Lead();
        string inbound = "4003,Pat Lee,Acme Dental,LinkedIn,10/21/2026,,\"INBOUND LinkedIn message 9:12 AM CST: thanks, we are moving forward with others.\"\r\n";

        Assert.Equal(SecondTouch.Prefix + Sequence.Replied, Check(lead, [First(lead)], Invite + EmailRow + inbound).Verdict.Reason);
        var replied = First(lead);
        var logged = new[] { Logged(replied) with { ReplyAt = Eight.AddDays(-2) } };
        Assert.Equal(SecondTouch.Prefix + Sequence.Replied,
            CampaignSend.Check(lead, [], [], Master(Invite + EmailRow), Today, Eight, new FollowUps(CampaignMode.On, logged, logged)).Verdict.Reason);
    }

    [Fact]
    public void No_follow_up_past_three_touches()
    {
        var lead = Lead();
        string inMail = "4005,Pat Lee,Acme Dental,LinkedIn InMail,10/18/2026,,\"INMAIL SENT 6:42 AM CST 10/18. Verified in the thread.\"\r\n";

        Assert.Equal(SecondTouch.Prefix + Sequence.ThreeTouches, Check(lead, [First(lead)], Invite + inMail + EmailRow).Verdict.Reason);
    }

    [Fact]
    public void A_record_row_is_never_a_touch()
    {
        var lead = Lead();
        string record = "4005,Pat Lee,Acme Dental,LinkedIn,10/18/2026,,\"CONNECTION REQUEST NOT SENT: the invite pause. UNVERIFIED.\"\r\n";

        Assert.True(Check(lead, [First(lead)], Invite + record + EmailRow).Verdict.Allowed);
    }

    [Fact]
    public void No_follow_up_to_a_second_person_at_one_company_by_email()
    {
        var lead = Lead();
        var other = CampaignSendTests.Lead(track: 'A', edit: b => { b.ContactName = "Sam Ray"; b.FirstName = "Sam"; b.ContactEmail = "sam@acmedental.com"; });
        var sam = First(other) with { CentralDay = Today.AddDays(-3), SentAt = Eight.AddDays(-3) };

        var verdict = Check(lead, [First(lead), sam]).Verdict;

        Assert.False(verdict.Allowed);
        Assert.DoesNotContain("follow-up", verdict.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void Its_own_first_email_and_day_0_hold_nothing()
    {
        var lead = Lead();

        Assert.True(Check(lead, [First(lead)]).Verdict.Allowed);
    }

    [Fact]
    public void No_thread_on_record_no_follow_up()
    {
        var lead = Lead();

        Assert.Equal(SecondTouch.NoThread, Check(lead, [First(lead) with { GmailThreadId = null }]).Verdict.Reason);
    }

    [Fact]
    public void Off_holds_a_due_follow_up_by_its_switch()
    {
        var lead = Lead();

        Assert.Equal(DaySeven.SwitchOff, Check(lead, [First(lead)], mode: CampaignMode.Off).Verdict.Reason);
    }

    [Fact]
    public async Task On_it_goes_in_the_first_email_s_thread_and_counts_in_the_cap()
    {
        var lead = Lead();
        var (send, db, mail, _) = Pass([lead], [First(lead)], CampaignMode.On);

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        var outgoing = Assert.Single(mail.Sent);
        Assert.Equal(("pat@acmedental.com", "t-first", "<first@mail.gmail.com>"), (outgoing.To, outgoing.ThreadId, outgoing.InReplyTo));
        Assert.Equal("Re: Remote Staff Software Engineer at Acme Dental", outgoing.Subject);
        var row = db.Emails[^1];
        Assert.Equal(("F", "v1", 2, false), (row.TemplateId, row.TemplateVersion, row.Touch, row.Shadow));
        Assert.Equal(1, result.Written);
        Assert.Contains(" 1 sent of ", result.Line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shadow_writes_the_would_send_and_sends_nothing()
    {
        var lead = Lead();
        var (send, db, mail, root) = Pass([lead], [First(lead)], CampaignMode.Shadow);

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Empty(mail.Sent);
        Assert.Single(db.Emails);
        Assert.Contains("follow-up shadow: 1 would-send in campaign/shadow/followup-2026-10-24.md", result.Line, StringComparison.Ordinal);
        string shadow = File.ReadAllText(Path.Combine(root, "campaign", "shadow", "followup-2026-10-24.md"));
        Assert.Contains("- To: pat@acmedental.com", shadow, StringComparison.Ordinal);
        Assert.Contains("- Thread: t-first", shadow, StringComparison.Ordinal);
        Assert.Contains("Pat, following up on the Staff Software Engineer role. Have you already filled it?", shadow, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_pass_line_splits_the_held_follow_ups_and_never_says_waits_on_an_approved_second_email()
    {
        var notDue = Lead();
        var noRole = CampaignSendTests.Lead(company: "Bolt Dental", key: "boltdental.com", edit: b => b.Touches = 1);
        var shared = Lead(b => { b.ContactEmail = "info@cove.com"; b.CompanyName = "Cove"; b.Company = b.Company with { Key = "cove.com", Names = ["Cove"] }; });
        var (send, _, _, _) = Pass([notDue, noRole, shared], [First(notDue) with { CentralDay = Today.AddDays(-2), SentAt = Eight.AddDays(-2) }, First(noRole, "B", "v1")], CampaignMode.On);

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Contains("1 no role", result.Line, StringComparison.Ordinal);
        Assert.Contains("1 not due", result.Line, StringComparison.Ordinal);
        Assert.Contains("1 shared mailbox", result.Line, StringComparison.Ordinal);
        Assert.DoesNotContain("follow-up", result.Line.Split("| held:")[1], StringComparison.Ordinal);
        Assert.DoesNotContain("waits on an approved second email", result.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void Follow_ups_go_after_the_firsts_and_before_template_b()
    {
        var b = new RankedLead(1, 0, 9, Eight) { Track = 'B' };
        var follow = new RankedLead(2, 2, 1, Eight) { Track = 'A', FirstEmail = Today.AddDays(-5) };
        var older = new RankedLead(3, 2, 1, Eight) { Track = 'A', FirstEmail = Today.AddDays(-6) };
        var posted = new RankedLead(4, 2, 1, Eight) { Track = 'A', Posted = true };
        var first = new RankedLead(5, 2, 1, Eight) { Track = 'A', AppliedAt = Eight };

        Assert.Equal([5L, 4, 3, 2, 1], SendOrder.Sort([b, follow, older, posted, first]).Select(l => l.LeadId));
    }

    private static (CampaignSend Send, CampaignSendTests.MemoryCampaign Db, CapturingSender Mail, string Root) Pass(IEnumerable<LeadRecord> leads, IEnumerable<EmailRecord> sent, CampaignMode followUps)
    {
        string root = Path.Combine(Path.GetTempPath(), "dayseven-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, MergePaths.Master), Header + Invite + EmailRow);
        var db = new CampaignSendTests.MemoryCampaign([.. leads]);
        db.Emails.AddRange(sent);
        var mail = new CapturingSender();
        return (new CampaignSend(db, db, mail, new FolderMergeStore(root), new FixedTime(Eight)) { Spacing = TimeSpan.Zero, FollowUpMode = followUps }, db, mail, root);
    }

    private sealed class CapturingSender : IMailSender
    {
        public List<OutgoingMail> Sent { get; } = [];

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            Sent.Add(mail);
            return Task.FromResult(new SentMail("m-" + Sent.Count, mail.ThreadId ?? "t-new", $"<{Sent.Count}@mail.gmail.com>"));
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
