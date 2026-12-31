using System.Text.RegularExpressions;

namespace JobHunt.Domain.Shared.Postings;

/// <summary>
/// The two readings of a posting's work arrangement that both processes take from the share (RULE 76 check 2's group,
/// WorkArrangement), in one file so the 6 AM apply list and the campaign's email cannot read a posting two ways: the ARR:
/// token the jobs lane writes in a READY row's Notes, and the picker's Remote column for the same address, both keyed by
/// the posting's address reduced to what names it (Key). Unknown stays unknown here; each reader says what unknown means
/// to it, and neither counts it as remote.
/// </summary>
public static partial class ArrangementRead
{
    /// <summary>The fully remote token, as the jobs lane writes it.</summary>
    public const string RemoteToken = "ARR:remote";

    /// <summary>The St. Louis-area hybrid token.</summary>
    public const string StLouisToken = "ARR:stl";

    /// <summary>Every other US hybrid or onsite role.</summary>
    public const string OtherToken = "ARR:other";

    /// <summary>The group an ARR: token in the text names, or null when it carries none.</summary>
    /// <param name="notes">A READY row's Notes, or any text that may carry the token.</param>
    public static int? Token(string notes) => TokenWord().Match(notes) is { Success: true } m
        ? m.Groups["v"].Value.ToLowerInvariant() switch
        {
            "remote" => WorkArrangement.Remote,
            "stl" => WorkArrangement.StLouis,
            _ => WorkArrangement.Other,
        }
        : null;

    /// <summary>
    /// A posting's address reduced to what names it: lower case, no trailing slash, no query or fragment, and no closing
    /// /application, because an Ashby posting is the same page with or without it (the JOBS tables carry the form's
    /// address, the picker the posting's). A Greenhouse embed form (/embed/job_app) keeps its for= and token= values:
    /// its path is the same for every company's posting, so without them one embed posting read as all of them.
    /// </summary>
    /// <param name="link">The address.</param>
    public static string Key(string link)
    {
        string trimmed = link.Trim();
        int end = trimmed.IndexOfAny(['?', '#']);
        string path = (end < 0 ? trimmed : trimmed[..end]).TrimEnd('/').ToLowerInvariant();
        if (path.EndsWith("/embed/job_app", StringComparison.Ordinal))
        {
            return path + EmbedQuery(end < 0 || trimmed[end] == '#' ? string.Empty : trimmed[(end + 1)..].Split('#')[0]);
        }
        return path.EndsWith("/application", StringComparison.Ordinal) ? path[..^"/application".Length] : path;
    }

    /// <summary>
    /// The picker's Remote column (nightly/jobs-candidates-&lt;day&gt;.tsv, the passed rows above the first # line) as
    /// groups (WorkArrangement.Group), by Key of each row's address; an empty cell gives no entry.
    /// </summary>
    /// <param name="tsv">The candidates file's text.</param>
    public static IReadOnlyDictionary<string, int> Candidates(string tsv)
    {
        var groups = new Dictionary<string, int>(StringComparer.Ordinal);
        string[] lines = tsv.Replace("\r", string.Empty).Split('\n');
        int header = Array.FindIndex(lines, line => line.StartsWith("Source\t", StringComparison.Ordinal));
        if (header < 0)
        {
            return groups;
        }
        string[] names = lines[header].Split('\t');
        int url = Array.IndexOf(names, "Url"), remote = Array.IndexOf(names, "Remote");
        if (url < 0 || remote < 0)
        {
            return groups;
        }
        for (int i = header + 1; i < lines.Length && !lines[i].StartsWith('#'); i++)
        {
            string[] cells = lines[i].Split('\t');
            if (cells.Length > Math.Max(url, remote) && cells[url].Trim().Length > 0 && cells[remote].Trim().Length > 0)
            {
                groups.TryAdd(Key(cells[url]), WorkArrangement.Group(cells[remote].Trim()));
            }
        }
        return groups;
    }

    private static string EmbedQuery(string query)
    {
        var values = query.Split('&').Select(part => part.Split('=', 2)).Where(pair => pair.Length == 2)
            .GroupBy(pair => pair[0].ToLowerInvariant(), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First()[1].ToLowerInvariant(), StringComparer.Ordinal);
        return $"?for={values.GetValueOrDefault("for", string.Empty)}&token={values.GetValueOrDefault("token", string.Empty)}";
    }

    [GeneratedRegex(@"\bARR:(?<v>remote|stl|other)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TokenWord();
}
