using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Campaign;

/// <summary>
/// The named people the night's jobs lane found for its ready roles, one tab-separated file a night
/// (nightly/track-a-contacts-&lt;date&gt;.tsv): the company and its registrable domain, the role and its posting, the
/// person named on a public page with that page, an address only when a page showed that exact address, and the
/// tagged code and links make_ref.py minted for the email. A row that does not read whole is skipped and counted.
/// </summary>
public static partial class TrackAContacts
{
    /// <summary>
    /// The columns, in order. Blog and Recommendations have none: the night's jobs lane and leaders.py write these
    /// seventeen, so the two links are made from the RefCode cell as the row is read.
    /// </summary>
    public static readonly IReadOnlyList<string> Columns = ["Company", "CompanyKey", "RoleTitle", "PostingUrl", "FirstName", "ContactName", "ContactTitle", "NamePage", "ContactEmail", "EmailSource", "RefCode", "ResumeLink", "SiteLink", "GitHubLink", "LinkedInLink", "AboutLink", "ProofKey"];

    /// <summary>
    /// The one cell a row may carry after the seventeen: the lane that wrote it. The leaders lane writes its name there
    /// (leaders.py add), so the send can tell its leader one level above the seat from the jobs lane's person; a row
    /// without it reads as before.
    /// </summary>
    public const string LaneColumn = "Lane";

    /// <summary>
    /// The place of AskFor1, AskFor2 after it: the two phrases the lead run read in the posting, for the fit line (FitLine).
    /// They follow every cell a row may already carry, by place, as every reader takes them: Lane, a posted row's FirstSeen and
    /// FirstTouch (PostedContacts.More) and the seat read leaders.py confirm writes (SeatSource, SeatDate). A row without
    /// them reads blank, and blank renders the fallback line.
    /// </summary>
    public const int AskForCell = 22;

    /// <summary>The file for a Central day.</summary>
    public static string File(DateOnly day) => $"nightly/track-a-contacts-{day:yyyy-MM-dd}.tsv";

    /// <summary>The rows that read whole, and how many did not.</summary>
    public static (IReadOnlyList<TrackAContact> Rows, int Unread) Parse(string text)
    {
        var rows = new List<TrackAContact>();
        int unread = 0;
        foreach (string raw in (text ?? string.Empty).Replace("\r", "", StringComparison.Ordinal).Split('\n'))
        {
            if (raw.Trim().Length == 0 || raw.StartsWith("Company\t", StringComparison.Ordinal))
            {
                continue;
            }
            string[] c = raw.Split('\t').Select(cell => cell.Trim()).ToArray();
            if (c.Length < Columns.Count || c[0].Length == 0 || !Key().IsMatch(c[1]) || c[4].Length == 0 || c[5].Length == 0 || !c[7].StartsWith("https://", StringComparison.Ordinal))
            {
                unread++;
                continue;
            }
            string? Cell(int i) => c[i].Length == 0 ? null : c[i];
            rows.Add(new TrackAContact(c[0], c[1].ToLowerInvariant(), Cell(2), Cell(3), c[4], c[5], c[6], c[7], Cell(8), Cell(9), Cell(10),
                Cell(12) is null || Cell(10) is null ? null : new SpoolLinks(c[11], c[12], c[13], c[14], c[15], SpoolLinks.BlogFor(c[10]), SpoolLinks.RecommendationsFor(c[10])), Cell(16))
            {
                Lane = c.Length > Columns.Count ? Cell(Columns.Count) : null,
                AskFor1 = c.Length > AskForCell ? Cell(AskForCell) : null,
                AskFor2 = c.Length > AskForCell + 1 ? Cell(AskForCell + 1) : null,
            });
        }
        return (rows, unread);
    }

    /// <summary>
    /// Whether an address is a shared mailbox and not a person's: info@, contact@, careers@ and the other boxes the lead
    /// run may write for Track B. A Track A email follows an application to the person who would hire, so a shared box
    /// is never its address.
    /// </summary>
    public static bool IsGeneralMailbox(string? address) =>
        address is { } a && a.IndexOf('@', StringComparison.Ordinal) is int at and > 0 && General().IsMatch(a[..at]);

    /// <summary>
    /// The shared boxes' local parts, '|' between them: the ones the lead run wrote and the campaign sent to under a
    /// leader's name (press, media, talentacquisition and the rest), read by <see cref="IsGeneralMailbox"/> and, with
    /// commas, by the finder's SQL, so the two can never disagree.
    /// </summary>
    public const string GeneralBoxes = "info|contact|contactus|hello|careers|jobs|talent|recruiting|recruitment|hr|information|press|pr|media|team|admin|office|support|sales|help"
        + "|talentacquisition|recruiters|communications|mediarelations|publicrelations|public.relations|news|connect|marketing|hiring";

    [GeneratedRegex(@"^[a-z0-9]([a-z0-9-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+$", RegexOptions.IgnoreCase)]
    private static partial Regex Key();

    [GeneratedRegex("^(" + GeneralBoxes + ")$", RegexOptions.IgnoreCase)]
    private static partial Regex General();
}

/// <summary>One named person for a ready role.</summary>
/// <param name="Company">The company as the posting names it.</param>
/// <param name="CompanyKey">Its registrable domain.</param>
/// <param name="RoleTitle">The role.</param>
/// <param name="PostingUrl">The posting.</param>
/// <param name="FirstName">The first name as the person uses it.</param>
/// <param name="ContactName">The full name.</param>
/// <param name="ContactTitle">The title as the page writes it.</param>
/// <param name="NamePage">The public page that named the person.</param>
/// <param name="ContactEmail">The address a public page showed, or null.</param>
/// <param name="EmailSource">That page, or null.</param>
/// <param name="RefCode">The tagged code make_ref.py minted, or null.</param>
/// <param name="Links">The tagged links, Blog and Recommendations made from the code, or null.</param>
/// <param name="ProofKey">reliability, platform, leadership or ai, or null.</param>
public sealed record TrackAContact(string Company, string CompanyKey, string? RoleTitle, string? PostingUrl, string FirstName, string ContactName, string ContactTitle,
    string NamePage, string? ContactEmail, string? EmailSource, string? RefCode, SpoolLinks? Links, string? ProofKey)
{
    /// <summary>The lane that wrote the row, from its Lane cell, or null when the row has none.</summary>
    public string? Lane { get; init; }

    /// <summary>The first phrase the posting asks for, as the lead run read it, or null.</summary>
    public string? AskFor1 { get; init; }

    /// <summary>The second phrase, or null.</summary>
    public string? AskFor2 { get; init; }
}
