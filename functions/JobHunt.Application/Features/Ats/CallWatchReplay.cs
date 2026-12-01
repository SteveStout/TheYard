using System.Globalization;
using System.Text;

namespace JobHunt.Application.Features.Ats;

/// <summary>
/// The call watch's replay, for its shadow week: the last 14 days of mail that could be a call change at all (from
/// anyone on a call on the calendar in that time, cancelled events included, or under a calendar-change subject), each
/// put through CallChange, one table row a message, written to inbox-pass/call-changes/replay-&lt;stamp&gt;.md. It reads
/// only: nothing is mailed, deleted, rowed or queued.
/// </summary>
/// <param name="store">The job-hunt share, for the tracker and the table.</param>
/// <param name="inbox">The inbox, read only.</param>
/// <param name="calendar">The calendar, cancelled events listed.</param>
public sealed class CallWatchReplay(IMergeStore store, IInboxReader inbox, ICallCalendar calendar)
{
    /// <summary>The days replayed.</summary>
    public const int Days = 14;

    /// <summary>The most messages one search reads.</summary>
    public const int Most = 150;

    /// <summary>The subject words of a calendar change, searched for in Gmail's own syntax.</summary>
    public static readonly IReadOnlyList<string> Subjects = ["Canceled", "Cancelled", "Updated invitation", "New Time Proposed", "Declined"];

    /// <summary>Replays the window and answers the table's text.</summary>
    /// <param name="now">Now.</param>
    /// <param name="also">Message ids read whatever the searches find.</param>
    /// <param name="ct">The cancellation.</param>
    public async Task<string> RunAsync(DateTimeOffset now, IReadOnlyList<string> also, CancellationToken ct)
    {
        DateTimeOffset after = now.AddDays(-Days);
        var calls = await calendar.CallsAsync(after, now.AddDays(CallChange.Days), ct);
        var tracker = await store.ExistsAsync(MergePaths.Master, ct) ? TrackerCsvText.Parse(TrackerCsvText.Decode(await store.ReadAsync(MergePaths.Master, ct))) : [];
        var known = ReplyDraft.Known(tracker);
        var ids = new List<string>(also);
        var people = (calls ?? []).SelectMany(c => c.Attendees).Distinct(StringComparer.Ordinal).ToList();
        foreach (var chunk in people.Chunk(20))
        {
            ids.AddRange(await inbox.FindAsync(new MailSearch(chunk, [], NotFromMe: true, After: after), Most, ct));
        }
        ids.AddRange(await inbox.FindAsync(new MailSearch([], Subjects, NotFromMe: true, After: after), Most, ct));
        var rows = new List<(DateTimeOffset At, string Row)>();
        int flagged = 0, cancelled = 0;
        foreach (string id in ids.Distinct(StringComparer.Ordinal))
        {
            var m = await inbox.ReadAsync(id, ct);
            var v = CallChange.Classify(m.Address, m.Subject, m.Text, m.At, calls ?? [], ReplyDraft.IsJobThread(m.Address, known));
            flagged += v is null ? 0 : 1;
            cancelled += v?.Class == CallChange.Cancelled ? 1 : 0;
            rows.Add((m.At, $"| {CentralClock.Local(m.At).ToString("M/d HH:mm", CultureInfo.InvariantCulture)} | {id} | {Cell(m.Address)} | {Cell(m.Subject.Length > 70 ? m.Subject[..70] : m.Subject)} | {v?.Class ?? "none"} | {Cell(v?.Matched ?? "")} | {(v is null ? "" : CallChange.When(v.Call))} |"));
        }
        var text = new StringBuilder();
        text.Append("> RULES FIRST: read systemRules.md before acting on this file (MASTER RULE: if stuck or a tech glitch happens, retry, then reread the .md rules).\n\n");
        text.Append(CultureInfo.InvariantCulture, $"# CALL WATCH replay, {CentralClock.Local(now):yyyy-MM-dd HH:mm} CST: the last {Days} days\n\n");
        text.Append(CultureInfo.InvariantCulture, $"Calendar: {(calls is null ? "not read" : $"{calls.Count} calls, cancelled events included")}. Messages read: {rows.Count} (from anyone on those calls, or under a calendar-change subject). Flagged: {flagged}, of them cancelled {cancelled}. Nothing was mailed, deleted or rowed.\n\n");
        text.Append("| Received (CST) | Message | From | Subject | Class | Matched | Call as the calendar had it |\n|---|---|---|---|---|---|---|\n");
        foreach (var row in rows.OrderByDescending(r => r.At))
        {
            text.Append(row.Row).Append('\n');
        }
        await store.EnsureFolderAsync(CallWatchPass.Folder, ct);
        await store.WriteAsync($"{CallWatchPass.Folder}/replay-{now.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}Z.md", TrackerCsvText.Encode(text.ToString()), ct);
        return text.ToString();
    }

    private static string Cell(string s) => s.Replace('|', '/').Replace('\n', ' ');
}
