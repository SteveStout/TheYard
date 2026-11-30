using JobHunt.Domain.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The outcomes pass's rules that are numbers and codes (ADR: Outcomes and reasons: the model proposes rows, code admits them): the lead time of a pull in minutes
/// and the 72-hour line that makes it last minute, the buckets the view writes, the codes and their cues, and the rules
/// code applies alone (silence after 45 days, the primary reason).
/// </summary>
public sealed class OutcomeRulesTests
{
    private static readonly DateTimeOffset Pulled = new(2026, 11, 30, 19, 50, 49, TimeSpan.Zero);

    [Fact]
    public void A_pull_twenty_one_point_seven_hours_out_is_1300_minutes_and_last_minute()
    {
        var call = new DateTimeOffset(2026, 12, 1, 17, 30, 0, TimeSpan.Zero);
        int? minutes = LeadTime.Minutes(Pulled, call);
        Assert.Equal(1300, minutes);
        Assert.Equal(21.7m, LeadTime.Hours(minutes));
        Assert.True(LeadTime.IsLastMinute(minutes));
        Assert.Equal("under 24 h", LeadTime.Bucket(minutes));
    }

    [Fact]
    public void Exactly_72_hours_is_last_minute_and_73_is_not()
    {
        Assert.True(LeadTime.IsLastMinute(LeadTime.Minutes(Pulled, Pulled.AddHours(72))));
        Assert.Equal("24 to 72 h", LeadTime.Bucket(LeadTime.Minutes(Pulled, Pulled.AddHours(72))));
        Assert.False(LeadTime.IsLastMinute(LeadTime.Minutes(Pulled, Pulled.AddHours(73))));
        Assert.Equal("3 to 7 days", LeadTime.Bucket(LeadTime.Minutes(Pulled, Pulled.AddHours(73))));
        Assert.Equal("over 7 days", LeadTime.Bucket(LeadTime.Minutes(Pulled, Pulled.AddDays(8))));
        Assert.Equal(72 * 60, LeadTime.LastMinuteMinutes);
    }

    [Fact]
    public void No_booked_call_gives_no_lead_time_and_a_pull_after_the_start_is_negative_and_last_minute()
    {
        Assert.Null(LeadTime.Minutes(Pulled, null));
        Assert.Null(LeadTime.Minutes(null, Pulled));
        Assert.False(LeadTime.IsLastMinute(null));
        Assert.Null(LeadTime.Bucket(null));
        Assert.Null(LeadTime.Hours(null));
        int? late = LeadTime.Minutes(Pulled, Pulled.AddMinutes(-30));
        Assert.Equal(-30, late);
        Assert.True(LeadTime.IsLastMinute(late));
        Assert.Equal("after the call time", LeadTime.Bucket(late));
    }

    [Fact]
    public void The_codes_are_eight_stages_six_outcomes_and_fourteen_reasons_with_fixed_ids()
    {
        Assert.Equal(Enumerable.Range(1, 8), OutcomeCodes.Stages.Select(s => s.Id));
        Assert.Equal(Enumerable.Range(1, 6), OutcomeCodes.Outcomes.Select(o => o.Id));
        Assert.Equal(Enumerable.Range(1, 14), OutcomeCodes.Reasons.Select(r => r.Id));
        Assert.Equal(["OPEN"], OutcomeCodes.Outcomes.Where(o => !o.IsClosed).Select(o => o.Code));
        Assert.All(OutcomeCodes.Reasons, r => Assert.Contains(r.Category, (string[])["Them", "Steve", "Fit", "Any"]));
        Assert.All(OutcomeCodes.CodeOnly.Concat(OutcomeCodes.NoWriter), code => Assert.Empty(OutcomeCodes.Reason(code)!.Cues));
        Assert.Equal("RECRUITER_SCREEN_BOOKED", OutcomeCodes.Stage(3).Code);
        Assert.Equal("CONTACT_ONLY", OutcomeCodes.Stage(99).Code);
        Assert.Null(OutcomeCodes.Stage("NOT_A_STAGE"));
        Assert.Null(OutcomeCodes.Outcome("PULLED_LATE"));
    }

    [Fact]
    public void A_quote_must_hold_a_cue_of_its_code_and_OTHER_STATED_takes_any_quote()
    {
        var internalFill = OutcomeCodes.Reason("FILLED_INTERNAL")!;
        Assert.True(OutcomeCodes.HasCue(internalFill, "we have filled this role now internally"));
        Assert.False(OutcomeCodes.HasCue(internalFill, "we have filled this role"));
        Assert.True(OutcomeCodes.HasCue(OutcomeCodes.Reason("ROLE_CANCELED")!, "the screen was Cancelled this morning"));
        Assert.True(OutcomeCodes.HasCue(OutcomeCodes.Reason("RESTRUCTURE_OR_LAYOFF")!, "after the restructuring we paused"));
        Assert.False(OutcomeCodes.HasCue(OutcomeCodes.Reason("HEADCOUNT_FROZEN")!, "threshold of the role"));
        Assert.True(OutcomeCodes.HasCue(OutcomeCodes.Reason("OTHER_STATED")!, "the team chose a different direction"));
    }

    [Fact]
    public void An_open_opportunity_with_no_row_for_45_days_goes_silent_at_Low_and_one_inside_stays_open()
    {
        var quiet = Draft(new DateOnly(2026, 10, 1));
        var reason = OutcomeRules.Silence(quiet, 300, new DateOnly(2026, 11, 30));
        Assert.Equal("WENT_SILENT", quiet.OutcomeCode);
        Assert.Equal(("WENT_SILENT", "Low", "300", "Inferred"), (reason!.ReasonCode, reason.Confidence, reason.EvidenceRef, reason.StatedBy));
        var recent = Draft(new DateOnly(2026, 10, 16));
        Assert.Null(OutcomeRules.Silence(recent, 301, new DateOnly(2026, 11, 30)));
        Assert.True(recent.IsOpen);
        var closed = Draft(new DateOnly(2026, 8, 1));
        closed.OutcomeTypeId = 3;
        Assert.Null(OutcomeRules.Silence(closed, 302, new DateOnly(2026, 11, 30)));
    }

    [Fact]
    public void The_primary_is_the_earliest_stated_reason_else_the_code_reason_that_matches_the_outcome()
    {
        var at = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
        var inferred = new ReasonRow("k", "REJECTED_NO_REASON", "Inferred", null, "tracker", "11", "Medium", at, "code");
        var silent = new ReasonRow("k", "WENT_SILENT", "Inferred", null, "tracker", "12", "Low", at.AddDays(9), "code");
        var them = new ReasonRow("k", "FILLED_EXTERNAL", "Them", "the role has been filled", "gmail", "1aaaaaaaaaaaaaa9", "High", at.AddDays(2), "lane");
        var steve = new ReasonRow("k", "PAY_BELOW_FLOOR", "Steve", "the range is below my floor", "gmail", "1aaaaaaaaaaaaaa8", "High", at.AddDays(1), "lane");
        Assert.Equal(steve, OutcomeRules.Primary([inferred, them, steve, silent], "PULLED_BY_THEM"));
        Assert.Equal(inferred, OutcomeRules.Primary([inferred, silent], "REJECTED"));
        Assert.Equal(silent, OutcomeRules.Primary([inferred, silent], "WENT_SILENT"));
        Assert.Equal(silent, OutcomeRules.Primary([inferred, silent], "OPEN"));
        Assert.Null(OutcomeRules.Primary([], "OPEN"));
        Assert.True(them.IsStated);
        Assert.False(inferred.IsStated);
    }

    [Fact]
    public void Code_never_writes_a_pull_or_a_stated_reason_from_tracker_text()
    {
        var opp = Draft(new DateOnly(2026, 11, 28));
        var row = OutcomeRow.Read(["4", "Dana Vale", "Zentrix", "Email", "11/30/2026", "", "Email received: recruiter screen CANCELLED, role filled internally (Gmail msg 1aaaaaaaaaaaaab1)."])!;
        Assert.Null(OutcomeRules.Apply(opp, row));
        Assert.Equal("OPEN", opp.OutcomeCode);
        Assert.Equal("ask", opp.ModelState);
        Assert.True(row.IsHumanInbound);
        Assert.True(row.HasEndingWords);
    }

    [Fact]
    public void A_generic_rejection_closes_an_open_one_without_asking_and_a_filled_notice_asks()
    {
        var generic = Draft(new DateOnly(2026, 11, 1));
        var row = OutcomeRow.Read(["5", "NA", "Zentrix", "Email", "11/3/2026", "", "REJECTION, generic, 11/3/2026 9:00 AM Central: applications on file: Counts 1. Logged by the Function's ATS sweep."])!;
        Assert.Equal("REJECTED_NO_REASON", OutcomeRules.Apply(generic, row)!.ReasonCode);
        Assert.Equal(("REJECTED", "none"), (generic.OutcomeCode, generic.ModelState));
        var filled = Draft(new DateOnly(2026, 11, 1));
        var notice = OutcomeRow.Read(["6", "NA", "Zentrix", "Email", "11/3/2026", "", "REJECTION, generic: 'the position has been filled'. No reason named."])!;
        Assert.Equal("REJECTED_NO_REASON", OutcomeRules.Apply(filled, notice)!.ReasonCode);
        Assert.Equal("ask", filled.ModelState);
        var reasoned = Draft(new DateOnly(2026, 11, 1));
        var given = OutcomeRow.Read(["7", "NA", "Zentrix", "Email", "11/3/2026", "", "REJECTION WITH A REASON: the role requires on-site work."])!;
        Assert.Null(OutcomeRules.Apply(reasoned, given));
        Assert.Equal(("REJECTED", "ask"), (reasoned.OutcomeCode, reasoned.ModelState));
    }

    [Fact]
    public void A_closed_silent_decision_row_closes_an_open_one_at_Medium()
    {
        var opp = Draft(new DateOnly(2026, 11, 4));
        var row = OutcomeRow.Read(["8", "NA", "Zentrix", "Email", "11/25/2026", "", "STATUS: CLOSED-SILENT, NO MESSAGE SENT. Day 21 since the application (Count 3, 11/4/2026), no human reply."])!;
        var reason = OutcomeRules.Apply(opp, row);
        Assert.Equal(("WENT_SILENT", "Medium", "8"), (reason!.ReasonCode, reason.Confidence, reason.EvidenceRef));
        Assert.Equal([3], row.BackRefs);
        Assert.Equal("none", opp.ModelState);
    }

    private static OpportunityDraft Draft(DateOnly last) => new()
    {
        Key = "zentrix|req:1",
        Company = "Zentrix",
        CompanyKey = "zentrix",
        FirstContact = last,
        LastEvent = last,
        BatchId = "test",
    };
}
