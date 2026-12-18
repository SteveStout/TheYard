using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Card;

/// <summary>
/// Steve's last LinkedIn message to each person, read from the rows the 6 AM program writes for every conversation it reads
/// (networklog/linkedin-inbox/*.tsv: Person, ..., LastInbound, LastOutbound, ...). A reply Steve types by hand on LinkedIn
/// leaves no tracker row, so a drafter's LinkedIn line for a person he has since answered stayed on the card for its seven
/// days; this read is the second way the card learns he answered.
/// </summary>
public static partial class TodayThreads
{
    /// <summary>{person, lower case: the newest LastOutbound any read gives, Central}; a file with no such header reads nothing.</summary>
    /// <param name="files">Each read's whole text.</param>
    public static IReadOnlyDictionary<string, DateTime> LastOutbound(IEnumerable<string> files)
    {
        var last = new Dictionary<string, DateTime>(StringComparer.Ordinal);
        foreach (string file in files)
        {
            string[] lines = file.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n');
            int person = Array.IndexOf(lines[0].Split('\t'), "Person"), outbound = Array.IndexOf(lines[0].Split('\t'), "LastOutbound");
            if (person < 0 || outbound < 0)
            {
                continue;
            }
            foreach (string[] cells in lines.Skip(1).Select(l => l.Split('\t')).Where(c => c.Length > Math.Max(person, outbound)))
            {
                string key = cells[person].Trim().ToLowerInvariant();
                if (key.Length > 0 && DateTimeOffset.TryParse(cells[outbound], CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
                    && (!last.TryGetValue(key, out var had) || CentralClock.Local(at) > had))
                {
                    last[key] = CentralClock.Local(at);
                }
            }
        }
        return last;
    }

    /// <summary>
    /// Whether a LinkedIn draft's person had a message from Steve after the one the draft answers. The read's name matches
    /// the draft's person with what follows a comma dropped, with or without its bracketed part ("Ann Lee" for "Ann Lee,
    /// CPA", "Ann Lee (Acme)" or "Ann Lee" for "Ann Lee (Acme), CPA", never "Ann"); an email draft is
    /// never answered here.
    /// </summary>
    /// <param name="draft">The draft line read back.</param>
    /// <param name="last">LastOutbound's answer.</param>
    public static bool AnsweredAfter(TodayDraft draft, IReadOnlyDictionary<string, DateTime> last)
    {
        if (draft.Person.Length == 0 || !draft.Address.EndsWith("linkedin.com", StringComparison.Ordinal))
        {
            return false;
        }
        string named = draft.Person.ToLowerInvariant().Split(',')[0].Trim();
        string bare = named.Split(" (")[0].Trim();
        return last.Any(t => t.Value > draft.At && (t.Key == named || t.Key == bare));
    }

    /// <summary>
    /// <see cref="AnsweredAfter"/> for a line <see cref="TodayDrafts.Read"/> cannot read, as lanes wrote some by hand: a
    /// minute written "5x" reads as the hour's last minute, so only a later message of his answers it, and the line must
    /// name LinkedIn, by a linkedin.com address or ", LinkedIn:" after the name.
    /// </summary>
    /// <param name="line">The REPLY DRAFT line as written.</param>
    /// <param name="last">LastOutbound's answer.</param>
    public static bool AnsweredLoose(string line, IReadOnlyDictionary<string, DateTime> last)
    {
        var m = Loose().Match(line);
        if (!m.Success || !DateTime.TryParseExact(m.Groups["day"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return false;
        }
        string minute = m.Groups["m"].Value;
        var at = day.AddHours(int.Parse(m.Groups["h"].Value, CultureInfo.InvariantCulture))
            .AddMinutes(minute.Contains('x', StringComparison.Ordinal) ? 59 : int.Parse(minute, CultureInfo.InvariantCulture));
        return AnsweredAfter(new TodayDraft(line, at, "linkedin.com", string.Empty) { Person = m.Groups["who"].Value.Trim() }, last);
    }

    [GeneratedRegex(@"^- REPLY DRAFT (?<day>\d{4}-\d{2}-\d{2}) (?<h>\d{2}):(?<m>\d{2}|\d?x{1,2}): (?<who>[^<>:]+?)(?: <[^<>@\s]+@(?:[\w-]+\.)*linkedin\.com>|, LinkedIn:)")]
    private static partial Regex Loose();
}
