using System.Text.RegularExpressions;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The posted leads (RULE 25 as amended for the campaign's decision makers): a decision maker named for a posted role before any
/// application is emailed on Day 2 with the "I saw" first line, P v1 to the poster and P v2 to the leader, byte for byte
/// as the campaign messages mock draws them; one person a company by email, the leader first; Day 2 waits on a
/// verified Day 0; the order is Track A, then posted leads oldest Day 0 first, then Template B; POSTED_SEND holds,
/// shadows or sends them; a failed 8 o'clock pass is caught up at 12 or 16. Every person, company and address is made up.
/// </summary>
public sealed class PostedLeadTests
{
    // 8:00 CST on Saturday 24 October 2026, the clock CampaignSendTests.Lead builds its leads around.
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 10, 24);

    /// <summary>The mock's DAY 2 card to the person who posted the role (NEW 2), as a template.</summary>
    private const string ApprovedPoster = """
        Subject: Remote {RoleTitle} at {Company}

        {FirstName},

        I saw your Remote {RoleTitle} opening.

        I build with AI and gate it so quality never slides. You can check my work in two minutes:

        {SiteLink}

        Would it be a bad idea to set up a time to talk?

        Steve

        """;

    /// <summary>The mock's DAY 2 card to the leader above the seat and to HR or talent leaders (NEW 1), as a template.</summary>
    private const string ApprovedLeader = """
        Subject: Remote {RoleTitle} at {Company}

        {FirstName},

        I saw the Remote {RoleTitle} opening on your team.

        I build with AI and gate it so quality never slides. You can check my work in two minutes:

        {SiteLink}

        Who on your team should I talk to about the {RoleTitle} role?

        Steve

        """;

    [Fact]
    public void P_v1_and_P_v2_are_the_mock_s_text_word_for_word()
    {
        static string Lf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert.Equal(Lf(ApprovedPoster), Lf(CampaignTemplate.All.Single(t => t.Id == CampaignTemplate.PostedId && t.Version == "v1").Text));
        Assert.Equal(Lf(ApprovedLeader), Lf(CampaignTemplate.All.Single(t => t.Id == CampaignTemplate.PostedId && t.Version == "v2").Text));
    }

    [Theory]
    [InlineData("posted/leaders-20261024", false, "P", "v4")]
    [InlineData("posted/server6am", false, "P", "v3")]
    [InlineData("posted/leaders-20261024/email", false, "P", "v4")]
    [InlineData("posted/leaders-20261024", true, "A", "v5")]
    [InlineData("posted/server6am", true, "A", "v4")]
    public void A_posted_lead_gets_P_until_its_application_is_in_and_then_A(string createdBy, bool applied, string id, string version)
    {
        var lead = Posted(createdBy, edit: b => b.AppliedAt = applied ? Eight.AddHours(-1) : null);
        var template = CampaignTemplate.For(lead);
        Assert.Equal((id, version), (template.Id, template.Version));
    }

    [Theory]
    [InlineData("v1")]
    [InlineData("v2")]
    public void A_P_email_never_says_applied_and_keeps_the_first_touch_shape(string version)
    {
        var lead = Posted("posted/leaders-20261024", edit: b => b.SiteLink = "https://theyard.stevenstout.biz/?view=review&r=abc123");
        var email = TemplateRender.Render(CampaignTemplate.All.Single(t => t.Id == "P" && t.Version == version), TemplateRender.Values(lead, Eight), TemplateRender.Optional);

        Assert.True(email.Complete, string.Join(", ", email.Blanks));
        Assert.DoesNotContain("appl", email.Subject + email.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Single(Regex.Matches(email.Text!, "https://"));
        Assert.InRange(EmailWords.Count(email.Text!), 1, EmailWords.Max);
        Assert.Empty(Tells.Find(email.Subject + "\n" + email.Text));
        string[] lines = [.. email.Text!.Split('\n').Skip(1).Where(line => line.Trim().Length > 0).Take(3)];
        Assert.StartsWith("I saw ", lines[0], StringComparison.Ordinal);
        Assert.Equal("https://theyard.stevenstout.biz/?view=review&r=abc123", lines[2]);
    }

    [Fact]
    public void The_posted_contact_file_reads_the_track_A_cells_then_first_seen_and_first_touch()
    {
        var (rows, unread) = PostedContacts.Parse(Header + Row("Northwind", "northwind.com", "Dana Ruiz", "leaders-20261024", "2026-10-23", "email") + "\n" + Row("Contoso", "contoso.com", "Lee Park", "server6am", "", "linkedin") + "\nbroken\trow\n");

        Assert.Equal(1, unread);
        Assert.Equal((new DateOnly(2026, 10, 23), true, "leaders-20261024"), (rows[0].FirstSeen, rows[0].EmailFirst, rows[0].Contact.Lane));
        Assert.Equal(((DateOnly?)null, false), (rows[1].FirstSeen, rows[1].EmailFirst));
    }

    [Fact]
    public async Task One_person_a_company_by_email_the_leader_first_and_a_second_pass_writes_nothing()
    {
        using var scratch = new Scratch();
        scratch.Write(PostedContacts.File(Today), Header
            + Row("Northwind", "northwind.com", "Sam Poster", "server6am", "2026-10-23", "linkedin") + "\n"
            + Row("Northwind", "northwind.com", "Dana Ruiz", "leaders-20261024", "2026-10-23", "linkedin") + "\n"
            + Row("Contoso", "contoso.com", "Lee Park", "server6am", "2026-10-22", "email") + "\n");
        var book = new Book();
        var feed = new PostedFeed(scratch.Store, book, new Mx(), new Fixed(Eight));

        string first = await feed.RunAsync(CancellationToken.None);
        string second = await feed.RunAsync(CancellationToken.None);

        Assert.Equal("posted: 3 named in 7 days (0 unread), 2 rows written, 0 companies already had one in 30 days, 1 skipped: one person a company by email", first);
        Assert.Equal("posted: 3 named in 7 days (0 unread), 0 rows written, 2 companies already had one in 30 days, 1 skipped: one person a company by email", second);
        var northwind = book.Leads.Single(l => l.Lead.CompanyKey == "northwind.com");
        Assert.Equal(("Dana Ruiz", "posted/leaders-20261024", "A"), (northwind.Lead.ContactName, northwind.Run, northwind.Lead.Track));
        Assert.Null(northwind.Lead.AppliedAt);
        Assert.Equal("posted/server6am/email", book.Leads.Single(l => l.Lead.CompanyKey == "contoso.com").Run);
    }

    // ADR-118, the addendum on the fit line: the HR or talent leader is the backup, written only when no engineering leader
    // was named for the company and role (Steve 12/9 11:23). RULE 73's leader one level above the seat stays the first target.
    [Fact]
    public async Task An_HR_or_talent_leader_gets_the_row_only_when_no_engineering_leader_is_named()
    {
        using var scratch = new Scratch();
        scratch.Write(PostedContacts.File(Today), Header
            + Row("Northwind", "northwind.com", "Hana Talent", "leaders-20261024", "2026-10-23", "linkedin", "Head of Talent") + "\n"
            + Row("Northwind", "northwind.com", "Dana Ruiz", "leaders-20261024", "2026-10-23", "linkedin") + "\n"
            + Row("Contoso", "contoso.com", "Hal People", "leaders-20261024", "2026-10-22", "linkedin", "VP of People") + "\n");
        var book = new Book();

        await new PostedFeed(scratch.Store, book, new Mx(), new Fixed(Eight)).RunAsync(CancellationToken.None);

        Assert.Equal("Dana Ruiz", book.Leads.Single(l => l.Lead.CompanyKey == "northwind.com").Lead.ContactName);
        Assert.Equal("Hal People", book.Leads.Single(l => l.Lead.CompanyKey == "contoso.com").Lead.ContactName);
        Assert.True(PostedFeed.IsTalent("Head of Talent"));
        Assert.True(PostedFeed.IsTalent("HR Director"));
        Assert.False(PostedFeed.IsTalent("VP of Engineering"));
    }

    // The two phrases the lead run read in the posting sit after the seat read cells (places 23 and 24), because a posted row
    // already carries FirstSeen and FirstTouch after Lane and leaders.py confirm writes the seat read after those.
    [Fact]
    public void The_ask_for_cells_are_read_after_the_seat_read_on_both_files()
    {
        string posted = Row("Northwind", "northwind.com", "Dana Ruiz", "leaders-20261024", "2026-10-23", "linkedin") + "\thttps://www.linkedin.com/in/dana\t2026-10-24\t.NET\tAzure\n";
        string trackA = string.Join('\t', Row("Contoso", "contoso.com", "Lee Park", "leaders-20261024", "", "").Split('\t')) + "\t\t\tReact\tTypeScript\n";

        var row = Assert.Single(PostedContacts.Parse(Header + posted).Rows).Contact;
        var contact = Assert.Single(TrackAContacts.Parse(trackA).Rows);

        Assert.Equal((".NET", "Azure"), (row.AskFor1, row.AskFor2));
        Assert.Equal(("React", "TypeScript"), (contact.AskFor1, contact.AskFor2));
        Assert.Equal(22, TrackAContacts.AskForCell);
        Assert.Null(Assert.Single(PostedContacts.Parse(Header + Row("Contoso", "contoso.com", "Lee Park", "server6am", "", "linkedin") + "\n").Rows).Contact.AskFor1);
    }

    [Fact]
    public async Task Track_A_gives_a_posted_person_its_application_when_no_Track_A_row_names_one()
    {
        using var scratch = new Scratch();
        scratch.Master("3601,NA,Northwind,Greenhouse,10/24/2026,,SUBMITTED by the 6 AM lane: Principal Engineer\r\n");
        scratch.Write(PostedContacts.File(new DateOnly(2026, 10, 22)), Header + Row("Northwind", "northwind.com", "Dana Ruiz", "leaders-20261022", "2026-10-21", "linkedin") + "\n");
        var book = new Book();

        await new TrackAFeed(scratch.Store, book, new Mx(), new Fixed(Eight)).RunAsync(CancellationToken.None);

        var lead = Assert.Single(book.Leads).Lead;
        Assert.Equal(("Dana Ruiz", 3601), (lead.ContactName, lead.AppliedCount!.Value));
        Assert.NotNull(lead.AppliedAt);
    }

    [Theory]
    [InlineData("10/22/2026", "CONNECTION REQUEST SENT by Claude (server6am) 06:23 Central. Verified on the sent page (name and Pending)", "posted/server6am", null)]
    [InlineData("10/23/2026", "CONNECTION REQUEST SENT by Claude (server6am) 06:23 Central. Verified on the sent page (name and Pending)", "posted/server6am", "posted Day 2 not due: Day 0 2026-10-23")]
    [InlineData("10/20/2026", "INMAIL SENT 6:42 AM CST, subject 'Staff Software Engineer'", "posted/server6am", null)]
    [InlineData("10/20/2026", "CONNECTION REQUEST SENT, UNVERIFIED: the sent page showed no card", "posted/server6am", "posted Day 2 not due: LinkedIn queued since 2026-10-22")]
    [InlineData("", "", "posted/server6am/email", null)]
    [InlineData("", "", "posted/server6am", "posted Day 2 not due: LinkedIn queued since 2026-10-22")]
    public void Day_2_waits_on_a_verified_Day_0_two_days_old_or_an_email_first_row(string day, string notes, string createdBy, string? hold)
    {
        var lead = Posted(createdBy);
        var master = day.Length == 0 ? new List<string[]>() : [["3700", "Pat Lee", "Acme Dental (VP Engineering)", "LinkedIn", day, "", notes]];

        Assert.Equal(hold, PostedFeed.DayTwo(lead, master, Today).Hold);
        var verdict = CampaignSend.Check(lead, [], [], master, Today, Eight).Verdict;
        Assert.Equal(hold, verdict.Allowed ? null : verdict.Reason);
    }

    [Fact]
    public void Three_days_with_LinkedIn_still_queued_make_Day_2_due()
    {
        var lead = Posted("posted/server6am", edit: b => b.CreatedAt = Eight.AddDays(-3));
        Assert.Equal((new DateOnly(2026, 10, 21), (string?)null), PostedFeed.DayTwo(lead, [], Today));
    }

    [Fact]
    public void Track_A_goes_first_then_posted_leads_oldest_Day_0_first_then_Template_B()
    {
        var b = new RankedLead(1, 0, 99, Eight);
        var a = new RankedLead(2, 2, 1, Eight) { Track = 'A', AppliedAt = Eight.AddDays(-1) };
        var newer = new RankedLead(3, 0, 50, Eight) { Track = 'A', Posted = true, DayZero = new DateOnly(2026, 10, 22) };
        var older = new RankedLead(4, 2, 1, Eight) { Track = 'A', Posted = true, DayZero = new DateOnly(2026, 10, 20) };

        Assert.Equal([2L, 4L, 3L, 1L], SendOrder.Sort([b, newer, a, older]).Select(r => r.LeadId));
    }

    [Theory]
    [InlineData(CampaignMode.Off)]
    [InlineData(CampaignMode.Shadow)]
    [InlineData(CampaignMode.On)]
    public async Task POSTED_SEND_holds_shadows_or_sends_a_posted_lead(CampaignMode posted)
    {
        using var scratch = new Scratch();
        scratch.Master("3700,Pat Lee,Acme Dental,LinkedIn,10/21/2026,,CONNECTION REQUEST SENT by Claude (server6am). Verified on the sent page (name and Pending)\r\n");
        var lead = Posted("posted/leaders-20261021");
        var db = new CampaignSendTests.MemoryCampaign([lead]);
        var mail = new CampaignSendTests.CountingSender();

        var result = await new CampaignSend(db, db, mail, scratch.Store, new Fixed(Eight)) { Spacing = TimeSpan.Zero, Posted = posted }.RunAsync(CampaignMode.On, CancellationToken.None);

        string shadow = $"{PostedFeed.ShadowFolder}/2026-10-24.md";
        if (posted == CampaignMode.On)
        {
            var sent = Assert.Single(db.Emails);
            Assert.Equal(("P", "v4", 1), (sent.TemplateId, sent.TemplateVersion, mail.Calls));
            Assert.StartsWith("Pat,\n\nI saw the Remote Staff Software Engineer opening on your team.", sent.BodyText, StringComparison.Ordinal);
            return;
        }
        Assert.Empty(db.Emails);
        Assert.Equal(0, mail.Calls);
        if (posted == CampaignMode.Off)
        {
            Assert.Equal(1, result.Held[PostedFeed.SwitchOff]);
            Assert.False(File.Exists(Path.Combine(scratch.Root, shadow)));
            return;
        }
        Assert.Contains(" | posted shadow: 1 would-send in " + shadow, result.Line, StringComparison.Ordinal);
        Assert.Contains("I saw the Remote Staff Software Engineer opening on your team.", scratch.Text(shadow), StringComparison.Ordinal);
    }

    [Fact]
    public void The_send_catches_up_at_12_and_16_only_when_the_day_has_no_sent_line()
    {
        Assert.Equal([12, 16], Enumerable.Range(0, 24).Where(h => CentralClock.IsCatchUpHour(new DateTimeOffset(2026, 12, 7, 6, 0, 0, TimeSpan.Zero).AddHours(h))));
        const string log = "2026-12-06 08:00:31 scan: scanned 01:00 | track A: ... | on: 30 open, 9 eligible, 7 sent of 10 left today | held: none\r\n"
            + "2026-12-07 08:00:12 scan: scanned 01:00 | track A: ... | on: 1 already today, cap 10\r\n";
        Assert.False(CampaignSend.CatchUpDue(log, new DateOnly(2026, 12, 6)));
        Assert.True(CampaignSend.CatchUpDue(log, new DateOnly(2026, 12, 7)));
        Assert.True(CampaignSend.CatchUpDue(string.Empty, new DateOnly(2026, 12, 8)));
    }

    private static string Header => string.Join('\t', TrackAContacts.Columns.Append(TrackAContacts.LaneColumn).Concat(PostedContacts.More)) + "\n";

    private static LeadRecord Posted(string createdBy, Action<LeadRecordBuilder>? edit = null) => CampaignSendTests.Lead('A', edit: b =>
    {
        b.CreatedBy = createdBy;
        b.AppliedAt = null;
        edit?.Invoke(b);
    });

    private static string Row(string company, string key, string full, string lane, string firstSeen, string firstTouch, string title = "VP of Engineering") => string.Join('\t',
        company, key, "Principal Engineer", $"https://jobs.lever.co/{key}/1", full.Split(' ')[0], full, title, $"https://{key}/team", $"{full.Split(' ')[0].ToLowerInvariant()}@{key}", $"https://{key}/team",
        "abc123", "https://theyard.stevenstout.biz/resume?src=email&r=abc123", "https://theyard.stevenstout.biz/?view=review&r=abc123", "https://theyard.stevenstout.biz/api/go/github?r=abc123",
        "https://theyard.stevenstout.biz/api/go/linkedin?r=abc123", "https://theyard.stevenstout.biz/?doc=author&r=abc123", "platform", lane, firstSeen, firstTouch);

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Mx : IMxCheck
    {
        public Task<bool?> HasMxAsync(string domain, CancellationToken ct) => Task.FromResult<bool?>(true);
    }

    private sealed class Book : ITrackABook
    {
        public List<(SpoolLead Lead, string Run, DateTimeOffset At)> Leads { get; } = [];

        public Task<IReadOnlyList<string>> TrackAKeysAsync(DateTimeOffset since, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([.. Leads.Where(l => l.Lead.AppliedAt >= since).Select(l => l.Lead.CompanyKey).Distinct()]);

        public Task<IReadOnlyList<string>> PostedKeysAsync(DateTimeOffset since, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([.. Leads.Where(l => l.Lead.AppliedAt >= since || (PostedFeed.IsPosted(l.Run) && l.At >= since)).Select(l => l.Lead.CompanyKey).Distinct()]);

        public Task<int> CompanyIdAsync(SpoolCompany company, string run, DateTimeOffset at, CancellationToken ct) => Task.FromResult(company.Key.Length);

        public Task SaveLeadAsync(int companyId, SpoolLead lead, bool? mx, int strength, string inputsHash, string run, DateTimeOffset at, CancellationToken ct)
        {
            Leads.Add((lead, run, at));
            return Task.CompletedTask;
        }
    }
}
