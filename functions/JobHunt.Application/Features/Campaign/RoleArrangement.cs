using JobHunt.Domain.Shared.Postings;

namespace JobHunt.Application.Features.Campaign;

/// <summary>What a role's lead was read as: fully remote or not, and the reading it came from (shown by the dry render).</summary>
/// <param name="Remote">True only when a reading says fully remote.</param>
/// <param name="From">The reading: the JOBS file's ARR token, the candidates file's Remote cell, the posting's own field, or unknown.</param>
public sealed record RoleRead(bool Remote, string From)
{
    /// <summary>No reading names the role's arrangement: not remote.</summary>
    public static RoleRead Unknown { get; } = new(false, "unknown");
}

/// <summary>
/// A role's arrangement for the campaign's email (ADR-118, the addendum "Remote only for a remote role"): a role is
/// remote only when something says so, read in the order of trust the 6 AM apply list reads it (ArrangementRead): the
/// ARR: token in a JOBS-&lt;day&gt;.md row for the same address, else the candidates file's Remote cell for it, else the
/// posting's own workplace field or location as the board scan stored it (IPostingTexts.StancesAsync). Unknown is not
/// remote. Read once a pass for the leads whose first email is still to go, over the Track A window's days, newest first.
/// </summary>
public static class RoleArrangement
{
    /// <summary>The share's JOBS file for a Central day, from its root.</summary>
    /// <param name="day">The Central day.</param>
    public static string JobsFile(DateOnly day) => $"JOBS-{day:yyyy-MM-dd}.md";

    /// <summary>The picker's candidates file for a Central day.</summary>
    /// <param name="day">The Central day.</param>
    public static string CandidatesFile(DateOnly day) => $"nightly/jobs-candidates-{day:yyyy-MM-dd}.tsv";

    /// <summary>Every table row's ARR: token in a JOBS file, by ArrangementRead.Key of the row's first address; the first row for an address wins.</summary>
    /// <param name="markdown">The JOBS file's text.</param>
    public static IReadOnlyDictionary<string, int> Tokens(string markdown)
    {
        var tokens = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string line in markdown.Replace("\r", string.Empty).Split('\n').Where(l => l.TrimStart().StartsWith('|')))
        {
            string? link = line.Split('|').Select(cell => cell.Trim()).FirstOrDefault(cell => cell.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !cell.Contains(' ', StringComparison.Ordinal));
            if (link is not null && ArrangementRead.Token(line) is { } group)
            {
                tokens.TryAdd(ArrangementRead.Key(link), group);
            }
        }
        return tokens;
    }

    /// <summary>
    /// Whether the share's readings may name an address's posting: one with no query, or a Greenhouse embed form, whose
    /// key keeps its for= and token= (ArrangementRead.Key). Any other address with a query (an ADP form's jobId=, a careers
    /// page's gh_jid=) can share its path with another posting, so only the posting's own stored field reads it, by the
    /// whole address: two postings never read as each other, and the one left unread is unknown, not remote.
    /// </summary>
    /// <param name="url">The lead's posting address.</param>
    public static bool ByPath(string url) => url.IndexOfAny(['?', '#']) < 0 || ArrangementRead.Key(url).Contains("?for=", StringComparison.Ordinal);

    /// <summary>What the board scan's stored workplace field says, as a read; "Unknown" or anything else gives none.</summary>
    /// <param name="stance">The stored RemoteStance: Remote, Hybrid, Onsite or Unknown.</param>
    public static RoleRead? Stance(string? stance) => stance switch
    {
        "Remote" => new RoleRead(true, "posting field: Remote"),
        "Hybrid" or "Onsite" => new RoleRead(false, "posting field: " + stance),
        _ => null,
    };

    /// <summary>
    /// The open leads, each Track A lead whose first email is still to go given its read (every other lead keeps none, which
    /// reads as not remote and changes nothing: no other template names an arrangement). The store gives a lead no read, so
    /// every one is read here; a lead handed in with one already keeps it.
    /// </summary>
    /// <param name="store">The share.</param>
    /// <param name="postings">The stored postings, for their workplace field; null reads none.</param>
    /// <param name="open">The open leads.</param>
    /// <param name="today">The Central day.</param>
    /// <param name="ct">Cancellation.</param>
    public static async Task<IReadOnlyList<LeadRecord>> ReadAsync(IShareReader store, IPostingTexts? postings, IReadOnlyList<LeadRecord> open, DateOnly today, CancellationToken ct)
    {
        var urls = open.Where(l => l.Track == 'A' && l.Touches == 0 && l.PostingUrl is { Length: > 0 }).Select(l => l.PostingUrl!).Distinct(StringComparer.Ordinal).ToList();
        if (urls.Count == 0)
        {
            return open;
        }
        var wanted = urls.Where(ByPath).Select(ArrangementRead.Key).ToHashSet(StringComparer.Ordinal);
        var reads = new Dictionary<string, RoleRead>(StringComparer.Ordinal);
        await ReadFilesAsync(store, today, wanted, reads, JobsFile, Tokens, "ARR token", ct);
        await ReadFilesAsync(store, today, wanted, reads, CandidatesFile, ArrangementRead.Candidates, "candidates Remote cell", ct);
        var left = urls.Where(u => !ByPath(u) || !reads.ContainsKey(ArrangementRead.Key(u))).ToList();
        if (postings is not null && left.Count > 0)
        {
            foreach (var (url, stance) in await postings.StancesAsync(left, ct))
            {
                if (Stance(stance) is { } read)
                {
                    reads.TryAdd(Lookup(url), read);
                }
            }
        }
        return [.. open.Select(l => l.Track == 'A' && l.Touches == 0 && l.PostingUrl is { Length: > 0 } url
            ? l with { Arrangement = l.Arrangement ?? reads.GetValueOrDefault(Lookup(url), RoleRead.Unknown) } : l)];
    }

    // A path-keyed address by its key; any other by its whole address, which no share reading is filed under.
    private static string Lookup(string url) => ByPath(url) ? ArrangementRead.Key(url) : "url:" + url.Trim();

    private static async Task ReadFilesAsync(IShareReader store, DateOnly today, HashSet<string> wanted, Dictionary<string, RoleRead> reads,
        Func<DateOnly, string> file, Func<string, IReadOnlyDictionary<string, int>> parse, string source, CancellationToken ct)
    {
        for (int back = 0; back < TrackAFeed.WindowDays && wanted.Any(k => !reads.ContainsKey(k)); back++)
        {
            string path = file(today.AddDays(-back));
            if (!await store.ExistsAsync(path, ct))
            {
                continue;
            }
            foreach (var (key, group) in parse(TrackerCsvText.Decode(await store.ReadAsync(path, ct))))
            {
                if (wanted.Contains(key) && !reads.ContainsKey(key))
                {
                    reads[key] = new RoleRead(group == WorkArrangement.Remote, $"{source} ({path})");
                }
            }
        }
    }
}
