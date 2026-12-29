using JobHunt.Application.Features.Campaign;
using JobHunt.Domain.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The day's sequence file and table (SequencePass): one row a campaign person whose first touch named a role, the columns
/// the 06:00 program reads by name, written as .tmp and renamed, and campaign.SequenceTouch replaced from the same touches.
/// Fakes only: a folder in the temp directory for the share and a list for the table (RULE 79).
/// </summary>
public sealed class SequencePassTests
{
    private static readonly DateTimeOffset FiveAm = new(2026, 12, 8, 11, 5, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 12, 8);

    private const string Rows = "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n"
        + "5001,Pat Lee,Acme Dental,LinkedIn,12/1/2026,https://www.linkedin.com/in/patlee,\"CONNECTION REQUEST SENT by Claude 6:40 AM CST. Verified on the sent page.\"\r\n"
        + "5002,Kim Ota,Brightly,LinkedIn,12/1/2026,https://www.linkedin.com/in/kimota,\"CONNECTION REQUEST SENT by Claude 6:41 AM CST. Verified on the sent page.\"\r\n"
        + "5003,Kim Ota,Brightly,LinkedIn,12/2/2026,,\"CONNECTION ACCEPTED, read in the 4 AM reply lane.\"\r\n"
        + "5004,Lou Fox,Cobalt,LinkedIn,12/1/2026,,\"CONNECTION REQUEST SENT by Claude 6:42 AM CST. Verified on the sent page.\"\r\n"
        + "5005,Lou Fox,Cobalt,LinkedIn,12/4/2026,,\"INBOUND LinkedIn message 9:12 AM CST: not hiring.\"\r\n";

    private static LeadRecord Lead(string name, string company, string key, char track = 'A', string? email = null, int touches = 0) =>
        CampaignSendTests.Lead(track: track, company: company, key: key, edit: b =>
        {
            b.ContactName = name;
            b.FirstName = name.Split(' ')[0];
            b.ContactEmail = email;
            b.Touches = touches;
            b.RoleTitle = track == 'A' ? "Staff Engineer" : null;
        });

    private static LoggedEmail Email(LeadRecord lead, DateOnly day, string template = "P-v1") =>
        new(lead.Id, lead.Company.Key, null, lead.CompanyName, day, false) { To = lead.ContactEmail, Template = template, Subject = "Remote Staff Engineer at " + lead.CompanyName, ThreadId = "t-" + lead.Id };

    private static IReadOnlyList<string[]> Master() =>
        [.. TrackerCsvText.Parse(Rows).Where(row => row.Length >= 7 && int.TryParse(row[0], out _))];

    [Fact]
    public void Each_campaign_person_gets_their_answer_and_a_cold_note_lead_is_not_in_the_file()
    {
        var pat = Lead("Pat Lee", "Acme Dental", "acmedental.com", email: "pat@acmedental.com", touches: 1);
        var kim = Lead("Kim Ota", "Brightly", "brightly.com");
        var lou = Lead("Lou Fox", "Cobalt", "cobalt.com");
        var cold = Lead("Ray Sun", "Dune", "dune.com", track: 'B', email: "ray@dune.com", touches: 1);

        var (lines, touches) = SequencePass.Read([pat, kim, lou, cold], [Email(pat, Today.AddDays(-5)), Email(cold, Today.AddDays(-5), "B-v1")], Master(), Today);

        Assert.Equal(["acmedental.com/pat lee", "brightly.com/kim ota", "cobalt.com/lou fox"], lines.Select(l => l.PersonKey));
        var p = lines[0];
        Assert.Equal((2, Sequence.Open, Sequence.Email, "https://mail.google.com/mail/u/0/#all/t-" + pat.Id), (p.TouchCount, p.Answer.State, p.Answer.Due, p.ThreadUrl));
        Assert.Equal((Sequence.Open, Sequence.LinkedIn, "https://www.linkedin.com/in/kimota"), (lines[1].Answer.State, lines[1].Answer.Due, lines[1].ThreadUrl));
        Assert.Equal((Sequence.Closed, Sequence.Replied), (lines[2].Answer.State, lines[2].Answer.Reason));
        Assert.Equal([1, 2], touches.Where(t => t.PersonKey == "acmedental.com/pat lee").Select(t => t.TouchNo));
        Assert.Equal([Sequence.LinkedIn, Sequence.Email], touches.Where(t => t.PersonKey == "acmedental.com/pat lee").Select(t => t.Channel));
        Assert.Equal(5001, touches.First(t => t.PersonKey == "acmedental.com/pat lee").TrackerCount);
    }

    [Fact]
    public void A_person_reached_on_linkedin_only_is_read_from_the_posted_contacts_and_the_tracker()
    {
        var contact = new TrackAContact("Brightly", "brightly.com", "Staff Engineer", null, "Kim", "Kim Ota", "VP Engineering", "https://brightly.com/team", null, null, "k1m0ta", null, null);
        var lead = Lead("Pat Lee", "Acme Dental", "acmedental.com", email: "pat@acmedental.com", touches: 1);
        var again = new TrackAContact("Acme Dental", "acmedental.com", "Staff Engineer", null, "Pat", "Pat Lee", "VP", "https://acmedental.com/team", null, null, "p4tl33", null, null);

        var (lines, _) = SequencePass.Read([lead], [Email(lead, Today.AddDays(-5))], Master(), Today, [new PostedContact(contact, Today, false), new PostedContact(again, Today, false)]);

        Assert.Equal(["acmedental.com/pat lee", "brightly.com/kim ota"], lines.Select(l => l.PersonKey));
        Assert.Equal((Sequence.LinkedIn, "Staff Engineer", 1), (lines[1].Answer.Due, lines[1].RoleTitle, lines[1].TouchCount));
    }

    // The real 12/9 rows, a nickname the sequence never read. nightly/posted-contacts-2026-12-09.tsv names "Mo Elshenawy" (the company's page);
    // every tracker row says "Mohamed Elshenawy" (LinkedIn's name): the verified invite Count 4404, the accept Count 4719,
    // the hand-sent follow-up Count 4837. No sequence file of December held him under either name.
    private const string Mohamed = "4404,Mohamed Elshenawy,hims & hers,LinkedIn,12/9/2026,,\"CONNECTION REQUEST SENT by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 10:11 Central. Verified on the sent page (name and Pending). Title as read: CTO at hims & hers. Page https://www.linkedin.com/in/mohamedelshenawy/.\"\r\n";
    private const string MohamedAccept = "4719,Mohamed Elshenawy,hims & hers,LinkedIn,12/17/2026,,\"INVITE ACCEPTED, read off LinkedIn's connections list by the accepts lane 12/19. The invite: Count 4404 (12/9/2026).\"\r\n";
    private const string MohamedFollowUp = "4837,Mohamed Elshenawy,hims & hers,LinkedIn,12/23/2026,https://www.linkedin.com/in/mohamedelshenawy/,\"FOLLOW-UP MESSAGE SENT by Claude (cloud chat) 11:35 Central, on Steve's \"\"Send\"\" 12/23 11:33 CST. Verified after a page reload: the message is in the thread.\"\r\n";

    private static TrackAContact Mo(string name = "Mo Elshenawy", string company = "hims & hers", string key = "hims.com") =>
        new(company, key, "Staff Software Engineer (Backend)", "https://www.linkedin.com/jobs/view/4439331385/", name.Split(' ')[0], name, "Chief Technology Officer",
            "https://investors.hims.com/governance/executive-management/default.aspx", null, null, "50xzoz", null, null);

    private static IReadOnlyList<string[]> With(params string[] rows) =>
        [.. TrackerCsvText.Parse(Rows + string.Concat(rows)).Where(row => row.Length >= 7 && int.TryParse(row[0], out _))];

    [Fact]
    public void Mo_on_the_posted_contacts_enters_the_sequence_by_the_tracker_s_Mohamed_rows()
    {
        var day = new DateOnly(2026, 12, 10);

        var line = Assert.Single(SequencePass.Read([], [], With(Mohamed), day, [new PostedContact(Mo(), day.AddDays(-1), false)]).Lines);

        Assert.Equal(("hims.com/mohamed elshenawy", "Mohamed Elshenawy", 1, Sequence.Open), (line.PersonKey, line.Name, line.TouchCount, line.Answer.State));
    }

    [Fact]
    public void Mo_s_touches_carry_the_invite_s_count_and_his_hand_sent_follow_up_counts_so_nothing_more_is_due()
    {
        var day = new DateOnly(2026, 12, 24);

        var (lines, touches) = SequencePass.Read([], [], With(Mohamed, MohamedAccept, MohamedFollowUp), day, [new PostedContact(Mo(), new DateOnly(2026, 12, 8), false)]);

        var line = Assert.Single(lines);
        Assert.Equal((Sequence.None, "https://www.linkedin.com/in/mohamedelshenawy/"), (line.Answer.Due, line.ThreadUrl));
        Assert.Equal([4404, 4837], touches.Select(t => t.TrackerCount));
    }

    [Fact]
    public void Mo_posted_and_Mohamed_as_a_lead_are_one_person_with_one_line()
    {
        var day = new DateOnly(2026, 12, 10);
        var lead = Lead("Mohamed Elshenawy", "hims & hers", "hims.com");

        var line = Assert.Single(SequencePass.Read([lead], [], With(Mohamed), day, [new PostedContact(Mo(), day.AddDays(-1), false)]).Lines);

        Assert.Equal("hims.com/mohamed elshenawy", line.PersonKey);
    }

    [Fact]
    public void Mo_as_a_lead_reads_the_same_rows_as_Mohamed()
    {
        var lead = Lead("Mo Elshenawy", "hims & hers", "hims.com");

        Assert.Equal("Mohamed Elshenawy", DaySeven.Tracked(lead, With(Mohamed)).ContactName);
        Assert.Equal([4404], DaySeven.Facts(lead, [], With(Mohamed)).Touches.Select(t => t.TrackerCount));
    }

    [Theory]
    [InlineData("Sara Elshenawy", "hims & hers")]
    [InlineData("Mo Elshenawy", "Brightly")]
    [InlineData("Mo Elshenaw", "hims & hers")]
    [InlineData("M Elshenawy", "hims & hers")]
    public void Another_first_name_another_company_another_family_name_or_a_bare_initial_is_not_him(string name, string company)
    {
        var day = new DateOnly(2026, 12, 10);

        Assert.Empty(SequencePass.Read([], [], With(Mohamed), day, [new PostedContact(Mo(name, company), day.AddDays(-1), false)]).Lines);
    }

    [Theory]
    [InlineData("Mo Elshenawy", "Mohamed Elshenawy", true)]
    [InlineData("Mohamed Elshenawy", "Mo Elshenawy", true)]
    [InlineData("Dan Ortiz", "Daniel Ortiz", true)]
    [InlineData("Dr. Mo Elshenawy", "Mohamed Elshenawy", true)]
    [InlineData("Mo Elshenawy, CTO", "Mohamed Elshenawy", true)]
    [InlineData("Mo (Mohamed) Elshenawy", "Mohamed Elshenawy", true)]
    [InlineData("Mohamed A. Elshenawy", "Mo Elshenawy", true)]
    [InlineData("  mo   ELSHENAWY ", "Mohamed Elshenawy", true)]
    [InlineData("Bill Ortiz", "William Ortiz", false)]
    [InlineData("M Elshenawy", "Mohamed Elshenawy", false)]
    [InlineData("Mo Elshenawy", "Mohamed Elshenawi", false)]
    [InlineData("Mo", "Mohamed Elshenawy", false)]
    [InlineData("", "Mohamed Elshenawy", false)]
    public void A_nickname_is_the_same_family_name_and_a_first_name_two_letters_or_more_that_starts_the_other(string a, string b, bool same)
    {
        Assert.Equal(same, DaySeven.Nickname(a, b));
    }

    [Fact]
    public void Two_people_at_the_company_either_of_whom_mo_could_be_is_neither()
    {
        var day = new DateOnly(2026, 12, 10);
        string moira = "4405,Moira Elshenawy,hims & hers,LinkedIn,12/9/2026,,\"CONNECTION REQUEST SENT by Claude 10:12 Central. Verified on the sent page.\"\r\n";

        Assert.Empty(SequencePass.Read([], [], With(Mohamed, moira), day, [new PostedContact(Mo(), day.AddDays(-1), false)]).Lines);
    }

    [Fact]
    public void A_name_the_tracker_already_holds_is_kept_as_it_is()
    {
        string mo = "4406,Mo Elshenawy,hims & hers,LinkedIn,12/9/2026,,\"CONNECTION REQUEST SENT by Claude 10:13 Central. Verified on the sent page.\"\r\n";
        var lead = Lead("Mo Elshenawy", "hims & hers", "hims.com");

        Assert.Same(lead, DaySeven.Tracked(lead, With(Mohamed, mo)));
    }

    [Fact]
    public void The_06_00_program_s_linkedin_follow_up_closes_the_sequence()
    {
        var kim = Lead("Kim Ota", "Brightly", "brightly.com");
        string sent = "5006,Kim Ota,Brightly,LinkedIn,12/8/2026,https://www.linkedin.com/in/kimota,\"LINKEDIN MESSAGE SENT by Claude 6:44 AM CST. Verified in the thread. | SEQUENCE: day 7\"\r\n";
        var master = TrackerCsvText.Parse(Rows + sent).Where(row => row.Length >= 7 && int.TryParse(row[0], out _)).ToList();

        var line = Assert.Single(SequencePass.Read([kim], [], master, Today.AddDays(1)).Lines);

        Assert.Equal((Sequence.Closed, Sequence.None, Sequence.Quiet, 2), (line.Answer.State, line.Answer.Due, line.Answer.Reason, line.TouchCount));
    }

    [Fact]
    public void A_person_quiet_more_than_thirty_days_after_the_end_drops_out()
    {
        var lou = Lead("Lou Fox", "Cobalt", "cobalt.com");

        Assert.Single(SequencePass.Read([lou], [], Master(), Today.AddDays(23)).Lines);
        Assert.Empty(SequencePass.Read([lou], [], Master(), Today.AddDays(24)).Lines);
    }

    [Fact]
    public void The_text_is_the_header_then_one_row_a_person_with_no_tab_inside_a_cell()
    {
        var line = new SequenceLine("x.com/a b", "A\tB", "X", "Staff Engineer", 2, Today, new SequenceAnswer(Sequence.Open, Sequence.None, Today.AddDays(1), Sequence.NotDue), "");

        string text = SequencePass.Text([line]);

        Assert.Equal(SequencePass.Header + "\nx.com/a b\tA B\tX\tStaff Engineer\t2\t2026-12-08\topen\tnone\t\tnot due\t\n", text);
        Assert.Equal("PersonKey Name Company RoleTitle TouchCount LastTouchAt State Due ThreadUrl Reason FollowUpText", SequencePass.Header.Replace('\t', ' '));
    }

    [Fact]
    public void Due_from_the_5_o_clock_hour_while_the_day_s_file_is_missing()
    {
        Assert.False(SequencePass.Due(FiveAm.AddHours(-1), written: false));
        Assert.True(SequencePass.Due(FiveAm, written: false));
        Assert.True(SequencePass.Due(FiveAm.AddHours(6), written: false));
        Assert.False(SequencePass.Due(FiveAm.AddHours(6), written: true));
    }

    [Fact]
    public async Task A_pass_writes_the_day_s_file_whole_and_replaces_the_table()
    {
        string root = Path.Combine(Path.GetTempPath(), "sequence-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, MergePaths.Master), Rows);
        var pat = Lead("Pat Lee", "Acme Dental", "acmedental.com", email: "pat@acmedental.com", touches: 1);
        var db = new CampaignSendTests.MemoryCampaign([pat]);
        db.Emails.Add(new EmailRecord
        {
            LeadId = pat.Id, Key = "acmedental.com", Company = "Acme Dental", To = "pat@acmedental.com", TemplateId = "P", TemplateVersion = "v1", Subject = "s",
            BodyText = "t", BodyHtml = "h", SentAt = FiveAm.AddDays(-5), CentralDay = Today.AddDays(-5), Touch = 1, Shadow = false, GmailThreadId = "t-1",
        });
        var book = new ListBook();

        string line = await new SequencePass(db, db, book, new FolderMergeStore(root), new FixedTime(FiveAm)).RunAsync(CancellationToken.None);

        string path = Path.Combine(root, "campaign", "sequence-2026-12-08.tsv");
        Assert.False(File.Exists(path + ".tmp"));
        string[] lines = File.ReadAllLines(path);
        Assert.Equal(SequencePass.Header, lines[0]);
        Assert.StartsWith("acmedental.com/pat lee\tPat Lee\tAcme Dental\tStaff Engineer\t2\t2026-12-03\topen\temail\t", lines[1], StringComparison.Ordinal);
        Assert.Equal(2, book.Rows.Count);
        Assert.StartsWith("sequence: 1 people, 1 open, 1 due by email, 0 due on LinkedIn, 0 closed, 2 touches", line, StringComparison.Ordinal);
    }

    private sealed class ListBook : ISequenceBook
    {
        public List<SequenceTouchRow> Rows { get; } = [];

        public Task ReplaceAsync(IReadOnlyList<SequenceTouchRow> rows, CancellationToken ct)
        {
            Rows.Clear();
            Rows.AddRange(rows);
            return Task.CompletedTask;
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
