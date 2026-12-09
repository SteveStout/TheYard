using System.Text;

namespace JobHunt.Application.Features.Ats;

/// <summary>
/// Puts a draft into a Gmail thread. There is no send here on purpose: the port has one write, a draft, and
/// ReplyDraftTests holds it to that.
/// </summary>
public interface IReplyDraftWriter
{
    /// <summary>Writes the draft, its plain and HTML parts, into the thread with the reply headers that keep it there, and answers its id.</summary>
    Task<string> CreateDraftAsync(ThreadReply reply, ReplyMail mail, CancellationToken ct);
}

/// <summary>What one reply pass did.</summary>
/// <param name="Read">Messages read from the inbox window.</param>
/// <param name="Waiting">Of them, from a person on a job thread (the tracker knows the address or the work domain) with no draft and no answer from Steve.</param>
/// <param name="Queued">Items queued this pass.</param>
/// <param name="Already">Messages an earlier pass queued.</param>
/// <param name="Placed">Drafts the items wrote that this pass put into Gmail, or made ready for LinkedIn.</param>
/// <param name="Skipped">Messages this pass found on a thread the tracker does not know, which get no item and no draft.</param>
/// <param name="Rows">With the rows on, the window's ids that have a row in jobhunt.ReplyDrafts.</param>
/// <param name="Mismatch">Queued rows the files contradicted (placed or stale on the share), each moved to match.</param>
/// <param name="SqlError">SQL calls that failed; the pass went on on its files.</param>
/// <param name="Screened">Messages the reply screen held, or in shadow would have held.</param>
public sealed record ReplyDraftPass(int Read, int Waiting, int Queued, int Already, int Placed, int Skipped = 0, int Rows = 0, int Mismatch = 0, int SqlError = 0, int Screened = 0)
{
    /// <summary>Messages the call watch read as a booked call cancelled or moved.</summary>
    public int CallChanges { get; init; }

    /// <summary>Decided nos sent and read back, or in shadow written as would-sends.</summary>
    public int Declined { get; init; }
}

/// <summary>
/// A reply reaches Steve with a draft (ReplyDraft): every firing reads the inbox of the last two hours for a message a
/// person wrote on a job thread, one whose writer's address or work domain is on a tracker row, that has no draft and
/// whose newest message is not his, and queues one dispatcher item for each: the item under a name the dispatcher does
/// not read, then the marker, written aside and renamed into place, then the item's rename, so a pass that stops part
/// way is finished by the next and a message gets one item. A message on any other thread gets no item and no draft,
/// and one log line, once. Then each draft an item has written is put into its thread's Gmail drafts, with the reply
/// headers that keep it there, by a writer that cannot send, once, and only when live, after the thread is read again:
/// a thread Steve has answered or that holds another draft since gets no draft, and the written one is marked stale. A
/// dry pass leaves the draft on the share. With <see cref="Rows"/> set, the rows decide: an id with a row costs the share
/// nothing, a draft is looked for only while its row is queued, and the files decide only for an id with no row, or
/// for the whole pass after a SQL error (ReplyDraftLedger). Before any marker or item, every person's message passes the
/// reply screen (ReplyScreen): with <see cref="ScreenOn"/>, a screened one gets no item, no draft and no card line, one
/// logged reason, a tracker row and the archive; in shadow the pass writes what it would screen and carries on as before.
/// With <see cref="Calls"/> set, every message read is first shown to the call watch (CallWatchPass), and an item for a
/// cancelled or moved call carries its class.
/// </summary>
/// <param name="store">The job-hunt share.</param>
/// <param name="inbox">The inbox, read only.</param>
/// <param name="drafts">The draft writer, or null on a dry pass.</param>
/// <param name="time">The clock.</param>
public sealed class ReplyDrafts(IMergeStore store, IInboxReader inbox, IReplyDraftWriter? drafts, TimeProvider time)
{
    /// <summary>The most messages one firing reads.</summary>
    public const int Most = 50;

    /// <summary>GitHub's mail, every address at the domain: the coding lanes' notifications, never a person on a job thread.</summary>
    public static IReadOnlyList<string> NotFrom { get; } = ["notifications@github.com", "github.com"];

    /// <summary>The rows beside the files, or null while jobhunt.ReplyDrafts is not there.</summary>
    public ReplyDraftLedger? Rows { get; init; }

    /// <summary>
    /// The mail this reads: the inbox, the window and no older, nothing Steve sent, nothing from GitHub. The search asks for
    /// the window itself, so a message older than it is never listed, never read and never needs a mark.
    /// </summary>
    /// <param name="now">Now.</param>
    public static MailSearch SearchAt(DateTimeOffset now) =>
        new([], [], InboxOnly: true, NotFromMe: true, After: now - ReplyDraft.Window, NotFrom: NotFrom);

    /// <summary>
    /// With the rows on, a first pass in this process also gives every open marker its row (one listing of the folder):
    /// a marker queued before the rows were written has none, and with the rows deciding it would never be placed.
    /// </summary>
    public bool Backfill { get; init; }

    /// <summary>True when REPLY_SCREEN reads on: a screened message is held back. False, shadow: it is only written down.</summary>
    public bool ScreenOn { get; init; }

    /// <summary>The inbox's archive, for a screened message; null leaves it in the inbox and the screened line says so.</summary>
    public IMessageArchive? Archive { get; init; }

    /// <summary>The call watch, which sees every message read before any other check; null watches nothing.</summary>
    public CallWatchPass? Calls { get; init; }

    /// <summary>The decided nos (ReplyDeclines): the item's decline step, a red message as class C, a decline file before its draft.</summary>
    public ReplyDeclines? Declines { get; init; }

    /// <summary>One pass: queue an item for each waiting message, then place the drafts the items wrote.</summary>
    public async Task<ReplyDraftPass> RunAsync(CancellationToken ct)
    {
        DateTimeOffset now = time.GetUtcNow();
        var log = new StringBuilder();
        int read = 0, waiting = 0, queued = 0, already = 0, skipped = 0;
        KnownContacts? known = null;
        var threads = new HashSet<string>(StringComparer.Ordinal);
        var window = await inbox.FindInThreadsAsync(SearchAt(now), Most, ct);
        var screen = new ReplyScreenPass(store, inbox, Archive, ScreenOn);
        var placer = new ReplyDraftPlacer(store, inbox, Rows, EnsureFolderAsync) { Screen = screen, Declines = Declines };
        var people = new OpenReplies(store);
        IReadOnlySet<string>? names = Rows is not null && Backfill ? await placer.BackfillAsync(now, ct) : null;
        // The rows of the window's ids, one query; null with the rows off or after a SQL error, and then the files decide.
        var settled = Rows is null ? null : await Rows.FindAsync([.. window.Select(w => w.Id).Distinct(StringComparer.Ordinal)], ct);
        var withRow = new HashSet<string>(settled?.Keys ?? [], StringComparer.Ordinal);
        if (Rows is null || settled is null)
        {
            await EnsureFolderAsync(ct);  // the files decide, as they did before the rows: the folder is made first
        }
        foreach (var (id, thread) in window)
        {
            // A message with a row is settled by it and costs the share nothing. A skipped one holds no thread; one queued,
            // placed or stale holds its thread, so an older message in that thread is not queued beside it. A queued row is
            // written after its item's rename, so it never has an item left to finish.
            if (settled is not null && settled.TryGetValue(id, out var row))
            {
                if (row.Status != ReplyDraftRow.Skipped && (thread is null || threads.Add(thread)))
                {
                    already++;
                }
                continue;
            }
            // A message an earlier pass skipped or marked is settled by its file, so it is not read again: rereading the
            // same fifty in full every five minutes is what ran the user's Gmail quota out. It still holds its thread, as
            // it did when it was read, so an older message in that thread is not queued beside it. With the rows deciding,
            // the files of an id with no row are read from one listing of the folder a pass, not two calls an id.
            if (settled is not null)
            {
                names ??= (await store.ListFilesAsync(ReplyDraft.Folder, ct)).Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
            }
            bool skippedBefore = names is not null && settled is not null ? names.Contains($"{id}.skipped") : await store.ExistsAsync(ReplyDraft.SkippedPath(id), ct);
            if (skippedBefore || (names is not null && settled is not null ? names.Contains($"{id}.md") : await store.ExistsAsync(ReplyDraft.Marker(id), ct)))
            {
                bool first = thread is null || threads.Add(thread);
                string files = names is not null ? ReplyDraftRow.FromFiles(id, names) ?? ReplyDraftRow.Queued : skippedBefore ? ReplyDraftRow.Skipped : ReplyDraftRow.Queued;
                if (skippedBefore || !first)
                {
                    await ReadThroughAsync(id, thread, files, withRow, now, ct);
                    continue;
                }
                if (await store.ExistsAsync(ReplyDraft.TempPath(id), ct))
                {
                    await store.ReplaceAsync(ReplyDraft.TempPath(id), ReplyDraft.ReadyPath(id), ct);
                    await NoteAsync(new ReplyDraftRow(id, thread, ReplyDraftRow.Queued), now, ct);
                    withRow.Add(id);
                    queued++;
                    log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} queued {ReplyDraft.ReadyPath(id)}, finishing a pass that stopped before it\n");
                    continue;
                }
                await ReadThroughAsync(id, thread, files, withRow, now, ct);
                already++;
                continue;
            }
            var message = await inbox.ReadAsync(id, ct);
            read++;
            if (now - message.At > ReplyDraft.Window || !HumanMail.IsPerson(message.Address) || !threads.Add(message.ThreadId))
            {
                continue;
            }
            // Before the draft and answered checks: a thread holding a day-before draft is the one a cancellation must reach.
            known ??= Calls is null ? null : ReplyDraft.Known(await screen.TrackerAsync(ct));
            var change = Calls is null ? null : await Calls.SeeAsync(message, ReplyDraft.IsJobThread(message.Address, known!), await screen.TrackerAsync(ct), now, ct);
            if (await inbox.ThreadHasDraftAsync(message.ThreadId, ct)
                || await inbox.ThreadNewestSenderAsync(message.ThreadId, ct) is { } newest && Mail.Address(newest) == HumanMail.Steve)
            {
                continue;
            }
            if ((ReplyDraft.Noise(message.Subject, message.Text) ?? ReplySender.Of(message.Address, message.Subject) ?? ReplyDraft.Alert(message.Subject, message.Text)) is { } noise)
            {
                await EnsureFolderAsync(ct);
                await store.WriteAsync(ReplyDraft.SkippedPath(message.Id), TrackerCsvText.Encode($"{now:O}\n"), ct);
                await NoteAsync(new ReplyDraftRow(message.Id, message.ThreadId, ReplyDraftRow.Skipped, noise), now, ct);
                withRow.Add(message.Id);
                log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} skipped {message.Id}: {noise}, no reply is drafted\n");
                skipped++;
                continue;
            }
            known ??= ReplyDraft.Known(await screen.TrackerAsync(ct));
            bool job = ReplyDraft.IsJobThread(message.Address, known);
            var (judged, verdict) = await screen.JudgeAsync(message, job, ct);
            if (verdict.Screened)
            {
                string done = await screen.RecordAsync(message.Id, judged, verdict, now, ct);
                if (screen.On)
                {
                    await EnsureFolderAsync(ct);
                    await store.WriteAsync(ReplyDraft.SkippedPath(message.Id), TrackerCsvText.Encode($"screened {now:O}\n"), ct);
                    await NoteAsync(new ReplyDraftRow(message.Id, message.ThreadId, ReplyDraftRow.Skipped, ReplyDraft.Clip($"screened: {verdict.Reason}")), now, ct);
                    withRow.Add(message.Id);
                    log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} screened {message.Id}: {verdict.Reason}; {done}; no item, no draft\n");
                    if (Declines is not null && verdict.Check != "blacklist")
                    {
                        log.Append(await Declines.RedAsync(message, verdict, now, ct));
                    }
                    skipped++;
                    continue;
                }
                log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} would screen {message.Id}: {verdict.Reason} (REPLY_SCREEN shadow), the pass carries on as before\n");
            }
            if (!job)
            {
                await EnsureFolderAsync(ct);
                await store.WriteAsync(ReplyDraft.SkippedPath(message.Id), TrackerCsvText.Encode($"{now:O}\n"), ct);
                await NoteAsync(new ReplyDraftRow(message.Id, message.ThreadId, ReplyDraftRow.Skipped, "not a job thread"), now, ct);
                withRow.Add(message.Id);
                log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} skipped {message.Id}: not a job thread, no tracker row holds the writer's address or work domain\n");
                skipped++;
                continue;
            }
            var reply = new WaitingReply(message.Id, message.ThreadId, message.Address, message.Name, message.Subject, message.At, message.Text, message.MessageId, message.References);
            // One conversation, one item: a second message from a person whose item is still open joins that item's marker.
            if (await people.FindAsync(reply.To, reply.Name, now, ct) is { } open)
            {
                await EnsureFolderAsync(ct);
                await store.AppendAsync(ReplyDraft.Marker(open), TrackerCsvText.Encode(OpenReplies.Joined(reply)), ct);
                await store.WriteAsync(ReplyDraft.SkippedPath(reply.Id), TrackerCsvText.Encode($"joined {open} {now:O}\n"), ct);
                await NoteAsync(new ReplyDraftRow(reply.Id, reply.ThreadId, ReplyDraftRow.Skipped, $"joined the open item of {open}"), now, ct);
                withRow.Add(reply.Id);
                log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} joined {reply.Id} to the open item of {open}, the same person's; no second item\n");
                already++;
                continue;
            }
            waiting++;
            // The item first, under a name the dispatcher does not read, then the marker, written aside and renamed over its
            // name in one step, then the item's rename: a pass that stops before the marker is in place starts over, and one
            // that stops after it finds the item waiting and renames it, once. The row comes last, so a queued row always
            // means the item is in the queue.
            await EnsureFolderAsync(ct);
            await store.EnsureFolderAsync(ReplyDraft.Ready, ct);
            await store.WriteAsync(ReplyDraft.TempPath(reply.Id), TrackerCsvText.Encode(ReplyDraft.Item(reply, drafts is not null, now, call: change?.Class, decline: Declines is null ? null : new DeclineAsk(Declines.On, await Declines.TargetsAsync(ct)))), ct);
            await store.WriteAsync(ReplyDraft.MarkerTempPath(reply.Id), TrackerCsvText.Encode(ReplyDraft.MarkerText(reply, now, verdict.Flags)), ct);
            await store.ReplaceAsync(ReplyDraft.MarkerTempPath(reply.Id), ReplyDraft.Marker(reply.Id), ct);
            await store.ReplaceAsync(ReplyDraft.TempPath(reply.Id), ReplyDraft.ReadyPath(reply.Id), ct);
            await NoteAsync(new ReplyDraftRow(reply.Id, reply.ThreadId, ReplyDraftRow.Queued), now, ct);
            withRow.Add(reply.Id);
            people.Add(reply);
            queued++;
            log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} queued {ReplyDraft.ReadyPath(reply.Id)} ({(drafts is null ? "dry" : "live")})\n");
        }
        if (drafts is not null)
        {
            await placer.SettleDeclinesAsync(log, now, ct);
        }
        int placed = drafts is null ? 0
            : Rows is { Broken: false } && settled is not null ? await placer.FromRowsAsync(drafts, log, names, now, ct)
            : await placer.FromFilesAsync(drafts, log, now, ct);
        if (log.Length > 0)
        {
            await EnsureFolderAsync(ct);
            await store.AppendAsync(ReplyDraft.Log, TrackerCsvText.Encode(log.ToString()), ct);
        }
        if (Rows is null)
        {
            return new ReplyDraftPass(read, waiting, queued, already, placed, skipped) { Screened = screen.Screened, CallChanges = Calls?.Found ?? 0, Declined = Declines?.Count ?? 0 };
        }
        Rows.Settle(window.Select(w => w.Id).Distinct(StringComparer.Ordinal).Count(withRow.Contains));
        return new ReplyDraftPass(read, waiting, queued, already, placed, skipped, Rows.Rows, Rows.Mismatch, Rows.SqlErrors, screen.Screened) { CallChanges = Calls?.Found ?? 0, Declined = Declines?.Count ?? 0 };
    }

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
