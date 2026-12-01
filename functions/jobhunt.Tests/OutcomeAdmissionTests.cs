using System.Text.Json;
using JobHunt.Domain.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The evidence rule, one check a test (ADR: Outcomes and reasons: the model proposes rows, code admits them): a line is
/// admitted only when every check passes, and the first that fails refuses it with its letter. Also the parts admission
/// leans on: the new text of a message, the Date header, a calendar part's start in a Windows or IANA zone or UTC, and a
/// time a lane wrote in a tracker row. Invented names only.
/// </summary>
public sealed class OutcomeAdmissionTests
{
    private const string Them = "dana@zentrix.example";
    private const string Steve = "stevenstout11@gmail.com";
    private static readonly DateTimeOffset Sent = new(2026, 11, 30, 19, 50, 49, TimeSpan.Zero);

    private static OutcomeRow R(int count, string day, string notes) => OutcomeRow.Read([count.ToString(System.Globalization.CultureInfo.InvariantCulture), "Dana Vale", "Zentrix", "Email", day, "", notes])!;

    private static OpportunityDraft Opp(string outcome = "OPEN") => new()
    {
        Key = "zentrix|req:1", Company = "Zentrix", CompanyKey = "zentrix", FirstContact = new DateOnly(2026, 10, 28), LastEvent = new DateOnly(2026, 11, 30),
        BatchId = "plan", OutcomeTypeId = OutcomeCodes.Outcome(outcome)!.Id, OutcomeAt = outcome == "OPEN" ? null : new DateTimeOffset(2026, 11, 4, 18, 0, 0, TimeSpan.Zero),
    };

    private static AdmissionContext Context(OpportunityDraft? opp = null, IEnumerable<OutcomeRow>? rows = null, IEnumerable<MessageFacts>? messages = null, IEnumerable<ReasonRow>? existing = null)
    {
        var all = (rows ?? [R(20, "10/28/2026", "APPLICATION SUBMITTED. Greenhouse 1."), R(25, "11/30/2026", "Email received: screen CANCELLED (Gmail msg 1aaaaaaaaaaaaaa4, thread 1aaaaaaaaaaaaaa1).")]).ToDictionary(r => r.Count);
        return new AdmissionContext(opp ?? Opp(), all.Keys.ToHashSet(), new Dictionary<int, string> { [99] = "other|req:9" }, all,
            (messages ?? [Facts("1aaaaaaaaaaaaaa4", Them, "Sorry, we have filled this role now internally.")]).ToDictionary(m => m.Id),
            [.. existing ?? []], a => a == Steve, "batch", "model:batch");
    }

    private static MessageFacts Facts(string id, string from, string text, DateTimeOffset? start = null, string thread = "1aaaaaaaaaaaaaa1") =>
        new(id, thread, from, Sent, MessageText.New(text), start, start is null ? null : "REQUEST");

    private static OutcomeLine Line(string code = "FILLED_INTERNAL", string quote = "we have filled this role now internally", string evidence = "1aaaaaaaaaaaaaa4", string by = "Them", string? outcome = "PULLED_BY_THEM", string? pass = null) => new()
    {
        Key = "zentrix|req:1", Counts = [20, 25], Outcome = outcome, SecondPass = pass, PullEvidence = outcome == "PULLED_BY_THEM" ? evidence : null,
        Reasons = [new OutcomeLineReason { Code = code, StatedBy = by, Quote = quote, Evidence = evidence }],
    };

    [Fact]
    public void A_clean_pull_is_admitted_at_High_with_the_message_s_own_time()
    {
        var verdict = OutcomeAdmission.Judge(Line(), Context());
        Assert.True(verdict.Admitted, verdict.Why);
        Assert.Equal(("PULLED_BY_THEM", Sent, "done"), (verdict.Updated!.OutcomeCode, verdict.Updated.PulledAt!.Value, verdict.Updated.ModelState));
        Assert.Null(verdict.Updated.PulledEventAt);
        Assert.Equal("High", Assert.Single(verdict.Reasons).Confidence);
        Assert.Equal("FILLED_INTERNAL", verdict.Primary!.ReasonCode);
    }

    [Theory]
    [InlineData("WENT_SILENT", "we have filled this role now internally", "(a) WENT_SILENT is written by code only")]
    [InlineData("UNICORN_POSTING", "we have filled this role now internally", "(a) UNICORN_POSTING is written by code only")]
    [InlineData("PULLED_LATE", "we have filled this role now internally", "(a) PULLED_LATE is not a reason code")]
    [InlineData("FILLED_INTERNAL", "filled internally", "(f) the quote has 2 words")]
    [InlineData("FILLED_INTERNAL", "we have filled this role and we wish you the very best of luck going forward", "(f) the quote has 16 words")]
    [InlineData("HEADCOUNT_FROZEN", "we have filled this role now internally", "(g) no cue of HEADCOUNT_FROZEN in: we have filled this role now internally")]
    [InlineData("FILLED_INTERNAL", "we chose an internal person for it", "(c) the quote is not in the new text of 1aaaaaaaaaaaaaa4")]
    public void One_failed_check_refuses_the_line_with_its_letter(string code, string quote, string why)
    {
        var verdict = OutcomeAdmission.Judge(Line(code, quote), Context());
        Assert.False(verdict.Admitted);
        Assert.Equal(why, verdict.Why);
    }

    [Fact]
    public void A_quote_only_in_the_quoted_history_is_refused()
    {
        var message = Facts("1aaaaaaaaaaaaaa4", Them, "Thanks for your time. On Mon, Nov 30, 2026 at 9:00 AM Lee wrote: we have filled this role now internally");
        var verdict = OutcomeAdmission.Judge(Line(), Context(messages: [message]));
        Assert.Equal("(c) the quote is not in the new text of 1aaaaaaaaaaaaaa4", verdict.Why);
    }

    [Fact]
    public void Their_reason_must_come_from_them_and_Steve_s_from_Steve()
    {
        var mine = Facts("1aaaaaaaaaaaaaa4", Steve, "Sorry, we have filled this role now internally.");
        Assert.Equal("(c) 1aaaaaaaaaaaaaa4 is from Steve, not who the line says", OutcomeAdmission.Judge(Line(), Context(messages: [mine])).Why);
        var floor = Facts("1aaaaaaaaaaaaaa4", Steve, "The salary range sits below my floor, so I will step back.");
        var withdrew = OutcomeAdmission.Judge(Line("PAY_BELOW_FLOOR", "the salary range sits below my floor", by: "Steve", outcome: "STEVE_WITHDREW"), Context(messages: [floor]));
        Assert.True(withdrew.Admitted, withdrew.Why);
        Assert.Equal(("STEVE_WITHDREW", "Steve"), (withdrew.Updated!.OutcomeCode, withdrew.Primary!.StatedBy));
    }

    [Fact]
    public void A_message_no_linked_row_names_is_refused()
    {
        var stray = Facts("1bbbbbbbbbbbbbb9", Them, "Sorry, we have filled this role now internally.", thread: "1bbbbbbbbbbbbbb9");
        Assert.Equal("(d) 1bbbbbbbbbbbbbb9 is named in no linked row, nor its thread", OutcomeAdmission.Judge(Line(evidence: "1bbbbbbbbbbbbbb9"), Context(messages: [stray])).Why);
        Assert.Equal("(c) message 1ccccccccccccc00 was not read", OutcomeAdmission.Judge(Line(evidence: "1ccccccccccccc00"), Context()).Why);
    }

    [Fact]
    public void Tracker_evidence_counts_at_Medium_and_must_sit_in_a_linked_row()
    {
        var rows = new[] { R(20, "10/28/2026", "APPLICATION SUBMITTED."), R(26, "11/30/2026", "LinkedIn reply 1:50 PM CST: 'the role was closed after a reorg' per Dana.") };
        var line = Line("RESTRUCTURE_OR_LAYOFF", "the role was closed after a reorg", "26") with { Counts = [20, 26] };
        var verdict = OutcomeAdmission.Judge(line, Context(rows: rows));
        Assert.True(verdict.Admitted, verdict.Why);
        Assert.Equal("Medium", Assert.Single(verdict.Reasons).Confidence);
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 19, 50, 0, TimeSpan.Zero), verdict.Updated!.PulledAt);
        Assert.Equal("(e) Count 27 is not a linked row", OutcomeAdmission.Judge(Line("ROLE_CANCELED", "the role was closed after a reorg", "27") with { Counts = [20, 26] }, Context(rows: rows)).Why);
        Assert.Equal("(b) Count 404 is not in the master or the moved-out file", OutcomeAdmission.Judge(Line() with { Counts = [404] }, Context()).Why);
    }

    [Fact]
    public void The_second_pass_refuses_on_disagree_and_holds_out_at_Low_when_unsure()
    {
        Assert.Equal("the blind second pass disagreed", OutcomeAdmission.Judge(Line(pass: "disagree"), Context()).Why);
        Assert.Equal("Low", Assert.Single(OutcomeAdmission.Judge(Line(pass: "unsure"), Context()).Reasons).Confidence);
    }

    [Fact]
    public void A_pull_after_Steve_withdrew_or_followed_by_a_new_booking_is_not_a_pull()
    {
        var withdrawn = new[] { R(20, "10/28/2026", "APPLICATION SUBMITTED."), R(23, "11/4/2026", "CLOSED BY STEVE 3:44 PM CST 11/4."), R(25, "11/30/2026", "Email received (Gmail msg 1aaaaaaaaaaaaaa4).") };
        Assert.Equal("(24) Steve withdrew before they ended it", OutcomeAdmission.Judge(Line() with { Counts = [20, 23, 25] }, Context(rows: withdrawn)).Why);
        var moved = new[] { R(20, "10/28/2026", "APPLICATION SUBMITTED."), R(25, "11/30/2026", "Email received (Gmail msg 1aaaaaaaaaaaaaa4)."), R(28, "12/1/2026", "NEW invite sent the same minute: rebooked for Thursday.") };
        Assert.Equal("(24) a reschedule, not a pull: a new booking came within a day", OutcomeAdmission.Judge(Line() with { Counts = [20, 25, 28] }, Context(rows: moved)).Why);
        Assert.Equal("a pull with no stated reason of theirs", OutcomeAdmission.Judge(Line() with { Reasons = [] }, Context()).Why);
    }

    [Fact]
    public void A_closed_outcome_with_a_stated_reason_stands_against_older_evidence_and_code_s_close_gives_way()
    {
        var stated = new ReasonRow("zentrix|req:1", "NOT_REMOTE", "Them", "the role is onsite five days", "gmail", "1aaaaaaaaaaaaaa2", "High", Sent.AddDays(9), "model");
        var rejected = Opp("REJECTED");
        rejected.OutcomeAt = Sent.AddDays(10);
        Assert.StartsWith("(25) the closed outcome REJECTED stands", OutcomeAdmission.Judge(Line(), Context(opp: rejected, existing: [stated])).Why, StringComparison.Ordinal);
        var silent = Opp("WENT_SILENT");
        silent.OutcomeAt = Sent.AddHours(10);
        Assert.True(OutcomeAdmission.Judge(Line(), Context(opp: silent)).Admitted);
        Assert.Equal("no opportunity has this key", OutcomeAdmission.Judge(Line(), Context() with { Opportunity = null }).Why);
    }

    [Fact]
    public void A_bookkeeping_stamp_that_moved_text_is_no_reschedule_and_a_model_s_OPEN_never_reopens_a_close()
    {
        var stamped = new[] { R(20, "10/28/2026", "APPLICATION SUBMITTED."), R(25, "11/30/2026", "CANCELED (Gmail msg 1aaaaaaaaaaaaaa4). [bg1021 10/21: Communication text moved to Notes] [FIX:fix-25-shape]") };
        Assert.True(OutcomeAdmission.Judge(Line(), Context(rows: stamped)).Admitted);
        var silent = Opp("WENT_SILENT");
        var open = OutcomeAdmission.Judge(new OutcomeLine { Key = "zentrix|req:1", Counts = [20, 25], Stage = "RECRUITER_SCREEN_HELD", Outcome = "OPEN" }, Context(opp: silent));
        Assert.True(open.Admitted, open.Why);
        Assert.Equal(("WENT_SILENT", 4), (open.Updated!.OutcomeCode, open.Updated.StageId));
        var withdrawn = Opp("STEVE_WITHDREW");
        var rejected = OutcomeAdmission.Judge(new OutcomeLine { Key = "zentrix|req:1", Counts = [20, 25], Outcome = "REJECTED" }, Context(opp: withdrawn));
        Assert.StartsWith("(25) the closed outcome STEVE_WITHDREW stands", rejected.Why, StringComparison.Ordinal);
        var inferred = Opp("REJECTED");
        var reopened = OutcomeAdmission.Judge(new OutcomeLine { Key = "zentrix|req:1", Counts = [20, 25], Outcome = "OFFER" }, Context(opp: inferred));
        Assert.Equal(("OFFER", new DateTimeOffset(2026, 11, 30, 18, 0, 0, TimeSpan.Zero)), (reopened.Updated!.OutcomeCode, reopened.Updated.OutcomeAt!.Value));
    }

    [Fact]
    public void A_notice_whose_booked_call_went_ahead_is_no_pull()
    {
        var notice = Facts("1aaaaaaaaaaaaaa4", Them, "At this time, the Staff Software Engineer role you applied to is no longer available.") with { Sent = new DateTimeOffset(2026, 8, 24, 21, 11, 14, TimeSpan.Zero) };
        var rows = new[]
        {
            R(20, "8/14/2026", "APPLICATION SUBMITTED."),
            R(24, "8/24/2026", "INTERVIEW BOOKED BY STEVE ON THE CALENDLY. WED 2026-09-02, 11:00 to 11:30 AM CT. Confirmation landed 8/24 11:37 AM."),
            R(25, "8/24/2026", "REJECTION, generic (role no longer available) (Gmail msg 1aaaaaaaaaaaaaa4)."),
            R(26, "9/2/2026", "THANK-YOU SENT BY STEVE HIMSELF 11:27 AM CDT after this morning's screen."),
        };
        var line = Line("ROLE_CANCELED", "role you applied to is no longer available") with { Counts = [20, 24, 25, 26], BookedEvidence = "24" };
        var verdict = OutcomeAdmission.Judge(line, Context(rows: rows, messages: [notice]));
        Assert.Equal("(24) the booked call went ahead: Count 26 is dated after the notice, on or after the call's day", verdict.Why);
        var cancelled = rows.Take(3).Append(R(26, "9/2/2026", "Screen CANCELLED on their side; the role is closed.")).ToArray();
        Assert.True(OutcomeAdmission.Judge(line, Context(rows: cancelled, messages: [notice])).Admitted);
        var unlinked = rows.Take(3).Append(R(27, "9/2/2026", "THANK-YOU SENT BY STEVE HIMSELF after this morning's screen.")).ToArray();
        var byPerson = OutcomeAdmission.Judge(line with { Counts = [20, 24, 25] }, Context(rows: unlinked, messages: [notice]) with { LinkedCounts = new HashSet<int> { 20, 24, 25 } });
        Assert.Equal("(24) the booked call went ahead: Count 27 is dated after the notice, on or after the call's day", byPerson.Why);
        var stranger = rows.Take(3).Append(OutcomeRow.Read(["28", "Bo Lin", "Zentrix", "Email", "9/2/2026", "", "EMAIL SENT about another role."])!).ToArray();
        Assert.True(OutcomeAdmission.Judge(line with { Counts = [20, 24, 25] }, Context(rows: stranger, messages: [notice]) with { LinkedCounts = new HashSet<int> { 20, 24, 25 } }).Admitted);
    }

    [Fact]
    public void A_row_s_booked_call_is_the_first_time_after_its_day_and_what_happened_is_the_first_on_its_day()
    {
        const string notes = "Confirmation email landed 8/24 11:37 AM. WED 2026-09-02, 11:00 to 11:30 AM CT, 30 minutes.";
        var day = new DateOnly(2026, 8, 24);
        Assert.Equal(new DateTimeOffset(2026, 9, 2, 16, 0, 0, TimeSpan.Zero), TrackerTime.DateAndTime(notes, day));
        Assert.Equal(new DateTimeOffset(2026, 8, 24, 16, 37, 0, TimeSpan.Zero), TrackerTime.OnDay(notes, day));
        Assert.Equal(2, TrackerTime.Candidates(notes, day).Count);
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 19, 50, 0, TimeSpan.Zero), TrackerTime.OnDay("cancelled at 1:50 PM CST; the call was Tue 12/1 11:30 AM CST", new DateOnly(2026, 11, 30)));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 17, 30, 0, TimeSpan.Zero), TrackerTime.DateAndTime("cancelled 11/30 1:50 PM; the call was Tue 12/1 11:30 AM CST", new DateOnly(2026, 11, 30)));
    }

    [Fact]
    public void The_booked_call_comes_from_the_invite_then_the_cancel_notice_then_a_row_s_own_text()
    {
        var invite = Facts("1aaaaaaaaaaaaaa3", "calendar@zentrix.example", "Invitation", new DateTimeOffset(2026, 12, 1, 17, 30, 0, TimeSpan.Zero));
        var pull = Facts("1aaaaaaaaaaaaaa4", Them, "Sorry, we have filled this role now internally.");
        var rows = new[] { R(20, "10/28/2026", "APPLICATION SUBMITTED."), R(24, "11/28/2026", "Calendly confirmation (Gmail msg 1aaaaaaaaaaaaaa3): Tue 12/1 11:30 AM CST."), R(25, "11/30/2026", "Email received (Gmail msg 1aaaaaaaaaaaaaa4).") };
        var byInvite = OutcomeAdmission.Judge(Line() with { Counts = [20, 24, 25], BookedEvidence = "1aaaaaaaaaaaaaa3" }, Context(rows: rows, messages: [invite, pull]));
        Assert.Equal(("ics", 1300), (byInvite.Updated!.PulledEventSource!, LeadTime.Minutes(byInvite.Updated.PulledAt, byInvite.Updated.PulledEventAt)!.Value));
        var byRow = OutcomeAdmission.Judge(Line() with { Counts = [20, 24, 25], BookedEvidence = "24" }, Context(rows: rows, messages: [pull]));
        Assert.Equal(("tracker", new DateTimeOffset(2026, 12, 1, 17, 30, 0, TimeSpan.Zero)), (byRow.Updated!.PulledEventSource!, byRow.Updated.PulledEventAt!.Value));
    }

    [Fact]
    public void Message_text_parts_read_as_code_needs_them()
    {
        Assert.Equal("Thanks.", MessageText.New("Thanks. From: Lee Park Sent: Monday old words"));
        Assert.True(MessageText.Holds("We’ve   FILLED the role", "we've filled the role"));
        Assert.Equal(7, MessageText.Words(" we have filled this role now internally "));
        Assert.Equal(Sent, MessageText.Date("Mon, 30 Nov 2026 13:50:49 -0600 (CST)"));
        Assert.Null(MessageText.Date("not a date"));
        Assert.Equal((new DateTimeOffset(2026, 12, 1, 11, 30, 0, TimeSpan.FromHours(-6)), "REQUEST"), MessageText.Calendar("METHOD:REQUEST\nBEGIN:VEVENT\nDTSTART;TZID=America/Chicago:20261201T113000\nEND:VEVENT"));
        Assert.Equal((new DateTimeOffset(2026, 12, 1, 12, 30, 0, TimeSpan.FromHours(-5)), "CANCEL"), MessageText.Calendar("METHOD:CANCEL\r\nBEGIN:VEVENT\r\nDTSTART;TZID=\"Eastern Standard Time\":20261201T123000\r\nEND:VEVENT"));
        Assert.Equal((new DateTimeOffset(2026, 12, 1, 17, 30, 0, TimeSpan.Zero), (string?)null), MessageText.Calendar("BEGIN:VEVENT\nDTSTART:20261201T173000Z\nEND:VEVENT"));
        Assert.Equal(((DateTimeOffset?)null, (string?)null), MessageText.Calendar("BEGIN:VEVENT\nDTSTART:20261201T173000\nEND:VEVENT"));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 17, 30, 0, TimeSpan.Zero), TrackerTime.DateAndTime("booked: Tue 12/1/2026 11:30 AM to 12:00 PM", new DateOnly(2026, 11, 28)));
        Assert.Equal(new DateTimeOffset(2027, 1, 5, 15, 0, 0, TimeSpan.Zero), TrackerTime.DateAndTime("9:00 AM CST 1/5", new DateOnly(2026, 12, 20)));
        Assert.Null(TrackerTime.DateAndTime("no time here", new DateOnly(2026, 12, 20)));
    }

    [Fact]
    public void A_model_s_line_reads_from_its_JSON_and_a_broken_one_says_why()
    {
        var (line, why) = OutcomeLine.Parse("""{"key":"zentrix|req:1","counts":["20",25],"outcome":"PULLED_BY_THEM","reasons":[{"code":"FILLED_INTERNAL","stated_by":"Them","quote":"q w e","evidence":"25"}]}""");
        Assert.Null(why);
        Assert.Equal([20, 25], line!.Counts);
        Assert.Equal("tracker", line.Reasons[0].Kind);
        Assert.Equal("no key", OutcomeLine.Parse("""{"counts":[1]}""").Why);
        Assert.StartsWith("not JSON", OutcomeLine.Parse("{").Why, StringComparison.Ordinal);
        Assert.Equal(line.Key, OutcomeLine.Parse(line.Json()).Line!.Key);
        Assert.Equal("gmail", JsonSerializer.Deserialize<OutcomeLineReason>("""{"evidence":"1aaaaaaaaaaaaaa4"}""")!.Kind);
    }
}
