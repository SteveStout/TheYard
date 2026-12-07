using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Jobs;

/// <summary>
/// The picker's two files on the share. In: the inbox pass's leads files (nightly/leads-&lt;date&gt;.md), whose own
/// tables carry a Filter column, read for the rows that passed, each dated by its alert's section. Out: the night's
/// candidates file (nightly/jobs-candidates-&lt;date&gt;.tsv), one row a candidate in the columns the jobs lane reads, its
/// supply line first, and every role a gate failed under the line "# FAILED" with that gate, so nothing is dropped
/// unseen. A passed row's Hold cell names what keeps it off READY (the resume headline the builder will refuse), and
/// the jobs lane writes such a row under NEEDS STEVE with the Hold as its control. Its Form cell names what the
/// posting's application form requires that no bank answers ("FORM: essay required"), for the row's Notes. Its
/// DiscoverySource cell names where the role was first discovered (DiscoverySources), for the scorecard. Also in: the
/// 6 AM apply lane's skip table (nightly/apply-skipped.tsv), read for the postings the lane found closed.
/// </summary>
public static partial class JobsFiles
{
    /// <summary>The event that starts the jobs lane in nightly.yml.</summary>
    public const string Event = "jobs";

    /// <summary>The candidates file for a Central day.</summary>
    public static string Candidates(DateOnly day) => $"nightly/jobs-candidates-{day:yyyy-MM-dd}.tsv";

    /// <summary>The inbox pass's leads file for a Central day.</summary>
    public static string Leads(DateOnly day) => $"nightly/leads-{day:yyyy-MM-dd}.md";

    /// <summary>The 6 AM apply lane's table of the postings it read and would not submit: address, day, reason.</summary>
    public const string Skips = "nightly/apply-skipped.tsv";

    /// <summary>The gate a posting the apply lane read closed fails.</summary>
    public const string ClosedFailure = "closed: the apply lane read this posting closed (" + Skips + ")";

    /// <summary>
    /// The addresses the apply lane read closed on any day up to this one, reduced as <see cref="Key"/> reduces them: a
    /// skip whose reason begins "closed" or "gone or closed", or that quotes LinkedIn's "No longer accepting applications"
    /// or "Not currently accepting applications". A closed posting does not come back, so the picker drops it however old
    /// the line is; the server's ApplySkips.Closed reads the same table the same way for the morning.
    /// </summary>
    /// <param name="table">The skip table's text.</param>
    /// <param name="today">The Central day.</param>
    public static HashSet<string> ClosedKeys(string table, DateOnly today) =>
        [.. table.Split('\n').Select(line => line.TrimEnd('\r').Split('\t'))
            .Where(cells => cells.Length >= 3 && DateOnly.TryParseExact(cells[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly written) && written <= today && ClosedReason().IsMatch(cells[2].Trim()))
            .Select(cells => Key(cells[0]))];

    /// <summary>
    /// A posting's address reduced to what names it: lower case, no trailing slash, no query or fragment, and no closing
    /// /application (an Ashby form and its posting are one page).
    /// </summary>
    /// <param name="link">The address.</param>
    public static string Key(string link)
    {
        string trimmed = link.Trim();
        int end = trimmed.IndexOfAny(['?', '#']);
        string path = (end < 0 ? trimmed : trimmed[..end]).TrimEnd('/').ToLowerInvariant();
        return path.EndsWith("/application", StringComparison.Ordinal) ? path[..^"/application".Length] : path;
    }

    /// <summary>The columns, in order.</summary>
    public static readonly IReadOnlyList<string> Columns = ["Source", "Company", "Title", "Level", "Url", "BoardKind", "Posted", "DaysOld", "Band", "BandFlag", "Remote", "Confirmed", "Stack", "TrackerNote", "WhyPassed", "Hold", "Form", "DiscoverySource"];

    /// <summary>The alert rows that passed the inbox pass's filter, as candidates dated by their alert, one a link.</summary>
    public static IReadOnlyList<Candidate> AlertRows(string text)
    {
        var rows = new List<Candidate>();
        string board = "alert";
        DateOnly? seen = null;
        foreach (string raw in (text ?? string.Empty).Split('\n'))
        {
            string line = raw.Trim();
            if (Section().Match(line) is { Success: true } section)
            {
                board = section.Groups[1].Value.Trim();
                seen = DateOnly.ParseExact(section.Groups[2].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
                continue;
            }
            string[] cells = line.Trim('|').Split(" | ").Select(c => c.Trim()).ToArray();
            if (cells.Length != 6 || cells[5] != "pass" || !cells[3].StartsWith("https://", StringComparison.Ordinal))
            {
                continue;
            }
            int band = cells[2].IndexOf("; band ", StringComparison.Ordinal);
            string where = band < 0 ? cells[2] : cells[2][..band];
            var figures = band < 0 ? [] : Thousands().Matches(cells[2][band..]).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 1000).ToList();
            rows.Add(new Candidate("alert:" + board, cells[0], cells[1], cells[3], board, seen, where, "Unknown", figures.Count == 0 ? null : figures.Max(), "alert", "")
            {
                BandMin = figures.Count == 0 ? null : figures.Min(),
            });
        }
        return [.. rows.DistinctBy(r => r.Url)];
    }

    /// <summary>The candidates file: the supply line, the header, the passed rows in order, then the failed ones under "# FAILED".</summary>
    public static string Write(string supply, IReadOnlyList<Verdict> passed, IReadOnlyList<Verdict> failed)
    {
        var text = new StringBuilder();
        text.Append("# ").Append(Flat(supply)).Append('\n');
        text.AppendJoin('\t', Columns).Append('\n');
        foreach (var verdict in passed)
        {
            text.AppendJoin('\t', Cells(verdict)).Append('\n');
        }
        text.Append("# FAILED\n");
        text.AppendJoin('\t', [.. Columns, "Failed"]).Append('\n');
        foreach (var verdict in failed)
        {
            text.AppendJoin('\t', [.. Cells(verdict), Flat(verdict.Failed ?? "")]).Append('\n');
        }
        return text.ToString();
    }

    private static IEnumerable<string> Cells(Verdict v)
    {
        var c = v.Candidate;
        string band = c.BandMax is { } max ? c.BandMin is { } min && min != max ? $"{Dollars(min)}-{Dollars(max)}" : Dollars(max) : "";
        return new[]
        {
            c.Source, c.Company, c.Title, c.Level, ApplyUrl(c), c.BoardKind, c.Posted?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "",
            v.DaysOld.ToString(CultureInfo.InvariantCulture), band, v.BandFlag, v.Remote, c.Confirmed, v.Stack, v.TrackerNote, v.WhyPassed, v.Hold, v.Form, v.DiscoverySource,
        }.Select(Flat);
    }

    /// <summary>
    /// The address a row's Url cell gives: the board's own, except a Greenhouse posting whose board sends the applicant
    /// to the company's own site, which gets Greenhouse's embedded form for the same posting (the form that site frames),
    /// so the 6 AM apply lane reaches it on a Greenhouse host with no account instead of stopping at the company's site.
    /// </summary>
    /// <param name="c">The role.</param>
    public static string ApplyUrl(Candidate c) =>
        c.BoardKind == "greenhouse" && c.BoardToken.Length > 0 && c.PostingId.Length > 0 && !GreenhouseHost().IsMatch(c.Url)
            ? $"https://job-boards.greenhouse.io/embed/job_app?for={Uri.EscapeDataString(c.BoardToken)}&token={Uri.EscapeDataString(c.PostingId)}"
            : c.Url;

    [GeneratedRegex(@"^https://([a-z0-9-]+\.)*greenhouse\.io/", RegexOptions.IgnoreCase)]
    private static partial Regex GreenhouseHost();

    private static string Dollars(int value) => "$" + value.ToString("N0", CultureInfo.InvariantCulture);

    private static string Flat(string text) => text.Replace('\t', ' ').Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal).Trim();

    [GeneratedRegex(@"^## \S+ \| ([^,|]+)[^|]*\| (\d{4}-\d{2}-\d{2}) \d{2}:\d{2} Central \|")]
    private static partial Regex Section();

    [GeneratedRegex(@"^(?:skipped:\s*)?(?:gone or )?closed\b|\b(?:no longer|not currently) accepting applications\b", RegexOptions.IgnoreCase)]
    private static partial Regex ClosedReason();

    [GeneratedRegex(@"\$(\d{2,3})K", RegexOptions.IgnoreCase)]
    private static partial Regex Thousands();
}
