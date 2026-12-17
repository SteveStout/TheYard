using System.Text;

namespace JobHunt.Application.Features.Ats;

/// <summary>
/// The second half of a reply pass (ReplyDrafts): the drafts the items have written go into their threads, from the
/// queued rows while the rows decide and from a listing of the folder while the files do, and a first pass gives every
/// open marker its row. Nothing here sends: the writer has one write, a draft.
/// </summary>
/// <param name="store">The job-hunt share.</param>
/// <param name="inbox">The inbox, read only, to read a thread again right before its draft is placed.</param>
/// <param name="rows">The rows, or null while they are off.</param>
/// <param name="ensureFolder">Makes the reply-drafts folder before the first write of the pass.</param>
public sealed partial class ReplyDraftPlacer(IMergeStore store, IInboxReader inbox, ReplyDraftLedger? rows, Func<CancellationToken, Task> ensureFolder)
{
    private readonly LinkCodes codes = new(store);

    /// <summary>The pass's reply screen, which records an item's screened close; null leaves such a close where it is.</summary>
    public ReplyScreenPass? Screen { get; init; }

    /// <summary>The pass's decided nos (ReplyDeclines); null leaves a decline file where it is and places the draft.</summary>
    public ReplyDeclines? Declines { get; init; }

    /// <summary>The codes taken, read once a pass and only when a draft is placed.</summary>
    private HashSet<string>? taken;

    /// <summary>
    /// Writes a queued row for every marker with no placed, stale or skipped file and no row, from one listing of the
    /// folder; answers the names it listed, so placing in the same pass lists nothing again.
    /// </summary>
    public async Task<IReadOnlySet<string>> BackfillAsync(DateTimeOffset now, CancellationToken ct)
    {
        var names = (await store.ListFilesAsync(ReplyDraft.Folder, ct)).Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        // Only a name shaped like a Gmail message id is a marker: the items' DONE notes (<stamp>-<id>-DONE.md) sit in the
        // same folder, and taken for markers they are ids wider than the table's key, which failed every firing's SQL.
        var open = names.Where(n => n.EndsWith(".md", StringComparison.Ordinal) && !n.EndsWith(".draft.md", StringComparison.Ordinal))
            .Select(n => n[..^".md".Length]).Where(id => ReplyDraftRow.IsMessageId(id) && ReplyDraftRow.FromFiles(id, names) == ReplyDraftRow.Queued).ToList();
        if (open.Count == 0 || rows is null)
        {
            return names;
        }
        var found = await rows.FindAsync(open, ct);
        foreach (string id in open.Where(id => found is not null && !found.ContainsKey(id)))
        {
            await NoteAsync(new ReplyDraftRow(id, null, ReplyDraftRow.Queued), now, ct);
        }
        return names;
    }

    /// <summary>
    /// Places the drafts of the queued rows, the only ones that can still be placed: no queued row asks the share nothing,
    /// and any number of them asks for one listing of the folder (none when the backfill listed it this pass), then reads
    /// only the drafts the items have written. A queued row whose files say placed or stale is moved to match, and counted.
    /// </summary>
    public async Task<int> FromRowsAsync(IReplyDraftWriter writer, StringBuilder log, IReadOnlySet<string>? listed, DateTimeOffset now, CancellationToken ct)
    {
        var queued = await rows!.QueuedAsync(ct);
        if (queued is null)
        {
            return await FromFilesAsync(writer, log, now, ct);
        }
        if (queued.Count == 0)
        {
            return 0;
        }
        var names = listed ?? (await store.ListFilesAsync(ReplyDraft.Folder, ct)).Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        int placed = 0;
        foreach (var row in queued.OrderBy(r => r.MessageId, StringComparer.Ordinal))
        {
            string id = row.MessageId;
            if (ReplyDraftRow.FromFiles(id, names) is { } files && files != ReplyDraftRow.Queued)
            {
                rows.Mismatched();
                await NoteAsync(row with { Status = files }, now, ct);
                continue;
            }
            if (Screen is not null && names.Contains($"{id}.screened") && names.Contains($"{id}.md"))
            {
                await ScreenedAsync(id, log, now, ct);
                continue;
            }
            if (Declines is not null && names.Contains($"{id}.decline.json") && !names.Contains($"{id}.decline.held") && names.Contains($"{id}.md")
                && await DeclineAsync(writer, id, names.Contains($"{id}.draft.md"), log, now, ct))
            {
                continue;
            }
            if (!names.Contains($"{id}.draft.md") || !names.Contains($"{id}.md"))
            {
                continue;  // the item has not written its draft yet, or never will; its row stays queued
            }
            if (await PlaceOneAsync(writer, id, log, now, ct))
            {
                placed++;
            }
        }
        return placed;
    }

    /// <summary>
    /// Each written draft with no placed file goes into its thread once; its placed file holds the draft's id. This is
    /// the files deciding: the pass's way with the rows off, or after a SQL error.
    /// </summary>
    public async Task<int> FromFilesAsync(IReplyDraftWriter writer, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        int placed = 0;
        var listed = await store.ListFilesAsync(ReplyDraft.Folder, ct);
        foreach (MergeEntry file in listed.Where(f => Screen is not null && f.Name.EndsWith(".screened", StringComparison.Ordinal)).OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            string id = file.Name[..^".screened".Length];
            if (!await store.ExistsAsync(ReplyDraft.StalePath(id), ct) && !await store.ExistsAsync(ReplyDraft.PlacedPath(id), ct) && await store.ExistsAsync(ReplyDraft.Marker(id), ct))
            {
                await ScreenedAsync(id, log, now, ct);
            }
        }
        var names = listed.Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        foreach (MergeEntry file in listed.Where(f => Declines is not null && f.Name.EndsWith(".decline.json", StringComparison.Ordinal)).OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            string id = file.Name[..^".decline.json".Length];
            if (!names.Contains($"{id}.decline.held") && !names.Contains($"{id}.placed") && !names.Contains($"{id}.stale") && names.Contains($"{id}.md"))
            {
                await DeclineAsync(writer, id, names.Contains($"{id}.draft.md"), log, now, ct);
            }
        }
        foreach (MergeEntry file in listed.Where(f => f.Name.EndsWith(".draft.md", StringComparison.Ordinal)).OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            string id = file.Name[..^".draft.md".Length];
            if (await store.ExistsAsync(ReplyDraft.PlacedPath(id), ct) || await store.ExistsAsync(ReplyDraft.StalePath(id), ct) || !await store.ExistsAsync(ReplyDraft.Marker(id), ct))
            {
                continue;
            }
            if (await PlaceOneAsync(writer, id, log, now, ct))
            {
                placed++;
            }
        }
        return placed;
    }

    /// <summary>
    /// One written draft into its thread, after the thread is read again: a thread Steve has answered or that holds
    /// another draft since is marked stale instead. Only the draft from its greeting on is placed, with the Portfolio block
    /// built here under one new code; a draft ReplyDraftBody refuses is not placed (RefuseAsync), and a LinkedIn relay's
    /// gets no Gmail draft, its text made ready to paste instead. Answers whether the draft was placed or made ready.
    /// </summary>
    private async Task<bool> PlaceOneAsync(IReplyDraftWriter writer, string id, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        string marker = TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.Marker(id), ct));
        if (ReplyDraft.ReadMarker(marker) is not { } to
            || ReplyDraftBody.Read(TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.DraftPath(id), ct))) is not { } reply)
        {
            return false;
        }
        await ensureFolder(ct);
        if (await StaleAsync(to.Thread, ct) is { } why)
        {
            await store.WriteAsync(ReplyDraft.StalePath(id), TrackerCsvText.Encode($"{why} {now:O}\n"), ct);
            await NoteAsync(new ReplyDraftRow(id, to.Thread, ReplyDraftRow.Stale, why), now, ct);
            log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} not placed the draft for {id}: {why}\n");
            return false;
        }
        if ((reply.Refused ?? (Declines is { } nos && nos.OnFor(ReplyDraft.IsLinkedIn(to.To)) && ReplyDraftBody.FreeDecline(reply.Prose, nos.LowballOn) ? ReplyDraftBody.FreeNo : null)) is { } refused)
        {
            await RefuseAsync(id, marker, to, refused, log, now, ct);
            return false;
        }
        string? code = reply.NoLinks ? null : RefCodes.New(taken ??= await codes.TakenAsync(ct));
        await PutAsync(writer, id, marker, to, ReplyDraftBody.Mail(reply, code), code, log, now, ct);
        return true;
    }

    /// <summary>A reply's mail into its thread's drafts, or on a LinkedIn relay made ready to paste, with its code spooled, its placed file and its row.</summary>
    private async Task PutAsync(IReplyDraftWriter writer, string id, string marker, ThreadReply to, ReplyMail mail, string? code, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        bool linkedIn = ReplyDraft.IsLinkedIn(to.To);
        if (!string.IsNullOrEmpty(code))
        {
            string person = ReplyDraft.MarkerFields(marker).GetValueOrDefault("name") is { Length: > 0 } name ? name : to.To;
            await codes.SpoolAsync(code, person, "", linkedIn ? "LinkedIn" : "Email", to.Thread, ReplyDraft.CodeLane, now, ct);
        }
        if (linkedIn)
        {
            await store.WriteAsync(ReplyDraft.LinkedInPath(id), TrackerCsvText.Encode(mail.Text + "\n"), ct);
            await store.WriteAsync(ReplyDraft.PlacedPath(id), TrackerCsvText.Encode($"{ReplyDraft.LinkedInReady} {now:O}\n"), ct);
            await NoteAsync(new ReplyDraftRow(id, to.Thread, ReplyDraftRow.Placed, ReplyDraft.LinkedInReady), now, ct);
            log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} {ReplyDraft.LinkedInReady} for {id} at {ReplyDraft.LinkedInPath(id)}, no Gmail draft\n");
            return;
        }
        string draftId = await writer.CreateDraftAsync(to, mail, ct);
        await store.WriteAsync(ReplyDraft.PlacedPath(id), TrackerCsvText.Encode($"{draftId} {now:O}\n"), ct);
        // The call watch deletes a placed draft only while its HTML still hashes to this: nobody edited it.
        await store.AppendAsync(CallWatchPass.PlacedPath, TrackerCsvText.Encode($"{draftId}\t{DraftDrop.Hash(CallWatchPass.Normal(mail.Html))}\t{id}\n"), ct);
        await NoteAsync(new ReplyDraftRow(id, to.Thread, ReplyDraftRow.Placed, DraftId: draftId), now, ct);
        log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} placed the draft for {id} in its thread, not sent\n");
    }

    /// <summary>
    /// A refused draft is not placed. The first time, the item is written again once with the reason as its first line,
    /// then the draft is moved aside for it to read, and the row stays queued reading "needs fix: reason"; the second
    /// time, the message closes "not placed: reason" (a stale file and row) and nothing reaches the card.
    /// </summary>
    private async Task RefuseAsync(string id, string marker, ThreadReply to, string reason, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        string at = CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        if (await store.ExistsAsync(ReplyDraft.RefusedPath(id), ct) || ReplyDraft.ReadWaiting(marker) is not { } waiting)
        {
            string closed = $"not placed: {reason}";
            await store.WriteAsync(ReplyDraft.StalePath(id), TrackerCsvText.Encode($"{closed} {now:O}\n"), ct);
            await NoteAsync(new ReplyDraftRow(id, to.Thread, ReplyDraftRow.Stale, closed), now, ct);
            if (reason == ReplyDraftBody.FreeNo && ReplyDraft.ReadWaiting(marker) is { } unwritten && await store.ExistsAsync(ReplyDraft.Card, ct))
            {
                await store.AppendAsync(ReplyDraft.Card, TrackerCsvText.Encode(ReplyDraft.UnwrittenLine(unwritten)), ct);
            }
            log.Append($"{at} {closed}, the draft for {id} was refused a second time and closes; nothing reaches the card but a line for a no\n");
            return;
        }
        await store.EnsureFolderAsync(ReplyDraft.Ready, ct);
        await store.WriteAsync(ReplyDraft.FixTempPath(id), TrackerCsvText.Encode(ReplyDraft.Item(waiting, live: true, now, reason, decline: reason == ReplyDraftBody.FreeNo && Declines is { } nos ? await nos.AskForItemAsync(ct) : null)), ct);
        await store.ReplaceAsync(ReplyDraft.FixTempPath(id), ReplyDraft.FixReadyPath(id), ct);
        await store.ReplaceAsync(ReplyDraft.DraftPath(id), ReplyDraft.RefusedPath(id), ct);
        await NoteAsync(new ReplyDraftRow(id, to.Thread, ReplyDraftRow.Queued, $"needs fix: {reason}"), now, ct);
        log.Append($"{at} needs fix: {reason}, the draft for {id} was not placed; {ReplyDraft.FixReadyPath(id)} is written once\n");
    }

    /// <summary>
    /// An item's screened close (its fit line or red flag line held the message, and it wrote no draft): the screen
    /// records it as it records any screened message, and the message closes stale with the item's words.
    /// </summary>
    private async Task ScreenedAsync(string id, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        string why = TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.ScreenedPath(id), ct)).Trim();
        why = why.StartsWith("screened:", StringComparison.OrdinalIgnoreCase) ? why["screened:".Length..].Trim() : why;
        string marker = TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.Marker(id), ct));
        await ensureFolder(ct);
        string done = await Screen!.RecordItemAsync(id, marker, why, now, ct);
        string closed = ReplyDraft.Clip($"screened: {why}");
        await store.WriteAsync(ReplyDraft.StalePath(id), TrackerCsvText.Encode($"{closed} {now:O}\n"), ct);
        await NoteAsync(new ReplyDraftRow(id, ReplyDraft.ReadMarker(marker)?.Thread, ReplyDraftRow.Stale, closed), now, ct);
        log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} {closed}, the item held {id} and wrote no draft; {done}\n");
    }

    /// <summary>Why a written draft is no longer wanted, read from the thread right before it would be placed, or null.</summary>
    private async Task<string?> StaleAsync(string thread, CancellationToken ct) =>
        await inbox.ThreadHasDraftAsync(thread, ct) ? "another draft is in the thread"
        : await inbox.ThreadNewestSenderAsync(thread, ct) is { } newest && Mail.Address(newest) == HumanMail.Steve ? "Steve has answered the thread"
        : null;

    /// <summary>Writes a decision's row when the rows are on; the file it sits beside is already written.</summary>
    private Task NoteAsync(ReplyDraftRow row, DateTimeOffset now, CancellationToken ct) => rows?.NoteAsync(row, now, ct) ?? Task.CompletedTask;
}
