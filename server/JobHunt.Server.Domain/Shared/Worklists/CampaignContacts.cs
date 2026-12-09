using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>A sent invite's seat read, handed to leaders.py confirm: the profile read live today is the seat's source.</summary>
/// <param name="Profile">The profile's address as the lane read it.</param>
/// <param name="Day">The Central day of the read.</param>
/// <param name="Person">The person as the profile shows the name.</param>
/// <param name="Company">The company the row named.</param>
/// <param name="Moved">True when the profile showed another current employer.</param>
public sealed record SeatRead(string Profile, DateOnly Day, string Person, string Company, bool Moved)
{
    /// <summary>The line the DONE note carries: seat_read=&lt;profile&gt;|&lt;yyyy-MM-dd&gt;, or moved.</summary>
    public string Mark => Moved ? "moved" : string.Create(CultureInfo.InvariantCulture, $"seat_read={Profile}|{Day:yyyy-MM-dd}");
}

/// <summary>
/// The campaign's decision makers (RULE 25 as amended for them): the people the leaders lane found for a posting,
/// applied or not. Three files name them, all on the share: the leaders lane's feed blocks
/// (staging/apply-&lt;day&gt;-leaders/OUTREACH-DRAFTS.md, a "## &lt;Company&gt; - &lt;Name&gt;, &lt;Title&gt;" heading each), the
/// week's Track A rows written by a leaders lane (Lane "leaders" or "leaders-&lt;day&gt;"), and the posted-contacts files of
/// postings with no application behind them (nightly/posted-contacts-&lt;day&gt;.tsv: the seventeen Track A columns, then
/// Lane, FirstSeen and FirstTouch). Their invites go right after the paired rows and ahead of every other cold invite; no
/// ceiling moves. When the browser is down, today's posted rows with an address are written again with FirstTouch
/// "email", so the 08:00 pass sends the Day 2 email without a Day 0.
/// </summary>
public static partial class CampaignContacts
{
    /// <summary>How many days of the three files are read.</summary>
    public const int Days = 7;

    /// <summary>
    /// The posted-contacts file's columns. A row may carry four more after them, read by place: the seat read leaders.py confirm
    /// writes (SeatSource, SeatDate), then the two phrases the posting asks for (AskFor1, AskFor2, the Function's TrackAContacts.AskForCell)
    /// that its fit line is built from.
    /// </summary>
    public static readonly IReadOnlyList<string> Columns =
    [
        "Company", "CompanyKey", "RoleTitle", "PostingUrl", "FirstName", "ContactName", "ContactTitle", "NamePage", "ContactEmail",
        "EmailSource", "RefCode", "ResumeLink", "SiteLink", "GitHubLink", "LinkedInLink", "AboutLink", "ProofKey", "Lane", "FirstSeen", "FirstTouch",
    ];

    /// <summary>The FirstTouch word for a person whose first touch is the email.</summary>
    public const string Email = "email";

    private const int RoleCell = 2;
    private const int PostingCell = 3;
    private const int Name = 5;
    private const int Address = 8;
    private const int LaneCell = 17;
    private const int Touch = 19;

    /// <summary>The posted-contacts file for a day.</summary>
    /// <param name="day">The Central day.</param>
    public static string PostedFile(DateOnly day) => string.Create(CultureInfo.InvariantCulture, $"nightly/posted-contacts-{day:yyyy-MM-dd}.tsv");

    /// <summary>The week's Track A file for a day.</summary>
    /// <param name="day">The Central day.</param>
    public static string TrackAFile(DateOnly day) => string.Create(CultureInfo.InvariantCulture, $"nightly/track-a-contacts-{day:yyyy-MM-dd}.tsv");

    /// <summary>The leaders lane's feed file for a day.</summary>
    /// <param name="day">The Central day.</param>
    public static string FeedFile(DateOnly day) => string.Create(CultureInfo.InvariantCulture, $"staging/apply-{day:yyyy-MM-dd}-leaders/OUTREACH-DRAFTS.md");

    /// <summary>A name as the files are compared: lower case, one space between words.</summary>
    /// <param name="name">The name.</param>
    public static string Key(string name) => string.Join(' ', name.ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The people the three files name, by <see cref="Key"/>.</summary>
    /// <param name="feeds">The leaders lane's OUTREACH-DRAFTS.md texts.</param>
    /// <param name="trackA">The week's Track A texts.</param>
    /// <param name="posted">The week's posted-contacts texts.</param>
    public static IReadOnlySet<string> People(IEnumerable<string> feeds, IEnumerable<string> trackA, IEnumerable<string> posted)
    {
        var people = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match heading in feeds.SelectMany(text => Heading().Matches(text)))
        {
            people.Add(Key(heading.Groups["name"].Value));
        }
        foreach (string[] row in trackA.SelectMany(Rows).Where(row => row.Length > LaneCell && row[LaneCell].StartsWith("leaders", StringComparison.Ordinal)))
        {
            people.Add(Key(row[Name]));
        }
        foreach (string[] row in posted.SelectMany(Rows))
        {
            people.Add(Key(row[Name]));
        }
        people.Remove(string.Empty);
        return people;
    }

    /// <summary>
    /// The posting each campaign person was found for, by <see cref="Key"/>: the RoleTitle cell of a posted-contacts row or a
    /// leaders-lane Track A row, else the "- Role:" line under the person's feed block heading, each with the posting link
    /// beside it (the PostingUrl cell, or the link on the "- Role:" line; empty when the line says "posting not read"). The
    /// first a person is named in wins, so the texts go newest day first, and the posted and Track A rows before the feed blocks.
    /// </summary>
    /// <param name="feeds">The leaders lane's OUTREACH-DRAFTS.md texts.</param>
    /// <param name="trackA">The week's Track A texts.</param>
    /// <param name="posted">The week's posted-contacts texts.</param>
    public static IReadOnlyDictionary<string, CampaignRole> Roles(IEnumerable<string> feeds, IEnumerable<string> trackA, IEnumerable<string> posted)
    {
        var roles = new Dictionary<string, CampaignRole>(StringComparer.Ordinal);
        foreach (string[] row in posted.SelectMany(Rows).Concat(trackA.SelectMany(Rows).Where(row => row.Length > LaneCell && row[LaneCell].StartsWith("leaders", StringComparison.Ordinal))))
        {
            if (row[RoleCell].Length > 0 && Key(row[Name]).Length > 0)
            {
                roles.TryAdd(Key(row[Name]), new CampaignRole(row[0], row[RoleCell], row[PostingCell]));
            }
        }
        foreach (Match block in feeds.SelectMany(text => FeedRole().Matches(text.Replace("\r", string.Empty, StringComparison.Ordinal))))
        {
            roles.TryAdd(Key(block.Groups["name"].Value), new CampaignRole(block.Groups["company"].Value.Trim(), block.Groups["role"].Value.Trim(), block.Groups["url"].Value));
        }
        roles.Remove(string.Empty);
        return roles;
    }

    /// <summary>
    /// The invite blocks with the campaign's after the paired ones: a block at a company with an application of the week
    /// keeps its place at the top (Pairing.Rank's order), then the blocks naming a campaign person, then the rest, each
    /// group in the order it came.
    /// </summary>
    /// <param name="ranked">The blocks in Pairing.Rank's order.</param>
    /// <param name="applications">The week's applications.</param>
    /// <param name="people">The campaign's people.</param>
    /// <param name="today">The Central day.</param>
    public static IReadOnlyList<QueueBlock> Order(IReadOnlyList<QueueBlock> ranked, IReadOnlyList<SentApplication> applications, IReadOnlySet<string> people, DateOnly today) =>
        [.. ranked.Select((block, index) => (block, index))
            .OrderBy(item => Pairing.For(applications, item.block.Company, item.block.Posting, today) is not null ? 0 : people.Contains(Key(item.block.Person)) ? 1 : 2)
            .ThenBy(item => item.index)
            .Select(item => item.block)];

    /// <summary>
    /// The lines to append to today's posted-contacts file when the browser is down: each of today's rows whose first touch
    /// is LinkedIn and that has an address, written again with FirstTouch "email" and every cell after it kept, once a person.
    /// </summary>
    /// <param name="today">Today's posted-contacts text, or empty.</param>
    public static IReadOnlyList<string> EmailFirst(string today)
    {
        var rows = Rows(today).ToList();
        var already = rows.Where(row => row.Length > Touch && row[Touch] == Email).Select(row => Key(row[Name])).ToHashSet(StringComparer.Ordinal);
        var lines = new List<string>();
        foreach (string[] row in rows.Where(row => row.Length > Touch && row[Touch] != Email && row[Address].Contains('@', StringComparison.Ordinal)))
        {
            if (already.Add(Key(row[Name])))
            {
                // The cells after FirstTouch (the seat read, the fit line's two phrases) go with the row.
                lines.Add(string.Join('\t', row[..Touch].Append(Email).Concat(row[(Touch + 1)..])));
            }
        }
        return lines;
    }

    /// <summary>The header line of a new posted-contacts file.</summary>
    public static string Header => string.Join('\t', Columns);

    /// <summary>The data rows of a tab-separated contacts file, header and blank lines left out.</summary>
    /// <param name="text">The file's text.</param>
    public static IEnumerable<string[]> Rows(string text) =>
        text.Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n')
            .Where(line => line.Trim().Length > 0 && !line.StartsWith("Company\t", StringComparison.Ordinal))
            .Select(line => line.Split('\t').Select(cell => cell.Trim()).ToArray())
            .Where(cells => cells.Length > Address);

    [GeneratedRegex(@"^## .+? - (?<name>[^,\n]+),", RegexOptions.Multiline)]
    private static partial Regex Heading();

    [GeneratedRegex(@"^## (?<company>.+?) - (?<name>[^,\n]+),[^\n]*\n(?:- (?!Role:)[^\n]*\n)*?- Role: (?<role>[^\n]+?), (?:(?<url>https?://\S+)|posting not read); applications", RegexOptions.Multiline)]
    private static partial Regex FeedRole();
}

/// <summary>The posting a campaign person was found for.</summary>
/// <param name="Company">The company the row or block named.</param>
/// <param name="Role">The posting's own title as the row or block wrote it.</param>
/// <param name="Posting">The posting's link as the row or block wrote it, or empty.</param>
public sealed record CampaignRole(string Company, string Role, string Posting = "");
