using JobHunt.Application.Features.Outcomes;
using JobHunt.Domain.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The edges of the outcomes rules (ADR: Outcomes and reasons: the model proposes rows, code admits them): where the only-open
/// rule stops (two open opportunities at one company link nothing), what starts an opportunity without an application (a
/// booked call, a person writing in about a named role, never a cold invite), the role a key joins on, the 60-day join
/// window, and the small readers admission leans on. Invented names only.
/// </summary>
public sealed class OutcomeEdgeTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static string[] Row(int count, string person, string company, string via, string day, string notes) =>
        [count.ToString(System.Globalization.CultureInfo.InvariantCulture), person, company, via, day, "", notes];

    private static OutcomePlan Plan(params string[][] rows) =>
        new OutcomePlanner([], [], [], CompanyHints.From(rows.Select(r => r[2])), "edge").Plan(rows, 0, 1000, Today);

    [Fact]
    public void Two_open_opportunities_at_one_company_leave_a_plain_row_unlinked()
    {
        var plan = Plan(
            Row(1, "NA", "Ostrava", "Greenhouse", "11/2/2026", "APPLIED 11/2. Staff Software Engineer, Greenhouse 5550010001."),
            Row(2, "NA", "Ostrava", "Greenhouse", "11/3/2026", "APPLIED 11/3. Engineering Manager, Greenhouse 5550010002."),
            Row(3, "Lia Moss", "Ostrava", "LinkedIn", "11/5/2026", "CONNECTION REQUEST SENT to the team lead."));
        Assert.Equal(2, plan.Touched.Count);
        Assert.Equal(1, plan.Unlinked);
        Assert.DoesNotContain(plan.Events, e => e.TrackerCount == 3);
    }

    [Fact]
    public void A_booked_call_or_a_person_writing_in_about_a_role_starts_one_and_a_cold_invite_does_not()
    {
        var plan = Plan(
            Row(1, "Lia Moss", "Ostrava", "Email", "11/20/2026", "CALL BOOKED Tue 11/24 10:00 AM CST with the recruiter."),
            Row(2, "Ira Bent", "Tallowby", "Email", "11/21/2026", "INBOUND: a recruiter about the Senior Software Engineer opening, asks for a call."),
            Row(3, "Ann Lee", "Brindle Labs", "LinkedIn", "11/22/2026", "CONNECTION REQUEST SENT. Hello from a fellow engineer."),
            Row(4, "Bo Lin", "Quillmark", "Email", "11/23/2026", "INBOUND: thanks for connecting, happy to chat sometime."));
        var booked = Assert.Single(plan.Touched, o => o.Company == "Ostrava");
        Assert.Equal((3, "start"), (booked.StageId, plan.Events.Single(e => e.TrackerCount == 1).LinkRule));
        var inbound = Assert.Single(plan.Touched, o => o.Company == "Tallowby");
        Assert.Equal((1, "ask"), (inbound.StageId, inbound.ModelState));
        Assert.Equal("tallowby|senior software engineer|2026-11", inbound.Key);
        Assert.Equal(2, plan.Touched.Count);
        Assert.Equal(2, plan.Unlinked);
    }

    [Fact]
    public void A_second_application_to_one_role_joins_inside_60_days_and_starts_anew_after()
    {
        var plan = Plan(
            Row(1, "NA", "Ostrava", "Ashby", "6/1/2026", "APPLIED 6/1. Staff Software Engineer, remote."),
            Row(2, "NA", "Ostrava", "Ashby", "7/20/2026", "APPLIED 7/20. Staff Software Engineer, remote."),
            Row(3, "NA", "Ostrava", "Ashby", "10/1/2026", "APPLIED 10/1. Staff Software Engineer, remote."));
        Assert.Equal(["ostrava|staff software engineer|2026-06", "ostrava|staff software engineer|2026-10"], plan.Touched.Select(o => o.Key).Order(StringComparer.Ordinal));
        Assert.Equal(["1", "2"], plan.Events.Where(e => e.OpportunityKey.EndsWith("2026-06", StringComparison.Ordinal)).Select(e => e.TrackerCount.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        Assert.True(OpportunityKeys.InWindow(new DateOnly(2026, 6, 1), new DateOnly(2026, 7, 31)));
        Assert.False(OpportunityKeys.InWindow(new DateOnly(2026, 6, 1), new DateOnly(2026, 8, 1)));
        Assert.False(OpportunityKeys.InWindow(new DateOnly(2026, 6, 1), new DateOnly(2026, 5, 31)));
    }

    [Fact]
    public void A_key_s_role_is_read_back_the_way_it_was_built()
    {
        Assert.Equal("staff software engineer", OpportunityKeys.RoleOf("ostrava|staff software engineer|2026-06", "Staff Software Engineer", "ostrava"));
        Assert.Equal("principal software engineer ai", OpportunityKeys.RoleOf("zentrix|req:1", "Zentrix, Principal Software Engineer - AI", "zentrix"));
        Assert.Equal("platform engineer", OpportunityKeys.NormalRole("Remote Platform Engineer", "ostrava"));
        Assert.Equal("", OpportunityKeys.RoleIn("thanks for connecting"));
        Assert.Equal("Head of Engineering", OpportunityKeys.RoleIn("We are hiring a Head of Engineering now."));
        Assert.Equal(OpportunityKeys.MostLength, OpportunityKeys.Key(new string('k', 400), null, "r", Today).Length);
        Assert.Equal("ostrava|req:R1", OpportunityKeys.Key("ostrava", "R1", "ignored", Today));
    }

    [Fact]
    public void A_company_cell_is_split_at_its_first_parenthesis_even_when_it_never_closes()
    {
        Assert.Equal(("Ostrava", "VP Engineering, AI platform"), OutcomeCompany.Split("Ostrava (VP Engineering, AI platform"));
        Assert.Equal(("Ostrava", (string?)null), OutcomeCompany.Split(" Ostrava "));
        Assert.True(OutcomeCompany.IsTitle("Senior Engineering Manager"));
        Assert.True(OutcomeCompany.IsTitle("former colleague"));
        Assert.False(OutcomeCompany.IsTitle("Kestrelix"));
        Assert.True(OutcomeCompany.IsBrand("Kestrelix Holdings INC"));
        Assert.False(OutcomeCompany.IsBrand("laid off 11/16"));
        Assert.Equal("Lumora", OutcomeCompany.Client("recruiter; client Lumora per the email"));
        Assert.Equal("Lumora Health", OutcomeCompany.Client("for portfolio company Lumora Health"));
        Assert.Null(OutcomeCompany.Client("Senior Recruiter"));
        Assert.True(OutcomeCompany.IsAgencyName("Brightpath Staffing"));
        Assert.False(OutcomeCompany.IsAgencyName("Ostrava"));
        Assert.Equal("", OutcomeCompany.Key("N/A"));
        Assert.Equal("ostrava", OutcomeCompany.Key("Ostrava, Inc."));
    }

    [Fact]
    public void An_ATS_sweep_s_rejection_with_its_applications_on_file_links_back_and_closes_by_code()
    {
        var plan = Plan(
            Row(1, "NA", "Ostrava", "Ashby", "11/2/2026", "APPLIED 11/2. Staff Software Engineer, remote."),
            Row(2, "NA", "Ostrava", "Email", "11/9/2026", "REJECTION, generic, 11/9/2026 9:00 AM Central (Gmail msg 1aaaaaaaaaaaab01, from no-reply@ats.example, subject 'Your application'): applications on file: Counts 1. Logged by the Function's ATS sweep."));
        var opp = Assert.Single(plan.Touched);
        Assert.Equal(("REJECTED", "none"), (opp.OutcomeCode, opp.ModelState));
        Assert.Equal("backref", plan.Events.Single(e => e.TrackerCount == 2).LinkRule);
        Assert.Equal("REJECTED_NO_REASON", plan.Primaries[opp.Key].ReasonCode);
        Assert.Contains("linked 2 (application 1, backref 1)", plan.Line(), StringComparison.Ordinal);
    }

    [Fact]
    public void An_open_one_quiet_for_45_days_is_closed_only_once_the_plan_has_read_every_row()
    {
        string[][] rows =
        [
            Row(1, "NA", "Ostrava", "Ashby", "9/1/2026", "APPLIED 9/1. Staff Software Engineer, remote."),
            Row(2, "NA", "Quillmark", "Ashby", "11/25/2026", "APPLIED 11/25. Staff Software Engineer, remote."),
        ];
        var partway = new OutcomePlanner([], [], [], CompanyHints.None, "p").Plan(rows, 0, 1, Today);
        Assert.False(partway.CaughtUp);
        Assert.Equal("OPEN", Assert.Single(partway.Touched).OutcomeCode);
        var whole = new OutcomePlanner([], [], [], CompanyHints.None, "w").Plan(rows, 0, 1000, Today);
        Assert.True(whole.CaughtUp);
        Assert.Equal("WENT_SILENT", whole.Touched.Single(o => o.Company == "Ostrava").OutcomeCode);
        Assert.Equal(("WENT_SILENT", "Low", "1"), whole.Reasons.Select(r => (r.ReasonCode, r.Confidence, r.EvidenceRef)).Single());
        Assert.Equal("OPEN", whole.Touched.Single(o => o.Company == "Quillmark").OutcomeCode);
    }

    [Fact]
    public void Times_and_quotes_read_the_way_admission_needs_them()
    {
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 19, 50, 0, TimeSpan.Zero), TrackerTime.OnDay("cancelled at 1:50 PM CST today", new DateOnly(2026, 11, 30)));
        Assert.Null(TrackerTime.OnDay("cancelled at 1:50 PM today", new DateOnly(2026, 11, 30)));
        Assert.Null(TrackerTime.DateAndTime("on 2/30 at 9:00 AM", new DateOnly(2026, 2, 1)));
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 17, 0, 0, TimeSpan.Zero), OutcomeClock.Noon(new DateOnly(2026, 7, 1)));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 18, 0, 0, TimeSpan.Zero), OutcomeClock.Noon(new DateOnly(2026, 12, 1)));
        Assert.Equal((new DateTimeOffset(2026, 12, 1, 17, 30, 0, TimeSpan.Zero), "CANCEL"), MessageText.Calendar("METHOD:CANCEL\r\nBEGIN:VEVENT\r\nDTSTART;VALUE=DATE-TIME:2026120\r\n 1T173000Z\r\nEND:VEVENT"));
        Assert.Equal(((DateTimeOffset?)null, "REQUEST"), MessageText.Calendar("METHOD:REQUEST\nBEGIN:VEVENT\nDTSTART;TZID=Nowhere/Zone:20261201T113000\nEND:VEVENT"));
        Assert.False(MessageText.Holds("anything", "  "));
        Assert.True(MessageText.Holds("She said “the role is closed.”", "\"the role is closed\""));
        Assert.Equal("Short note", MessageText.New("Short note ________________ older thread"));
        Assert.Equal("Reply", MessageText.New("Reply -----Original Message----- old"));
    }
}

/// <summary>
/// The outcomes pass's share reads and run-line counts (ADR: Outcomes and reasons: the model proposes rows, code admits
/// them): the master read without its header whatever byte order marks its Count cell carries, an absent moved-out file
/// read as empty, a message cut to the facts admission judges by, and the counts the hourly run line reads out of each
/// step's own line. Fakes only.
/// </summary>
public sealed class OutcomeShareTests
{
    [Fact]
    public async Task The_master_is_read_without_its_header_and_an_absent_moved_out_file_reads_as_empty()
    {
        var share = new MemoryShare().Put(MergePaths.Master, "﻿\"﻿\"\"Count\"\"\",Person,Company,Communication,Date,Phone/Email,Notes\r\n7,NA,Ostrava,Email,11/1/2026,,\"a, b\"\r\n8,NA,Ostrava,Email\r\n");
        var rows = await OutcomeShare.MasterAsync(share, CancellationToken.None);
        Assert.Equal(["7", "NA", "Ostrava", "Email", "11/1/2026", "", "a, b"], Assert.Single(rows));
        Assert.Empty(await OutcomeShare.MovedOutAsync(share, CancellationToken.None));
        share.Put(MergePaths.MovedOut, MergePaths.MovedOutHeader + "\r\n3,NA,Ostrava,Email,9/1/2026,,moved\r\n");
        Assert.Equal("3", Assert.Single(await OutcomeShare.MovedOutAsync(share, CancellationToken.None))[0]);
    }

    [Fact]
    public async Task A_whole_file_goes_through_a_temp_file_and_the_log_gains_one_Central_line()
    {
        var share = new MemoryShare();
        await OutcomeShare.WriteAsync(share, "outcomes/x/y.txt", "body", CancellationToken.None);
        Assert.Equal("body", share.Text("outcomes/x/y.txt"));
        Assert.False(share.Files.ContainsKey(MergePaths.Temp("outcomes/x/y.txt")));
        await OutcomeShare.LogAsync(share, new DateTimeOffset(2026, 11, 30, 21, 33, 5, TimeSpan.Zero), "plan read 1", CancellationToken.None);
        Assert.Equal("2026-11-30 15:33:05 plan read 1\n", share.Text(OutcomePaths.Log));
    }

    [Fact]
    public void A_message_is_cut_to_its_sender_its_Date_header_its_new_text_and_its_calendar_part()
    {
        var at = new DateTimeOffset(2026, 11, 30, 20, 0, 0, TimeSpan.Zero);
        var message = new InboxMessage("1aaaaaaaaaaaab02", "1aaaaaaaaaaaab00", "Dana Vale <Dana@Zentrix.example>", "Re: call", at, "New words. On Mon, Nov 30, 2026 at 9:00 AM Steve wrote: old words")
        {
            DateHeader = "Mon, 30 Nov 2026 13:50:49 -0600",
            Calendar = "METHOD:CANCEL\nBEGIN:VEVENT\nDTSTART:20261201T173000Z\nEND:VEVENT",
        };
        var read = OutcomeShare.Facts(message);
        Assert.Equal(("dana@zentrix.example", "New words.", "Re: call"), (read.From, read.NewText, read.Subject));
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 19, 50, 49, TimeSpan.Zero), read.Sent);
        Assert.Equal(("CANCEL", new DateTimeOffset(2026, 12, 1, 17, 30, 0, TimeSpan.Zero)), (read.Facts.CalendarMethod!, read.Facts.CalendarStart!.Value));
        Assert.Equal(at, OutcomeShare.Facts(message with { DateHeader = "" }).Sent);
    }

    [Fact]
    public void The_hourly_run_line_reads_its_counts_out_of_each_step_s_own_line()
    {
        var run = new JobHunt.Application.Shared.Runs.RunLine("Outcomes", new DateTimeOffset(2026, 11, 30, 21, 33, 0, TimeSpan.Zero), [33]);
        RunLines.Counted(run, "plan read 12 through 4040 linked 9 (application 2, thread 7) unlinked 3 opportunities 4 new 1 reasons 0 ask 2 merges 0",
            ("planned", @"\bread (\d+)"), ("linked", @"\blinked (\d+)"), ("asked", @"\bask (\d+)"));
        RunLines.Counted(run, "worklist 20261130-213300Z opportunities 2 booked 1 rest 1 reads 6 left 0 ingest files 1 admitted 5 refused 1 reads 9 left 0",
            ("worklisted", @"worklist \S+ opportunities (\d+)"), ("admitted", @"admitted (\d+)"), ("refused", @"refused (\d+)"));
        Assert.Equal(new Dictionary<string, long> { ["admitted"] = 5, ["asked"] = 2, ["linked"] = 9, ["planned"] = 12, ["refused"] = 1, ["worklisted"] = 2 }, run.Counts);
        Assert.Contains("process:Outcomes outcome=success", run.Text(new DateTimeOffset(2026, 11, 30, 21, 33, 30, TimeSpan.Zero)), StringComparison.Ordinal);
    }
}

/// <summary>
/// The readers the grouping rests on, as tables of the shapes the tracker writes, each on an invented name (ADR: Outcomes
/// and reasons: the model proposes rows, code admits them): the requisition id a note names, the role a note names and
/// its normal form, and the employer a Company cell names.
/// </summary>
public sealed class OutcomeReaderTableTests
{
    private static readonly CompanyHints Hints = CompanyHints.From(["Brightpath Staffing (client: Lumora)", "Corvel Partners (client Tessaline)", "Varnholt (Kestrelix)", "Varnholt (Pellavine)"]);

    [Theory]
    [InlineData("Greenhouse requisition 5550001001, remote", "5550001001")]
    [InlineData("job-boards.greenhouse.io/zentrix/jobs/5550002002/confirmation", "5550002002")]
    [InlineData("boards.greenhouse.io/embed/job_app?for=zentrix&gh_jid=5550003003", "5550003003")]
    [InlineData("Greenhouse 8350725, San Mateo", "8350725")]
    [InlineData("jobs.lever.co/ostrava/0a1b2c3d-1111-2222-3333-444455556666/apply", "0A1B2C3D1111222233334444555566 66")]
    [InlineData("Ashby 0a1b2c3d-1111-2222-3333-444455556677, U.S. Remote", "0A1B2C3D111122223333444455556677")]
    [InlineData("Workday JR114418, US Remote", "JR114418")]
    [InlineData("iCIMS req 46416, US-Remote", "46416")]
    [InlineData("Zillow-shaped req P751275, Workday", "P751275")]
    [InlineData("Staff Software Engineer, Job ID 10760", "10760")]
    [InlineData("LinkedIn job 4483153805, Remote", "4483153805")]
    [InlineData("Senior Engineering Manager, Req 26-2534", "262534")]
    [InlineData("no posting id here at all", null)]
    public void A_note_s_requisition_id_is_its_first_one_without_hyphens(string notes, string? id) =>
        Assert.Equal(id?.Replace(" ", "", StringComparison.Ordinal), OutcomeRowText.ReqId(notes));

    [Theory]
    [InlineData("APPLICATION SUBMITTED. Zentrix, Principal Software Engineer - AI, Greenhouse 1.", "zentrix", "principal software engineer ai")]
    [InlineData("SUBMITTED AND CONFIRMED. Senior Software Engineer, remote", "zentrix", "senior software engineer")]
    [InlineData("APPLIED 9/28. Staff Software Engineer - .NET, JR5208", "zentrix", "staff software engineer")]
    [InlineData("Applied: Sr. Software Engineer - Risk, remote", "zentrix", "sr software engineer risk")]
    [InlineData("APPLICATION SUBMITTED BY CLAUDE. Director, Engineering, remote", "zentrix", "director engineering")]
    [InlineData("SUBMITTED. Lead Applications Developer, iCIMS req 46416", "zentrix", "lead applications developer")]
    [InlineData("APPLIED. Engineering Manager I, US Remote", "zentrix", "engineering manager i")]
    [InlineData("SUBMITTED. Remote Platform Engineer", "zentrix", "platform engineer")]
    [InlineData("APPLIED via the page, no title written", "zentrix", "")]
    public void A_note_s_role_reads_to_one_normal_form(string notes, string companyKey, string role) =>
        Assert.Equal(role, OpportunityKeys.NormalRole(OpportunityKeys.RoleIn(notes), companyKey));

    [Theory]
    [InlineData("Zentrix", "Zentrix", null, "zentrix")]
    [InlineData("Zentrix, LLC", "Zentrix, LLC", null, "zentrix")]
    [InlineData("Zentrix (CTO)", "Zentrix", null, "zentrix")]
    [InlineData("Zentrix (Director of Engineering)", "Zentrix", null, "zentrix")]
    [InlineData("Zentrix (laid off 11/16)", "Zentrix", null, "zentrix")]
    [InlineData("Brightpath Staffing (client: Lumora)", "Lumora", "Brightpath Staffing", "lumora")]
    [InlineData("Brightpath Staffing (Ostrava)", "Ostrava", "Brightpath Staffing", "ostrava")]
    [InlineData("Brightpath Staffing (staffing, end client unnamed)", "Brightpath Staffing", null, "brightpath staffing")]
    [InlineData("Corvel Partners (re Tessaline)", "Tessaline", "Corvel Partners", "tessaline")]
    [InlineData("Corvel Partners (for an unnamed wealth firm)", "Corvel Partners", null, "corvel partners")]
    [InlineData("Varnholt (Kestrelix)", "Kestrelix", null, "kestrelix")]
    [InlineData("Varnholt (Technical Recruiting)", "Varnholt", null, "varnholt")]
    [InlineData("Quillmark (Nordhaven)", "Quillmark", null, "quillmark")]
    [InlineData("NA (staffing)", null, null, null)]
    [InlineData("(formerly Quillmark)", null, null, null)]
    [InlineData("Quillmark; Nordhaven", null, null, null)]
    public void A_company_cell_names_its_employer(string cell, string? company, string? agency, string? key)
    {
        var name = OutcomeCompany.Read(cell, Hints);
        Assert.Equal(company, name?.Company);
        Assert.Equal(agency, name?.Agency);
        Assert.Equal(key, name?.Key);
    }
}
