using System.Text;

namespace JobHunt.Application.Features.Ats;

/// <summary>
/// The drop folder's Gmail port: a draft, its read-back, and the delete of a draft the folder placed itself. There is no
/// send on purpose, and DraftDropTests holds it to that.
/// </summary>
public interface IDropDraftWriter
{
    /// <summary>Writes the draft, its plain and HTML parts, into the thread (a new one when the thread is empty) and answers its id and its message's id.</summary>
    Task<(string DraftId, string MessageId)> CreateDraftAsync(ThreadReply reply, ReplyMail mail, CancellationToken ct);

    /// <summary>The draft's HTML part as Gmail stored it, or null when the draft is gone.</summary>
    Task<string?> ReadHtmlAsync(string draftId, CancellationToken ct);

    /// <summary>Deletes a draft; one already gone is no error.</summary>
    Task DeleteDraftAsync(string draftId, CancellationToken ct);
}

/// <summary>What one look at the drop folder did.</summary>
/// <param name="Open">Requests with no answer when the folder was listed.</param>
/// <param name="Placed">Of them, placed as Gmail drafts.</param>
/// <param name="Refused">Of them, refused with a reason.</param>
/// <param name="Deleted">Drafts the folder had placed that a request replaced or retired.</param>
/// <param name="Wrapped">Placed drafts whose read-back held a google.com/url link, each a defect.</param>
public sealed record DraftDropResult(int Open, int Placed, int Refused, int Deleted, int Wrapped);

/// <summary>
/// A session's email reaches Gmail with links that open (DraftDrop): the reply pass, when live, lists the drop folder once
/// and places each request with no answer as one Gmail draft, then writes its placed file; or writes its refused file with
/// the reason. A request answering a message carries that message's thread, Message-ID and References, and is refused when
/// Steve has answered the thread since. A request that replaces a draft this folder placed deletes that draft first, so one
/// stands; a draft the folder did not place is never deleted. A request with no body that replaces one of the folder's own
/// drafts only retires it. With no writer (a dry pass) nothing is listed, read or written.
/// </summary>
/// <param name="store">The job-hunt share.</param>
/// <param name="inbox">The inbox, read only, for the message a request answers and its thread's newest sender.</param>
/// <param name="drafts">The draft port, or null on a dry pass.</param>
public sealed class DraftDropPass(IMergeStore store, IInboxReader inbox, IDropDraftWriter? drafts)
{
    /// <summary>The drafts this folder placed, by draft id to the request that placed it; read only when a request replaces one.</summary>
    private Dictionary<string, string>? own;

    private int placed, refused, deleted, wrapped;

    /// <summary>One look: one listing, then each open request in name order, once.</summary>
    public async Task<DraftDropResult> RunAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (drafts is null)
        {
            return new DraftDropResult(0, 0, 0, 0, 0);
        }
        var names = (await store.ListFilesAsync(DraftDrop.Folder, ct)).Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        var open = names.Where(n => n.EndsWith(DraftDrop.Suffix, StringComparison.Ordinal)).Select(DraftDrop.Stem)
            .Where(stem => !names.Contains($"{stem}.placed") && !names.Contains($"{stem}.refused")).Order(StringComparer.Ordinal).ToList();
        var log = new StringBuilder();
        foreach (string stem in open)
        {
            try
            {
                await OneAsync(drafts, stem, names, log, now, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A request Gmail or the share will not take is answered, not tried every five minutes: the session reads why and writes a new one.
                await RefuseAsync(stem, "", $"failed: {ex.GetType().Name}: {First(ex.Message)}", log, now, ct);
            }
        }
        if (log.Length > 0)
        {
            await store.AppendAsync(DraftDrop.Log, TrackerCsvText.Encode(log.ToString()), ct);
        }
        return new DraftDropResult(open.Count, placed, refused, deleted, wrapped);
    }

    private async Task OneAsync(IDropDraftWriter writer, string stem, IReadOnlySet<string> names, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        if (DraftDrop.Read(TrackerCsvText.Decode(await store.ReadAsync(DraftDrop.RequestPath(stem), ct))) is not { } request)
        {
            await RefuseAsync(stem, "", DraftDrop.Unreadable, log, now, ct);
            return;
        }
        string old = request.Replaces.Trim();
        string? owner = old.Length > 0 && (own ??= await OwnAsync(names, ct)).TryGetValue(old, out string? by) ? by : null;
        if (DraftDrop.Refusal(request) is { } why)
        {
            if (why == DraftDrop.NoBody && owner is not null)
            {
                await RetireAsync(writer, old, owner, stem, now, ct);
                why = $"{why}; deleted {old}, which {owner} placed";
            }
            await RefuseAsync(stem, request.Lane, why + Kept(old, owner), log, now, ct);
            return;
        }
        var (reply, notThere) = await ReplyAsync(request, ct);
        if (reply is null)
        {
            await RefuseAsync(stem, request.Lane, notThere, log, now, ct);
            return;
        }
        if (owner is not null)
        {
            await RetireAsync(writer, old, owner, stem, now, ct);
        }
        var (draftId, messageId) = await writer.CreateDraftAsync(reply, new ReplyMail(request.Plain, request.Markup), ct);
        string readBack = DraftDrop.ReadBack(await writer.ReadHtmlAsync(draftId, ct));
        await AnswerAsync(DraftDrop.PlacedPath(stem), DraftDrop.Placed(draftId, messageId, now, request, owner is null ? "" : old, readBack), ct);
        placed++;
        wrapped += readBack == "wrapped" ? 1 : 0;
        log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} placed {stem} as draft {draftId}, not sent; read back {readBack}{(readBack == "wrapped" ? ", a defect" : "")}{Kept(old, owner)}\n");
    }

    /// <summary>
    /// Where the draft goes: a new thread, or the given one, or the thread of the message it answers with that message's
    /// Message-ID and References and, with no subject given, its subject with one Re: in front. No reply, and why, when the
    /// message answered sits in another thread than the one named, or Steve has answered its thread since.
    /// </summary>
    private async Task<(ThreadReply? Reply, string Why)> ReplyAsync(DraftRequest request, CancellationToken ct)
    {
        string to = Mail.Address(request.To), thread = request.Thread.Trim(), subject = request.Subject.Trim();
        if (request.InReplyTo.Trim() is not { Length: > 0 } answered)
        {
            return (new ThreadReply(thread, to, subject, "", ""), "");
        }
        var message = await inbox.ReadAsync(answered, ct);
        if (thread.Length > 0 && thread != message.ThreadId)
        {
            return (null, DraftDrop.OtherThread);
        }
        if (await AnsweredAsync(message, ct))
        {
            return (null, DraftDrop.Answered);
        }
        return (new ThreadReply(message.ThreadId, to, subject.Length > 0 ? subject : ReplyDraft.ReplySubject(message.Subject), message.MessageId, $"{message.References} {message.MessageId}".Trim()), "");
    }

    /// <summary>ReplyDraftPlacer.StaleAsync's second test: the thread's newest message is Steve's, and the one answered is not.</summary>
    private async Task<bool> AnsweredAsync(InboxMessage message, CancellationToken ct) =>
        message.Address != HumanMail.Steve && await inbox.ThreadNewestSenderAsync(message.ThreadId, ct) is { } newest && Mail.Address(newest) == HumanMail.Steve;

    /// <summary>Deletes a draft this folder placed and says so in the placed file that holds it.</summary>
    private async Task RetireAsync(IDropDraftWriter writer, string draftId, string owner, string by, DateTimeOffset now, CancellationToken ct)
    {
        await writer.DeleteDraftAsync(draftId, ct);
        await store.AppendAsync(DraftDrop.PlacedPath(owner), TrackerCsvText.Encode($"deleted={now:O} by {by}\n"), ct);
        deleted++;
    }

    private async Task RefuseAsync(string stem, string lane, string why, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        await AnswerAsync(DraftDrop.RefusedPath(stem), $"{why}\nrefused={now:O}\nlane={lane.Replace('\n', ' ').Trim()}\n", ct);
        refused++;
        log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} refused {stem}: {why}\n");
    }

    /// <summary>An answer is written aside and renamed into place, so a session that sees it reads it whole.</summary>
    private async Task AnswerAsync(string path, string text, CancellationToken ct)
    {
        string temp = $"{DraftDrop.Folder}/.{path[(DraftDrop.Folder.Length + 1)..]}.tmp";
        await store.WriteAsync(temp, TrackerCsvText.Encode(text), ct);
        await store.ReplaceAsync(temp, path, ct);
    }

    /// <summary>The draft ids the folder's placed files hold, each to its request's stem.</summary>
    private async Task<Dictionary<string, string>> OwnAsync(IReadOnlySet<string> names, CancellationToken ct)
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in names.Where(n => n.EndsWith(".placed", StringComparison.Ordinal) && !n.StartsWith('.')))
        {
            string text = TrackerCsvText.Decode(await store.ReadAsync($"{DraftDrop.Folder}/{name}", ct));
            if (DraftDrop.DraftOf(text) is { } id)
            {
                ids[id] = name[..^".placed".Length];
            }
        }
        return ids;
    }

    private static string Kept(string old, string? owner) => old.Length > 0 && owner is null ? $"; {old} was not placed by this folder and is left as it is" : "";

    private static string First(string message)
    {
        string line = message.Split('\n')[0].Trim();
        return line.Length > 200 ? line[..200] : line;
    }
}
