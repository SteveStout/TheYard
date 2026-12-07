using System.Globalization;

namespace JobHunt.Application.Features.Ats;

/// <summary>Steve's calendar as the call watch reads it: the calls between two times, read only.</summary>
public interface ICallCalendar
{
    /// <summary>The calls between two times, soonest first, or null when the calendar could not be read.</summary>
    Task<IReadOnlyList<BookedCall>?> CallsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct);
}

/// <summary>A draft as Gmail's drafts list shows it.</summary>
/// <param name="DraftId">The draft's id.</param>
/// <param name="ThreadId">The thread it sits in.</param>
/// <param name="FirstLine">The start of its text.</param>
/// <param name="At">When it was last written.</param>
public sealed record DraftSeen(string DraftId, string ThreadId, string FirstLine, DateTimeOffset At);

/// <summary>Steve's drafts as the call watch reads and retires them: no write but a delete, and no send.</summary>
public interface ICallDrafts
{
    /// <summary>The drafts addressed to a person.</summary>
    Task<IReadOnlyList<DraftSeen>> ToAsync(string address, CancellationToken ct);

    /// <summary>A draft's HTML as it stands now, or null when it is gone.</summary>
    Task<string?> ReadHtmlAsync(string draftId, CancellationToken ct);

    /// <summary>Deletes one draft.</summary>
    Task DeleteDraftAsync(string draftId, CancellationToken ct);
}

/// <summary>The outcomes pass as the call watch hands it a cancel notice: one line in outcomes/inbox/, or none.</summary>
public interface ICallOutcomes
{
    /// <summary>Writes the notice's line when it says the role ended and one open opportunity is its; true when a line was written.</summary>
    /// <param name="message">The notice.</param>
    /// <param name="booked">True when its sender was on a call the calendar held.</param>
    /// <param name="ct">The pass's cancellation.</param>
    Task<bool> CancelledAsync(InboxMessage message, bool booked, CancellationToken ct);
}

/// <summary>
/// The call watch, run by the reply pass on each message it reads, for the email the calendar has not caught up with: a message that cancels
/// or moves a booked call (CallChange) is told to Steve that pass, in one mail to his own address a call a day, and one
/// line on dispatch/CALL-CHANGES.md that the card prints first. A draft to that person the Function placed before the
/// change and nobody edited (its HTML still hashes to what was placed) is deleted; any other draft is never touched and
/// is named in the mail as "do not send"; the calendar is never written, and an event of that company's in the next 48
/// hours is named. One tracker row a call a day through the spool, with the mail. Its calls are the calendar's, read once a pass, joined
/// with the ones it read before (inbox-pass/call-changes/calls.tsv), because Google takes an event off the calendar
/// seconds after its organizer cancels it. On, a cancel whose words say the role ended is handed to the outcomes pass
/// (ICallOutcomes) as one line its next hourly ingest judges, and the tracker row names the message so that line can be
/// admitted. In shadow it writes the card line and the would-mail text and mails nothing,
/// deletes nothing and rows nothing.
/// </summary>
/// <param name="store">The job-hunt share.</param>
/// <param name="calendar">The calendar, read only.</param>
/// <param name="on">True when CALL_WATCH reads on.</param>
public sealed class CallWatchPass(IMergeStore store, ICallCalendar calendar, bool on)
{
    /// <summary>What the watch keeps: the ledgers, the calls it read and the would-mail texts.</summary>
    public const string Folder = "inbox-pass/call-changes";

    /// <summary>Each message the watch handled, with its class, so a message is handled once.</summary>
    public const string SeenPath = Folder + "/seen.tsv";

    /// <summary>Each call mailed, a line a Central day, so a call gets one mail a day however many messages.</summary>
    public const string MailedPath = Folder + "/mailed.tsv";

    /// <summary>Each call handed to the outcomes pass, a line a Central day as mailed.tsv keeps it, so a call's twin notices hand one line.</summary>
    public const string HandedPath = Folder + "/handed.tsv";

    /// <summary>The calls the calendar held when last read.</summary>
    public const string CallsPath = Folder + "/calls.tsv";

    /// <summary>Each draft the reply pass placed, with the hash of its HTML: draft id, hash, message id.</summary>
    public const string PlacedPath = "inbox-pass/placed-drafts.tsv";

    /// <summary>The drop folder of the drafts sessions ask for (DraftDrop.Folder).</summary>
    public const string DropFolder = "outbox/drafts";

    /// <summary>The mail port; null mails nothing.</summary>
    public IMailSender? Mail { get; init; }

    /// <summary>The drafts, listed, read and deleted; null names and deletes nothing.</summary>
    public ICallDrafts? Drafts { get; init; }

    /// <summary>The outcomes pass's hand-off; null hands nothing.</summary>
    public ICallOutcomes? Outcomes { get; init; }

    /// <summary>The call changes this pass found.</summary>
    public int Found { get; private set; }

    private Dictionary<string, string>? seen;
    private List<BookedCall>? calls;

    /// <summary>The verdict for one message the reply pass read, acted on once; null when it changes no call.</summary>
    /// <param name="message">The message.</param>
    /// <param name="jobThread">Whether the tracker knows its writer.</param>
    /// <param name="tracker">The tracker's rows.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<CallChangeVerdict?> SeeAsync(InboxMessage message, bool jobThread, IReadOnlyList<string[]> tracker, DateTimeOffset now, CancellationToken ct)
    {
        seen ??= (await TextAsync(SeenPath, ct)).Split('\n').Select(l => l.TrimEnd('\r').Split('\t')).Where(f => f.Length >= 2)
            .GroupBy(f => f[0], StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First()[1], StringComparer.Ordinal);
        if (seen.TryGetValue(message.Id, out var known))
        {
            return new CallChangeVerdict(known, null, "seen");
        }
        var verdict = CallChange.Classify(message.Address, message.Subject, message.Text, message.At, await CallsAsync(now, ct), jobThread);
        if (verdict is null)
        {
            return null;
        }
        Found++;
        string address = message.Address.Trim().ToLowerInvariant();
        var notice = new CallChangeNotice(verdict, message.Name.Length > 0 ? message.Name : address, CallChangeText.Company(address, tracker), address, message.ThreadId, CallChange.Sentences(message.Text), message.At, message.Id);
        var retired = await RetireAsync(address, message.At, ct);
        DateTime local = CentralClock.Local(now);
        retired.AddRange(calls!.Where(c => c.At >= local && c.At <= local.AddHours(48) && notice.Company.Length >= 3 && c.Summary.Contains(notice.Company, StringComparison.OrdinalIgnoreCase))
            .Select(c => $"still on your calendar, left as it is: {c.Summary} {CallChange.When(c)}"));
        string day = local.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string key = CallChange.Key(verdict, address);
        await store.EnsureFolderAsync(Folder, ct);
        bool rowed = false;
        if (!(await TextAsync(MailedPath, ct)).Contains($"{day}\t{key}\n", StringComparison.Ordinal))
        {
            string text = CallChangeText.Body(notice, retired);
            if (on && Mail is not null)
            {
                try
                {
                    await Mail.SendAsync(new OutgoingMail(HumanMail.Steve, CallChangeText.Subject(notice), text, $"<pre>{System.Net.WebUtility.HtmlEncode(text)}</pre>"), ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // The card line still goes on the file below; a mail that did not go is not a failed pass.
                }
            }
            else
            {
                await store.WriteAsync($"{Folder}/{Stamp(now)}-{message.Id}.would-mail.txt", TrackerCsvText.Encode($"To: {HumanMail.Steve}\nSubject: {CallChangeText.Subject(notice)}\n\n{text}\nWould row: {TrackerCsvText.Line(CallChangeText.Row(notice))}\n"), ct);
            }
            await store.AppendAsync(MailedPath, TrackerCsvText.Encode($"{day}\t{key}\n"), ct);
            await store.EnsureFolderAsync("dispatch", ct);
            string card = CallChangeText.Prepend(await TextAsync(CallChangeText.Path, ct), CallChangeText.Line(notice, retired, !on), now);
            await store.WriteAsync(MergePaths.Temp(CallChangeText.Path), TrackerCsvText.Encode(card), ct);
            await store.ReplaceAsync(MergePaths.Temp(CallChangeText.Path), CallChangeText.Path, ct);
            if (on)
            {
                await RowAsync(notice, now, ct);
                rowed = true;
            }
        }
        // The outcomes pass admits the line only when a linked row names the message: a second message about a call
        // already rowed today gets a row of its own when, and only when, its line was written.
        if (on && verdict.Class == CallChange.Cancelled && await HandOffAsync(message, verdict.Call is not null, $"{day}\t{key}", ct) && !rowed)
        {
            await RowAsync(notice, now, ct);
        }
        await store.AppendAsync(SeenPath, TrackerCsvText.Encode($"{message.Id}\t{verdict.Class}\t{key}\n"), ct);
        seen[message.Id] = verdict.Class;
        return verdict;
    }

    /// <summary>One tracker row through the spool, named for the message.</summary>
    private async Task RowAsync(CallChangeNotice notice, DateTimeOffset now, CancellationToken ct)
    {
        await store.EnsureFolderAsync(AtsSweep.Spool, ct);
        await store.WriteAsync($"{AtsSweep.Spool}/{Stamp(now)}-callwatch-{notice.MessageId}.csv", TrackerCsvText.Encode(
            "Person,Company,Communication,Date,Phone/Email,Notes\r\n" + TrackerCsvText.Line(CallChangeText.Row(notice)) + "\r\n"), ct);
    }

    /// <summary>The hand-off to the outcomes pass; a failure (the tables out of reach) hands nothing and never fails the pass.</summary>
    private async Task<bool> HandOffAsync(InboxMessage message, bool booked, string handed, CancellationToken ct)
    {
        try
        {
            if (Outcomes is null || (await TextAsync(HandedPath, ct)).Split('\n').Contains(handed, StringComparer.Ordinal) || !await Outcomes.CancelledAsync(message, booked, ct))
            {
                return false;
            }
            await store.AppendAsync(HandedPath, TrackerCsvText.Encode(handed + "\n"), ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>The calls: the calendar's, read once a pass, joined with the ones read before that have not yet passed.</summary>
    private async Task<IReadOnlyList<BookedCall>> CallsAsync(DateTimeOffset now, CancellationToken ct)
    {
        if (calls is not null)
        {
            return calls;
        }
        DateTime local = CentralClock.Local(now);
        var before = Parse(await TextAsync(CallsPath, ct)).Where(c => c.At >= local.AddDays(-1)).ToList();
        var fresh = await calendar.CallsAsync(now.AddHours(-1), now.AddDays(CallChange.Days + 1), ct);
        calls = [.. (fresh ?? []).Concat(before).GroupBy(c => (c.At, c.Summary)).Select(g => g.First()).OrderBy(c => c.At)];
        if (fresh is not null)
        {
            await store.EnsureFolderAsync(Folder, ct);
            await store.WriteAsync(CallsPath, TrackerCsvText.Encode(string.Concat(calls.Select(c => $"{c.At.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture)}\t{c.Summary.Replace('\t', ' ')}\t{string.Join(' ', c.Attendees)}\n"))), ct);
        }
        return calls;
    }

    /// <summary>
    /// The drafts to the person written before the change: one the Function placed whose HTML still hashes to what it
    /// placed is deleted (on) or would be (shadow); any other is never touched and is named "do not send".
    /// </summary>
    private async Task<List<string>> RetireAsync(string address, DateTimeOffset before, CancellationToken ct)
    {
        var lines = new List<string>();
        if (Drafts is null)
        {
            return lines;
        }
        IReadOnlyList<DraftSeen> drafts;
        try
        {
            drafts = await Drafts.ToAsync(address, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return [$"the drafts to {address} could not be read ({ex.GetType().Name}); check that thread's drafts before sending any"];
        }
        Dictionary<string, string>? placed = null;
        foreach (var draft in drafts.Where(d => d.At < before))
        {
            placed ??= await PlacedAsync(ct);
            string first = draft.FirstLine.Replace('\n', ' ').Trim();
            if (placed.TryGetValue(draft.DraftId, out var hash) && await Drafts.ReadHtmlAsync(draft.DraftId, ct) is { } html && DraftDrop.Hash(Normal(html)) == hash)
            {
                if (on)
                {
                    await Drafts.DeleteDraftAsync(draft.DraftId, ct);
                }
                lines.Add($"{(on ? "deleted" : "would delete")} draft {draft.DraftId}, which the Function placed and nobody edited: \"{first}\"");
                continue;
            }
            lines.Add($"do not send draft {draft.DraftId} (thread {draft.ThreadId}): \"{first}\"");
        }
        return lines;
    }

    /// <summary>Each draft id the Function placed, with the hash of the HTML it placed: the reply pass's and the drop folder's.</summary>
    private async Task<Dictionary<string, string>> PlacedAsync(CancellationToken ct)
    {
        var placed = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var f in (await TextAsync(PlacedPath, ct)).Split('\n').Select(l => l.TrimEnd('\r').Split('\t')).Where(f => f.Length >= 2))
        {
            placed[f[0]] = f[1];
        }
        foreach (var entry in (await store.ListFilesAsync(DropFolder, ct)).Where(e => e.Name.EndsWith(".placed", StringComparison.Ordinal)))
        {
            var fields = ReplyDraft.MarkerFields(await TextAsync($"{DropFolder}/{entry.Name}", ct));
            if (fields.TryGetValue("draft", out var id) && fields.TryGetValue("html_sha256", out var hash) && !fields.ContainsKey("deleted"))
            {
                placed[id] = hash;
            }
        }
        return placed;
    }

    /// <summary>The HTML as it is hashed: line ends made one kind and the ends trimmed, as ShadowDrafts compares it.</summary>
    /// <param name="html">The HTML.</param>
    public static string Normal(string html) => html.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();

    private static IEnumerable<BookedCall> Parse(string text) =>
        text.Split('\n').Select(l => l.TrimEnd('\r').Split('\t')).Where(f => f.Length >= 3
            && DateTime.TryParseExact(f[0], "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .Select(f => new BookedCall(DateTime.ParseExact(f[0], "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture), f[1], [.. f[2].Split(' ', StringSplitOptions.RemoveEmptyEntries)]));

    private static string Stamp(DateTimeOffset now) => now.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "Z";

    private async Task<string> TextAsync(string path, CancellationToken ct) =>
        await store.ExistsAsync(path, ct) ? TrackerCsvText.Decode(await store.ReadAsync(path, ct)) : string.Empty;
}
