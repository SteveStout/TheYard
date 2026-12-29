using JobHunt.Application.Features.Campaign;
using JobHunt.Application.Shared.Mail;
using JobHunt.Domain.Features.Campaign;
using JobHunt.Domain.Shared.Mail;
using JobHunt.Infrastructure.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The 8 AM pass with COLDFOLLOWUP on, on a NO-EMAIL-DAY, eleven days after Pat Lee's first email
/// with no reply. The follow-up goes through the no-email-day gate as cold mail, in the first email's thread, after a read
/// of that thread finds only our one email; it spools its new code and writes the day's ledger. A draft in the thread, or a
/// thread that cannot be read, holds it. Every person and address is invented.
/// </summary>
public sealed class ColdPassTests
{
    private static readonly DateTimeOffset Eight = new(2026, 12, 29, 14, 0, 5, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 29);
    private const string Header = "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n";
    private const string Rows = "4001,Pat Lee,Acme Dental,LinkedIn,12/16/2026,,\"CONNECTION REQUEST SENT by Claude 6:40 AM CST. Verified on the sent page.\"\r\n"
        + "4002,Pat Lee,Acme Dental,Email,12/18/2026,pat@acmedental.com,\"CAMPAIGN EMAIL SENT 8:00 AM CST, Template A v2. Verified in Sent.\"\r\n";

    [Fact]
    public async Task On_a_no_email_day_the_cold_follow_up_goes_in_its_thread_spools_its_code_and_is_ledgered()
    {
        var (send, mail, root) = Pass(new Threads(new MailThreadState(1, 0, 0)));

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        var outgoing = Assert.Single(mail.Sent);
        Assert.True(outgoing.Cold);
        Assert.Equal(("t-first", "<first@mail.example.com>"), (outgoing.ThreadId, outgoing.InReplyTo));
        Assert.StartsWith("Pat,\n\nFollowing up on the Staff Software Engineer role. Have you already filled it?\n\nTheYard shows how I build: https://theyard.stevenstout.biz/?view=review&r=", outgoing.Text, StringComparison.Ordinal);
        Assert.Contains("cold follow-ups: 1 sent", result.Line, StringComparison.Ordinal);
        Assert.Single(Directory.GetFiles(Path.Combine(root, "inbox", "link-tokens"), "*-ColdFollowUp-*.csv"));
        string ledger = File.ReadAllText(Path.Combine(root, ColdFollowUp.LedgerPath(Today)));
        Assert.Contains("\temail\tsent\tPat Lee\tAcme Dental\t", ledger, StringComparison.Ordinal);
        Assert.Equal("cold follow-ups sent 1, held 0", ColdCard.Line(ledger));
    }

    [Fact]
    public async Task A_draft_in_the_thread_holds_it_and_the_ledger_says_why()
    {
        var (send, mail, root) = Pass(new Threads(new MailThreadState(1, 0, 1)));

        await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Empty(mail.Sent);
        Assert.Contains("held\tPat Lee\tAcme Dental\t" + ColdFollowUp.HeldPrefix + "a draft waits in the thread", File.ReadAllText(Path.Combine(root, ColdFollowUp.LedgerPath(Today))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task With_no_thread_reader_nothing_goes()
    {
        var (send, mail, _) = Pass(null);

        await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Empty(mail.Sent);
    }

    [Fact]
    public async Task Shadow_sends_nothing_and_spools_no_code()
    {
        var (send, mail, root) = Pass(new Threads(new MailThreadState(1, 0, 0)), "shadow");

        await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Empty(mail.Sent);
        Assert.False(Directory.Exists(Path.Combine(root, "inbox", "link-tokens")) && Directory.GetFiles(Path.Combine(root, "inbox", "link-tokens")).Length > 0);
        Assert.Contains("\temail\tshadow\tPat Lee\t", File.ReadAllText(Path.Combine(root, ColdFollowUp.LedgerPath(Today))), StringComparison.Ordinal);
    }

    private static (CampaignSend Send, Capture Mail, string Root) Pass(IThreadRead? threads, string cold = "on")
    {
        string root = Path.Combine(Path.GetTempPath(), "coldpass-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, MergePaths.Master), Header + Rows);
        var lead = CampaignSendTests.Lead(track: 'A', edit: b => { b.Touches = 1; b.AppliedAt = Eight.AddDays(-12); });
        var db = new CampaignSendTests.MemoryCampaign([lead]);
        db.Emails.Add(new EmailRecord
        {
            LeadId = lead.Id, Key = lead.Company.Key, Company = lead.CompanyName, To = lead.ContactEmail!, TemplateId = "A", TemplateVersion = "v2",
            Subject = $"Remote {lead.RoleTitle} at {lead.CompanyName}", BodyText = "t", BodyHtml = "h", SentAt = new DateTimeOffset(2026, 12, 18, 14, 0, 0, TimeSpan.Zero),
            CentralDay = new DateOnly(2026, 12, 18), Touch = 1, Shadow = false, GmailMessageId = "m-first", GmailThreadId = "t-first", RfcMessageId = "<first@mail.example.com>",
        });
        var mail = new Capture();
        var time = new Fixed(Eight);
        var gate = new NoEmailDayGate(mail, NoEmailDays.Parse("2026-12-24..2027-01-01\n"), time, "steve@example.com");
        return (new CampaignSend(db, db, gate, new FolderMergeStore(root), time)
        {
            Spacing = TimeSpan.Zero, FollowUpMode = CampaignMode.On, ColdFollowUps = new(cold, true, threads),
        }, mail, root);
    }

    private sealed class Threads(MailThreadState state) : IThreadRead
    {
        public Task<MailThreadState> ReadAsync(string threadId, CancellationToken ct) => Task.FromResult(state);
    }

    private sealed class Capture : IMailSender
    {
        public List<OutgoingMail> Sent { get; } = [];

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            Sent.Add(mail);
            return Task.FromResult(new SentMail("m-" + Sent.Count, mail.ThreadId ?? "t-new", $"<{Sent.Count}@mail.example.com>"));
        }
    }

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
