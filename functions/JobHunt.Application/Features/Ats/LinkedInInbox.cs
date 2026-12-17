using System.Globalization;
using System.Text;

namespace JobHunt.Application.Features.Ats;

/// <summary>
/// The second source of LinkedIn's decided nos. LinkedIn sends no Gmail notice for some messages, and mails an InMail from
/// an address the pass drops as a machine's, so the box reads the unread conversations in its own Chrome and spools one
/// file each (InboxRead). This settles every file once: one that does not read, a blacklisted sender, a message a Gmail
/// notice's item already covers, pay at or above his ask and a sender the reply screen holds get nothing and one log line,
/// and the conversation stays unread for Steve. The rest are handed back to be queued as decline-only items, or in shadow
/// are listed. It never decides a class and never sends.
/// </summary>
/// <param name="store">The job-hunt share.</param>
/// <param name="declines">The decided nos, for his ask and the blacklist.</param>
/// <param name="screen">The pass's reply screen.</param>
/// <param name="on">True when LINKEDIN_INBOX_READ reads on.</param>
public sealed class LinkedInInbox(IMergeStore store, ReplyDeclines declines, ReplyScreenPass screen, bool on)
{
    /// <summary>How much earlier than the message a notice may read and still be its own: LinkedIn shows minutes, Gmail seconds.</summary>
    private static readonly TimeSpan Slack = TimeSpan.FromMinutes(5);

    /// <summary>The messages to queue this pass, oldest first; empty in shadow. Each file is settled before its item is written, except the ones handed back.</summary>
    /// <param name="log">The pass's log.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<IReadOnlyList<WaitingReply>> ReadAsync(StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        var queue = new List<WaitingReply>();
        if (on)
        {
            await ReturnShadowAsync(ct);
        }
        var files = (await store.ListFilesAsync(InboxRead.Folder, ct)).Where(f => f.Name.EndsWith(".json", StringComparison.Ordinal))
            .OrderBy(f => f.LastWritten).ThenBy(f => f.Name, StringComparer.Ordinal).Take(InboxRead.Most);
        foreach (var file in files)
        {
            string name = file.Name[..^".json".Length];
            if (!InboxRead.IsId(name))
            {
                continue;
            }
            var read = InboxRead.Read(TrackerCsvText.Decode(await store.ReadAsync(InboxRead.Path(name), ct)));
            string? why = read is null || read.Id != name ? "the file does not read" : await WhyNotAsync(read, now, ct);
            string at = CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            if (why is not null || read is null)
            {
                log.Append($"{at} linkedin inbox {name}: {why}\n");
                await SettleAsync(name, InboxRead.DoneFolder, ct);
                continue;
            }
            Found++;
            if (on)
            {
                queue.Add(read.Reply());
                continue;
            }
            await store.EnsureFolderAsync(InboxRead.WouldFolder, ct);
            await store.AppendAsync(InboxRead.WouldPath(DateOnly.FromDateTime(CentralClock.Local(now))), TrackerCsvText.Encode(read.WouldLine(now)), ct);
            log.Append($"{at} linkedin inbox {name}: would queue a decline-only item for {read.Person} ({InboxRead.Setting} shadow)\n");
            await SettleAsync(name, InboxRead.ShadowFolder, ct);
        }
        return queue;
    }

    /// <summary>Puts back what shadow set aside, so the pass that turns the switch on reads it by the same rules.</summary>
    private async Task ReturnShadowAsync(CancellationToken ct)
    {
        foreach (var file in (await store.ListFilesAsync(InboxRead.ShadowFolder, ct)).Where(f => f.Name.EndsWith(".json", StringComparison.Ordinal) && InboxRead.IsId(f.Name[..^".json".Length])))
        {
            await store.ReplaceAsync($"{InboxRead.ShadowFolder}/{file.Name}", $"{InboxRead.Folder}/{file.Name}", ct);
        }
    }

    /// <summary>Conversations that became items, or in shadow would have.</summary>
    public int Found { get; private set; }

    /// <summary>Moves a settled file out of the folder the pass lists; one already there from a pass that stopped is replaced.</summary>
    /// <param name="id">The box's id.</param>
    /// <param name="folder">Where it goes.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task SettleAsync(string id, string folder, CancellationToken ct)
    {
        await store.EnsureFolderAsync(folder, ct);
        await store.ReplaceAsync(InboxRead.Path(id), $"{folder}/{id}.json", ct);
    }

    /// <summary>Why a conversation gets no item, or null when the decision path should read it.</summary>
    private async Task<string?> WhyNotAsync(InboxRead read, DateTimeOffset now, CancellationToken ct)
    {
        if (await declines.BlacklistedAsync(read.Company, read.Person, ct))
        {
            return "blacklisted, nothing is queued or written";
        }
        if (await CoveredAsync(read, now, ct) is { } covered)
        {
            return covered;
        }
        if (read.AtAsk(await declines.AskAsync(ct)))
        {
            return "pay at or above the ask, left unread for Steve";
        }
        if (now - read.At > InboxRead.Window)
        {
            return "older than two days, left unread for Steve";
        }
        if (read.Newest.Length > InboxRead.NewestCap)
        {
            return "too long to read whole, left unread for Steve";
        }
        var message = new InboxMessage(read.Id, read.Thread, $"\"{read.Person.Replace("\"", "", StringComparison.Ordinal)}\" <{ReplyDraft.NoticeAddress}>", read.Subject, read.At, read.Newest);
        var (judged, verdict) = await screen.JudgeAsync(message, false, ct);
        return !verdict.Screened ? null : $"screened: {verdict.Reason}; {await screen.RecordAsync(read.Id, judged, verdict, now, ct)}";
    }

    /// <summary>The item that already has this message: its own marker, or a LinkedIn notice's for the same person that came with it or after it.</summary>
    private async Task<string?> CoveredAsync(InboxRead read, DateTimeOffset now, CancellationToken ct)
    {
        if (await store.ExistsAsync(ReplyDraft.Marker(read.Id), ct))
        {
            // A pass that stopped after the marker left the item under its other name: queue it again, over itself.
            return await store.ExistsAsync(ReplyDraft.TempPath(read.Id), ct) ? null : "already an item";
        }
        string person = PoliteNoRules.Person(read.Person);
        var markers = (await store.ListFilesAsync(ReplyDraft.Folder, ct)).Where(f => f.Name.EndsWith(".md", StringComparison.Ordinal) && f.LastWritten >= now - OpenReplies.Span * 2);
        foreach (string id in markers.Select(f => f.Name[..^".md".Length]).Where(ReplyDraftRow.IsMessageId).Order(StringComparer.Ordinal))
        {
            var waiting = ReplyDraft.ReadWaiting(TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.Marker(id), ct)));
            if (waiting is not null && ReplyDraft.IsLinkedIn(waiting.To) && PoliteNoRules.Person(waiting.Name) == person && waiting.At >= read.At - Slack)
            {
                return $"covered by the item of {id}, the same person's";
            }
        }
        return null;
    }
}
