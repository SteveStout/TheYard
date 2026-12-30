using System.Globalization;

namespace JobHunt.Application.Features.Jobs;

/// <summary>
/// The night's picker (PROMPT-JOBHUNT-NIGHTLY-JOBS rung 3, D4), a command run in the 2 o'clock hour Central right before
/// the jobs lane is started: every posting the 1 AM scan saw open on an employer's board, and every alert lead that
/// passed the inbox pass's filter today or yesterday, held to JobsGates against the tracker's SQL copy, the do-not-
/// apply list and BLACKLIST.md; a description is read only for a posting the other gates passed, or one they failed
/// only as a Senior role with no band, whose text may print the band its board's pay fields left out (PostingBand). An alert lead whose company and title
/// the scan read tonight is dropped for the posting, which is confirmed. The result is the candidates file, with its
/// supply line first and every failure at its foot. The passed rows keep RULE 76's order (remote first, then
/// confirmed, then freshness) with the senior third (SeniorMix) laid over it. With the postings tables not yet published it writes from the
/// alert leads alone and its line says so; a tracker copy that cannot be read falls back to the share's CSV, named on
/// the line. Each passed posting the scan read has its application form read from its board, four at a time, and
/// what the form requires that no bank answers goes in its Form cell. A posting the 6 AM apply lane already read closed
/// (nightly/apply-skipped.tsv) fails as closed, whatever day the lane read it. Every row, passed or failed, carries where it was
/// first discovered (DiscoverySources), a seeded board read from the imported boards-inbox files. It writes nothing else.
/// </summary>
public sealed class JobsPick(IMergeStore store, IJobsPostings postings, ITrackerRows tracker, IPostingForms forms, TimeProvider time)
{
    /// <summary>How far back a posting counts as seen tonight: the 1 AM scan, with room for a late one.</summary>
    public static readonly TimeSpan Tonight = TimeSpan.FromHours(30);

    /// <summary>Runs one pass and answers what it wrote.</summary>
    public async Task<JobsPickResult> RunAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(CentralClock.Local(now));
        var (master, trackerWord) = await MasterAsync(ct);
        string rules = await store.ExistsAsync("systemRules.md", ct) ? TrackerCsvText.Decode(await store.ReadAsync("systemRules.md", ct)) : string.Empty;
        var list = ApplicationCap.DoNotApplyList(rules);
        var blacklist = Blacklist.Read(await store.ExistsAsync(Blacklist.File, ct) ? TrackerCsvText.Decode(await store.ReadAsync(Blacklist.File, ct)) : string.Empty);

        bool ready = await postings.ReadyAsync(ct);
        var feed = ready ? await postings.OpenAsync(now - Tonight, ct) : [];
        var first = feed.Select(f => (f.Key, Verdict: JobsGates.Judge(f.Candidate, master, list, today, blacklist))).ToList();
        var texts = await postings.TextsAsync([.. first.Where(f => f.Verdict.Failed is null or JobsGates.SeniorNoBand).Select(f => f.Key)], ct);
        var feedVerdicts = first.Select(f => f.Verdict.Failed is null or JobsGates.SeniorNoBand && texts.TryGetValue(f.Key, out var text)
            ? JobsGates.Judge(JobsGates.WithText(f.Verdict.Candidate, text), master, list, today, blacklist) : f.Verdict).ToList();

        var alerts = new List<Candidate>();
        foreach (var day in new[] { today, today.AddDays(-1) })
        {
            if (await store.ExistsAsync(JobsFiles.Leads(day), ct))
            {
                alerts.AddRange(JobsFiles.AlertRows(TrackerCsvText.Decode(await store.ReadAsync(JobsFiles.Leads(day), ct))));
            }
        }
        var seen = feed.Select(f => JobsGates.Same(f.Candidate)).ToHashSet(StringComparer.Ordinal);
        var alertVerdicts = alerts.DistinctBy(a => a.Url).Where(a => !seen.Contains(JobsGates.Same(a))).Select(a => JobsGates.Judge(a, master, list, today, blacklist)).ToList();

        var closed = await store.ExistsAsync(JobsFiles.Skips, ct) ? JobsFiles.ClosedKeys(TrackerCsvText.Decode(await store.ReadAsync(JobsFiles.Skips, ct)), today) : [];
        var all = feedVerdicts.Concat(alertVerdicts)
            .Select(v => v.Failed is null && closed.Contains(JobsFiles.Key(v.Candidate.Url)) ? v with { Failed = JobsFiles.ClosedFailure } : v).ToList();
        var passed = all.Where(v => v.Failed is null).DistinctBy(v => JobsGates.Same(v.Candidate))
            .OrderBy(v => JobsGates.Arrangement(v.Remote)).ThenBy(v => v.Candidate.Confirmed == "feed" ? 0 : 1).ThenBy(v => v.DaysOld).ToList();
        passed = [.. SeniorMix.Order(passed, v => SeniorMix.Counts(v.Candidate.Title, v.Candidate.BandMax))];
        passed = await FormsAsync(passed, ct);
        var failed = all.Where(v => v.Failed is not null).ToList();
        var seeded = await SeededAsync(ct);
        passed = [.. passed.Select(v => v with { DiscoverySource = DiscoverySources.Of(v.Candidate, seeded) })];
        failed = [.. failed.Select(v => v with { DiscoverySource = DiscoverySources.Of(v.Candidate, seeded) })];
        int boards = feed.Select(f => f.Candidate.Source + "|" + f.Candidate.Company).Distinct(StringComparer.Ordinal).Count();
        int confirmed = passed.Count(v => v.Candidate.Confirmed == "feed");
        string supply = $"scanned {feed.Count} postings from {boards} boards, {alerts.Count} alert leads; {passed.Count} passed the gates; {confirmed} confirmed by the feeds"
            + (ready ? "" : "; postings blocked: no_postings, alert leads alone") + $"; tracker {trackerWord}";

        string path = JobsFiles.Candidates(today);
        await store.EnsureFolderAsync("nightly", ct);
        await store.WriteAsync(path, TrackerCsvText.Encode(JobsFiles.Write(supply, passed, failed)), ct);
        return new JobsPickResult($"{path}: {supply}, {failed.Count} failed", path, feed.Count, boards, alerts.Count, passed.Count, confirmed);
    }

    /// <summary>How many forms are read at once.</summary>
    public const int FormsAtOnce = 4;

    /// <summary>Each passed posting the scan read, with its form's note; an alert row's form is the jobs lane's to read.</summary>
    private async Task<List<Verdict>> FormsAsync(List<Verdict> passed, CancellationToken ct)
    {
        var noted = passed.ToArray();
        await Parallel.ForEachAsync(Enumerable.Range(0, noted.Length), new ParallelOptions { MaxDegreeOfParallelism = FormsAtOnce, CancellationToken = ct }, async (i, token) =>
        {
            var c = noted[i].Candidate;
            if (c.Confirmed == "feed" && c.BoardToken.Length > 0 && c.PostingId.Length > 0)
            {
                noted[i] = noted[i] with { Form = FormNotes.Of(await forms.ReadAsync(c.BoardKind, c.BoardToken, c.PostingId, token)) };
            }
        });
        return [.. noted];
    }

    /// <summary>The boards a seed brought onto the watchlist, read from the imported boards-inbox files.</summary>
    private async Task<IReadOnlyDictionary<(string Kind, string Token), string>> SeededAsync(CancellationToken ct)
    {
        var texts = new List<string>();
        foreach (var entry in (await store.ListFilesAsync(DiscoverySources.SeedFolder, ct)).Where(e => e.Name.EndsWith(".tsv", StringComparison.Ordinal)))
        {
            texts.Add(TrackerCsvText.Decode(await store.ReadAsync($"{DiscoverySources.SeedFolder}/{entry.Name}", ct)));
        }
        return DiscoverySources.SeededBoards(texts);
    }

    private async Task<(IReadOnlyList<string[]> Rows, string Word)> MasterAsync(CancellationToken ct)
    {
        try
        {
            return (Applications(await tracker.RowsAsync(ct)), "sql");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var rows = TrackerCsvText.Parse(TrackerCsvText.Decode(await store.ReadAsync(MergePaths.Master, ct)));
            return (Applications(rows), "csv (the sql copy did not answer: " + ex.GetType().Name + ")");
        }
    }

    /// <summary>The tracker rows both the picker and the pounce judge against: seven cells and a numbered Count.</summary>
    internal static List<string[]> Applications(IEnumerable<string[]> rows) =>
        [.. rows.Where(row => row.Length >= 7 && int.TryParse(row[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out _))];
}
