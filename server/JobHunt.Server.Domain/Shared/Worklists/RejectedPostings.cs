using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>One posting the night's jobs lane read and turned down by judgment.</summary>
/// <param name="Url">The posting's address as the candidates file has it.</param>
/// <param name="Day">The night whose JOBS file turned it down.</param>
/// <param name="Company">The company.</param>
/// <param name="Title">The posting's title.</param>
/// <param name="Reason">The jobs lane's words.</param>
public sealed record Rejection(string Url, DateOnly Day, string Company, string Title, string Reason);

/// <summary>
/// The postings the jobs lane rejected (nightly/rejected-postings.tsv: url, date, company, title, reason), which no
/// worklist path may take: the apply worklist, the feed's apply list, a paired invite and the email leg. The picker's
/// passed rows reach the apply list by themselves (FreshPostings), so without this list a role the jobs lane turned down
/// as the wrong seat still went in all the same. A JOBS file of a later night that lists the same posting under
/// READY TO APPLY wins over the rejection: the jobs lane read it again and changed its mind.
/// </summary>
public sealed partial class RejectedPostings
{
    /// <summary>The file, from the share's root.</summary>
    public const string Path = "nightly/rejected-postings.tsv";

    /// <summary>Its header line.</summary>
    public const string Header = "url\tdate\tcompany\ttitle\treason";

    private readonly Dictionary<string, Rejection> newest;
    private readonly Dictionary<string, DateOnly> ready;

    private RejectedPostings(Dictionary<string, Rejection> newest, Dictionary<string, DateOnly> ready)
    {
        this.newest = newest;
        this.ready = ready;
    }

    /// <summary>A list with no rows, for a share that holds no file.</summary>
    public static RejectedPostings Empty { get; } = new([], []);

    /// <summary>How many postings the list holds, each once.</summary>
    public int Count => newest.Count;

    /// <summary>The list, with the READY rows of the JOBS files that may win over it.</summary>
    /// <param name="tsv">The file's text.</param>
    /// <param name="postings">Postings read from JOBS files; each one's Source names its file, so its night.</param>
    public static RejectedPostings Parse(string tsv, IEnumerable<Posting> postings)
    {
        var newest = new Dictionary<string, Rejection>(StringComparer.Ordinal);
        foreach (string line in tsv.Replace("\r", string.Empty).Split('\n'))
        {
            string[] cells = line.Split('\t');
            if (cells.Length < 2 || !cells[0].StartsWith("http", StringComparison.OrdinalIgnoreCase)
                || !DateOnly.TryParseExact(cells[1].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day))
            {
                continue;
            }
            string key = Identity(cells[0]);
            if (!newest.TryGetValue(key, out Rejection? held) || held.Day < day)
            {
                newest[key] = new Rejection(cells[0].Trim(), day, Cell(cells, 2), Cell(cells, 3), Cell(cells, 4));
            }
        }
        var ready = new Dictionary<string, DateOnly>(StringComparer.Ordinal);
        foreach (Posting posting in postings)
        {
            if (JobsDay(posting.Source) is { } day && posting.Link.Trim().Length > 0)
            {
                string key = Identity(posting.Link);
                if (!ready.TryGetValue(key, out DateOnly held) || held < day)
                {
                    ready[key] = day;
                }
            }
        }
        return new RejectedPostings(newest, ready);
    }

    /// <summary>The rejection that holds the posting off every worklist, or null when none does or a later READY row won.</summary>
    /// <param name="url">The posting's address.</param>
    public Rejection? Holds(string url)
    {
        string key = Identity(url);
        return newest.TryGetValue(key, out Rejection? rejection) && !(ready.TryGetValue(key, out DateOnly listed) && listed > rejection.Day) ? rejection : null;
    }

    /// <summary>
    /// One posting's identity across the forms its address takes: ApplySkips.Key, and for Greenhouse the board's own
    /// posting address, so an embed form, the board page and either Greenhouse host name the one posting (Pairing.Bare).
    /// </summary>
    /// <param name="url">A posting's address.</param>
    public static string Identity(string url) =>
        url.Contains("greenhouse.io/", StringComparison.OrdinalIgnoreCase) && Pairing.Bare(url) is var bare && bare.Contains("/jobs/", StringComparison.OrdinalIgnoreCase)
            ? "job-boards." + bare[(bare.IndexOf("greenhouse.io/", StringComparison.OrdinalIgnoreCase))..].ToLowerInvariant()
            : ApplySkips.Key(url);

    /// <summary>The gate's words for a held posting.</summary>
    /// <param name="rejection">The rejection.</param>
    public static string Reason(Rejection rejection) =>
        string.Create(CultureInfo.InvariantCulture, $"the jobs lane rejected the posting on {rejection.Day:yyyy-MM-dd}{(rejection.Reason.Length > 0 ? ": " + rejection.Reason : string.Empty)} ({Path})");

    /// <summary>The night a JOBS file's row was written, from its source ("JOBS-yyyy-MM-dd.md:12"), or null for any other file.</summary>
    /// <param name="source">The posting's source.</param>
    public static DateOnly? JobsDay(string source) =>
        JobsFile().Match(source) is { Success: true } m && DateOnly.TryParseExact(m.Groups["day"].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day) ? day : null;

    private static string Cell(string[] cells, int i) => cells.Length > i ? cells[i].Trim() : string.Empty;

    [GeneratedRegex(@"(?:^|/)JOBS-(?<day>\d{4}-\d{2}-\d{2})\.md:")]
    private static partial Regex JobsFile();
}
