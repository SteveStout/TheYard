using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>One application the tracker shows submitted, as the paired touch reads it.</summary>
/// <param name="Company">The company.</param>
/// <param name="Posting">The bare posting link its notes carry (JobLinkNote.PostingUrl), empty when they carry none.</param>
/// <param name="Day">The row's day.</param>
/// <param name="Match">Its MATCH score, null when it carries none.</param>
/// <param name="Paired">True when a tracker row already carries PAIRED: for its posting.</param>
public sealed record SentApplication(string Company, string Posting, DateOnly Day, int? Match, bool Paired);

/// <summary>
/// RULE 87's paired touch: every application gets a same-day message to the person who posted it, and the better the
/// match the more outreach. An application the tracker shows submitted (the Function's TrackAFeed.Submitted, mirrored here
/// because the server links TrackerRows.cs and not the Function's Application layer) takes the invite room first: a row
/// at a company with an application dated today, the poster's before the leader's and each by MATCH; then the
/// applications of the last seven days that no PAIRED row answers yet, newest first; then the cold rows as HotRank
/// orders them. The tier comes from MATCH (1 at 8 to 10, 2 at 6 or 7, 3 at 5 or under or none). The markers go at the
/// END of a row's Notes, never in the opening 80 characters the counts and Submitted read, and nothing but this
/// program writes them.
/// </summary>
public static partial class Pairing
{
    /// <summary>How far back an application nobody touched yet is still worked, as a late touch.</summary>
    public const int UnpairedDays = 7;

    /// <summary>The feed's slot word for the first person found on a posting.</summary>
    public const string Poster = "poster";

    /// <summary>The feed's found_by word for a person Meet the hiring team showed.</summary>
    public const string RungA = "a";

    /// <summary>The feed's found_by word for a hiring manager a public page named.</summary>
    public const string RungB = "b";

    /// <summary>The feed's found_by word for RULE 73's leader one level above the seat, whose email is Template A v3 (Lane leaders-).</summary>
    public const string RungC = "c";

    /// <summary>The feed's slot word for a Tier 1 row's second person, RULE 73's leader.</summary>
    public const string Leader = "leader";

    /// <summary>True for a row that records a submitted application, read as TrackAFeed.Submitted reads it.</summary>
    /// <param name="row">Seven cells.</param>
    public static bool Submitted(string[] row)
    {
        if (row.Length < 7 || !TrackerRows.IsApplication(row))
        {
            return false;
        }
        string opening = row[6].TrimStart()[..Math.Min(TrackerRows.OpeningLength, row[6].TrimStart().Length)];
        return (StatusWord().IsMatch(opening) || FirstWord().IsMatch(opening)) && !Touch().IsMatch(opening);
    }

    /// <summary>The MATCH score a Notes cell carries, 1 to 10, or null.</summary>
    /// <param name="notes">A Notes cell or a READY row's Notes.</param>
    public static int? Match(string notes) =>
        MatchMark().Match(notes) is { Success: true } found && int.TryParse(found.Groups[1].Value, CultureInfo.InvariantCulture, out int score) && score is >= 1 and <= 10 ? score : null;

    /// <summary>The tier a score gives: 1 at 8 to 10, 2 at 6 or 7, 3 at 5 or under or with no score.</summary>
    /// <param name="match">The score, or null.</param>
    public static int Tier(int? match) => match switch
    {
        >= 8 => 1,
        >= 6 => 2,
        _ => 3,
    };

    /// <summary>The marker an application row ends on: " | MATCH:&lt;n&gt; T&lt;tier&gt;", or MATCH:none T3 with no score.</summary>
    /// <param name="match">The score, or null.</param>
    public static string ApplicationMark(int? match) =>
        string.Create(CultureInfo.InvariantCulture, $" | MATCH:{(match is { } score ? score.ToString(CultureInfo.InvariantCulture) : "none")} T{Tier(match)}");

    /// <summary>The marker a paired touch's row ends on: " | PAIRED:&lt;bare posting link&gt; | MATCH:&lt;n&gt; T&lt;tier&gt;".</summary>
    /// <param name="posting">The bare posting link, or the company when the application named none.</param>
    /// <param name="match">The score, or null.</param>
    public static string PairMark(string posting, int? match) => $" | PAIRED:{posting}{ApplicationMark(match)}";

    /// <summary>The submitted applications of the last <see cref="UnpairedDays"/> days, newest first.</summary>
    /// <param name="rows">Tracker rows, master and spool, seven cells each.</param>
    /// <param name="today">The Central day.</param>
    public static IReadOnlyList<SentApplication> Applications(IReadOnlyList<string[]> rows, DateOnly today)
    {
        var paired = rows.Where(row => row.Length >= 7).Select(row => PairedLink().Match(row[6])).Where(match => match.Success).Select(match => Key(match.Groups[1].Value)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. rows
            .Where(Submitted)
            .Select(row => (row, day: TrackerKinds.Day(row)))
            .Where(pair => pair.day is { } day && today.DayNumber - day.DayNumber is >= 0 and < UnpairedDays)
            .Select(pair =>
            {
                string posting = JobLinkNote.PostingUrl(pair.row[6]) ?? string.Empty;
                return new SentApplication(pair.row[2].Trim(), posting, pair.day!.Value, Match(pair.row[6]), paired.Contains(posting.Length > 0 ? Key(posting) : pair.row[2].Trim()));
            })
            .OrderByDescending(application => application.Day)];
    }

    /// <summary>A late touch's reason line (answer A15): when its application was sent; empty for a same-day touch or an unpaired row.</summary>
    /// <param name="application">The application the row pairs with, or null.</param>
    /// <param name="today">The Central day.</param>
    public static string LateNote(SentApplication? application, DateOnly today) =>
        application is { Posting.Length: > 0 } sent && sent.Day != today
            ? string.Create(CultureInfo.InvariantCulture, $"late touch: the application at {sent.Company} was sent {sent.Day:ddd M/d}, {today.DayNumber - sent.Day.DayNumber} days before today")
            : string.Empty;

    /// <summary>The application a row at this company pairs with: the one its block names, else today's, else the newest unpaired.</summary>
    /// <param name="applications">The week's applications, newest first.</param>
    /// <param name="company">The row's company.</param>
    /// <param name="posting">The block's own posting link, empty when it names none.</param>
    /// <param name="today">The Central day.</param>
    public static SentApplication? For(IReadOnlyList<SentApplication> applications, string company, string posting, DateOnly today)
    {
        var at = applications.Where(application => ApplicationCap.Same(application.Company, company)).ToList();
        return at.FirstOrDefault(application => SamePosting(posting, application.Posting))
            ?? at.FirstOrDefault(application => application.Day == today)
            ?? at.FirstOrDefault(application => !application.Paired);
    }

    /// <summary>
    /// The invite blocks in the paired order: rows at a company with an application today (poster rows by MATCH, then the
    /// rest by MATCH), then rows at a company with an unpaired application of the week (newest first), then the cold rows
    /// in the order they came, which is HotRank's.
    /// </summary>
    /// <param name="blocks">The open invite blocks, hottest first.</param>
    /// <param name="applications">The week's applications.</param>
    /// <param name="today">The Central day.</param>
    public static IReadOnlyList<QueueBlock> Rank(IReadOnlyList<QueueBlock> blocks, IReadOnlyList<SentApplication> applications, DateOnly today) =>
        [.. blocks.Select((block, index) => (block, index, application: For(applications, block.Company, block.Posting, today)))
            .OrderBy(item => item.application is null ? 3 : item.application.Day == today ? (item.block.Slot == Poster ? 0 : 1) : 2)
            .ThenByDescending(item => item.application is { Day: var day } && day != today ? day.DayNumber : 0)
            .ThenByDescending(item => item.application is null ? 0 : item.block.Match ?? item.application.Match ?? 0)
            .ThenBy(item => item.index)
            .Select(item => item.block)];

    /// <summary>A posting link without its scheme or trailing slash, as JobLinkNote.PostingUrl writes it.</summary>
    /// <param name="link">A link.</param>
    public static string Bare(string link) => JobLinkNote.PostingUrl(link) ?? link.Trim().Replace("https://", string.Empty, StringComparison.OrdinalIgnoreCase).TrimEnd('/');

    /// <summary>
    /// True when two links name one posting. Greenhouse serves a posting on boards.greenhouse.io and on
    /// job-boards.greenhouse.io alike, and the feed can name it on the one while the application row names the other;
    /// read as two postings, the poster's invite went out cold.
    /// </summary>
    /// <param name="link">A link.</param>
    /// <param name="other">Another.</param>
    public static bool SamePosting(string link, string other) =>
        link.Trim().Length > 0 && string.Equals(Key(link), Key(other), StringComparison.OrdinalIgnoreCase);

    private static string Key(string link)
    {
        string bare = Bare(link);
        return bare.StartsWith(OldGreenhouse, StringComparison.OrdinalIgnoreCase) ? "job-" + bare : bare;
    }

    private const string OldGreenhouse = "boards.greenhouse.io/";

    [GeneratedRegex(@"\b(SUBMITTED|APPLIED|EASY APPLY)\b")]
    private static partial Regex StatusWord();

    [GeneratedRegex(@"^(applied|submitted)\b", RegexOptions.IgnoreCase)]
    private static partial Regex FirstWord();

    [GeneratedRegex(@"\b(CONNECTION|INVITE|INBOUND|REMINDER|INMAIL|FOLLOW-UP|MESSAGE)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Touch();

    [GeneratedRegex(@"\bMATCH:\s*(\d{1,2})\b")]
    private static partial Regex MatchMark();

    [GeneratedRegex(@"\| PAIRED:(\S+)")]
    private static partial Regex PairedLink();
}
