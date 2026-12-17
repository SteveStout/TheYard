using System.Text;

namespace JobHunt.Application.Features.Ats;

/// <summary>The reply pass's writes to the share and its rows: the folder made once, a read-through row, and a decision's row.</summary>
public sealed partial class ReplyDrafts
{
    private bool folderMade;

    /// <summary>Makes the reply-drafts folder once a pass, and only when the pass writes into it: a pass the rows settle writes nothing.</summary>
    private async Task EnsureFolderAsync(CancellationToken ct)
    {
        if (!folderMade)
        {
            await store.EnsureFolderAsync(ReplyDraft.Folder, ct);
            folderMade = true;
        }
    }

    /// <summary>
    /// Queues one item. The item first, under a name the dispatcher does not read, then the marker, written aside and renamed
    /// over its name in one step, then the item's rename: a pass that stops before the marker is in place starts over, and one
    /// that stops after it finds the item waiting and renames it, once. The row comes last, so a queued row always means the
    /// item is in the queue.
    /// </summary>
    private async Task QueueAsync(WaitingReply reply, string? call, bool only, IReadOnlyList<string> flags, DateTimeOffset now, CancellationToken ct)
    {
        await EnsureFolderAsync(ct);
        await store.EnsureFolderAsync(ReplyDraft.Ready, ct);
        await store.WriteAsync(ReplyDraft.TempPath(reply.Id), TrackerCsvText.Encode(ReplyDraft.Item(reply, drafts is not null, now, call: call, decline: Declines is null ? null : await Declines.AskForItemAsync(ct), only: only)), ct);
        await store.WriteAsync(ReplyDraft.MarkerTempPath(reply.Id), TrackerCsvText.Encode(ReplyDraft.MarkerText(reply, now, flags)), ct);
        await store.ReplaceAsync(ReplyDraft.MarkerTempPath(reply.Id), ReplyDraft.Marker(reply.Id), ct);
        await store.ReplaceAsync(ReplyDraft.TempPath(reply.Id), ReplyDraft.ReadyPath(reply.Id), ct);
        await NoteAsync(new ReplyDraftRow(reply.Id, reply.ThreadId, ReplyDraftRow.Queued), now, ct);
    }

    /// <summary>
    /// The unread LinkedIn conversations the box read (LinkedInInbox), each queued as a decline-only item, its file moved
    /// aside last: a pass that stops between finds the marker the next time and settles the file then.
    /// </summary>
    private async Task<int> InboxAsync(LinkedInInbox inbox, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var reply in await inbox.ReadAsync(log, now, ct))
        {
            await QueueAsync(reply, null, true, [], now, ct);
            log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} queued {ReplyDraft.ReadyPath(reply.Id)} (live), {reply.Name}'s unread LinkedIn conversation the box read\n");
            await inbox.SettleAsync(reply.Id, InboxRead.DoneFolder, ct);
        }
        return inbox.Found;
    }

    /// <summary>An id its files settled that has no row yet gets one, so the next pass settles it from the row.</summary>
    private async Task ReadThroughAsync(string id, string? thread, string status, HashSet<string> withRow, DateTimeOffset now, CancellationToken ct)
    {
        if (Rows is not null && !withRow.Contains(id))
        {
            await NoteAsync(new ReplyDraftRow(id, thread, status), now, ct);
            withRow.Add(id);
        }
    }

    /// <summary>Writes a decision's row when the rows are on; the file it sits beside is already written.</summary>
    private Task NoteAsync(ReplyDraftRow row, DateTimeOffset now, CancellationToken ct) => Rows?.NoteAsync(row, now, ct) ?? Task.CompletedTask;
}
