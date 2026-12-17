namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The daily board scan (ADR-118, Decision 5, and its addendum on the 1 AM scan): once a day, in the 1 o'clock hour
/// Central, one request per company with a public board, keyless JSON. Each company is marked with the newest
/// posting whose title names .NET, which Track B ranks by. With the postings tables present every posting becomes a
/// row keyed by its board and its id: seen again moves LastSeenAt, a changed Title, Level, CompMin, CompMax or
/// RemoteStance writes one change row each, a posting gone from its board is closed, a new one at the same board
/// whose title matches one closed in 30 days within one level is linked as its re-post, and a description is
/// written on first sight or a new hash only. Without the tables the scan marks the companies as before and its
/// line says the postings are blocked. About 2 % of the Function's free grant a month at two hundred companies.
/// The boards are read least recently scanned first and the scan stops starting boards at <see cref="Budget"/>, so
/// a long night ends inside the host's ten minutes; with <see cref="Since"/> set (the carry hours, 2 to 5 AM) it reads only
/// the boards not read since then, so the night reads on from where the 1 AM scan stopped.
/// </summary>
public sealed class BoardScan(ICompanyBook companies, IBoardReader boards, TimeProvider time, IPostingBook? postings = null)
{
    /// <summary>How long the scan keeps starting boards; under the host's ten-minute limit with room for the rest of the hour's work.</summary>
    public TimeSpan Budget { get; init; } = TimeSpan.FromMinutes(8);

    /// <summary>
    /// Null for the 1 AM scan, which reads every board; else the night's start, and the scan reads only the boards not read
    /// since it, and its line opens "&lt;n&gt; of &lt;all&gt; boards unread tonight".
    /// </summary>
    public DateTimeOffset? Since { get; init; }

    /// <summary>The waits before a board's second and third tries after a write that may pass on a later try.</summary>
    public static readonly IReadOnlyList<TimeSpan> Waits = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15)];

    /// <summary>How the scan waits between a board's tries; null waits on the clock.</summary>
    public Func<TimeSpan, CancellationToken, Task>? Wait { get; init; }

    /// <summary>Scans every board once and answers the part's line: counts only.</summary>
    public async Task<string> RunAsync(CancellationToken ct)
    {
        long started = time.GetTimestamp();
        var every = await companies.BoardsAsync(ct);
        IReadOnlyList<BoardCompany> all = Since is { } since ? [.. every.Where(c => c.ScannedAt is not { } at || at < since)] : every;
        bool keep = postings is not null && await postings.ReadyAsync(ct);
        int answered = 0, dotNet = 0, read = 0;
        var tally = new Tally();
        var skipped = new List<string>();
        int left = 0;
        foreach (var company in all)
        {
            if (time.GetElapsedTime(started) >= Budget)
            {
                left++;
                continue;
            }
            var found = await boards.PostingsAsync(company.Kind, company.Token, ct);
            if (found is null)
            {
                tally.Failed++;
                continue;
            }
            answered++;
            read += found.Count;
            var newest = found.Where(p => IsDotNet(p.Title)).OrderByDescending(p => p.Posted ?? DateOnly.MinValue).FirstOrDefault();
            dotNet += found.Count(p => IsDotNet(p.Title));
            var now = time.GetUtcNow();
            bool marked = false;
            string? error = await TriedAsync(async (board, token) =>
            {
                if (!marked)
                {
                    await companies.MarkScannedAsync(company.Id, newest?.Posted ?? (newest is null ? null : DateOnly.FromDateTime(CentralClock.Local(now))), newest?.Title, now, token);
                    marked = true;
                }
                if (keep)
                {
                    await KeepOnceAsync(postings!, now, company, found, board, token);
                }
            }, tally, ex => Transient(postings, ex), Wait ?? Clock(time), ct);
            if (error is not null)
            {
                skipped.Add($"{company.Kind} {company.Token} ({error})");
            }
        }
        string line = (Since is null ? $"{all.Count} boards" : $"{all.Count} of {every.Count} boards unread tonight") + $", {answered} answered, {read} postings, {dotNet} .NET" + (left > 0 ? $", {left} left at the {Budget.TotalMinutes:0}-minute budget" : "");
        return (skipped.Count > 0 && skipped.Count == answered ? "FAILED: every board skipped, " : "") + line + (postings is null ? "" : keep
            ? $", postings_first_seen_24h {tally.FirstSeenDay}, postings_seen {tally.Seen}, postings_new {tally.New}, postings_changed {tally.Changed}, postings_closed {tally.Closed}, postings_failed {tally.Failed}"
            : ", postings blocked: no_postings") + Skipped(skipped);
    }

    /// <summary>
    /// One board's writes, tried up to three times when a write throws an error that may pass on a later try, 5 s then
    /// 15 s apart, each try from what the table holds by then. Null when a try finished, its counts added to
    /// <paramref name="tally"/> (only the try that finishes is counted); else the error's name and the tries spent,
    /// for the scan to skip that one board and go on to the next. An error that would fail the same way is not tried again.
    /// </summary>
    internal static async Task<string?> TriedAsync(Func<Tally, CancellationToken, Task> board, Tally tally, Func<Exception, string?> transient, Func<TimeSpan, CancellationToken, Task> wait, CancellationToken ct)
    {
        for (int tries = 1; ; tries++)
        {
            var counts = new Tally();
            try
            {
                await board(counts, ct);
                tally.Add(counts);
                return null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                string? name = transient(ex);
                if (name is null || tries > Waits.Count)
                {
                    return $"{name ?? ex.GetType().Name}, {tries} {(tries == 1 ? "try" : "tries")}";
                }
                await wait(Waits[tries - 1], ct);
            }
        }
    }

    /// <summary>The book's own answer on whether an error may pass on a later try; with no book, a timeout only.</summary>
    internal static string? Transient(IPostingBook? postings, Exception ex) =>
        postings is null ? (ex is TimeoutException ? nameof(TimeoutException) : null) : postings.Transient(ex);

    /// <summary>A wait on the scan's own clock.</summary>
    internal static Func<TimeSpan, CancellationToken, Task> Clock(TimeProvider time) => (span, ct) => Task.Delay(span, time, ct);

    /// <summary>The line's last part naming every skipped board and its error, or nothing when none was.</summary>
    internal static string Skipped(IReadOnlyList<string> skipped) => skipped.Count == 0 ? "" : $", skipped {skipped.Count}: {string.Join("; ", skipped)}";

    /// <summary>
    /// One board's answer kept as rows: seen again, changed, described, new or closed. The employer pages keep theirs
    /// the same way (CareerPageScan), so a page's role is a posting like any other. A later try (<see cref="TriedAsync"/>)
    /// reads what the table holds by then: a row its first try wrote is described again and counted as new.
    /// </summary>
    internal static async Task KeepOnceAsync(IPostingBook postings, DateTimeOffset now, BoardCompany company, IReadOnlyList<BoardPosting> found, Tally tally, CancellationToken ct)
    {
        var stored = await postings.BoardAsync(company.Kind, company.Token, now - PostingRules.RepostWindow, ct);
        var byId = stored.GroupBy(p => p.PostingId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var unchanged = new List<long>();
        foreach (var board in found.Where(p => p.Id.Length > 0).DistinctBy(p => p.Id))
        {
            var posting = Of(company.Kind, company.Token, board);
            seenIds.Add(posting.PostingId);
            tally.Seen++;
            if (byId.TryGetValue(posting.PostingId, out var known) && known.FirstSeenAt == now)
            {
                // Written by this scan's first try before a write stalled, perhaps without its description.
                await postings.DescribeAsync(known.Key, posting.ContentHash, posting.Text, now, ct);
                tally.New++;
                tally.FirstSeenDay++;
                continue;
            }
            if (known is not null)
            {
                tally.FirstSeenDay += known.FirstSeenAt is { } first && now - first <= TimeSpan.FromHours(24) ? 1 : 0;
                var changes = PostingRules.Changes(known, posting);
                bool described = known.ContentHash != posting.ContentHash;
                if (changes.Count == 0 && !described && known.ClosedAt is null)
                {
                    unchanged.Add(known.Key);
                    continue;
                }
                // The description goes before the row's hash moves, so a stall between the two leaves it to the next try.
                if (described)
                {
                    await postings.DescribeAsync(known.Key, posting.ContentHash, posting.Text, now, ct);
                }
                await postings.UpdateAsync(known.Key, posting, now, ct);
                foreach (var (field, old, value) in changes)
                {
                    await postings.ChangeAsync(known.Key, field, old, value, now, ct);
                }
                tally.Changed += changes.Count > 0 ? 1 : 0;
                continue;
            }
            bool added = await AddNewAsync(postings, company, posting, stored, now, ct);
            tally.New += added ? 1 : 0;
            tally.FirstSeenDay += added ? 1 : 0;
        }
        if (unchanged.Count > 0)
        {
            await postings.SeenAsync(unchanged, now, ct);
        }
        var gone = stored.Where(p => p.ClosedAt is null && !seenIds.Contains(p.PostingId)).Select(p => p.Key).ToList();
        if (gone.Count > 0)
        {
            await postings.CloseAsync(gone, now, ct);
            tally.Closed += gone.Count;
        }
    }

    /// <summary>
    /// A posting the table does not hold, added the one way both scans add one: the row, its description, and its
    /// repost_of note when it replaces one of <paramref name="stored"/> closed in the last 30 days. False, with nothing
    /// written, when another scan wrote the row first.
    /// </summary>
    internal static async Task<bool> AddNewAsync(IPostingBook postings, BoardCompany company, Posting posting, IReadOnlyList<StoredPosting> stored, DateTimeOffset now, CancellationToken ct)
    {
        if (await postings.AddAsync(posting, company.Key, now, ct) is not { } key)
        {
            return false;
        }
        await postings.DescribeAsync(key, posting.ContentHash, posting.Text, now, ct);
        if (PostingRules.RepostOf(posting, stored, now) is { } original)
        {
            await postings.ChangeAsync(key, "repost_of", original.Key.ToString(System.Globalization.CultureInfo.InvariantCulture), key.ToString(System.Globalization.CultureInfo.InvariantCulture), now, ct);
        }
        return true;
    }

    /// <summary>A board's answer as a posting row of this board.</summary>
    public static Posting Of(string kind, string token, BoardPosting board) =>
        new(kind, token, board.Id, board.Title, board.Location, board.Url, board.Posted)
        {
            RemoteStance = PostingRules.Stance(board.Workplace, board.Location, board.IsRemote),
            CompMin = board.CompMin,
            CompMax = board.CompMax,
            CompCurrency = board.CompCurrency,
            CompInterval = board.CompInterval,
            PublishedAt = board.PublishedAt,
            Country = board.Country,
            Text = board.Text,
        };

    /// <summary>Whether a posting's title names .NET or C#: the scan's count and the recency date read titles only.</summary>
    public static bool IsDotNet(string title) =>
        title.Contains(".NET", StringComparison.OrdinalIgnoreCase) || title.Contains("C#", StringComparison.Ordinal) || title.Contains("dotnet", StringComparison.OrdinalIgnoreCase);

    /// <summary>The scan's counts for its line.</summary>
    internal sealed class Tally
    {
        /// <summary>Postings read from boards that answered.</summary>
        public int Seen { get; set; }

        /// <summary>Postings written for the first time.</summary>
        public int New { get; set; }

        /// <summary>
        /// Postings still listed that any scan first wrote in the last 24 hours. The quarter-hour pass writes new postings
        /// all day, so New counts only the minutes since its last run; this is the day's real count of new postings.
        /// </summary>
        public int FirstSeenDay { get; set; }

        /// <summary>Postings with at least one compared field moved.</summary>
        public int Changed { get; set; }

        /// <summary>Postings closed because their board no longer lists them.</summary>
        public int Closed { get; set; }

        /// <summary>Boards that did not answer.</summary>
        public int Failed { get; set; }

        /// <summary>Adds one board's counts to the scan's.</summary>
        public void Add(Tally board)
        {
            (Seen, New, FirstSeenDay, Changed, Closed, Failed) = (Seen + board.Seen, New + board.New, FirstSeenDay + board.FirstSeenDay, Changed + board.Changed, Closed + board.Closed, Failed + board.Failed);
        }
    }
}
