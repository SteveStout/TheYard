using System.Globalization;

namespace JobHunt.Server.Application.Features.Run;

/// <summary>One role on the day's apply list, as the feed reads it before the apply lane runs (RULE 87).</summary>
/// <param name="Company">The company.</param>
/// <param name="Title">The posting's title as the source has it.</param>
/// <param name="Link">The posting's link.</param>
/// <param name="Match">Its MATCH score, or null.</param>
/// <param name="Manager">The READY row's sentence naming the hiring manager and its page, empty when none.</param>
public sealed record ApplyListRow(string Company, string Title, string Link, int? Match, string Manager);

/// <summary>
/// The apply worklist, and the same list as the feed reads it before the apply lane runs: one set of gates
/// (ApplyCandidatesAsync) builds both, so the feed's people are found for exactly the roles the apply lane will work. The
/// list keeps the order its files give and lays the senior third (SeniorMix) over it before the day's room cuts it. Each
/// application row carries RULE 87's MATCH marker; a pounce role takes the score its feed wrote in candidates.json.
/// </summary>
public sealed partial class WorklistBuilder
{
    /// <summary>The header of $RUN_DIR/apply-list.tsv.</summary>
    public const string ApplyListHeader = "company\ttitle\tlink\tmatch\ttier\thiring_manager";

    /// <summary>The apply worklist.</summary>
    /// <param name="reads">The morning's reads.</param>
    /// <param name="linkedInClosed">Why LinkedIn is closed today, or null; its postings then stay off the list.</param>
    /// <param name="dry">True for a dry run.</param>
    /// <param name="ct">Stops the build.</param>
    public async Task<Worklist> ApplyAsync(DayReads reads, string? linkedInClosed, bool dry, CancellationToken ct)
    {
        (List<(Candidate Candidate, Posting Posting)> candidates, List<Dropped> dropped, List<Posting> blockers) = await ApplyCandidatesAsync(reads, linkedInClosed, dry, ct);
        int room = dry ? config.DryRows : config.MostApplications;
        Worklist list = await FinishAsync(candidates.Select(pair => pair.Candidate), reads, _ => null, room, dry, ct);
        return list with { Dropped = [.. dropped, .. list.Dropped], Blockers = blockers };
    }

    /// <summary>The roles the apply lane will work today, in its order and cut to its room, before any resume is built.</summary>
    /// <param name="reads">The morning's reads.</param>
    /// <param name="linkedInClosed">Why LinkedIn is closed today, or null.</param>
    /// <param name="dry">True for a dry run.</param>
    /// <param name="ct">Stops the reads.</param>
    public async Task<IReadOnlyList<ApplyListRow>> ApplyListAsync(DayReads reads, string? linkedInClosed, bool dry, CancellationToken ct)
    {
        var (candidates, _, _) = await ApplyCandidatesAsync(reads, linkedInClosed, dry, ct);
        int room = dry ? config.DryRows : config.MostApplications;
        return [.. candidates.Where(pair => reads.Gate.Blacklisted(pair.Candidate.Person, pair.Candidate.Company, pair.Candidate.Url) is null).Take(Math.Max(0, room))
            .Select(pair => new ApplyListRow(pair.Posting.Company, pair.Posting.Role, pair.Posting.Link, pair.Posting.Match, pair.Posting.Manager))];
    }

    /// <summary>The apply list as a TSV, one header.</summary>
    /// <param name="rows">The rows.</param>
    public static string ApplyListTsv(IEnumerable<ApplyListRow> rows) =>
        string.Concat(rows.Select(row => string.Join('\t', Cell(row.Company), Cell(row.Title), Cell(row.Link), row.Match?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            Pairing.Tier(row.Match).ToString(CultureInfo.InvariantCulture), Cell(row.Manager)) + "\n").Prepend(ApplyListHeader + "\n"));

    private static string Cell(string value) => value.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

    private async Task<(List<(Candidate Candidate, Posting Posting)> Candidates, List<Dropped> Dropped, List<Posting> Blockers)> ApplyCandidatesAsync(DayReads reads, string? linkedInClosed, bool dry, CancellationToken ct)
    {
        var dropped = new List<Dropped>();
        var postings = reads.Role is { } role
            ? [new Posting(role.Company, role.Title, role.Url, string.Empty, role.Path, RunSlot.Day(role.LiveAt).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), await PounceMatchAsync(reads, role, dry, ct))]
            : await ApplyPostings.ReadAsync(share, reads.Day, dropped, ct);

        var blockers = new List<Posting>();
        var candidates = new List<(Candidate Candidate, Posting Posting)>();
        foreach (Posting posting in postings.Where(posting => posting.Link.Trim().Length == 0))
        {
            dropped.Add(new Dropped($"{posting.Company}, {posting.Role}", $"no link in the row ({posting.Source}), nothing to apply to"));
        }
        foreach (Posting posting in await ApplyPostings.Unskipped(share, reads, ApplyPostings.Unapplied(postings, reads.Gate, dropped), dropped, ct))
        {
            string what = $"{posting.Company}, {posting.Role}";
            if (reads.Gate.Apply(posting.Company, posting.Link, posting.Role) is { } reason)
            {
                dropped.Add(new Dropped(what, reason));
            }
            else if (RoleTitle.Failure(posting.Role) is { } title)
            {
                dropped.Add(new Dropped(what, title));
            }
            else if (linkedInClosed is not null && ApplyBoards.OnLinkedIn(posting))
            {
                dropped.Add(new Dropped(what, $"on LinkedIn, and LinkedIn is closed today: {linkedInClosed}"));
            }
            else if (ApplyBoards.Age(posting, reads.Day) is > ApplyBoards.NewestDays and int age)
            {
                dropped.Add(new Dropped(what, $"skipped: age {age} days (posted {posting.Posted[..10]}, {posting.Source})"));
            }
            else if (!ApplyBoards.Reachable(posting))
            {
                blockers.Add(posting);
                dropped.Add(new Dropped(what, "skipped: account wall or no form this lane may use"));
            }
            else if (candidates.Any(candidate => ApplicationCap.Same(candidate.Candidate.Company, posting.Company)))
            {
                dropped.Add(new Dropped(what, "one application a company a morning"));
            }
            else
            {
                string posted = ApplyBoards.Age(posting, reads.Day) is null ? string.Empty : $", posted {posting.Posted[..10]}";
                candidates.Add((new Candidate(string.Empty, posting.Company, WorkAction.Apply, string.Empty, posting.Link, $"{posting.Source}, {posting.Role}{posted}", posting.Role, Pair: Pairing.ApplicationMark(posting.Match), Remote: posting.Remote), posting));
            }
        }
        return ([.. SeniorMix.Order(candidates, pair => SeniorMix.Counts(pair.Posting.Role, pair.Posting.BandTop))], dropped, blockers);
    }

    /// <summary>A caught role never passes the jobs lane: its score is the one its own feed wrote for the company.</summary>
    private async Task<int?> PounceMatchAsync(DayReads reads, RoleHandoff role, bool dry, CancellationToken ct)
    {
        string path = $"{RunSlot.RunFolder(reads.Day, Lane.Feed, config.For(Lane.Feed).Model, dry, reads.Slot)}/candidates.json";
        return await share.ExistsAsync(path, ct)
            ? FeedQueue.Parse(await share.ReadAsync(path, ct)).Where(candidate => ApplicationCap.Same(candidate.Company ?? string.Empty, role.Company)).Select(candidate => candidate.Score).FirstOrDefault(score => score is not null)
            : null;
    }
}
