using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>
/// The apply lane's memory of the postings it read and would not submit. A form it skipped (a signature page, an essay it
/// has no banked text for, a forced onsite question, a posting that is gone) is as unsubmittable tomorrow as it was this
/// morning, and left on the list it takes one of the day's few rows again, so a run could spend its whole room on the same
/// ten forms and never reach the postings behind them. A skip is kept for a week, by the posting's address, in one table
/// of three cells (address, day, reason); a skip that is the run's own trouble (a browser that froze, a run that ended
/// before the row) is not kept, because the form was never read. A skip whose reason is the company's and not the posting's
/// (see <see cref="Boards"/>) holds the company's whole board for the week. A posting the lane read closed (see
/// <see cref="Closed"/>) is held for good, because a closed posting does not come back. Taking a line out of the table,
/// or naming the address in apply-reopen.tsv, puts the posting back on the list.
/// </summary>
public static partial class ApplySkips
{
    /// <summary>How many days a skip keeps its posting off the list.</summary>
    public const int Days = 7;

    /// <summary>The table's line for a skipped row, or null when the skip was the run's own trouble.</summary>
    /// <param name="url">The posting's address.</param>
    /// <param name="reason">The reason the lane gave.</param>
    /// <param name="day">The Central day.</param>
    public static string? Line(string url, string reason, DateOnly day)
    {
        string cleaned = Whitespace().Replace(reason, " ").Trim();
        return url.Trim().Length == 0 || cleaned.Length == 0 || Trouble().IsMatch(cleaned)
            ? null
            : $"{url.Trim()}\t{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\t{cleaned}\n";
    }

    /// <summary>The addresses skipped within the last <see cref="Days"/> days, as <see cref="Key"/> reads them.</summary>
    /// <param name="table">The table's text.</param>
    /// <param name="day">The Central day.</param>
    public static HashSet<string> Remembered(string table, DateOnly day) => [.. Recent(table, day).Select(cells => Key(cells[0]))];

    /// <summary>
    /// The addresses the lane read closed on any day up to this one, as <see cref="Key"/> reads them: a skip whose reason
    /// begins "closed" or "gone or closed", or that quotes LinkedIn's "No longer accepting applications" or "Not currently
    /// accepting applications". The week does not end them: on 11/30 three of the four LinkedIn rows the lane found closed
    /// had been read closed on 11/19, and each took a row of the day again.
    /// </summary>
    /// <param name="table">The table's text.</param>
    /// <param name="day">The Central day.</param>
    public static HashSet<string> Closed(string table, DateOnly day) =>
        [.. Rows(table).Where(cells => cells.Length >= 3 && Written(cells) is { } written && written <= day && IsClosed(cells[2])).Select(cells => Key(cells[0]))];

    /// <summary>True when the lane's reason says the posting is closed, a kind that never reopens.</summary>
    /// <param name="reason">The reason the lane gave.</param>
    public static bool IsClosed(string reason) => ClosedReason().IsMatch(reason.Trim());

    /// <summary>
    /// The company boards skipped within the last <see cref="Days"/> days for a reason that is the company's, as
    /// <see cref="Board"/> reads them: a signature page, a question no bank answers, an account wall, or a board that
    /// sends the applicant to the company's own site. A company serves one form, one set of questions and one board to
    /// all its postings, so its next posting stops on the same thing (heal-server6am-apply-20261123: 1Password four
    /// mornings on one question, Esri three on one redirect, Anduril two on its export-control questions, each under an
    /// address the table had not seen). A skip about the posting itself (gone, closed, its age, its band, its title, where
    /// it sits, an essay) holds that posting alone, and a LinkedIn posting names no board.
    /// </summary>
    /// <param name="table">The table's text.</param>
    /// <param name="day">The Central day.</param>
    public static HashSet<string> Boards(string table, DateOnly day) =>
        [.. Recent(table, day).Where(cells => cells.Length >= 3 && CompanyWide().IsMatch(cells[2])).Select(cells => Board(cells[0])).OfType<string>()];

    /// <summary>
    /// The company's board an address sits on, "greenhouse/esri", "lever/acme" or "ashby/1password", lower case and the
    /// same for every Greenhouse host, EU included; null for any other address and for Greenhouse's embed pages, which name no company.
    /// </summary>
    /// <param name="link">The address.</param>
    public static string? Board(string link)
    {
        Match match = BoardToken().Match(link.Trim());
        if (!match.Success || match.Groups["token"].Value.Equals("embed", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        string host = match.Groups["host"].Value.ToLowerInvariant();
        string board = host.Contains("greenhouse", StringComparison.Ordinal) ? "greenhouse" : host.Contains("lever", StringComparison.Ordinal) ? "lever" : "ashby";
        return $"{board}/{match.Groups["token"].Value.ToLowerInvariant()}";
    }

    /// <summary>
    /// The postings skipped for a question with no banked answer on or before the day standard-answers.md last changed:
    /// the answer may be banked now, so they come off the skip list that day rather than a week on. A posting skipped
    /// again after the change was read against the bank as it stands and stays off, or a company whose form the bank
    /// still does not answer takes a row every morning.
    /// </summary>
    /// <param name="table">apply-skipped.tsv.</param>
    /// <param name="day">The Central day.</param>
    /// <param name="answersChanged">The Central day standard-answers.md last changed.</param>
    public static HashSet<string> Answered(string table, DateOnly day, DateOnly answersChanged)
    {
        var recent = Recent(table, day).Select(cells => (Key: Key(cells[0]), Written: DateOnly.ParseExact(cells[1], "yyyy-MM-dd", CultureInfo.InvariantCulture), Cells: cells)).ToList();
        var readAgain = recent.Where(skip => skip.Written > answersChanged).Select(skip => skip.Key).ToHashSet(StringComparer.Ordinal);
        return [.. recent.Where(skip => skip.Cells.Length >= 3 && Unbanked().IsMatch(skip.Cells[2]) && skip.Written <= answersChanged && !readAgain.Contains(skip.Key)).Select(skip => skip.Key)];
    }

    private static IEnumerable<string[]> Recent(string table, DateOnly day) =>
        Rows(table).Where(cells => Written(cells) is { } written && day.DayNumber - written.DayNumber is >= 0 and < Days);

    private static IEnumerable<string[]> Rows(string table) => table.Split('\n').Select(line => line.TrimEnd('\r').Split('\t'));

    private static DateOnly? Written(string[] cells) =>
        cells.Length >= 2 && DateOnly.TryParseExact(cells[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly written) ? written : null;

    /// <summary>
    /// A posting's address reduced to what names it: lower case, no trailing slash, no query or fragment, and no closing
    /// /application, because an Ashby posting is the same page with or without it (the JOBS tables carry the form's
    /// address, the picker the posting's). A Greenhouse embed form (/embed/job_app) keeps its for= and token= values:
    /// its path is the same for every company's posting, so without them one skipped, closed or rejected embed posting
    /// read as all of them.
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

    private static string EmbedQuery(string query)
    {
        var values = query.Split('&').Select(part => part.Split('=', 2)).Where(pair => pair.Length == 2)
            .GroupBy(pair => pair[0].ToLowerInvariant(), StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First()[1].ToLowerInvariant(), StringComparer.Ordinal);
        return $"?for={values.GetValueOrDefault("for", string.Empty)}&token={values.GetValueOrDefault("token", string.Empty)}";
    }

    [GeneratedRegex(@"^(?:skipped:\s*)?no banked answer\b", RegexOptions.IgnoreCase)]
    private static partial Regex Unbanked();

    [GeneratedRegex(@"^(?:skipped:\s*)?(?:gone or )?closed\b|\b(?:no longer|not currently) accepting applications\b", RegexOptions.IgnoreCase)]
    private static partial Regex ClosedReason();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"^(?:skipped:\s*)?(?:signature page|no banked answer|account wall|company site)\b", RegexOptions.IgnoreCase)]
    private static partial Regex CompanyWide();

    [GeneratedRegex(@"^https?://(?<host>job-boards(\.eu)?\.greenhouse\.io|boards(\.eu)?\.greenhouse\.io|jobs\.lever\.co|jobs\.ashbyhq\.com)/(?<token>[^/?#\s]+)", RegexOptions.IgnoreCase)]
    private static partial Regex BoardToken();

    [GeneratedRegex(@"browser|renderer|froze|frozen|timed? ?out|run ended|not opened|not reached|tab group|could not be (?:read|opened)", RegexOptions.IgnoreCase)]
    private static partial Regex Trouble();
}
