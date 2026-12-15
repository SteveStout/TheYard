using System.Globalization;

namespace JobHunt.Server.Application.Features.Run;

/// <summary>What the feed lane works with beside the share.</summary>
/// <param name="Claude">The CLI.</param>
/// <param name="Prose">check_aiisms.py.</param>
/// <param name="Usage">The usage report.</param>
public sealed record FeedTools(IClaudeCli Claude, IProseCheck Prose, UsageReport Usage);

/// <summary>
/// Runs the hot-manager feed, the first lane of the morning. The model reads the share and LinkedIn and writes only
/// candidates.json in its run folder; the program holds every candidate to the gates (FeedQueue), proofreads each text
/// with check_aiisms.py, and writes the day's queue, which the invites and messages lanes read next. A live run writes
/// linkedin-proof/QUEUE-hotmgr-&lt;day&gt;.md, and to one already there adds only the people it does not hold; a dry run writes the same file into its run
/// folder only, replacing an earlier dry run's of the same day. The feed mints nothing, sends nothing and writes no tracker row. A person or company named in
/// linkedin-proof/FEED-HOLD.md waits on Steve and is never queued by the feed. Before the model starts it writes
/// apply-list.tsv in its run folder, the roles the apply lane will work, built by the apply worklist's own gates, so
/// the model finds RULE 87's poster for each. In a slot run for one caught role the
/// model is told that role, a candidate at any other company is dropped before the gates read any, only the first
/// that passes them is queued, a budget-flagged role's text may ask the
/// timeline question, and the queue is QUEUE-pounce-&lt;day&gt;-&lt;key&gt;.md, so the role's blocks are a file of their own.
/// </summary>
/// <param name="share">The share.</param>
/// <param name="tools">The CLI, the proofread and the usage report.</param>
/// <param name="config">The settings.</param>
/// <param name="time">The clock.</param>
public sealed class FeedLane(IShare share, FeedTools tools, ServerConfig config, TimeProvider time)
{
    /// <summary>The apply worklist's builder, which writes apply-list.tsv (RULE 87) before the model starts; null writes none.</summary>
    public WorklistBuilder? Applies { get; init; }

    /// <summary>The file naming the people the feed leaves for Steve.</summary>
    public const string HoldFile = "linkedin-proof/FEED-HOLD.md";

    /// <summary>The queue the feed writes for a day, relative to the share or to its run folder.</summary>
    /// <param name="day">The Central day.</param>
    /// <param name="role">The caught role a slot run works, or null for the morning's feed.</param>
    public static string QueueName(DateOnly day, RoleHandoff? role = null) => role is null
        ? string.Create(CultureInfo.InvariantCulture, $"QUEUE-hotmgr-{day:yyyy-MM-dd}.md")
        : string.Create(CultureInfo.InvariantCulture, $"QUEUE-pounce-{day:yyyy-MM-dd}-{role.Key}.md");

    /// <summary>Runs the feed and writes its queue and DONE note.</summary>
    /// <param name="start">The lane.</param>
    /// <param name="reads">The morning's reads, for the gates and the open queue blocks.</param>
    /// <param name="ct">Stops the run.</param>
    public async Task<LaneReport> RunAsync(LaneStart start, DayReads reads, CancellationToken ct)
    {
        DateTimeOffset began = time.GetUtcNow();
        LaneConfig lane = config.For(Lane.Feed);
        string folder = RunSlot.RunFolder(start.Day, Lane.Feed, lane.Model, start.Dry, start.Slot);
        string runFolder = share.Full(folder);
        var lines = new List<string>(start.Lines);
        IReadOnlyList<ApplyListRow> applyList = await WriteApplyListAsync(start, folder, reads, lines, ct);
        var request = new ClaudeRequest(ClaudeArguments.For(lane, Lane.Feed, share.Root, runFolder, start.Dry, start.Role), runFolder, $"{runFolder}/stream.jsonl", TimeSpan.FromMinutes(lane.TimeoutMinutes));
        ClaudeRun run = await tools.Claude.RunAsync(request, ct);
        lines.Add($"claude -p exit {run.ExitCode}{(run.TimedOut ? ", killed at the wall-clock limit or by a stop" : string.Empty)}.");
        CancellationToken finish = CancellationToken.None;
        LaneResult? result = LaneResult.FromLine(run.ResultLine);
        if (result?.Rows.Any(row => row.Outcome == "sent") == true)
        {
            lines.Add("DEFECT: the feed reported a send; it may send nothing. Read the page.");
        }

        string candidatesPath = $"{folder}/candidates.json";
        IReadOnlyList<FeedCandidate> candidates = await share.ExistsAsync(candidatesPath, finish) ? FeedQueue.Parse(await share.ReadAsync(candidatesPath, finish)) : [];
        lines.Add($"{candidates.Count} candidates read from {candidatesPath}.");
        var dropped = new List<Dropped>();
        if (start.Role is { } role)
        {
            dropped.AddRange(candidates.Where(candidate => !ApplicationCap.Same(candidate.Company ?? string.Empty, role.Company))
                .Select(candidate => new Dropped($"{candidate.Person}, {candidate.Company}".Trim(' ', ','), $"not the caught role's company ({role.Company})")));
            candidates = [.. candidates.Where(candidate => ApplicationCap.Same(candidate.Company ?? string.Empty, role.Company))];
        }
        FeedCut cut = FeedQueue.Cut(candidates, reads.Gate, reads.Queues, reads.Holds, start.Role?.Budget == true);
        dropped.AddRange(cut.Dropped);
        var kept = new List<FeedCandidate>();
        foreach (FeedCandidate candidate in cut.Kept)
        {
            if (start.Role is not null && kept.Count > 0)
            {
                dropped.Add(new Dropped($"{candidate.Person}, {candidate.Company}".Trim(' ', ','), "one person a caught role: the first that passed is queued"));
            }
            else if (await tools.Prose.CleanAsync(candidate.Text!, finish))
            {
                kept.Add(candidate);
            }
            else
            {
                dropped.Add(new Dropped($"{candidate.Person}, {candidate.Company}".Trim(' ', ','), "text failed check_aiisms.py"));
            }
        }
        await WriteQueueAsync(start, folder, kept, lines, finish);
        lines.AddRange(Unpaired(applyList, kept, dropped, result));
        await tools.Usage.WriteAsync(run, start, folder, began, lines, finish);
        var report = new LaneReport(Lane.Feed, lane.Model, start.Dry, began, time.GetUtcNow(), start.Before, [], dropped, result, [], lines, null, run.TimedOut || result is null) { Queued = kept.Count, SignedOut = run.SignedOut };
        await share.WriteAsync($"{folder}/DONE.md", DoneNote.Render(report), finish);
        return report;
    }

    /// <summary>
    /// RULE 87 item 5's written reason: one line for each apply-list role the run queued nobody at, saying why, so the
    /// paired count names the cause and never reads a worked role as unworked. The why is a gate's drop of the model's
    /// person at the company, else the model's own row for the company (FEED-LANE.md input 0 asks "&lt;company&gt;: no
    /// person found (...)", preferred over its other rows there), else that the model named no row for it.
    /// </summary>
    /// <param name="list">The apply list the run wrote.</param>
    /// <param name="kept">The candidates queued.</param>
    /// <param name="dropped">What the gates left out.</param>
    /// <param name="result">The model's result, or null.</param>
    public static IReadOnlyList<string> Unpaired(IReadOnlyList<ApplyListRow> list, IReadOnlyList<FeedCandidate> kept, IReadOnlyList<Dropped> dropped, LaneResult? result) =>
        [.. list.Where(role => !kept.Any(candidate => ApplicationCap.Same(candidate.Company ?? string.Empty, role.Company)))
            .Select(role => $"NO PAIRED PERSON: {role.Company}: {Why(role.Company, dropped, result)} Role: {role.Title}.".ReplaceLineEndings(" "))];

    private static string Why(string company, IReadOnlyList<Dropped> dropped, LaneResult? result)
    {
        string[] gated = [.. dropped.Where(drop => drop.What.Split(", ")[^1] is var at && ApplicationCap.Same(at, company)).Select(drop => $"{drop.What} ({drop.Reason})")];
        if (gated.Length > 0)
        {
            return $"the gates left out {string.Join("; ", gated)}.";
        }
        string[] said = [.. (result?.Rows ?? []).Select(row => row.Reason ?? string.Empty)
            .Where(reason => reason.IndexOf(':', StringComparison.Ordinal) is > 0 and var colon && ApplicationCap.Same(reason[..colon], company))
            .Select(reason => reason[(reason.IndexOf(':', StringComparison.Ordinal) + 1)..].Trim())];
        string? why = said.FirstOrDefault(reason => reason.StartsWith("no person found", StringComparison.OrdinalIgnoreCase)) ?? said.FirstOrDefault();
        return why is null ? "the model's result names no row for it." : why.TrimEnd('.') + ".";
    }

    private async Task<IReadOnlyList<ApplyListRow>> WriteApplyListAsync(LaneStart start, string folder, DayReads reads, List<string> lines, CancellationToken ct)
    {
        if (Applies is null)
        {
            return [];
        }
        IReadOnlyList<ApplyListRow> list = await Applies.ApplyListAsync(start.Role is null ? reads : reads with { Role = start.Role, Slot = start.Slot }, null, start.Dry, ct);
        await share.WriteAsync($"{folder}/apply-list.tsv", WorklistBuilder.ApplyListTsv(list), ct);
        lines.Add($"apply-list.tsv written before the model started: {list.Count} roles the apply lane will work (RULE 87).");
        lines.AddRange(list.Where(row => row.Match is null).Select(row => $"NO MATCH: {row.Company}, {row.Title} has no MATCH score; worked as Tier 3 (RULE 87 check)."));
        return list;
    }

    private async Task WriteQueueAsync(LaneStart start, string folder, IReadOnlyList<FeedCandidate> kept, List<string> lines, CancellationToken ct)
    {
        if (kept.Count == 0)
        {
            lines.Add("No candidate passed the gates; no queue written.");
            return;
        }
        string name = QueueName(start.Day, start.Role);
        string path = start.Dry ? $"{folder}/{name}" : $"linkedin-proof/{name}";
        if (!start.Dry && await share.ExistsAsync(path, ct))
        {
            await AddToQueueAsync(start, folder, path, kept, lines, ct);
            return;
        }
        string? heading = start.Role is { } role ? $"{name[..^3]}: one caught role, {role.Company}, {role.Title}" : null;
        string text = FeedQueue.Render(start.Day, RunSlot.Local(time.GetUtcNow()), folder, kept, heading, start.Role?.Budget == true);
        if (start.Dry)
        {
            // A dry run's folder has one name a day, so a second dry run that day replaces the first one's queue.
            await share.WriteAsync(path, text, ct);
            if (await share.ReadAsync(path, ct) != text)
            {
                throw new IOException($"{path} did not read back as written");
            }
        }
        else
        {
            await share.WriteNewAsync(path, text, ct);
        }
        lines.Add($"Queue written and read back: {path}, {kept.Count} blocks.");
        lines.AddRange(kept.Select((block, index) => BlockLine(block, index + 1)));
    }

    /// <summary>
    /// A day's queue already on the share, from an earlier run that day (one that met browser_down, or one run again by
    /// hand), keeps every block and line it has; the people it does not hold yet are added after its last block, so a
    /// block's file and line never name two people.
    /// </summary>
    private async Task AddToQueueAsync(LaneStart start, string folder, string path, IReadOnlyList<FeedCandidate> kept, List<string> lines, CancellationToken ct)
    {
        IReadOnlyList<QueueBlock> held = QueueBlocks.All(Path.GetFileName(path), await share.ReadAsync(path, ct));
        var there = held.Select(block => Who(block.Person, block.Company)).ToHashSet(StringComparer.Ordinal);
        var fresh = kept.Where(candidate => !there.Contains(Who(candidate.Person!, candidate.Company!))).ToList();
        if (fresh.Count == 0)
        {
            lines.Add($"{path} is already on the share and holds every person this run kept; nothing added.");
            return;
        }
        int first = held.Count == 0 ? 1 : held.Max(block => block.Number) + 1;
        await share.AppendAsync(path, FeedQueue.More(RunSlot.Local(time.GetUtcNow()), folder, fresh, first, start.Role?.Budget == true), ct);
        lines.Add($"Queue added to and read back: {path}, {fresh.Count} new blocks after the {held.Count} it held.");
        lines.AddRange(fresh.Select((block, index) => BlockLine(block, first + index)));
    }

    private static string Who(string person, string company) =>
        person.Trim().Length > 0 ? CampaignContacts.Key(person) : "company " + CampaignContacts.Key(company);

    private static string BlockLine(FeedCandidate block, int number) =>
        $"Block {number}: {(block.Person!.Length > 0 ? block.Person + ", " : string.Empty)}{block.Company} ({block.Seat}), hot {block.Hot}, {block.Action}.";
}
