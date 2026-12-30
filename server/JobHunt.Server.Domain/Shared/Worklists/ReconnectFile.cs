using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>One eligible person of the reconnect file, as J:\dispatch\reconnect\reconnect.py judged them.</summary>
/// <param name="Person">The person's full name as the search card shows it.</param>
/// <param name="Profile">The profile address, https://www.linkedin.com/in/&lt;name&gt;/.</param>
/// <param name="Title">The title the card ties to the company.</param>
/// <param name="Company">The company, as the tracker or the list names it.</param>
/// <param name="Why">Why the company is a target ("applied 12/08 (Count 4336)", "on the research list").</param>
/// <param name="Source">applied, signal, research or network.</param>
/// <param name="Role">The posting title of the newest application at the company, empty when none was read.</param>
/// <param name="Rank">1 an engineering manager or director, 2 a VP or head, 3 a CTO, 4 a staff or principal engineer, 5 a technical recruiter.</param>
/// <remarks>A network row (an engineering leader among his connections at any company) is read at rank 1 to 3, and at rank 4 (a staff
/// engineer or architect, the peers) only when the caller reads the peers.</remarks>
public sealed record ReconnectPerson(string Person, string Profile, string Title, string Company, string Why, string Source, string Role, int Rank);

/// <summary>
/// The reconnect source of the 06:00 messages run, which runs until Steve stops it: an existing 1st-degree connection at a company he applied to in the last 60 days, or one
/// on hiring-signal.tsv or the research list, whom no lane has touched, gets SAMPLE 73 with "Good to reconnect." as its opener
/// (writing-samples.md, SAMPLE 73, RECONNECT VARIANT). The people come from nightly/reconnect-candidates.tsv, written by the box's
/// nightly read; this side picks at most <see cref="MostADay"/> a day, every day of the week, one a company, the applied companies first and the person
/// closest to the hiring manager first, and only while dispatch/SWITCHES.md carries the line "reconnect: on". Each row's tracker
/// row ends on <see cref="Mark"/>, so the source is countable apart from the accept follow-ups, and a company with such a row in
/// the last <see cref="QuietDays"/> days gets no second person. The network source, with the same approved wording,
/// adds engineering leaders among his connections at any company: read only while the file also carries "reconnect-network: on",
/// sent last inside the same <see cref="MostADay"/>, always Version A. The peers:
/// network rows at rank 4, staff-level software engineers and software, solutions, application, cloud, platform or enterprise
/// architects, read only while the file also carries "reconnect-peers: on", after the leaders inside the same three, the same text.
/// </summary>
public static partial class ReconnectFile
{
    /// <summary>The candidates file on the share.</summary>
    public const string Path = "nightly/reconnect-candidates.tsv";

    /// <summary>The switch file: one line "reconnect: on" turns the source on, anything else leaves it off.</summary>
    public const string SwitchPath = "dispatch/SWITCHES.md";

    /// <summary>The most reconnect messages a day, Saturday and Sunday included (three, after the accept follow-ups).</summary>
    public const int MostADay = 3;

    /// <summary>One person a company in this many days (the RULE 25 spirit).</summary>
    public const int QuietDays = 30;

    /// <summary>The source of a row found by title among his connections at any company.</summary>
    public const string Network = "network";

    /// <summary>The rank of a peer: a network row's staff engineer or architect, picked after the leaders (ranks 1 to 3).</summary>
    public const int PeerRank = 4;

    /// <summary>
    /// The former employers this note may reach (Hunter Engineering and Payless are allowed); the messages gate refuses every
    /// other former employer for it, and reconnect.py leaves Storee, Conway, Cass and State of Missouri out. Without this the gate
    /// refused a Hunter Engineering connection, the only eligible person, and the 06:00 run had nothing to send.
    /// </summary>
    public static readonly IReadOnlyList<string> FormerAllowed = ["Hunter Engineering", "Payless"];

    /// <summary>The marker a reconnect row's tracker row ends on.</summary>
    public const string Mark = " | RECONNECT";

    /// <summary>The opener Steve approved for this source, in place of "Thanks for connecting; I appreciate it."</summary>
    public const string Opener = "Good to reconnect.";

    /// <summary>True when the switch file turns the source on.</summary>
    /// <param name="switches">SWITCHES.md's text, or null when it is missing.</param>
    public static bool On(string? switches) => SwitchLine().Match(switches ?? string.Empty) is { Success: true } line && line.Groups["value"].Value.Equals("on", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when the switch file also turns the network rows on ("reconnect-network: on"); "reconnect: off" still stops them.</summary>
    /// <param name="switches">SWITCHES.md's text, or null when it is missing.</param>
    public static bool NetworkOn(string? switches) => NetworkSwitchLine().Match(switches ?? string.Empty) is { Success: true } line && line.Groups["value"].Value.Equals("on", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True when the switch file also turns the peers on ("reconnect-peers: on"); "reconnect-network: off" or "reconnect: off" still stops them.
    /// </summary>
    /// <param name="switches">SWITCHES.md's text, or null when it is missing.</param>
    public static bool PeersOn(string? switches) => On(switches) && NetworkOn(switches)
        && PeersSwitchLine().Match(switches ?? string.Empty) is { Success: true } line && line.Groups["value"].Value.Equals("on", StringComparison.OrdinalIgnoreCase);

    /// <summary>The eligible people of the file, read by its header; a file with no Person or Status column reads as nobody, and a network row ranked past 3 is not read.</summary>
    /// <param name="tsv">The file's text.</param>
    public static IReadOnlyList<ReconnectPerson> Parse(string? tsv) => Parse(tsv, peers: false);

    /// <summary>The eligible people of the file; a network row ranked past 3 is read only at <see cref="PeerRank"/> and only with <paramref name="peers"/>.</summary>
    /// <param name="tsv">The file's text.</param>
    /// <param name="peers">True to read the peers (the switch file says "reconnect-peers: on").</param>
    public static IReadOnlyList<ReconnectPerson> Parse(string? tsv, bool peers)
    {
        string[] lines = (tsv ?? string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal).TrimStart('\uFEFF').Split('\n');
        string[] header = [.. lines[0].Split('\t').Select(cell => cell.Trim())];
        if (Array.IndexOf(header, "Person") < 0 || Array.IndexOf(header, "Status") < 0)
        {
            return [];
        }
        string Cell(string[] cells, string column) => Array.IndexOf(header, column) is int at and >= 0 && at < cells.Length ? cells[at].Trim() : string.Empty;
        return [.. lines.Skip(1).Select(line => line.Split('\t'))
            .Where(cells => Cell(cells, "Status") == "eligible" && Cell(cells, "Person").Length > 0 && Cell(cells, "Profile").StartsWith("https://www.linkedin.com/in/", StringComparison.Ordinal))
            .Select(cells => new ReconnectPerson(Cell(cells, "Person"), Cell(cells, "Profile"), Cell(cells, "Title"), Cell(cells, "Company"), Cell(cells, "Why"), Cell(cells, "Source"),
                Cell(cells, "Role"), int.TryParse(Cell(cells, "Rank"), NumberStyles.None, CultureInfo.InvariantCulture, out int rank) && rank > 0 ? rank : 9))
            .Where(person => person.Source != Network || person.Rank <= 3 || (peers && person.Rank == PeerRank))];
    }

    /// <summary>
    /// The day's picks: applied companies first, then hiring-signal, then research, then network; in a source the lowest rank; one a company;
    /// a person the gate refuses is passed over for the next one; at most <paramref name="most"/>.
    /// </summary>
    /// <param name="people">The file's eligible people.</param>
    /// <param name="refuse">Why a person may not get one today, or null.</param>
    /// <param name="most">The most to pick.</param>
    public static IReadOnlyList<ReconnectPerson> Pick(IReadOnlyList<ReconnectPerson> people, Func<ReconnectPerson, string?> refuse, int most = MostADay)
    {
        var picked = new List<ReconnectPerson>();
        foreach (ReconnectPerson person in people.OrderBy(p => SourceOrder(p.Source)).ThenBy(p => p.Rank).ThenBy(p => p.Company, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Person, StringComparer.Ordinal))
        {
            if (picked.Count >= most)
            {
                break;
            }
            if (picked.Any(p => ApplicationCap.Same(p.Company, person.Company)) || refuse(person) is not null)
            {
                continue;
            }
            picked.Add(person);
        }
        return picked;
    }

    /// <summary>
    /// Why a company may not get a reconnect today: a tracker row ending on <see cref="Mark"/> at the company in the last
    /// <see cref="QuietDays"/> days. Null when none.
    /// </summary>
    /// <param name="company">The company.</param>
    /// <param name="rows">Tracker rows, seven cells each.</param>
    /// <param name="day">The Central day.</param>
    public static string? Recent(string company, IReadOnlyList<string[]> rows, DateOnly day) =>
        rows.FirstOrDefault(row => row.Length >= 7 && row[6].Contains(Mark.Trim(), StringComparison.Ordinal) && ApplicationCap.Same(row[2], company)
            && TrackerKinds.Day(row) is { } at && day.DayNumber - at.DayNumber is >= 0 and < QuietDays) is { } hit
            ? $"a reconnect went to {company} within {QuietDays} days (Count {hit[0].Trim()})"
            : null;

    /// <summary>True when the person's message is Version B: an applied company with the posting's title read.</summary>
    /// <param name="person">The person.</param>
    public static bool Applied(ReconnectPerson person) => person.Source == "applied" && person.Role.Length > 0;

    /// <summary>
    /// SAMPLE 73, RECONNECT VARIANT: Version B (as amended 12/9, the fit line by FitLine's fallback for no posting text) for an
    /// applied company (the title led by Remote, <see cref="Titled"/>), else Version A (as amended 12/3, one link), with "Good to reconnect." for "Thanks for connecting; I
    /// appreciate it." and the code left for the program.
    /// </summary>
    /// <param name="person">The person.</param>
    public static string Text(ReconnectPerson person)
    {
        string first = person.Person.Trim().Split(' ')[0];
        const string Proof = "I am a Lead / Staff .NET Engineer; I consolidated four apps onto one .NET platform on Azure and cut release cycle time 50%.";
        const string Link = "https://theyard.stevenstout.biz/?view=review&r=[code]";
        return Applied(person)
            ? $"{first},\n\n{Opener} I recently applied for the {Titled(person.Role)} role on your team. I wanted to put a person behind the application.\n\n{Fit(person.Role)}\n\n"
                + $"Built with AI, gated so quality never slides. Check my work in two minutes:\n\n{Link}\n\n{Proof}\n\n"
                + "I would value any advice, assistance or connections you may be able to share.\n\nThanks,\nSteve\n"
            : $"{first},\n\n{Opener}\n\nI build with AI and gate it so quality never slides. You can check my work in two minutes:\n\n{Link}\n\n{Proof}\n\n"
                + "What is the biggest problem your team is stuck on right now that nobody has been hired to fix yet?\n\nThanks,\nSteve\n";
    }

    /// <summary>
    /// The fit line with no posting text read (SAMPLE 73 as amended 12/9, the fallback by the proof key): a role that leads people
    /// takes the leadership clause, any other the AI default.
    /// </summary>
    /// <param name="role">The posting title.</param>
    public static string Fit(string role) => Leads().IsMatch(role) ? "At Storee, I led a four-person team." : "I was Lead Software Engineer at Storee.";

    /// <summary>The title as the message names it: Remote leads it, as check_draft.py's TITLE WITHOUT REMOTE asks ("We lead with what we expect and deserve").</summary>
    /// <param name="role">The posting title.</param>
    public static string Titled(string role) => role.Trim().StartsWith("Remote", StringComparison.OrdinalIgnoreCase) ? role.Trim() : "Remote " + role.Trim();

    /// <summary>The row's source line for the worklist and the tracker.</summary>
    /// <param name="person">The person.</param>
    public static string Source(ReconnectPerson person) => $"{Path}, reconnect {(person.Source == Network ? Network : Applied(person) ? "B" : "A")}: {person.Title} at {person.Company}, {person.Why}";

    private static int SourceOrder(string source) => source switch { "applied" => 0, "signal" => 1, "research" => 2, Network => 3, _ => 4 };

    [GeneratedRegex(@"^reconnect:\s*(?<value>\w+)", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex SwitchLine();

    [GeneratedRegex(@"^reconnect-network:\s*(?<value>\w+)", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex NetworkSwitchLine();

    [GeneratedRegex(@"^reconnect-peers:\s*(?<value>\w+)", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex PeersSwitchLine();

    [GeneratedRegex(@"\b(manager|director|head|vp|vice president|lead|leader|cto|chief)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Leads();
}
