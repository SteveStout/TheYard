using System.Globalization;
using System.Text;

namespace JobHunt.Domain.Features.NetworkLog;

/// <summary>A pass's counts as its line on the share says them.</summary>
/// <param name="Mode">shadow or on.</param>
/// <param name="Threads">Threads read.</param>
/// <param name="Upserted">Rows written or moved.</param>
/// <param name="Stopped">Rows stopped or closed.</param>
/// <param name="Quiet">Rows made Quiet.</param>
/// <param name="Personal">Two-way threads with a personal address nobody in the job hunt knows, left out.</param>
/// <param name="Due">Rows owed a follow-up this Monday.</param>
/// <param name="Drafted">Drafts written, or in shadow would-drafts.</param>
/// <param name="Seconds">How long the pass took.</param>
/// <param name="StartedThisWeek">Conversations started this ISO week.</param>
/// <param name="Extra">Further counts, in the order given, after the standard ones.</param>
public sealed record PassLine(string Mode, int Threads, int Upserted, int Stopped, int Quiet, int Personal, int Due, int Drafted, int Seconds, int StartedThisWeek, IReadOnlyList<(string Name, int Value)> Extra);

/// <summary>
/// The network log's files on the share and their text: the pass log, the TopicLine export the 4 AM lane reads, the
/// shadow's would-drafts, and the LinkedIn spool the 6 AM program writes. The share is private, so the would-drafts
/// carry the rendered text; the pass log carries counts only.
/// </summary>
public static class NetworkFiles
{
    /// <summary>The feature's folder on the share.</summary>
    public const string Folder = "networklog";

    /// <summary>One line a pass.</summary>
    public const string PassLog = "networklog/pass.log";

    /// <summary>The rows waiting on a TopicLine, rewritten whole each pass.</summary>
    public const string TopicsNeeded = "networklog/topics-needed.tsv";

    /// <summary>The TopicLines the rule refused, a line each with the check.</summary>
    public const string TopicsRefused = "networklog/topics-refused.log";

    /// <summary>The shadow's would-drafts, one file a Monday.</summary>
    public const string WouldDrafts = "networklog/would-drafts";

    /// <summary>NETWORK_SEND's shadow: the exact HTML each reconnect would send, one folder a Central day.</summary>
    public const string WouldSends = "networklog/would-sends";

    /// <summary>The spool the merger folds into the tracker; a sent reconnect drops one fragment there.</summary>
    public const string TrackerSpool = "inbox/tracker-inbox";

    /// <summary>The reconnects sent, one tab-separated file a Central day, which the 07:30 card reads.</summary>
    public const string Sent = "networklog/sent";

    /// <summary>A day's would-sends folder.</summary>
    public static string WouldSendsFolder(DateOnly day) => $"{WouldSends}/{day:yyyy-MM-dd}";

    /// <summary>A day's would-sends index: one line a would-send, written with them, which a flip of NETWORK_SEND looks for.</summary>
    public static string WouldSendsIndex(DateOnly day) => $"{WouldSendsFolder(day)}/index.tsv";

    /// <summary>The marker a flip's re-run writes before it runs, so the day re-runs once.</summary>
    public static string FlippedPath(DateOnly day) => $"{WouldSendsFolder(day)}/flipped.log";

    /// <summary>A day's sent file.</summary>
    public static string SentPath(DateOnly day) => $"{Sent}/{day:yyyy-MM-dd}.tsv";

    /// <summary>The reconnects a guard held or that failed, one tab-separated file a Central day, every reason on each line.</summary>
    public const string Held = "networklog/held";

    /// <summary>The reconnects that did not send twice, a line each, which the 7:30 card turns into NOT WORKING lines (TodayCard.ReconnectNotWorking).</summary>
    public const string NotWorking = "networklog/not-working.tsv";

    /// <summary>The dry-run route's reports, one file a run, each would-send's HTML in a folder beside it.</summary>
    public const string DryRuns = "networklog/dry-runs";

    /// <summary>A day's held file.</summary>
    public static string HeldPath(DateOnly day) => $"{Held}/{day:yyyy-MM-dd}.tsv";

    /// <summary>One held line: the row's key, name and company, every reason that holds it, and its thread.</summary>
    public static string HeldLine(Conversation row, IEnumerable<string> reasons) =>
        string.Join('\t', row.PersonKey, Clean(row.FullName), Clean(row.Company ?? row.CompanyKey ?? ""), Clean(string.Join(", ", reasons)), row.ThreadIds.Count > 0 ? row.ThreadIds[0] : "") + "\n";

    /// <summary>One not-working line: the Central day, the person, the company and what happened.</summary>
    public static string NotWorkingLine(DateOnly day, Conversation row) =>
        string.Join('\t', day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Clean(row.FullName), Clean(row.Company ?? row.CompanyKey ?? ""), "sent twice, not in Sent") + "\n";

    /// <summary>A thread id as a file name: letters, digits and dashes only.</summary>
    public static string Safe(string id) => new([.. id.Select(c => char.IsAsciiLetterOrDigit(c) || c == '-' ? c : '-')]);

    /// <summary>
    /// A would-send file: a comment naming who and which subject, then the HTML part exactly as the send would carry it,
    /// so the file opens in a browser as the email reads.
    /// </summary>
    public static string WouldSendText(Conversation row, FollowUpDraft mail) =>
        $"<!-- To: {Comment(row.FullName)} <{row.Email}> | Subject: {Comment(mail.Subject)} | {ReconnectTemplate.Version} -->\n{mail.Html}\n";

    /// <summary>A field inside an HTML comment, which may not hold two dashes in a row.</summary>
    private static string Comment(string field) => Clean(field).Replace("--", "- -", StringComparison.Ordinal);

    /// <summary>One sent line: the Central time, the name, the company, the address, the thread, the message and the code.</summary>
    public static string SentLine(DateTime centralAt, Conversation row, string threadId, string messageId, string code) =>
        string.Join('\t', centralAt.ToString("HH:mm", CultureInfo.InvariantCulture), Clean(row.FullName), Clean(row.Company ?? row.CompanyKey ?? ""), row.Email ?? "", threadId, messageId, code) + "\n";

    /// <summary>Where the 6 AM program leaves LinkedIn rows.</summary>
    public const string LinkedInInbox = "networklog/linkedin-inbox";

    /// <summary>The pass line: the Central time, the counts, and the week's scoreboard last.</summary>
    public static string Line(DateTime centralNow, PassLine p)
    {
        var text = new StringBuilder().Append(CultureInfo.InvariantCulture, $"{centralNow:yyyy-MM-dd HH:mm:ss} mode={p.Mode} threads={p.Threads} upserted={p.Upserted} stopped={p.Stopped} quiet={p.Quiet} personal={p.Personal} due={p.Due} drafted={p.Drafted}");
        foreach (var (name, value) in p.Extra)
        {
            text.Append(CultureInfo.InvariantCulture, $" {name}={value}");
        }
        return text.Append(CultureInfo.InvariantCulture, $" seconds={p.Seconds} conversations started this ISO week: {p.StartedThisWeek}").ToString();
    }

    /// <summary>
    /// The 4 AM lane's export: a header and one row per Open row with no TopicLine, a TopicLine the rule now refuses, or
    /// within a few days of due with no post named yet; Needs says which (topic, fix, post), DueOn the Central day it is owed, and LastOutbound when
    /// Steve last wrote, so a post picked is newer than that. Tabs and line breaks are taken out of every field.
    /// </summary>
    public static string TopicsNeededText(IEnumerable<Conversation> rows, DateTimeOffset now)
    {
        var text = new StringBuilder("PersonKey\tChannel\tThreadIds\tFirstName\tCompany\tLastSubject\tTextPath\tNeeds\tDueOn\tLastOutbound\n");
        foreach (var row in rows.Where(r => r.State == ConversationState.Open).OrderBy(r => r.PersonKey, StringComparer.Ordinal))
        {
            bool topic = string.IsNullOrWhiteSpace(row.TopicLine), post = BlogLine.Needed(row, now);
            bool fix = !topic && TopicLineRule.Fails(row.TopicLine!, row.LastSubject) is not null;
            if (!topic && !post && !fix)
            {
                continue;
            }
            string textPath = row.Channel == Channel.LinkedIn && row.ThreadIds.Count > 0 ? $"{LinkedInInbox}/text/{row.ThreadIds[0]}.txt" : "";
            string needs = string.Join(' ', new[] { (topic, "topic"), (fix, "fix"), (post, "post") }.Where(n => n.Item1).Select(n => n.Item2));
            string due = row.LastExchangeAt is { } last ? CentralClock.Local(last.AddDays(DueRule.Days)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
            string sent = row.LastOutboundAt?.ToString("o", CultureInfo.InvariantCulture) ?? "";
            string[] fields = [row.PersonKey, row.Channel.ToString(), string.Join(' ', row.ThreadIds), row.FirstName, row.Company ?? "", row.LastSubject ?? "", textPath, needs, due, sent];
            text.Append(string.Join('\t', fields.Select(Clean))).Append('\n');
        }
        return text.ToString();
    }

    /// <summary>The shadow's would-drafts for a Monday: one block a row, its key, its address and the rendered text, or the check it failed.</summary>
    public static string WouldDraftsText(DateOnly monday, IEnumerable<(Conversation Row, FollowUpDraft Draft, IReadOnlyList<string> Failed)> drafts)
    {
        var text = new StringBuilder().Append(CultureInfo.InvariantCulture, $"# Would-drafts for Monday {monday:yyyy-MM-dd} ({DraftTemplate.Version}, shadow: nothing was written to Gmail)\n");
        foreach (var (row, draft, failed) in drafts)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n## {row.PersonKey}\n\n- To: {row.Email ?? "(LinkedIn)"}\n- Thread: {(row.ThreadIds.Count > 0 ? row.ThreadIds[0] : "")}\n- Channel: {row.LastChannel}\n");
            text.Append(failed.Count == 0 ? "- Checks: pass\n" : $"- Checks: FAILED {string.Join(", ", failed)}\n");
            text.Append(CultureInfo.InvariantCulture, $"\nSubject: {draft.Subject}\n\n{draft.Text}\n");
        }
        return text.ToString();
    }

    /// <summary>
    /// A Monday's LinkedIn follow-ups in the reply queue's format 2, every item under section A with its draft's path and
    /// a note of the last exchange and the profile, so the morning card shows each in full for Steve's send.
    /// </summary>
    public static string LinkedInQueueText(DateOnly monday, IEnumerable<Conversation> rows)
    {
        var text = new StringBuilder("<!-- reply-queue: 2 -->\n").Append(CultureInfo.InvariantCulture, $"# LinkedIn follow-ups for Monday {monday:yyyy-MM-dd} (the network log, {DraftTemplate.Version}; typed in the thread only on Steve's send)\n\n## A. Warm follow-ups on LinkedIn, 21 days after the last exchange\n\n");
        foreach (var row in rows.Where(r => r.ThreadIds.Count > 0))
        {
            string name = row.FullName.Replace('*', ' ').Replace('|', ' ').Trim();
            string company = (row.Company ?? "").Replace('|', ' ').Trim();
            text.Append(CultureInfo.InvariantCulture, $"- **{name}** | {(company.Length > 0 ? company : "-")} | thread: linkedin {row.ThreadIds[0]} | draft: {LinkedInDraftPath(monday, row.ThreadIds[0])}\n");
            text.Append(CultureInfo.InvariantCulture, $"Note: last exchange {row.LastExchangeAt?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "unknown"} on LinkedIn; profile {row.ProfileUrl ?? "not read"}\n");
        }
        return text.ToString();
    }

    /// <summary>A LinkedIn follow-up's draft text for a Monday, by its thread.</summary>
    public static string LinkedInDraftPath(DateOnly monday, string threadId) => $"{FollowUpQueue.Texts(monday)}/{threadId}.txt";

    /// <summary>The would-drafts file of a Monday.</summary>
    public static string WouldDraftsPath(DateOnly monday) => $"{WouldDrafts}/{monday:yyyy-MM-dd}.md";

    private static string Clean(string field) => field.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ').Trim();
}
