using JobHunt.Domain.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The outcomes pass's grouping (answers 13 to 17 of the build; ADR: Outcomes and reasons: the model proposes rows, code admits them): what an opportunity is, how its
/// key is built, and how a tracker row is linked to one, each on invented names standing in for a shape the live
/// tracker holds. A row no rule links stays unlinked; nothing is guessed.
/// </summary>
public sealed class OutcomeGroupingTests
{
    private static readonly DateOnly Today = new(2026, 11, 30);

    private static string[] Row(int count, string person, string company, string via, string day, string notes) =>
        [count.ToString(System.Globalization.CultureInfo.InvariantCulture), person, company, via, day, "", notes];

    private static OutcomePlan Plan(params string[][] rows) =>
        new OutcomePlanner([], [], [], CompanyHints.From(rows.Select(r => r[2])), "test").Plan(rows, 0, 1000, Today);

    private static OpportunityDraft Only(OutcomePlan plan, string company) => Assert.Single(plan.Touched, o => o.Company == company);

    private static string[] Counts(OutcomePlan plan, OpportunityDraft opp) =>
        [.. plan.Events.Where(e => e.OpportunityKey == opp.Key).Select(e => e.TrackerCount.ToString(System.Globalization.CultureInfo.InvariantCulture))];

    [Fact]
    public void One_title_on_two_requisitions_is_two_opportunities()
    {
        var plan = Plan(
            Row(10, "Application", "Zentrix", "Greenhouse", "9/1/2026", "APPLICATION SUBMITTED. Zentrix, Principal Software Engineer - AI, Greenhouse requisition 5550001001."),
            Row(11, "NA", "Zentrix (Zentrix Holdings INC)", "Email", "9/14/2026", "REJECTED, generic. Principal Software Engineer - AI (application submitted 9/1, Count 10). No real reason named."),
            Row(12, "Application", "Zentrix", "Greenhouse", "10/28/2026", "APPLICATION SUBMITTED. NEW REQ for the same title as Count 10: job-boards.greenhouse.io/zentrix/jobs/5550002002, Principal Software Engineer - AI."));

        Assert.Equal(2, plan.Touched.Count);
        var first = Assert.Single(plan.Touched, o => o.Key == "zentrix|req:5550001001");
        var second = Assert.Single(plan.Touched, o => o.Key == "zentrix|req:5550002002");
        Assert.Equal("REJECTED", first.OutcomeCode);
        Assert.Equal(["10", "11"], Counts(plan, first));
        Assert.Equal("OPEN", second.OutcomeCode);
        var reason = Assert.Single(plan.Reasons);
        Assert.Equal(("REJECTED_NO_REASON", "Inferred", "tracker", "11"), (reason.ReasonCode, reason.StatedBy, reason.EvidenceKind, reason.EvidenceRef));
        Assert.Equal(reason, plan.Primaries[first.Key]);
    }

    [Fact]
    public void Two_applications_to_one_requisition_are_two_events_on_one_opportunity()
    {
        var plan = Plan(
            Row(20, "Application", "Zentrix", "Greenhouse", "10/28/2026", "[shape fix: Date rewritten] APPLICATION SUBMITTED. Zentrix, Principal Software Engineer - AI, Greenhouse 5550002002."),
            Row(21, "", "Zentrix", "Application", "11/4/2026", "APPLICATION SUBMITTED by Claude via Greenhouse: Principal Software Engineer - AI, Remote US."),
            Row(22, "Dana Vale", "Zentrix", "Email", "11/24/2026", "INBOUND 12:59 PM CST (Gmail msg 1aaaaaaaaaaaaaa1, thread 1aaaaaaaaaaaaaa1): interview request for Principal Software Engineer - AI (the 11/4 application, Count 21, Greenhouse 5550002002)."),
            Row(23, "Dana Vale", "Zentrix", "Email", "11/25/2026", "REPLY SENT (Gmail msg 1aaaaaaaaaaaaaa2, thread 1aaaaaaaaaaaaaa1) answering her interview request (Count 22)."),
            Row(24, "Dana Vale", "Zentrix", "Email", "11/28/2026", "INBOUND 4:43 PM CST (Gmail msg 1aaaaaaaaaaaaaa3), Calendly confirmation: Recruiter Teams Video Interview, Tue 12/1 11:30 AM CST."));

        var opp = Only(plan, "Zentrix");
        Assert.Equal(["20", "21", "22", "23", "24"], Counts(plan, opp));
        Assert.Equal(["application", "application", "requisition", "backref", "only-open"], plan.Events.Select(e => e.LinkRule));
        Assert.Equal("ask", opp.ModelState);
        Assert.Equal("OPEN", opp.OutcomeCode);
    }

    [Fact]
    public void A_title_in_the_Company_cell_is_dropped_and_a_parent_in_parenthesis_too()
    {
        var hints = CompanyHints.From(["Zentrix (CTO)", "Zentrix (Senior Talent Acquisition Partner)", "Zentrix (Zentrix Holdings INC)"]);
        Assert.Equal(new CompanyName("Zentrix", null, "zentrix"), OutcomeCompany.Read("Zentrix (CTO)", hints));
        Assert.Equal(new CompanyName("Zentrix", null, "zentrix"), OutcomeCompany.Read("Zentrix (Senior Talent Acquisition Partner)", hints));
        Assert.Equal(new CompanyName("Zentrix", null, "zentrix"), OutcomeCompany.Read("Zentrix (Zentrix Holdings INC)", hints));
        Assert.Equal(new CompanyName("Quillmark", null, "quillmark"), OutcomeCompany.Read("Quillmark (Nordhaven)", hints));
    }

    [Fact]
    public void An_agency_s_named_client_is_the_company_and_an_unnamed_client_keeps_the_agency()
    {
        string[] cells = ["Brightpath Staffing (client: Lumora)", "Brightpath Staffing (client Ostrava)", "Brightpath Staffing (unnamed client)", "Corvel Partners (client Tessaline)", "Corvel Partners (Tessaline)", "Corvel Partners (retained search for Tessaline)"];
        var hints = CompanyHints.From(cells);
        Assert.Contains("corvel partners", hints.Agencies);
        Assert.Equal(new CompanyName("Lumora", "Brightpath Staffing", "lumora"), OutcomeCompany.Read(cells[0], hints));
        Assert.Equal(new CompanyName("Ostrava", "Brightpath Staffing", "ostrava"), OutcomeCompany.Read(cells[1], hints));
        Assert.Equal(new CompanyName("Brightpath Staffing", null, "brightpath staffing"), OutcomeCompany.Read(cells[2], hints));
        Assert.Equal(new CompanyName("Tessaline", "Corvel Partners", "tessaline"), OutcomeCompany.Read(cells[4], hints));
        Assert.Equal(new CompanyName("Tessaline", "Corvel Partners", "tessaline"), OutcomeCompany.Read(cells[5], hints));
        Assert.Equal(new CompanyName("Brightpath Staffing", null, "brightpath staffing"), OutcomeCompany.Read("Brightpath Staffing (agency; client unnamed)", hints));
    }

    [Fact]
    public void Two_brands_of_one_parent_stay_two_employers()
    {
        string[] cells = ["Varnholt (Kestrelix)", "Varnholt (Pellavine)", "Varnholt (Technical Recruiting)", "Kestrelix (Varnholt)"];
        var hints = CompanyHints.From(cells);
        Assert.Contains("varnholt", hints.Parents);
        Assert.Equal("kestrelix", OutcomeCompany.Read(cells[0], hints)!.Key);
        Assert.Equal("pellavine", OutcomeCompany.Read(cells[1], hints)!.Key);
        Assert.Equal("varnholt", OutcomeCompany.Read(cells[2], hints)!.Key);
        Assert.Equal("kestrelix", OutcomeCompany.Read(cells[3], hints)!.Key);
    }

    [Fact]
    public void Spelling_and_legal_form_variants_join_and_a_prefix_join_is_written_down()
    {
        Assert.Equal(OutcomeCompany.Key("Brindle Labs, LLC"), OutcomeCompany.Key("Brindle Labs"));
        Assert.Equal(OutcomeCompany.Key("ReThinkPath"), OutcomeCompany.Key("RethinkPath"));
        var plan = Plan(
            Row(30, "NA", "Tallowby", "Lever", "9/2/2026", "APPLIED 9/2. Staff Software Engineer, jobs.lever.co/tallowby/0a1b2c3d-1111-2222-3333-444455556666."),
            Row(31, "Ira Bent", "Tallowby Technologies", "Email", "9/10/2026", "INBOUND (Gmail msg 1bbbbbbbbbbbbbb1): about the Staff Software Engineer application (Count 30), a phone screen request."),
            Row(32, "NA", "Tallow By", "Email", "9/12/2026", "RECEIPT for the application (Count 30)."));

        var opp = Only(plan, "Tallowby");
        Assert.Equal(["30", "31", "32"], Counts(plan, opp));
        Assert.Equal(["tallowby technologies\ttallowby", "tallow by\ttallowby"], plan.Merges);
    }

    [Fact]
    public void NA_blank_parenthesis_only_and_a_list_of_companies_name_no_company()
    {
        var none = CompanyHints.None;
        Assert.Null(OutcomeCompany.Read("NA", none));
        Assert.Null(OutcomeCompany.Read("", none));
        Assert.Null(OutcomeCompany.Read("(formerly Quillmark)", none));
        Assert.Null(OutcomeCompany.Read("-", none));
        Assert.Null(OutcomeCompany.Read("Quillmark, Nordhaven", none));
        Assert.Null(OutcomeCompany.Read("Quillmark / Nordhaven (Staff Engineer)", none));
        var plan = Plan(Row(40, "Application", "NA", "Greenhouse", "9/1/2026", "APPLICATION SUBMITTED. Staff Software Engineer, Greenhouse 5550004004."));
        Assert.Empty(plan.Touched);
        Assert.Equal(1, plan.Unlinked);
    }

    [Fact]
    public void A_post_row_and_a_record_row_are_never_opportunities()
    {
        var plan = Plan(
            Row(50, "NA", "Quillmark", "Greenhouse", "9/1/2026", "APPLICATION SUBMITTED. Staff Software Engineer, Greenhouse 5550005005."),
            Row(51, "Steve", "LinkedIn post, a blog", "LinkedIn", "9/2/2026", "LINKEDIN FEED POST, PUBLISHED. Applied lessons from Quillmark."),
            Row(52, "Ira Bent", "Quillmark", "LinkedIn", "9/3/2026", "NOT A SEND. Superseded record, Record, not a send."));

        Assert.Equal(["50"], Counts(plan, Only(plan, "Quillmark")));
        Assert.Equal(2, plan.Unlinked);
    }

    [Fact]
    public void A_bare_Count_mention_is_not_a_link_and_goes_to_the_model()
    {
        var row = OutcomeRow.Read(Row(62, "Application", "Zentrix", "Greenhouse", "10/28/2026", "APPLICATION SUBMITTED. NEW REQ for the same title as Count 60: Greenhouse 5550006006."))!;
        Assert.Empty(row.BackRefs);
        Assert.Equal([60], row.BareCounts);
        var plan = Plan(
            Row(60, "Application", "Zentrix", "Greenhouse", "9/1/2026", "APPLICATION SUBMITTED. Greenhouse 5550001001."),
            Row(61, "NA", "Zentrix", "Email", "9/3/2026", "RECEIPT. Thanks for applying."),
            row.Cells.ToArray());
        Assert.Equal(2, plan.Touched.Count);
        Assert.Equal("ask", Assert.Single(plan.Touched, o => o.ReqId == "5550006006").ModelState);
        Assert.Equal("none", Assert.Single(plan.Touched, o => o.ReqId == "5550001001").ModelState);
    }

    [Fact]
    public void A_moved_call_and_a_cancel_on_Steve_s_own_word_are_not_pulls_by_code()
    {
        var plan = Plan(
            Row(70, "Application", "Ostrava", "Ashby", "11/18/2026", "APPLICATION SUBMITTED. Staff Software Engineer, Ashby 0a1b2c3d-1111-2222-3333-444455556677."),
            Row(71, "Lia Moss", "Ostrava", "Email", "11/20/2026", "CALL BOOKED Tue 9/22 11:00 AM CDT (Gmail msg 1ccccccccccccc01, thread 1ccccccccccccc00)."),
            Row(72, "Lia Moss", "Ostrava", "Email", "11/22/2026", "INBOUND 7:22 AM CDT, thread 1ccccccccccccc00: SAME MINUTE the 11 AM event CANCELED and a NEW invite sent for 10 AM."),
            Row(73, "Lia Moss", "Ostrava", "Calendly", "11/23/2026", "CALL BOOKED, THEN REBOOKED. On Steve's 'cancel and rebook' the slot was cancelled (thread 1ccccccccccccc00)."));

        var opp = Only(plan, "Ostrava");
        Assert.Equal("OPEN", opp.OutcomeCode);
        Assert.Equal(3, opp.StageId);
        Assert.Equal("ask", opp.ModelState);
        Assert.Empty(plan.Reasons);
        Assert.Equal(["70", "71", "72", "73"], Counts(plan, opp));
    }

    [Fact]
    public void Their_cancel_notice_after_Steve_s_withdrawal_leaves_it_withdrawn()
    {
        var plan = Plan(
            Row(80, "NA", "Nordhaven", "Workday", "9/28/2026", "APPLIED 9/28. Staff Software Engineer - .NET, JR5208, Remote."),
            Row(81, "Tara Quinn", "Nordhaven", "Email", "11/4/2026", "CLOSED BY STEVE 3:44 PM CST 11/4. Budget below his floor (Gmail msg 1ddddddddddddd01). Staff Software Engineer JR5208."),
            Row(82, "Tara Quinn", "Nordhaven", "Email", "11/10/2026", "CALENDAR CANCELLATION 12:57 PM CST 11/10 (Gmail msg 1ddddddddddddd02, subject 'Canceled: Staff Software Engineer - JR5208')."));

        var opp = Only(plan, "Nordhaven");
        Assert.Equal("STEVE_WITHDREW", opp.OutcomeCode);
        Assert.Null(opp.PulledAt);
        Assert.Equal(new DateOnly(2026, 11, 4), DateOnly.FromDateTime(OutcomeClock.Local(opp.OutcomeAt!.Value)));
        Assert.Equal("STEVE_WITHDREW", plan.Primaries[opp.Key].ReasonCode);
    }

    [Fact]
    public void A_bracketed_fix_stamp_before_APPLICATION_SUBMITTED_still_reads_as_the_application()
    {
        var row = OutcomeRow.Read(Row(90, "Application", "Zentrix", "Greenhouse", "10/28/2026", "[bookkeeping shape fix: Date \"2026-10-28\" rewritten] APPLICATION SUBMITTED BY CLAUDE. Zentrix, Principal Software Engineer - AI."))!;
        Assert.True(row.IsApplication);
        Assert.StartsWith("APPLICATION SUBMITTED", row.Opening, StringComparison.Ordinal);
        Assert.Equal("principal software engineer ai", OpportunityKeys.NormalRole(row.Role, "zentrix"));
    }

    [Fact]
    public void Both_date_shapes_read_and_a_cell_that_is_neither_has_no_day()
    {
        Assert.Equal(new DateOnly(2026, 9, 22), OutcomeRow.ReadDay("2026-09-22"));
        Assert.Equal(new DateOnly(2026, 9, 22), OutcomeRow.ReadDay("9/22/2026"));
        Assert.Null(OutcomeRow.ReadDay("Sept 22"));
        var plan = Plan(Row(95, "Application", "Zentrix", "Greenhouse", "Sept 22", "APPLICATION SUBMITTED. Greenhouse 5550009009."));
        Assert.Empty(plan.Touched);
        Assert.Equal(1, plan.Unlinked);
    }
}
