namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// The postings the morning's apply lane may work: the CONFIRMED LIVE and READY TO APPLY tables of the sweeps written in
/// the last 21 days, newest first, then the picker's passed rows of the last three days (FreshPostings), and the leads
/// scored 8 or above, each with its work arrangement read (PostingArrangement). A slot run reads none of them: its one posting is
/// the caught role's own. A LEADS.md none of whose numbered lines read is one left-out line, never a silent empty source.
/// A posting the jobs lane rejected (RejectedPostings) leaves before the gates, unless a later night's READY row lists it.
/// </summary>
public static class ApplyPostings
{
    private const string ReopenList = "nightly/apply-reopen.tsv";
    private const string StandardAnswers = "standard-answers.md";

    /// <summary>Every posting the morning's lists put forward, before any gate.</summary>
    /// <param name="share">The share.</param>
    /// <param name="day">The Central day.</param>
    /// <param name="dropped">Where a LEADS.md none of whose lines read is named (<see cref="ApplyBoards.Unread"/>).</param>
    /// <param name="ct">Stops the reads.</param>
    public static async Task<List<Posting>> ReadAsync(IShare share, DateOnly day, List<Dropped> dropped, CancellationToken ct)
    {
        var postings = new List<Posting>();
        foreach (string pattern in new[] { "JOBS-*.md", "priority-jobs-*.md", "APPLY-SWEEP-*.md" })
        {
            foreach (ShareFile file in (await share.ListAsync(string.Empty, pattern, ct)).Where(file => day.DayNumber - DateOnly.FromDateTime(file.Changed.UtcDateTime).DayNumber <= ApplyBoards.NewestDays).OrderByDescending(file => file.Path, StringComparer.Ordinal))
            {
                postings.AddRange(ApplyBoards.Confirmed(file.Path, await share.ReadAsync(file.Path, ct)));
            }
        }
        IReadOnlyDictionary<string, int> column = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (string fresh in new[] { FreshPostings.PathFor(day), FreshPostings.PathFor(day.AddDays(-1)) })
        {
            if (await share.ExistsAsync(fresh, ct))
            {
                string picker = await share.ReadAsync(fresh, ct);
                postings.AddRange(FreshPostings.Read(fresh, picker, day));
                column = FreshPostings.Arrangements(picker);
                break;
            }
        }
        string leads = await share.ReadAsync("nightly/LEADS.md", ct);
        postings.AddRange(ApplyBoards.Scored(await share.ReadAsync("leads/scored.tsv", ct), leads, day));
        if (ApplyBoards.Unread(leads) is { } unread)
        {
            dropped.Add(unread);
        }
        return [.. postings.Select(posting => PostingArrangement.Resolve(posting, column))];
    }

    /// <summary>
    /// The jobs lane's rejected list (RejectedPostings) with the READY rows that may win over it taken from the postings
    /// already read; an empty list when the share holds no file.
    /// </summary>
    /// <param name="share">The share.</param>
    /// <param name="postings">The morning's postings, the JOBS files' among them.</param>
    /// <param name="ct">Stops the read.</param>
    public static async Task<RejectedPostings> RejectedAsync(IShare share, IEnumerable<Posting> postings, CancellationToken ct) =>
        await share.ExistsAsync(RejectedPostings.Path, ct) ? RejectedPostings.Parse(await share.ReadAsync(RejectedPostings.Path, ct), postings) : RejectedPostings.Empty;

    /// <summary>
    /// The rejected list for a builder that has not read the JOBS files (the invites worklist, the email leg): the list,
    /// then, only when it holds a row, the READY rows of the JOBS files of the last 21 days that may win over it.
    /// </summary>
    /// <param name="share">The share.</param>
    /// <param name="day">The Central day.</param>
    /// <param name="ct">Stops the reads.</param>
    public static async Task<RejectedPostings> RejectedAsync(IShare share, DateOnly day, CancellationToken ct)
    {
        if (!await share.ExistsAsync(RejectedPostings.Path, ct))
        {
            return RejectedPostings.Empty;
        }
        string tsv = await share.ReadAsync(RejectedPostings.Path, ct);
        if (RejectedPostings.Parse(tsv, []).Count == 0)
        {
            return RejectedPostings.Empty;
        }
        var ready = new List<Posting>();
        foreach (ShareFile file in (await share.ListAsync(string.Empty, "JOBS-*.md", ct)).Where(file => day.DayNumber - DateOnly.FromDateTime(file.Changed.UtcDateTime).DayNumber <= ApplyBoards.NewestDays))
        {
            ready.AddRange(ApplyBoards.Confirmed(file.Path, await share.ReadAsync(file.Path, ct)));
        }
        return RejectedPostings.Parse(tsv, ready);
    }

    /// <summary>
    /// The postings less every one the jobs lane rejected (RejectedPostings.Holds), as one count line: a role it read and
    /// turned down as the wrong seat never comes back through the picker's fresh rows or an older sweep.
    /// </summary>
    /// <param name="postings">The postings.</param>
    /// <param name="rejected">The rejected list.</param>
    /// <param name="dropped">Where the count line goes.</param>
    public static List<Posting> Unrejected(IEnumerable<Posting> postings, RejectedPostings rejected, List<Dropped> dropped)
    {
        var kept = postings.ToList();
        var names = kept.Where(posting => posting.Link.Trim().Length > 0 && rejected.Holds(posting.Link) is not null)
            .Select(posting => $"{posting.Company}, {posting.Role}").Distinct(StringComparer.Ordinal).ToList();
        if (names.Count == 0)
        {
            return kept;
        }
        kept.RemoveAll(posting => posting.Link.Trim().Length > 0 && rejected.Holds(posting.Link) is not null);
        dropped.Add(new Dropped($"{names.Count} postings", $"off the list before the gates: the jobs lane rejected them by judgment ({RejectedPostings.Path}): {string.Join("; ", names)}"));
        return kept;
    }

    /// <summary>
    /// The postings less the ones the lane read closed on any morning (<see cref="ApplySkips.Closed"/>), less the ones it
    /// read and skipped on their forms in the last week (<see cref="ApplySkips"/>), and less every other posting on the board of a company whose form stopped the lane for the company's own reason
    /// (<see cref="ApplySkips.Boards"/>), as one count line each. A form the reopen list names is worked first, never
    /// held back by the memory, and a slot run's caught role is its own posting.
    /// </summary>
    /// <param name="share">The share.</param>
    /// <param name="reads">The morning's reads.</param>
    /// <param name="postings">The postings the tracker has not closed.</param>
    /// <param name="dropped">Where the count line goes.</param>
    /// <param name="ct">Stops the reads.</param>
    public static async Task<List<Posting>> Unskipped(IShare share, DayReads reads, List<Posting> postings, List<Dropped> dropped, CancellationToken ct)
    {
        if (reads.Role is not null || !await share.ExistsAsync(WritePolicy.SkipsTable, ct))
        {
            return postings;
        }
        string table = await share.ReadAsync(WritePolicy.SkipsTable, ct);
        var closed = ApplySkips.Closed(table, reads.Day);
        var skipped = ApplySkips.Remembered(table, reads.Day);
        var boards = ApplySkips.Boards(table, reads.Day);
        var reopened = skipped.Count + closed.Count > 0 && await share.ExistsAsync(ReopenList, ct) ? ReopenKeys(await share.ReadAsync(ReopenList, ct)).ToHashSet(StringComparer.Ordinal) : [];
        if (skipped.Count > 0 && (await share.ListAsync(string.Empty, StandardAnswers, ct)).FirstOrDefault() is { } answers)
        {
            reopened.UnionWith(ApplySkips.Answered(table, reads.Day, RunSlot.Day(answers.Changed)));
        }
        closed.ExceptWith(reopened);
        skipped.ExceptWith(reopened);
        int gone = postings.RemoveAll(posting => closed.Contains(ApplySkips.Key(posting.Link)));
        if (gone > 0)
        {
            dropped.Add(new Dropped($"{gone} postings", $"off the list before the gates: the lane read them closed, and a closed posting does not come back ({WritePolicy.SkipsTable})"));
        }
        int held = postings.RemoveAll(posting => skipped.Contains(ApplySkips.Key(posting.Link)));
        if (held > 0)
        {
            dropped.Add(new Dropped($"{held} postings", $"off the list before the gates: the lane read their forms and skipped them in the last {ApplySkips.Days} days ({WritePolicy.SkipsTable})"));
        }
        int company = postings.RemoveAll(posting => ApplySkips.Board(posting.Link) is { } board && boards.Contains(board) && !reopened.Contains(ApplySkips.Key(posting.Link)));
        if (company > 0)
        {
            dropped.Add(new Dropped($"{company} postings", $"off the list before the gates: another of the company's forms stopped the lane in the last {ApplySkips.Days} days on a signature page, an unbanked question, an account wall or its own site ({WritePolicy.SkipsTable})"));
        }
        return postings;
    }

    private static IEnumerable<string> ReopenKeys(string list) =>
        list.Split('\n').Select(line => line.Split('\t')[0]).Where(cell => cell.StartsWith("http", StringComparison.OrdinalIgnoreCase)).Select(ApplySkips.Key);

    /// <summary>
    /// The linked postings, once each, less every one the tracker shows submitted (RULE 76 f4): those leave before the
    /// gates as one count line, never a skip row each, so a run's skip list holds only what a gate decided today.
    /// </summary>
    /// <param name="postings">Every posting the lists put forward.</param>
    /// <param name="gate">The tracker's gates.</param>
    /// <param name="dropped">Where the count line goes.</param>
    public static List<Posting> Unapplied(IEnumerable<Posting> postings, PersonGate gate, List<Dropped> dropped)
    {
        var linked = postings.Where(posting => posting.Link.Trim().Length > 0).DistinctBy(posting => posting.Link).ToList();
        int applied = linked.RemoveAll(posting => gate.Applied(posting.Company, posting.Link, posting.Role));
        if (applied > 0)
        {
            dropped.Add(new Dropped($"{applied} postings", "off the list before the gates: the tracker shows them submitted"));
        }
        return linked;
    }
}
