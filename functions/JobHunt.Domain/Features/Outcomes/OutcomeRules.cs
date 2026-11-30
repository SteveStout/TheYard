namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// What code decides about an opportunity on its own, from one linked tracker row, with no model: a withdrawal by Steve
/// closes it STEVE_WITHDREW and wins over any later notice from them; a generic rejection closes an open one REJECTED with
/// REJECTED_NO_REASON; a closed-silent decision row closes an open one WENT_SILENT; a booked call raises the stage; and an
/// open one with no row of any kind for 45 days is WENT_SILENT at Low. Code never writes PULLED_BY_THEM or a stated
/// reason from the tracker's text alone: a row that may carry one marks the opportunity for the model.
/// </summary>
public static class OutcomeRules
{
    /// <summary>Days with no linked row after which an open opportunity has gone silent.</summary>
    public const int SilentAfterDays = 45;

    /// <summary>The name code signs its reasons with.</summary>
    public const string CodeAuthor = "outcomes-code";

    /// <summary>Applies the row to the opportunity and returns the reason code wrote, if any.</summary>
    public static ReasonRow? Apply(OpportunityDraft opp, OutcomeRow row)
    {
        var at = OutcomeClock.Noon(row.Day ?? opp.LastEvent);
        ReasonRow? reason = null;
        if (row.IsWithdrawal && opp.OutcomeCode != "STEVE_WITHDREW")
        {
            Close(opp, "STEVE_WITHDREW", at);
            opp.NextEventAt = null;
            reason = Inferred(opp, "STEVE_WITHDREW", row, "Medium", at);
        }
        else if (row.IsGenericRejection && opp.IsOpen)
        {
            Close(opp, "REJECTED", at);
            reason = Inferred(opp, "REJECTED_NO_REASON", row, "Medium", at);
        }
        else if (row.IsReasonedRejection && opp.IsOpen)
        {
            Close(opp, "REJECTED", at);
        }
        else if (row.IsClosedSilent && opp.IsOpen)
        {
            Close(opp, "WENT_SILENT", at);
            reason = Inferred(opp, "WENT_SILENT", row, "Medium", at);
        }
        if (row.IsBooked && opp.StageId < 3)
        {
            opp.StageId = 3;
            opp.Changed = true;
        }
        if (Asks(opp, row))
        {
            opp.ModelState = "ask";
            opp.Changed = true;
        }
        return reason;
    }

    /// <summary>
    /// True when the row may hold what only the model can settle: a person writing in, cancel, filled, closed, hold or
    /// paused wording, any sign of a booked call, a stage past APPLIED, a rejection that may give a reason, or a bare
    /// Count mention. An application with only receipts and a generic rejection is settled by code.
    /// </summary>
    public static bool Asks(OpportunityDraft opp, OutcomeRow row) =>
        row.IsHumanInbound || row.HasBookingSign || row.IsBooked || row.IsReasonedRejection || row.BareCounts.Count > 0
        || (row.HasEndingWords && !row.IsWithdrawal && !row.IsClosedSilent && !(row.IsGenericRejection && !FilledWords(row)))
        || (opp.StageId > 2 && !row.IsGenericRejection);

    /// <summary>The open opportunity, gone silent: no linked row for SilentAfterDays before today. Returns the reason, or null.</summary>
    public static ReasonRow? Silence(OpportunityDraft opp, int lastCount, DateOnly today)
    {
        if (!opp.IsOpen || today.DayNumber - opp.LastEvent.DayNumber <= SilentAfterDays)
        {
            return null;
        }
        var at = OutcomeClock.Noon(opp.LastEvent.AddDays(SilentAfterDays));
        Close(opp, "WENT_SILENT", at);
        return new ReasonRow(opp.Key, "WENT_SILENT", "Inferred", null, "tracker", lastCount.ToString(System.Globalization.CultureInfo.InvariantCulture), "Low", at, CodeAuthor);
    }

    /// <summary>
    /// The primary reason among an opportunity's reasons: the stated one (Them or Steve) with the earliest evidence,
    /// else the reason code wrote that matches its outcome, newest first, else the newest code reason; null for none.
    /// </summary>
    public static ReasonRow? Primary(IEnumerable<ReasonRow> reasons, string outcomeCode)
    {
        var all = reasons.ToList();
        return all.Where(r => r.IsStated).OrderBy(r => r.EvidenceAt).FirstOrDefault()
            ?? all.Where(r => Matches(r.ReasonCode, outcomeCode)).OrderByDescending(r => r.EvidenceAt).FirstOrDefault()
            ?? all.OrderByDescending(r => r.EvidenceAt).FirstOrDefault();
    }

    private static bool Matches(string reason, string outcome) => (reason, outcome) switch
    {
        ("REJECTED_NO_REASON", "REJECTED") => true,
        ("WENT_SILENT", "WENT_SILENT") => true,
        ("STEVE_WITHDREW", "STEVE_WITHDREW") => true,
        _ => false,
    };

    private static bool FilledWords(OutcomeRow row) =>
        System.Text.RegularExpressions.Regex.IsMatch(row.Notes, @"\b(?:filled|cancel\w*|on hold|paused|frozen|freeze|no longer)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));

    private static void Close(OpportunityDraft opp, string outcome, DateTimeOffset at)
    {
        opp.OutcomeTypeId = OutcomeCodes.Outcome(outcome)!.Id;
        opp.OutcomeAt = at;
        opp.Changed = true;
    }

    private static ReasonRow Inferred(OpportunityDraft opp, string code, OutcomeRow row, string confidence, DateTimeOffset at) =>
        new(opp.Key, code, "Inferred", null, "tracker", row.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), confidence, at, CodeAuthor);
}

/// <summary>Central days as instants: the outcomes pass keeps a tracker day as noon Central, so its month never slips a day.</summary>
public static class OutcomeClock
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById(NightlySlots.ZoneId);

    /// <summary>Noon Central on the day, as an instant.</summary>
    public static DateTimeOffset Noon(DateOnly day)
    {
        var local = day.ToDateTime(new TimeOnly(12, 0));
        return new DateTimeOffset(local, Zone.GetUtcOffset(local));
    }

    /// <summary>A wall-clock time read as Central, as an instant.</summary>
    public static DateTimeOffset AtCentral(DateTime wallClock) => new(DateTime.SpecifyKind(wallClock, DateTimeKind.Unspecified), Zone.GetUtcOffset(wallClock));

    /// <summary>An instant as Central wall-clock time.</summary>
    public static DateTime Local(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, Zone).DateTime;
}
