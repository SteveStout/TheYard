using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// The evidence rule: a model's line is admitted only when every check passes, and one failure refuses the whole line
/// with the check that failed. The code exists and is the model's to name (a); every Count it links is a tracker row
/// (b); a Gmail quote is in the new text of the message as code read it, from the right sender (c), in a message a
/// linked row names (d); a tracker quote is in the Notes of a linked row, at Medium at most (e); 3 to 14 words (f); a
/// cue of its code (g). Code sets every time (h), the confidence (i) and the primary (j). A pull needs a stated reason
/// of theirs, comes after no withdrawal by Steve, and is no reschedule.
/// </summary>
public static partial class OutcomeAdmission
{
    /// <summary>The fewest and most words a quote may have.</summary>
    public const int FewestWords = 3, MostWords = 14;

    /// <summary>Judges one line against what code read itself.</summary>
    public static Admission Judge(OutcomeLine line, AdmissionContext context)
    {
        if (context.Opportunity is not { } opp)
        {
            return Admission.Refused("no opportunity has this key");
        }
        if (line.SecondPass == "disagree")
        {
            return Admission.Refused("the blind second pass disagreed");
        }
        var links = new List<EventLink>();
        var linked = new HashSet<int>(context.LinkedCounts);
        foreach (int count in line.Counts.Distinct())
        {
            if (!context.Rows.ContainsKey(count))
            {
                return Admission.Refused($"(b) Count {count} is not in the master or the moved-out file");
            }
            if (linked.Add(count) && !context.LinkedElsewhere.ContainsKey(count))
            {
                links.Add(new EventLink(count, opp.Key, "model"));
            }
            else if (context.LinkedElsewhere.ContainsKey(count))
            {
                linked.Remove(count);
            }
        }
        var named = linked.Where(context.Rows.ContainsKey).SelectMany(c => context.Rows[c].GmailIds).ToHashSet(StringComparer.Ordinal);
        var reasons = new List<ReasonRow>();
        foreach (var said in line.Reasons)
        {
            var (row, why) = Reason(said, opp.Key, line.SecondPass == "unsure", linked, named, context);
            if (row is null)
            {
                return Admission.Refused(why!);
            }
            reasons.Add(row);
        }
        var next = Copy(opp);
        if (OutcomeCodes.Stage(line.Stage) is { } stage && stage.Id > next.StageId)
        {
            next.StageId = stage.Id;
        }
        next.RoleTitle ??= line.Role is { Length: > 0 } role ? Cut(role, 200) : null;
        next.Agency ??= line.Agency is { Length: > 0 } agency ? Cut(agency, 200) : null;
        string? outcome = line.Outcome is "WENT_SILENT" || (line.Outcome == "OPEN" && !opp.IsOpen) ? null : OutcomeCodes.Outcome(line.Outcome)?.Code;
        if (line.Outcome is { Length: > 0 } named2 && OutcomeCodes.Outcome(named2) is null)
        {
            return Admission.Refused($"(a) {named2} is not an outcome");
        }
        if (outcome is not null && outcome != opp.OutcomeCode)
        {
            string? refused = Close(next, outcome, line, reasons, linked, named, context);
            if (refused is not null)
            {
                return Admission.Refused(refused);
            }
        }
        next.ModelState = "done";
        next.BatchId = context.Batch;
        next.Changed = true;
        var primary = OutcomeRules.Primary(context.ExistingReasons.Concat(reasons), next.OutcomeCode);
        return new Admission(true, "admitted", next, links, reasons, primary);
    }

    private static (ReasonRow? Row, string? Why) Reason(OutcomeLineReason said, string key, bool unsure, HashSet<int> linked, HashSet<string> named, AdmissionContext context)
    {
        if (OutcomeCodes.Reason(said.Code) is not { } code)
        {
            return (null, $"(a) {said.Code} is not a reason code");
        }
        if (OutcomeCodes.CodeOnly.Contains(code.Code) || OutcomeCodes.NoWriter.Contains(code.Code))
        {
            return (null, $"(a) {code.Code} is written by code only");
        }
        if (said.StatedBy is not ("Them" or "Steve"))
        {
            return (null, $"(a) stated_by {said.StatedBy} is not Them or Steve");
        }
        int words = MessageText.Words(said.Quote);
        if (words is < FewestWords or > MostWords)
        {
            return (null, $"(f) the quote has {words} words");
        }
        if (!OutcomeCodes.HasCue(code, said.Quote))
        {
            return (null, $"(g) no cue of {code.Code} in: {Cut(said.Quote, 120)}");
        }
        if (said.Kind == "gmail")
        {
            if (!context.Messages.TryGetValue(said.Evidence, out var message))
            {
                return (null, $"(c) message {said.Evidence} was not read");
            }
            if (!MessageText.Holds(message.NewText, said.Quote))
            {
                return (null, $"(c) the quote is not in the new text of {said.Evidence}");
            }
            if ((said.StatedBy == "Them") == context.IsSteve(message.From))
            {
                return (null, $"(c) {said.Evidence} is from {(context.IsSteve(message.From) ? "Steve" : "them")}, not who the line says");
            }
            if (!named.Contains(message.Id) && !named.Contains(message.ThreadId))
            {
                return (null, $"(d) {said.Evidence} is named in no linked row, nor its thread");
            }
            string confidence = unsure ? "Low" : "High";
            return (new ReasonRow(key, code.Code, said.StatedBy, Cut(said.Quote.Trim(), 300), "gmail", said.Evidence, confidence, message.Sent, context.By), null);
        }
        if (!int.TryParse(said.Evidence, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) || !linked.Contains(count) || !context.Rows.TryGetValue(count, out var row))
        {
            return (null, $"(e) Count {said.Evidence} is not a linked row");
        }
        if (!MessageText.Holds(row.Notes, said.Quote))
        {
            return (null, $"(e) the quote is not in the Notes of Count {count}");
        }
        var at = row.Day is { } day ? TrackerTime.OnDay(row.Notes, day) ?? OutcomeClock.Noon(day) : OutcomeClock.Noon(context.Opportunity!.LastEvent);
        return (new ReasonRow(key, code.Code, said.StatedBy, Cut(said.Quote.Trim(), 300), "tracker", said.Evidence, unsure ? "Low" : "Medium", at, context.By), null);
    }

    private static string? Close(OpportunityDraft next, string outcome, OutcomeLine line, List<ReasonRow> reasons, HashSet<int> linked, HashSet<string> named, AdmissionContext context)
    {
        DateTimeOffset at;
        if (outcome == "PULLED_BY_THEM")
        {
            if (!reasons.Any(r => r.StatedBy == "Them"))
            {
                return "a pull with no stated reason of theirs";
            }
            string evidence = line.PullEvidence ?? reasons.First(r => r.StatedBy == "Them").EvidenceRef;
            var (pulledAt, pullMessage, why) = Pulled(evidence, linked, named, context);
            if (pulledAt is not { } pulled)
            {
                return why;
            }
            if (context.Rows.Where(r => linked.Contains(r.Key)).Any(r => r.Value.IsWithdrawal && r.Value.Day is { } d && OutcomeClock.Noon(d) < pulled.AddHours(12)))
            {
                return "(24) Steve withdrew before they ended it";
            }
            if (context.Rows.Where(r => linked.Contains(r.Key)).Any(r => r.Value.Day is { } d && d.DayNumber - DateOnly.FromDateTime(OutcomeClock.Local(pulled)).DayNumber is >= 0 and <= 1 && Rebooked().IsMatch(Stamps().Replace(r.Value.Notes, " "))))
            {
                return "(24) a reschedule, not a pull: a new booking came within a day";
            }
            var (eventAt, source) = Booked(line.BookedEvidence, pullMessage, linked, context);
            if (eventAt is { } call && WentAhead(call, pulled, linked, context) is { } ahead)
            {
                return $"(24) the booked call went ahead: Count {ahead} is dated after the notice, on or after the call's day";
            }
            next.PulledAt = pulled;
            next.PulledEventAt = eventAt;
            next.PulledEventSource = eventAt is null ? null : source;
            at = pulled;
        }
        else
        {
            if (outcome == "STEVE_WITHDREW" && !reasons.Any(r => r.StatedBy == "Steve"))
            {
                return "a withdrawal with no stated reason of Steve's";
            }
            var last = context.Rows.Where(r => linked.Contains(r.Key) && r.Value.Day is not null).Select(r => r.Value.Day!.Value).DefaultIfEmpty(next.LastEvent).Max();
            at = reasons.Count > 0 ? reasons.Max(r => r.EvidenceAt) : OutcomeClock.Noon(last);
        }
        var current = context.Opportunity!;
        // A close code inferred from the tracker's text (a generic rejection, silence) gives way to a line that reads the
        // messages behind the same rows; a withdrawal by Steve never does, and a stated close gives way only to newer evidence.
        bool codeClosed = !context.ExistingReasons.Any(r => r.IsStated);
        bool may = current.OutcomeCode != "STEVE_WITHDREW" && (current.IsOpen || codeClosed || (current.OutcomeAt is { } c2 && at > c2));
        if (!may)
        {
            return $"(25) the closed outcome {current.OutcomeCode} stands: this evidence is not newer";
        }
        next.OutcomeTypeId = OutcomeCodes.Outcome(outcome)!.Id;
        next.OutcomeAt = outcome == "OPEN" ? null : at;
        next.NextEventAt = outcome == "OPEN" ? next.NextEventAt : null;
        return null;
    }

    /// <summary>
    /// A row dated after the pull's day, on the booked call's day or the two after, that says nothing ended: the call went
    /// ahead. The row is linked, or names in its Person cell someone a linked row names (the recruiter who booked it), so
    /// a confirmation or a thank-you no rule linked still counts.
    /// </summary>
    private static int? WentAhead(DateTimeOffset call, DateTimeOffset pulled, HashSet<int> linked, AdmissionContext context)
    {
        var callDay = DateOnly.FromDateTime(OutcomeClock.Local(call));
        var pullDay = DateOnly.FromDateTime(OutcomeClock.Local(pulled));
        var people = linked.Where(context.Rows.ContainsKey).Select(c => Person(context.Rows[c].Person)).Where(p => p.Length > 0).ToHashSet(StringComparer.Ordinal);
        return context.Rows.Where(r => (linked.Contains(r.Key) || people.Contains(Person(r.Value.Person))) && r.Value.Day is { } d && d > pullDay && d >= callDay
                && d.DayNumber - callDay.DayNumber <= 2 && !r.Value.HasEndingWords)
            .Select(r => (int?)r.Key).Min();
    }

    private static string Person(string cell)
    {
        string name = Whitespace().Replace((cell ?? string.Empty).Trim().ToLowerInvariant(), " ");
        return name is "" or "na" or "n/a" or "application" or "none" or "steve" || !name.Contains(' ', StringComparison.Ordinal) ? "" : name;
    }

    private static (DateTimeOffset? At, MessageFacts? Message, string? Why) Pulled(string evidence, HashSet<int> linked, HashSet<string> named, AdmissionContext context)
    {
        if (int.TryParse(evidence, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count))
        {
            if (!linked.Contains(count) || !context.Rows.TryGetValue(count, out var row) || row.Day is not { } day)
            {
                return (null, null, $"(h) the pull's Count {evidence} is not a linked row with a day");
            }
            return (TrackerTime.OnDay(row.Notes, day) ?? OutcomeClock.Noon(day), null, null);
        }
        if (!context.Messages.TryGetValue(evidence, out var message))
        {
            return (null, null, $"(h) the pull's message {evidence} was not read");
        }
        if (context.IsSteve(message.From))
        {
            return (null, null, $"(24) the pull's message {evidence} is from Steve");
        }
        return !named.Contains(message.Id) && !named.Contains(message.ThreadId)
            ? (null, null, $"(d) the pull's message {evidence} is named in no linked row")
            : (message.Sent, message, null);
    }

    private static (DateTimeOffset? At, string Source) Booked(string? evidence, MessageFacts? pull, HashSet<int> linked, AdmissionContext context)
    {
        if (evidence is { Length: > 0 } && context.Messages.TryGetValue(evidence, out var invite) && invite.CalendarStart is { } start)
        {
            return (start, "ics");
        }
        if (pull?.CalendarStart is { } cancelled)
        {
            return (cancelled, "ics");
        }
        if (int.TryParse(evidence, NumberStyles.Integer, CultureInfo.InvariantCulture, out int count) && linked.Contains(count)
            && context.Rows.TryGetValue(count, out var row) && row.Day is { } day && TrackerTime.DateAndTime(row.Notes, day) is { } written)
        {
            return (written, "tracker");
        }
        return (null, "");
    }

    private static OpportunityDraft Copy(OpportunityDraft o) => new()
    {
        Id = o.Id, Key = o.Key, Company = o.Company, CompanyKey = o.CompanyKey, Agency = o.Agency, RoleTitle = o.RoleTitle, RoleKey = o.RoleKey,
        ReqId = o.ReqId, Source = o.Source, FirstContact = o.FirstContact, LastEvent = o.LastEvent, StageId = o.StageId, OutcomeTypeId = o.OutcomeTypeId,
        OutcomeAt = o.OutcomeAt, NextEventAt = o.NextEventAt, PulledAt = o.PulledAt, PulledEventAt = o.PulledEventAt, PulledEventSource = o.PulledEventSource,
        ModelState = o.ModelState, BatchId = o.BatchId,
    };

    private static string Cut(string text, int most) => text.Length > most ? text[..most] : text;

    [GeneratedRegex(@"\b(?:new invite|rebook\w*|reschedul\w*|moved (?:it|the (?:call|screen|interview|meeting)) to)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Rebooked();

    [GeneratedRegex(@"\[[^\]]*\]")]
    private static partial Regex Stamps();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
