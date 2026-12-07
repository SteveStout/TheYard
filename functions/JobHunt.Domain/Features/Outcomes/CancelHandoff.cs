using System.Text.Json;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// The line a cancel notice hands the outcomes pass the hour it arrives (ADR: Outcomes and reasons: the model proposes
/// rows, code admits them, the addendum on the call watch's hand-off): the one open opportunity the sender's or the
/// thread's linked rows belong to, a quote of theirs that says the role itself ended (filled, frozen, restructured, closed),
/// the cancel's Gmail id as the reason's evidence and the pull's, in the shape the model step writes. It proposes and
/// admission judges it like any model line; a notice that only cancels a call, or names a new time, makes no line.
/// </summary>
public static partial class CancelHandoff
{
    /// <summary>The reason a notice's new text states that the role ended, as a Them code and 3 to 14 of its words, or null.</summary>
    /// <param name="newText">The message's text above its quoted history (MessageText.New).</param>
    public static (string Code, string Quote)? Reason(string newText)
    {
        if (Moved().IsMatch(newText ?? string.Empty))
        {
            return null;
        }
        foreach (string sentence in SentenceEnd().Split(newText ?? string.Empty).Select(s => s.Trim()).Where(s => s.Length > 0))
        {
            if (!Role().IsMatch(sentence) || !Ended().IsMatch(sentence))
            {
                continue;
            }
            string code = Internal().IsMatch(sentence) ? "FILLED_INTERNAL"
                : Filled().IsMatch(sentence) ? "FILLED_EXTERNAL"
                : Frozen().IsMatch(sentence) ? "HEADCOUNT_FROZEN"
                : Restructure().IsMatch(sentence) ? "RESTRUCTURE_OR_LAYOFF"
                : "ROLE_CANCELED";
            if (Quote(sentence, OutcomeCodes.Reason(code)!) is { } quote && MessageText.Holds(newText, quote))
            {
                return (code, quote);
            }
        }
        return null;
    }

    /// <summary>
    /// The one open opportunity linked to a row that names the thread or the message, else to a row whose address cell
    /// holds the sender; null when none, or more than one, so a guess is never written.
    /// </summary>
    /// <param name="address">The sender, lower case.</param>
    /// <param name="threadId">The notice's thread.</param>
    /// <param name="messageId">The notice's id.</param>
    /// <param name="rows">The master's rows and the moved-out file's.</param>
    /// <param name="events">Every link.</param>
    /// <param name="opportunities">Every opportunity.</param>
    public static OpportunityDraft? Opportunity(string address, string threadId, string messageId, IEnumerable<OutcomeRow> rows, IEnumerable<EventLink> events, IEnumerable<OpportunityDraft> opportunities)
    {
        var open = opportunities.Where(o => o.IsOpen).ToDictionary(o => o.Key, StringComparer.Ordinal);
        var linked = events.GroupBy(e => e.TrackerCount).ToDictionary(g => g.Key, g => g.First().OpportunityKey);
        var mine = rows.Where(r => linked.ContainsKey(r.Count)).ToList();
        foreach (var named in new Func<OutcomeRow, bool>[]
        {
            r => r.GmailIds.Contains(threadId, StringComparer.Ordinal) || r.GmailIds.Contains(messageId, StringComparer.Ordinal),
            r => address.Length > 3 && r.Cells[5].Contains(address, StringComparison.OrdinalIgnoreCase),
        })
        {
            var keys = mine.Where(named).Select(r => linked[r.Count]).Where(open.ContainsKey).Distinct(StringComparer.Ordinal).ToList();
            if (keys.Count > 0)
            {
                return keys.Count == 1 ? open[keys[0]] : null;
            }
        }
        return null;
    }

    /// <summary>The line as one line of JSON, in the model prompt's shape and order.</summary>
    /// <param name="opp">The opportunity.</param>
    /// <param name="counts">The Counts linked to it that the master or the moved-out file holds.</param>
    /// <param name="booked">True when the notice's sender was on a call the calendar held.</param>
    /// <param name="reason">The reason and its quote.</param>
    /// <param name="messageId">The notice's Gmail id.</param>
    /// <param name="bookedEvidence">The Count of a linked row that writes the booked call's day and time, or null.</param>
    public static string Line(OpportunityDraft opp, IReadOnlyList<int> counts, bool booked, (string Code, string Quote) reason, string messageId, string? bookedEvidence) =>
        JsonSerializer.Serialize(new
        {
            key = opp.Key,
            company = opp.Company,
            agency = opp.Agency,
            role = opp.RoleTitle,
            req = opp.ReqId,
            counts,
            stage = OutcomeCodes.Stage(booked ? Math.Max(opp.StageId, 3) : opp.StageId).Code,
            outcome = "PULLED_BY_THEM",
            reasons = new[] { new { code = reason.Code, stated_by = "Them", quote = reason.Quote, evidence = messageId } },
            booked_evidence = bookedEvidence,
            pull_evidence = messageId,
        });

    /// <summary>The sentence when it is 3 to 14 words, else the 14 around its first cue of the code (a cue may be two words); null when that holds no cue.</summary>
    private static string? Quote(string sentence, ReasonCode code)
    {
        string[] words = Space().Split(sentence.Trim().TrimEnd('.', '!', '?', ';', ':', ','));
        int cue = Enumerable.Range(0, words.Length).FirstOrDefault(i => OutcomeCodes.HasCue(code, string.Join(' ', words.Skip(i).Take(2))), -1);
        if (cue < 0)
        {
            return null;
        }
        int start = words.Length <= OutcomeAdmission.MostWords ? 0 : Math.Clamp(cue - 6, 0, words.Length - OutcomeAdmission.MostWords);
        string quote = string.Join(' ', words.Skip(start).Take(OutcomeAdmission.MostWords)).TrimEnd('.', ',', ';', ':');
        int count = MessageText.Words(quote);
        return count >= OutcomeAdmission.FewestWords && count <= OutcomeAdmission.MostWords && OutcomeCodes.HasCue(code, quote) ? quote : null;
    }

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    [GeneratedRegex(@"\b(?:role|position|opening|req|requisition|job|search)s?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Role();

    [GeneratedRegex(@"\bfilled\b|another candidate|\bfreeze\b|\bfrozen\b|\bon hold\b|\bpaused\b|restructur|\blayoffs?\b|\blaid off\b|\breorg|\bno longer (?:available|open|hiring|recruiting|accepting|considering|moving forward)|\b(?:role|position|opening|requisition|req|search)\b[^.!?]{0,40}\b(?:closed|cancell?ed)\b|\b(?:cancell?(?:ed|ing)?|closed?|closing) (?:the|this|that|our) (?:role|position|opening|requisition|req|search)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Ended();

    [GeneratedRegex(@"\bfilled\b.*\binternal|\binternal\w*\b.*\bfilled\b", RegexOptions.IgnoreCase)]
    private static partial Regex Internal();

    [GeneratedRegex(@"\bfilled\b|another candidate|\baccepted\b", RegexOptions.IgnoreCase)]
    private static partial Regex Filled();

    [GeneratedRegex(@"\bfreeze\b|\bfrozen\b|\bon hold\b|\bpaused\b|\bheadcount\b", RegexOptions.IgnoreCase)]
    private static partial Regex Frozen();

    [GeneratedRegex(@"restructur|\blayoffs?\b|\blaid off\b|\breorg", RegexOptions.IgnoreCase)]
    private static partial Regex Restructure();

    [GeneratedRegex(@"reschedul|\bnew time\b|\banother time\b|\bdifferent time\b|\bfind a time\b|\brebook|\bmove (?:our|the) (?:call|interview|meeting|chat)\b|\bstill (?:open|interested|hiring|moving)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Moved();
}
