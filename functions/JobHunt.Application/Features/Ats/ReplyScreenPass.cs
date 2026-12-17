using System.Globalization;

namespace JobHunt.Application.Features.Ats;

/// <summary>
/// The reply screen's share side for one pass (ReplyScreen holds the checks): the tracker, BLACKLIST.md and the seen
/// file read once each and only when a message reaches the screen, the thread read for Steve's own messages, and what a
/// screened message leaves. On, that is one line in inbox-pass/screened/&lt;day&gt;.tsv, one row in the tracker's spool
/// (once a company in 30 days), and the message out of the inbox the way the ATS sweep archives it, never deleted. In
/// shadow it is one line in inbox-pass/would-screen/&lt;day&gt;.tsv and nothing else changes.
/// </summary>
/// <param name="store">The job-hunt share.</param>
/// <param name="inbox">The inbox, read only, for the thread's senders.</param>
/// <param name="archive">The archive, or null, when a screened message stays where it is and the line says so.</param>
/// <param name="on">True when REPLY_SCREEN reads on.</param>
public sealed class ReplyScreenPass(IMergeStore store, IInboxReader inbox, IMessageArchive? archive, bool on)
{
    private IReadOnlyList<string[]>? tracker;
    private Blacklist? blacklist;
    private List<SeenContact>? seen;
    private readonly List<string[]> rowed = [];

    /// <summary>True when the screen holds a message back; false when it only writes what it would hold.</summary>
    public bool On => on;

    /// <summary>The messages this pass screened, or would have.</summary>
    public int Screened { get; private set; }

    /// <summary>The tracker's rows, read once a pass; an absent tracker has none.</summary>
    public async Task<IReadOnlyList<string[]>> TrackerAsync(CancellationToken ct) =>
        tracker ??= await store.ExistsAsync(MergePaths.Master, ct) ? TrackerCsvText.Parse(TrackerCsvText.Decode(await store.ReadAsync(MergePaths.Master, ct))) : [];

    /// <summary>The verdict for one person's message; a job thread's first contact is added to the seen file.</summary>
    /// <param name="message">The message as read.</param>
    /// <param name="jobThread">Whether the tracker knows the writer.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<(ScreenMessage Message, ScreenVerdict Verdict)> JudgeAsync(InboxMessage message, bool jobThread, CancellationToken ct)
    {
        bool steve = jobThread && (await inbox.ThreadSendersAsync(message.ThreadId, ct)).Any(from => Mail.Address(from) == HumanMail.Steve);
        var m = new ScreenMessage(message.Address, message.Name, message.Subject, message.Text, message.At, jobThread, steve, message.Labels);
        var files = new ScreenFiles(blacklist ??= await BlacklistAsync(ct), await TrackerAsync(ct), seen ??= await SeenAsync(ct));
        var verdict = ReplyScreen.Judge(m, files);
        if (jobThread && !steve && verdict.Check is null or "first contact")
        {
            var contact = FirstContact.Seen(m);
            seen.Add(contact);
            await store.EnsureFolderAsync("inbox-pass", ct);
            await store.AppendAsync(ReplyScreen.SeenPath, TrackerCsvText.Encode(FirstContact.SeenLine(contact)), ct);
        }
        return (m, verdict);
    }

    /// <summary>
    /// What a screened message leaves, and answers it in a few words for the pass's log: on, the screened line, the row
    /// (once a company in 30 days) and the archive, read back; in shadow, the would-screen line only.
    /// </summary>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="m">The message.</param>
    /// <param name="v">Its verdict.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<string> RecordAsync(string id, ScreenMessage m, ScreenVerdict v, DateTimeOffset now, CancellationToken ct)
    {
        Screened++;
        var day = DateOnly.FromDateTime(CentralClock.Local(now));
        if (!on)
        {
            await store.EnsureFolderAsync("inbox-pass/would-screen", ct);
            await store.AppendAsync(ReplyScreen.WouldScreenPath(day), TrackerCsvText.Encode(ReplyScreen.Line(id, m, v, "shadow: nothing done")), ct);
            return "would screen (shadow), nothing done";
        }
        string done = string.Empty;
        var rows = await TrackerAsync(ct);
        if (!ReplyScreen.RowedLately(v.Company, m.Address, [.. rows, .. rowed], day))
        {
            var row = ReplyScreen.Row(id, m, v);
            string name = $"{now.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}Z-replyscreen-{id}.csv";
            await store.EnsureFolderAsync(AtsSweep.Spool, ct);
            await store.WriteAsync($"{AtsSweep.Spool}/{name}", TrackerCsvText.Encode(TrackerCsvText.Line(row) + "\r\n"), ct);
            rowed.Add(["NA", .. row]);
            done = $"row {name}; ";
        }
        done += InboxRead.IsId(id) ? "left unread on LinkedIn" : archive is null ? "not archived: no archive this pass" : await archive.ArchiveAsync(id, ct) ? "archived" : "archive FAILED: INBOX still on it";
        await store.EnsureFolderAsync("inbox-pass/screened", ct);
        await store.AppendAsync(ReplyScreen.ScreenedPath(day), TrackerCsvText.Encode(ReplyScreen.Line(id, m, v, done)), ct);
        return done;
    }

    /// <summary>
    /// An item's own screened close (its fit line or red flag line held it): the message as its marker keeps it, its
    /// verdict the item's words, recorded as any screened message is.
    /// </summary>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="marker">The marker's text.</param>
    /// <param name="why">The item's verdict line.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<string> RecordItemAsync(string id, string marker, string why, DateTimeOffset now, CancellationToken ct)
    {
        var waiting = ReplyDraft.ReadWaiting(marker);
        var fields = ReplyDraft.MarkerFields(marker);
        string address = (waiting?.To ?? fields.GetValueOrDefault("to", "")).Trim().ToLowerInvariant();
        var m = new ScreenMessage(address, waiting?.Name ?? "", waiting?.Subject ?? "", waiting?.Text ?? "", waiting?.At ?? now, true, false, []);
        var companies = ReplyScreen.Companies(address, m.Name, await TrackerAsync(ct));
        string company = ReplyScreen.CompanyOf(address, m.Name, companies);
        return await RecordAsync(id, m, new ScreenVerdict("item", $"red: {why}", [], company), now, ct);
    }

    private async Task<Blacklist> BlacklistAsync(CancellationToken ct) =>
        await store.ExistsAsync(Blacklist.File, ct) ? Blacklist.Read(TrackerCsvText.Decode(await store.ReadAsync(Blacklist.File, ct))) : Blacklist.None;

    private async Task<List<SeenContact>> SeenAsync(CancellationToken ct) =>
        await store.ExistsAsync(ReplyScreen.SeenPath, ct) ? [.. FirstContact.ReadSeen(TrackerCsvText.Decode(await store.ReadAsync(ReplyScreen.SeenPath, ct)))] : [];
}
