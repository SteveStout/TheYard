using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>One posting a sweep or the scored leads put forward.</summary>
/// <param name="Company">The company.</param>
/// <param name="Role">The role's title.</param>
/// <param name="Link">The posting's link.</param>
/// <param name="Board">What the source says about the board.</param>
/// <param name="Source">file:line.</param>
/// <param name="Posted">The posted date the source read off the board, empty when it gives none.</param>
/// <param name="Match">RULE 87's MATCH score, 1 to 10: the READY row's "MATCH:&lt;n&gt;" or the lead's score; null when it has none.</param>
/// <param name="Manager">The READY row's sentence naming the hiring manager or whom the seat reports to, empty when none.</param>
/// <param name="Remote">True when the posting's arrangement reads fully remote, false when it reads otherwise, null when nothing read it (<see cref="PostingArrangement"/>).</param>
/// <param name="BandTop">The band's top a year read from the row's Band cell (SeniorMix.BandTop), null when it names none.</param>
/// <param name="Arrangement">RULE 76 check 2's group (WorkArrangement), null until a reader decides it: the READY row's ARR: token, the picker's Remote column, or the Notes.</param>
/// <param name="Notes">The READY row's Notes as written, empty for any other source.</param>
public sealed record Posting(string Company, string Role, string Link, string Board, string Source, string Posted = "", int? Match = null, string Manager = "", bool? Remote = null, int? BandTop = null, int? Arrangement = null, string Notes = "");

/// <summary>
/// Reads the postings the apply lane may work: the CONFIRMED LIVE and READY TO APPLY tables of the newest sweeps, and
/// the leads scored 8 or above. Then sorts them by whether a form can be reached at all. Only LinkedIn Easy Apply and
/// the Greenhouse, Lever and Ashby forms take an application with no sign-in; anything else, or a posting a source
/// marks with an account wall, goes to the day's blockers list and never reaches the model.
/// </summary>
public static partial class ApplyBoards
{
    /// <summary>The newest a lead may be scored and still be read: Rule 58's limit on a posting's age.</summary>
    public const int NewestDays = 21;

    /// <summary>The score a lead needs.</summary>
    public const int Score = 8;

    /// <summary>The rows of a sweep's confirmed tables.</summary>
    /// <param name="name">The file's name.</param>
    /// <param name="text">The file's text.</param>
    public static IReadOnlyList<Posting> Confirmed(string name, string text)
    {
        string[] lines = text.Split('\n');
        var postings = new List<Posting>();
        for (int i = 0; i < lines.Length; i++)
        {
            if (!lines[i].StartsWith('#') || !Heading().IsMatch(lines[i]))
            {
                continue;
            }
            int header = Array.FindIndex(lines, i + 1, line => line.StartsWith('|') || line.StartsWith('#'));
            if (header < 0 || lines[header].StartsWith('#'))
            {
                continue;
            }
            string[] names = Cells(lines[header]);
            int company = Array.IndexOf(names, "Company"), role = Array.IndexOf(names, "Role"), board = Array.IndexOf(names, "Board"), link = Array.IndexOf(names, "Link"), posted = Array.IndexOf(names, "Posted"), notes = Array.IndexOf(names, "Notes"), band = Array.IndexOf(names, "Band");
            if (company < 0 || role < 0 || link < 0)
            {
                continue;
            }
            for (int j = header + 2; j < lines.Length && lines[j].StartsWith('|'); j++)
            {
                string[] cells = Cells(lines[j]);
                if (cells.Length > link && !lines[j].Contains("DROPPED", StringComparison.OrdinalIgnoreCase))
                {
                    string note = notes >= 0 && cells.Length > notes ? cells[notes] : string.Empty;
                    postings.Add(new Posting(Parenthesis().Replace(cells[company], string.Empty).Trim(), cells[role], cells[link], board >= 0 && cells.Length > board ? cells[board] : string.Empty, $"{name}:{j + 1}", posted >= 0 && cells.Length > posted ? cells[posted] : string.Empty,
                        Pairing.Match(note), ManagerLine().Match(note) is { Success: true } manager ? manager.Value.Trim() : string.Empty, IsRemote(note),
                        band >= 0 && cells.Length > band ? SeniorMix.BandTop(cells[band]) : null, PostingArrangement.Token(note), note));
                }
            }
        }
        return postings;
    }

    /// <summary>The scored leads at <see cref="Score"/> or above and under <see cref="NewestDays"/> days, named from LEADS.md; a link LEADS.md names twice takes its first, best-ranked line.</summary>
    /// <param name="scored">leads/scored.tsv.</param>
    /// <param name="leads">nightly/LEADS.md.</param>
    /// <param name="today">The Central day.</param>
    public static IReadOnlyList<Posting> Scored(string scored, string leads, DateOnly today)
    {
        var named = LeadLine().Matches(leads).DistinctBy(m => m.Groups["link"].Value.Trim(), StringComparer.Ordinal).ToDictionary(m => m.Groups["link"].Value.Trim(), m => m, StringComparer.Ordinal);
        var postings = new List<Posting>();
        string[] lines = scored.Replace("\r", string.Empty).Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string[] cells = lines[i].Split('\t');
            if (cells.Length < 4 || !int.TryParse(cells[1], out int score) || score < Score
                || !DateOnly.TryParse(cells[3].Split(' ')[0], out var seen) || today.DayNumber - seen.DayNumber > NewestDays
                || !named.TryGetValue(cells[0].Trim(), out var lead))
            {
                continue;
            }
            postings.Add(new Posting(lead.Groups["company"].Value.Trim(), lead.Groups["role"].Value.Trim(), cells[0].Trim(), string.Empty, $"leads/scored.tsv:{i + 1}", Match: score is >= 1 and <= 10 ? score : null));
        }
        return postings;
    }

    /// <summary>The left-out line's name for the scored leads' file when none of its lines read.</summary>
    public const string LeadsFile = "LEADS.md";

    /// <summary>
    /// The left-out line for a LEADS.md that holds numbered lines and none in the shape the reader takes
    /// (rank, company, role, ..., link, cut by pipes): then no scored lead reaches the worklist, and a run that never says
    /// so reads as a quiet supply. Null when any line reads or none is numbered.
    /// </summary>
    /// <param name="leads">nightly/LEADS.md.</param>
    public static Dropped? Unread(string leads)
    {
        string[] numbered = [.. NumberedLine().Matches(leads).Select(line => line.Value)];
        if (numbered.Length == 0 || LeadLine().IsMatch(leads))
        {
            return null;
        }
        string shape = numbered.Any(line => line.Contains('|', StringComparison.Ordinal)) ? "not the Company, Role, ..., link shape" : "no pipe cells";
        return new Dropped(LeadsFile, string.Create(CultureInfo.InvariantCulture, $"{numbered.Length} numbered lines, 0 read ({shape})"));
    }

    /// <summary>The posting's age in days on the given day, or null when its source gives no date it can read.</summary>
    /// <param name="posting">The posting.</param>
    /// <param name="today">The Central day.</param>
    public static int? Age(Posting posting, DateOnly today) =>
        posting.Posted.Length >= 10 && DateOnly.TryParseExact(posting.Posted[..10], "yyyy-MM-dd", out DateOnly posted) ? today.DayNumber - posted.DayNumber : null;

    /// <summary>True when the posting takes an application with no account.</summary>
    /// <param name="posting">The posting.</param>
    public static bool Reachable(Posting posting) => !Wall().IsMatch(posting.Board) && NoAccountForm().IsMatch(posting.Link);

    /// <summary>True when the posting is on linkedin.com, which makes it a LinkedIn drive like the other two lanes.</summary>
    /// <param name="posting">The posting.</param>
    public static bool OnLinkedIn(Posting posting) => posting.Link.Contains("linkedin.com", StringComparison.OrdinalIgnoreCase);

    private static string[] Cells(string line) => [.. line.Trim().Trim('|').Split('|').Select(cell => cell.Trim())];

    [GeneratedRegex(@"CONFIRMED LIVE|READY TO APPLY")]
    private static partial Regex Heading();

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Parenthesis();

    /// <summary>
    /// True when Notes call the seat remote and never hybrid or onsite; null when there are no Notes to read. An ARR:
    /// token decides by itself. Otherwise the RULE 76 note ("remote ask in the first human reply"), which the jobs lane
    /// writes on rows that are not remote, and a remote the Notes deny ("remote not considered") are taken out first, so
    /// they never read as remote; a denied remote reads as an office word.
    /// </summary>
    /// <param name="notes">A READY row's Notes.</param>
    public static bool? IsRemote(string notes)
    {
        if (notes.Trim().Length == 0)
        {
            return null;
        }
        if (PostingArrangement.Token(notes) is { } token)
        {
            return token == WorkArrangement.Remote;
        }
        string read = RemoteAsk().Replace(notes, " ");
        return !NotRemote().IsMatch(read) && RemoteWord().IsMatch(read) && !OfficeWord().IsMatch(read);
    }

    /// <summary>The Notes' own group, the last reading of the three (<see cref="PostingArrangement.Resolve"/>): remote, St. Louis hybrid, or the rest; null with no Notes.</summary>
    /// <param name="notes">A READY row's Notes.</param>
    public static int? NotesArrangement(string notes) => IsRemote(notes) switch
    {
        null => null,
        true => WorkArrangement.Remote,
        false => PostingArrangement.Token(notes) ?? (StLouisHybrid().Match(notes) is { Success: true } stl && !MoreThanOneDay().IsMatch(stl.Value) ? WorkArrangement.StLouis : WorkArrangement.Other),
    };

    [GeneratedRegex(@"\b(?:the\s+)?remote ask\b[^.;|]*", RegexOptions.IgnoreCase)]
    private static partial Regex RemoteAsk();

    [GeneratedRegex(@"\b(?:not|no|non)[\s-]remote\b|\bremote\s+(?:is\s+)?(?:not|never)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NotRemote();

    // The St. Louis area the picker reads (JobsGates), beside "hybrid", in one clause.
    [GeneratedRegex(@"(?:\b(?:st\.? ?louis|saint louis|stl|clayton|chesterfield|creve coeur|maryland heights|town and country|st\.? charles)\b|\b63\d{3}\b)[^.;|]*\bhybrid\b[^.;|]*|\bhybrid\b[^.;|]*(?:\b(?:st\.? ?louis|saint louis|stl|clayton|chesterfield|creve coeur|maryland heights|town and country|st\.? charles)\b|\b63\d{3}\b)[^.;|]*", RegexOptions.IgnoreCase)]
    private static partial Regex StLouisHybrid();

    [GeneratedRegex(@"\b(?:[2-5]|two|three|four|five)(?:\s*(?:-|to)\s*(?:[2-5]|two|three|four|five))?\s+days?\b", RegexOptions.IgnoreCase)]
    private static partial Regex MoreThanOneDay();

    [GeneratedRegex(@"\b(?:[Hh]iring manager|[Rr]eports (?:up )?to)\b(?:[^.;(]|\([^)]*\)|\.(?=\S))*")]
    private static partial Regex ManagerLine();

    [GeneratedRegex(@"\bremote\b", RegexOptions.IgnoreCase)]
    private static partial Regex RemoteWord();

    [GeneratedRegex(@"\b(?:hybrid|onsite|on-site|in-office|in office)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OfficeWord();

    [GeneratedRegex(@"(?m)^\d+\.\s+(?<company>[^|]+)\|(?<role>[^|]+)\|.*\|\s*(?<link>https://\S+)\s*$")]
    private static partial Regex LeadLine();

    [GeneratedRegex(@"(?m)^\d+\.\s.*$")]
    private static partial Regex NumberedLine();

    [GeneratedRegex(@"account wall|workday|successfactors|icims|taleo", RegexOptions.IgnoreCase)]
    private static partial Regex Wall();

    [GeneratedRegex(@"^https://(www\.linkedin\.com/jobs/view/|job-boards(\.eu)?\.greenhouse\.io/|boards(\.eu)?\.greenhouse\.io/|jobs\.lever\.co/|jobs\.ashbyhq\.com/)", RegexOptions.IgnoreCase)]
    private static partial Regex NoAccountForm();
}
