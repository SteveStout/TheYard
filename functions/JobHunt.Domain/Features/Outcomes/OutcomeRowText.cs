using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// The ids a tracker row's Notes carry, read the same way for every row: Gmail message and thread ids, the requisition id
/// of a posting (Greenhouse, Lever, Ashby, Workday and JR or REQ style, a posting address's job id), the Counts it names
/// as its own application, rejection or close, and every other Count it mentions. A bare mention is never a link.
/// </summary>
public static partial class OutcomeRowText
{
    /// <summary>The Notes with any leading bracketed stamps ("[bookkeeping shape fix: ...]") taken off.</summary>
    public static string Unstamped(string? notes) => Stamps().Replace((notes ?? string.Empty).TrimStart(), string.Empty);

    /// <summary>Every Gmail id in the text, in order, once each.</summary>
    public static IReadOnlyList<string> GmailIds(string? notes) =>
        [.. GmailId().Matches(notes ?? string.Empty).Select(m => m.Value).Distinct(StringComparer.Ordinal)];

    /// <summary>The ids written after the word thread.</summary>
    public static IReadOnlyList<string> ThreadIds(string? notes) =>
        [.. ThreadId().Matches(notes ?? string.Empty).Select(m => m.Groups[1].Value).Distinct(StringComparer.Ordinal)];

    /// <summary>The requisition id written first in the text, upper case with no hyphen, or null.</summary>
    public static string? ReqId(string? notes)
    {
        string text = notes ?? string.Empty;
        Match? first = null;
        foreach (var pattern in (Regex[])[Greenhouse(), Uuid(), Workday(), ReqWord(), JobId()])
        {
            var match = pattern.Match(text);
            if (match.Success && (first is null || match.Index < first.Index))
            {
                first = match;
            }
        }
        return first is null ? null : first.Groups["id"].Value.Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
    }

    /// <summary>
    /// The Counts the text names as the row's own application or what closes it: "applied 9/1, Count 12", "application
    /// submitted 9/1, Count 12", "the application (Count 12", "applications on file: Counts 12, 14", "Closes Count 12",
    /// "answering ... (Count 12)".
    /// </summary>
    public static IReadOnlyList<int> BackRefs(string? notes)
    {
        string text = notes ?? string.Empty;
        var found = new List<int>();
        foreach (var pattern in (Regex[])[AppliedRef(), ApplicationRef(), OnFile(), Closes(), Answering()])
        {
            foreach (Match match in pattern.Matches(text))
            {
                found.AddRange(Numbers(match.Groups["n"].Value));
            }
        }
        return [.. found.Distinct()];
    }

    /// <summary>Every Count the text mentions ("Count 12", "Counts 12, 14 and 16").</summary>
    public static IReadOnlyList<int> Counts(string? notes) =>
        [.. AnyCount().Matches(notes ?? string.Empty).SelectMany(m => Numbers(m.Groups["n"].Value)).Distinct()];

    private static IEnumerable<int> Numbers(string list) =>
        Digits().Matches(list).Select(m => int.TryParse(m.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0).Where(n => n > 0);

    [GeneratedRegex(@"^(?:\[[^\]]*\]\s*)+")]
    private static partial Regex Stamps();

    [GeneratedRegex(@"\b1[0-9a-f]{15}\b")]
    private static partial Regex GmailId();

    [GeneratedRegex(@"\bthread(?: id)?[ :]+(1[0-9a-f]{15})\b", RegexOptions.IgnoreCase)]
    private static partial Regex ThreadId();

    [GeneratedRegex(@"(?:greenhouse[\w.\-]*/[\w\-]+/jobs/|\bgreenhouse(?:\s+(?:requisition|job|req))?\s+#?|[?&]gh_jid=)(?<id>\d{6,})", RegexOptions.IgnoreCase)]
    private static partial Regex Greenhouse();

    [GeneratedRegex(@"(?:lever\.co/[\w\-]+/|ashbyhq\.com/[\w\-]+/|\bAshby\s+|rippling\.com/[\w\-]+/jobs/)(?<id>[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})", RegexOptions.IgnoreCase)]
    private static partial Regex Uuid();

    [GeneratedRegex(@"\b(?<id>(?:JR|REQ)-?\d{3,})\b")]
    private static partial Regex Workday();

    [GeneratedRegex(@"\b(?:req(?:uisition)?|job req)(?:\s+(?:id|#|no\.?))?\s*[#:]?\s*(?<id>[A-Z]?\d[\d\-]{2,}\d)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ReqWord();

    [GeneratedRegex(@"\b(?:LinkedIn job|Job ID|job id|/j/)\s*#?(?<id>[0-9A-F]{6,})\b")]
    private static partial Regex JobId();

    [GeneratedRegex(@"\bapplied(?: on)? \d{1,2}/\d{1,2}(?:/\d{2,4})?,? \(?Counts? (?<n>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex AppliedRef();

    [GeneratedRegex(@"\b(?:application submitted \d{1,2}/\d{1,2}(?:/\d{2,4})?,?|the (?:[\d/]+ )?application,|(?:the|since the|for the) [^()\n]{0,40}application \((?:[^()]{0,80}?, )?)\s?Count (?<n>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex ApplicationRef();

    [GeneratedRegex(@"\bapplications on file: Counts? (?<n>\d+(?:(?:,\s*|\s+and\s+)\d+(?![\d/]))*)", RegexOptions.IgnoreCase)]
    private static partial Regex OnFile();

    [GeneratedRegex(@"\bCloses Count (?<n>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex Closes();

    [GeneratedRegex(@"\banswering [^()\n]{0,120}\(Count (?<n>\d+)\)", RegexOptions.IgnoreCase)]
    private static partial Regex Answering();

    [GeneratedRegex(@"\bCounts? (?<n>\d+(?:(?:,\s*|\s+and\s+)\d+(?![\d/]))*)", RegexOptions.IgnoreCase)]
    private static partial Regex AnyCount();

    [GeneratedRegex(@"\d+")]
    private static partial Regex Digits();
}
