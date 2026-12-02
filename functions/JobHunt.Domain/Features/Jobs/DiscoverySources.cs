namespace JobHunt.Domain.Features.Jobs;

/// <summary>
/// Where a candidate was first discovered, one fixed value a row, so the Tuesday scorecard can set each source's
/// interview rate beside its benchmark. A posting the scan read from a board a seed brought onto the watchlist (a
/// boards-inbox file whose Source cell names a seed, such as wellfound) carries the seed; any other posting the scan
/// read carries its board's feed; a role read from a page careerpages.tsv names carries employer-page; an alert carries
/// the board that sent it. A source it cannot name reads <see cref="Unknown"/>, never a guess. A seed is never evidence: its board is still read and gated like any other.
/// </summary>
public static class DiscoverySources
{
    /// <summary>The value for a source nothing names.</summary>
    public const string Unknown = "unknown";

    /// <summary>Every value a row may carry, in the scorecard's order.</summary>
    public static readonly IReadOnlyList<string> Values =
    [
        "greenhouse-feed", "lever-feed", "ashby-feed", "employer-page", "linkedin-alert", "indeed-alert", "builtin-alert", "dice-alert",
        "ziprecruiter-alert", "ladders-alert", "lensa-alert", "wellfound", "google-jobs", "recruiter", "referral", "outreach", Unknown,
    ];

    /// <summary>The folder the watchlist's imported boards-inbox files are moved to, each row's Source cell kept as written.</summary>
    public const string SeedFolder = "campaign/boards-inbox/merged";

    /// <summary>The board kinds the scan reads.</summary>
    public static readonly IReadOnlyList<string> Feeds = ["greenhouse", "lever", "ashby"];

    /// <summary>The values a boards-inbox row's Source cell may name to seed its board.</summary>
    public static readonly IReadOnlyList<string> Seeds = ["wellfound", "google-jobs", "recruiter", "referral", "outreach"];

    private static readonly (string Word, string Value)[] Alerts =
    [
        ("linkedin", "linkedin-alert"), ("indeed", "indeed-alert"), ("builtin", "builtin-alert"), ("built in", "builtin-alert"),
        ("dice", "dice-alert"), ("ziprecruiter", "ziprecruiter-alert"), ("ladders", "ladders-alert"), ("lensa", "lensa-alert"),
        ("wellfound", "wellfound"), ("angel.co", "wellfound"), ("angellist", "wellfound"), ("google", "google-jobs"),
    ];

    /// <summary>The boards a seed brought onto the watchlist, keyed on kind and token in lower case, from the boards-inbox files' text.</summary>
    public static IReadOnlyDictionary<(string Kind, string Token), string> SeededBoards(IEnumerable<string> inboxFiles)
    {
        var seeded = new Dictionary<(string, string), string>();
        foreach (string line in inboxFiles.SelectMany(text => (text ?? string.Empty).Split('\n')))
        {
            // CompanyKey, Company, BoardKind, BoardToken, Source: the boards inbox's columns.
            string[] cells = line.Split('\t').Select(c => c.Trim().ToLowerInvariant()).ToArray();
            if (cells.Length >= 5 && Feeds.Contains(cells[2]) && cells[3].Length > 0 && Seeds.Contains(cells[4]))
            {
                seeded.TryAdd((cells[2], cells[3]), cells[4]);
            }
        }
        return seeded;
    }

    /// <summary>The candidate's source: its seed, its board's feed, the alert's board, or unknown.</summary>
    public static string Of(Candidate candidate, IReadOnlyDictionary<(string Kind, string Token), string> seeded)
    {
        if (candidate.Confirmed == "feed")
        {
            string kind = candidate.BoardKind.ToLowerInvariant();
            return seeded.TryGetValue((kind, candidate.BoardToken.ToLowerInvariant()), out var seed) ? seed
                : Feeds.Contains(kind) ? kind + "-feed" : Unknown;
        }
        if (candidate.Confirmed == "page")
        {
            return candidate.BoardKind == CareerPages.Kind ? CareerPages.Kind : Unknown;
        }
        if (candidate.Confirmed == "alert")
        {
            string board = candidate.BoardKind.ToLowerInvariant();
            return Alerts.FirstOrDefault(a => board.Contains(a.Word, StringComparison.Ordinal)).Value ?? Unknown;
        }
        return Unknown;
    }
}
