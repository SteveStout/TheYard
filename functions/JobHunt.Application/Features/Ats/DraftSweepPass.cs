using System.Text;

namespace JobHunt.Application.Features.Ats;

/// <summary>What one sweep did.</summary>
/// <param name="Retired">Dead drafts deleted, or in shadow written as would-retire.</param>
/// <param name="Kept">Drafts someone edited, left in Gmail.</param>
/// <param name="Gone">Drafts already gone from Gmail, recorded so they are not asked for again.</param>
/// <param name="Failed">Drafts whose read or delete failed; each is tried again on the next run.</param>
public sealed record DraftSweepResult(int Retired, int Kept, int Gone, int Failed);

/// <summary>
/// The draft sweep, run by the reply pass's host after placing (DraftSweep): Steve's Drafts folder holds only what waits
/// on him. It reads only the Gmail drafts the Function placed itself, each named by a placed file (a reply item's
/// <c>&lt;id&gt;.placed</c> under inbox-pass/reply-drafts, or a drop folder request's <c>.placed</c> with no <c>deleted=</c>
/// line), oldest first; a draft Steve or a chat wrote has no placed file and is never listed, read or deleted. A draft
/// whose body no longer reads as what was placed is kept, recorded once and never read again. On, a dead one is deleted,
/// its retired file (a drop request's <c>deleted=</c> line) holds the reason and time, its row keeps the status placed with
/// the reason <c>retired: why</c>, and reply-drafts.log gains one line; nothing is sent or drafted, and the message it
/// answered stays in the inbox as it was. In shadow nothing is deleted and nothing is marked: each decision is one line
/// in the day's would-retire file (would-retire, gone or kept), and a draft already in it is not read again that day. At most <see cref="DraftSweep.Most"/>
/// deletes a run.
/// </summary>
/// <param name="store">The job-hunt share.</param>
/// <param name="inbox">The inbox, read only, for whether Steve answered a draft's thread.</param>
/// <param name="drafts">Gmail's drafts: a read and a delete, no send.</param>
/// <param name="on">True when DRAFT_SWEEP reads on.</param>
public sealed class DraftSweepPass(IMergeStore store, IInboxReader inbox, ICallDrafts drafts, bool on)
{
    /// <summary>The reply pass's rows, or null while they are off.</summary>
    public ReplyDraftLedger? Rows { get; init; }

    /// <summary>One run.</summary>
    public async Task<DraftSweepResult> RunAsync(DateTimeOffset now, CancellationToken ct)
    {
        string wouldPath = DraftSweep.WouldPath(now);
        var written = on ? new HashSet<string>() : DraftSweep.Written(await TextAsync(wouldPath, ct));
        var hashes = (await TextAsync(CallWatchPass.PlacedPath, ct)).Split('\n').Select(l => l.TrimEnd('\r').Split('\t')).Where(f => f.Length >= 2)
            .GroupBy(f => f[0], StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last()[1], StringComparer.Ordinal);
        var found = new List<(PlacedDraft Draft, string? Hash, string? Thread)>();
        var names = (await store.ListFilesAsync(ReplyDraft.Folder, ct)).Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        foreach (string name in names.Where(n => n.EndsWith(".placed", StringComparison.Ordinal)))
        {
            string id = name[..^".placed".Length];
            if (!names.Contains($"{id}.retired") && !names.Contains($"{id}.kept")
                && DraftSweep.Read(id, await ListedAsync(ReplyDraft.PlacedPath(id), ct)) is { } draft && !written.Contains(draft.Draft))
            {
                found.Add((draft, hashes.GetValueOrDefault(draft.Draft), null));
            }
        }
        foreach (var entry in (await store.ListFilesAsync(DraftDrop.Folder, ct)).Where(e => e.Name.EndsWith(".placed", StringComparison.Ordinal)))
        {
            var fields = ReplyDraft.MarkerFields(await ListedAsync($"{DraftDrop.Folder}/{entry.Name}", ct));
            if (DraftSweep.Read(entry.Name[..^".placed".Length], fields) is { } draft && !written.Contains(draft.Draft))
            {
                found.Add((draft, fields.GetValueOrDefault("html_sha256"), fields.GetValueOrDefault("thread")));
            }
        }
        var log = new StringBuilder();
        int retired = 0, kept = 0, gone = 0, failed = 0;
        foreach (var (draft, hash, dropThread) in found.OrderBy(f => f.Draft.At).ThenBy(f => f.Draft.Key, StringComparer.Ordinal))
        {
            if (retired >= DraftSweep.Most)
            {
                break;
            }
            try
            {
                var (to, subject, thread, placed) = draft.Dropped
                    ? (await DropToAsync(draft.Key, ct), "", dropThread ?? "", null)
                    : await ItemAsync(draft.Key, hash is null, names, ct);
                if (await drafts.ReadHtmlAsync(draft.Draft, ct) is not { } html)
                {
                    await RecordAsync(draft, to, thread, retire: true, DraftSweep.Gone, wouldPath, log, now, ct);
                    gone++;
                    continue;
                }
                if (!DraftSweep.Unedited(html, hash, placed))
                {
                    await RecordAsync(draft, to, thread, retire: false, hash is null && placed is null ? DraftSweep.Unknown : DraftSweep.Edited, wouldPath, log, now, ct);
                    kept++;
                    continue;
                }
                string? why = DraftSweep.Dead(to, subject, draft.At, now, html)
                    ?? (thread.Length > 0 && await inbox.ThreadNewestSenderAsync(thread, ct) is { } newest && Mail.Address(newest) == HumanMail.Steve ? DraftSweep.Answered : null);
                if (why is null)
                {
                    continue;
                }
                if (on)
                {
                    await drafts.DeleteDraftAsync(draft.Draft, ct);
                }
                await RecordAsync(draft, to, thread, retire: true, why, wouldPath, log, now, ct);
                retired++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One draft that cannot be read or deleted is tried again next run; it never stops the sweep or the pass.
                log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} draft sweep could not finish draft {draft.Draft} ({ex.GetType().Name}); tried again next run\n");
                failed++;
            }
        }
        if (log.Length > 0)
        {
            await store.AppendAsync(ReplyDraft.Log, TrackerCsvText.Encode(log.ToString()), ct);
        }
        return new DraftSweepResult(retired, kept, gone, failed);
    }

    /// <summary>
    /// A reply item's recipient, subject and thread from its marker, and the HTML the placer put in Gmail rebuilt from the
    /// draft file when no hash was kept for it.
    /// </summary>
    private async Task<(string To, string Subject, string Thread, string? Placed)> ItemAsync(string id, bool rebuild, IReadOnlySet<string> names, CancellationToken ct)
    {
        var to = names.Contains($"{id}.md") ? ReplyDraft.ReadMarker(await ListedAsync(ReplyDraft.Marker(id), ct)) : null;
        string? placed = rebuild && names.Contains($"{id}.draft.md") ? DraftSweep.Legacy(await ListedAsync(ReplyDraft.DraftPath(id), ct)) : null;
        return (to?.To ?? "", to?.Subject ?? "", to?.Thread ?? "", placed);
    }

    private async Task<string> DropToAsync(string stem, CancellationToken ct) =>
        ReplyDraft.MarkerFields(await TextAsync(DraftDrop.PlacedPath(stem), ct)).GetValueOrDefault("to", "");

    /// <summary>
    /// One decision written down. Shadow: one line in the day's would-retire file, nothing else. On: the retired or kept
    /// file (a drop request's placed file gains the line), the row's reason, and a log line.
    /// </summary>
    private async Task RecordAsync(PlacedDraft draft, string to, string thread, bool retire, string why, string wouldPath, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        if (!on)
        {
            await store.EnsureFolderAsync(DraftSweep.WouldFolder, ct);
            await store.AppendAsync(wouldPath, TrackerCsvText.Encode(DraftSweep.Line(!retire ? "kept" : why == DraftSweep.Gone ? "gone" : "would-retire", draft, to, why)), ct);
            return;
        }
        string at = CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        string reason = retire ? $"retired: {why}" : $"kept: {why}";
        if (draft.Dropped)
        {
            await store.AppendAsync(DraftDrop.PlacedPath(draft.Key), TrackerCsvText.Encode(retire ? $"deleted={now:O} by the draft sweep: {why}\n" : $"kept={why} {now:O}\n"), ct);
        }
        else
        {
            await store.WriteAsync(retire ? DraftSweep.RetiredPath(draft.Key) : DraftSweep.KeptPath(draft.Key), TrackerCsvText.Encode($"{why} {now:O}\n"), ct);
            if (Rows is not null)
            {
                await Rows.NoteAsync(new ReplyDraftRow(draft.Key, thread.Length > 0 ? thread : null, ReplyDraftRow.Placed, ReplyDraft.Clip(reason), draft.Draft), now, ct);
            }
        }
        log.Append(retire && why != DraftSweep.Gone
            ? $"{at} retired draft {draft.Draft} for {draft.Key}: {why}; deleted in Gmail, nothing sent\n"
            : $"{at} {reason}, draft {draft.Draft} for {draft.Key}; nothing deleted\n");
    }

    /// <summary>A file the folder's listing named: read with no existence check first.</summary>
    private async Task<string> ListedAsync(string path, CancellationToken ct) => TrackerCsvText.Decode(await store.ReadAsync(path, ct));

    private async Task<string> TextAsync(string path, CancellationToken ct) =>
        await store.ExistsAsync(path, ct) ? TrackerCsvText.Decode(await store.ReadAsync(path, ct)) : string.Empty;
}
