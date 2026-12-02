using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JobHunt.Application.Features.Leads;

/// <summary>
/// One pass of the leads harvest: every board's job alerts of the last week, in the inbox or not (BoardAlerts.All: LinkedIn's
/// digest and nudges, Ladders, SuccessFactors agents), less those a leads file already names by Gmail id, every requisition read out of
/// them, each judged by LeadsFilter, the result written to leads-shadow/last-pass.tsv and one line to
/// leads-shadow/leads.log on the share. In shadow it stops there. On, it harvests before it archives: the
/// requisitions of every alert that read whole go to nightly/leads-&lt;date&gt;.md (appended, never rewritten,
/// the file the records run writes), and only then is each of those alerts still in the inbox archived and its labels
/// read back; one already out of the inbox (a Gmail filter, the triage run or a hand archive took it first) is harvested and left where it is.
/// An alert with a block it could not read, with no job in it, or with anybody but the alert sender in its
/// thread stays in the inbox for the triage run. Every pass also writes the canary: each sender's mail of the week
/// beside how much of it is harvested, so a sender whose mail is never harvested, or a board that stopped sending,
/// is named (check_empty_runs.py) instead of looking like a quiet day. It never sends, drafts, trashes or deletes.
/// </summary>
public sealed partial class LeadsHarvest(IMergeStore store, IInbox inbox, TimeProvider time)
{
    /// <summary>The harvest's folder on the share.</summary>
    public const string Folder = "leads-shadow";

    /// <summary>At most this many alerts a pass, as the records run capped itself.</summary>
    public const int Cap = 150;

    /// <summary>How far back a pass looks, in days; what a leads file names is not harvested twice.</summary>
    public const int Days = 7;

    /// <summary>Each alert sender's mail of the week and how much of it is harvested, replaced every pass.</summary>
    public const string Canary = Folder + "/canary.tsv";

    /// <summary>The leads already logged by link; its Gmail ids, where a row carries one, count as harvested.</summary>
    public const string SeenList = "campaign/leads-seen.tsv";

    /// <summary>
    /// One sender's alerts of the last week wherever Gmail filed them, with the board's subject phrases when it has any.
    /// The search never names the inbox, so an alert taken out of it before a pass read it is still harvested.
    /// </summary>
    /// <param name="board">The board.</param>
    /// <param name="sender">One of the board's senders.</param>
    public static MailSearch SearchFor(IBoardAlert board, string sender) => new([sender], board.SubjectPhrases, NewerThanDays: Days, NotFromMe: true);

    /// <summary>The leads the list run has already scored, one link a line first in each row (written by that run, read here).</summary>
    public const string Scored = "leads/scored.tsv";

    /// <summary>The event that fires the leads list run in nightly.yml.</summary>
    public const string ListEvent = "leads";

    /// <summary>After a pass: the links that passed the filter and that the leads list run has not scored yet.</summary>
    public IReadOnlyList<string> Unscored { get; private set; } = [];

    /// <summary>The day's leads file on the share, by Central date: the one the records run appends to.</summary>
    public static string LeadsFile(DateTime local) => $"nightly/leads-{local:yyyy-MM-dd}.md";

    /// <summary>Runs one pass and returns its log line; <paramref name="on"/> harvests to the leads file and archives.</summary>
    public async Task<string> RunAsync(bool on, CancellationToken ct)
    {
        var local = CentralClock.Local(time.GetUtcNow());
        var master = TrackerCsvText.Parse(TrackerCsvText.Decode(await store.ReadAsync(MergePaths.Master, ct)))
            .Where(row => row.Length >= 7 && int.TryParse(row[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out _)).ToList();
        string rules = await store.ExistsAsync("systemRules.md", ct) ? TrackerCsvText.Decode(await store.ReadAsync("systemRules.md", ct)) : string.Empty;
        var seen = await SeenAsync(local, ct);
        var alerts = new List<Alert>();
        var senders = new List<(string Board, string Sender, IReadOnlyList<string> Ids)>();
        foreach (var (board, sender) in BoardAlerts.All.SelectMany(b => b.Senders.Select(s => (b, s))))
        {
            // A full harvest asks no more boards: the cap is met, and a search for none is a wasted read, or a 400.
            if (alerts.Count >= Cap)
            {
                break;
            }
            var ids = await inbox.FindAsync(SearchFor(board, sender), Cap - alerts.Count, ct);
            senders.Add((board.Board, sender, ids));
            foreach (string id in ids)
            {
                if (alerts.Count >= Cap || seen.Contains(id) || alerts.Any(a => a.Message.Id == id))
                {
                    continue;
                }
                var message = await inbox.ReadAsync(id, ct);
                var (found, missed) = board.Read(message);
                bool alone = !on || (await inbox.ThreadSendersAsync(message.ThreadId, ct)).All(from => board.Sends(Mail.Address(from)));
                alerts.Add(new Alert(message, found, missed, alone) { Board = board.Board });
            }
        }
        int already = senders.Sum(s => s.Ids.Count(seen.Contains));
        var blacklist = Blacklist.Read(await store.ExistsAsync(Blacklist.File, ct) ? TrackerCsvText.Decode(await store.ReadAsync(Blacklist.File, ct)) : string.Empty);
        var judged = LeadsFilter.Judge(alerts.SelectMany(a => a.Leads), master, ApplicationCap.DoNotApplyList(rules), DateOnly.FromDateTime(local), blacklist);
        var verdicts = judged.ToDictionary(j => j.Lead.Link, j => j.Failed, StringComparer.Ordinal);
        var scored = await store.ExistsAsync(Scored, ct)
            ? TrackerCsvText.Decode(await store.ReadAsync(Scored, ct)).Split('\n').Select(row => row.Split('\t')[0].Trim()).ToHashSet(StringComparer.Ordinal)
            : [];
        Unscored = [.. judged.Where(j => j.Failed is null && !scored.Contains(j.Lead.Link)).Select(j => j.Lead.Link)];
        int unread = alerts.Sum(a => a.Unread);
        int headers = alerts.Sum(a => LinkedInAlert.DigestHeaders(a.Message.Lines.Length > 0 ? a.Message.Lines : a.Message.Text));
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"# {local:yyyy-MM-dd HH:mm:ss} Central, {(on ? "on" : "shadow")}, {alerts.Count} alerts, {judged.Count} requisitions, {judged.Count(j => j.Failed is null)} pass\r\n");
        text.Append("Pass\tCompany\tTitle\tLocation\tBand\tLink\tGmail id\tWhy not\r\n");
        foreach (var (lead, failed) in judged.OrderBy(j => j.Failed is null ? 0 : 1))
        {
            text.AppendJoin('\t', new[] { failed is null ? "yes" : "no", Flat(lead.Company), Flat(lead.Title), Flat(lead.Location), Flat(lead.Band ?? (lead.Estimate is { } guess ? "estimate " + guess : "")), lead.Link, lead.MessageId, Flat(failed ?? "") }).Append("\r\n");
        }
        await store.EnsureFolderAsync(Folder, ct);
        await store.WriteAsync($"{Folder}/last-pass.tsv", TrackerCsvText.Encode(text.ToString()), ct);
        string line = $"{(on ? "ON" : "SHADOW")} alerts {alerts.Count}, requisitions {judged.Count}, pass {judged.Count(j => j.Failed is null)}, blocks unread {unread}, digest headers skipped {headers}, already harvested {already}";
        if (on)
        {
            var ready = alerts.Where(a => a.Ready).ToList();
            int archived = 0, failedArchive = 0, elsewhere = 0;
            if (ready.Count > 0)
            {
                await store.EnsureFolderAsync("nightly", ct);
                await store.AppendAsync(LeadsFile(local), TrackerCsvText.Encode(Section(ready, verdicts, local)), ct);
                foreach (var alert in ready)
                {
                    // Only what is in the inbox is archived; an alert Gmail filed elsewhere is harvested and left there.
                    if (!alert.Message.Labels.Contains(Inbox, StringComparer.Ordinal))
                    {
                        elsewhere++;
                    }
                    else if (await inbox.ArchiveAsync(alert.Message.Id, ct))
                    {
                        archived++;
                    }
                    else
                    {
                        failedArchive++;
                    }
                }
            }
            line += $" | harvested {ready.Count} to {LeadsFile(local)}, {archived} archived and read back, {failedArchive} failed, {alerts.Count - ready.Count} left (a block unread, no job, or another sender in the thread), {elsewhere} outside the inbox left where they are";
            // Shadow harvests nothing, so only a pass that is on can say a sender's mail went unharvested.
            var harvested = ready.Select(a => a.Message.Id).Concat(seen).ToHashSet(StringComparer.Ordinal);
            var blind = senders.Where(s => s.Ids.Count > 0 && !s.Ids.Any(harvested.Contains)).Select(s => s.Sender).ToList();
            await store.WriteAsync(Canary, TrackerCsvText.Encode(CanaryText(senders, harvested, local)), ct);
            if (blind.Count > 0)
            {
                line += $" | canary: mail and 0 harvested in {Days} days from {string.Join(", ", blind)}";
            }
        }
        await store.AppendAsync($"{Folder}/leads.log", TrackerCsvText.Encode($"{local:yyyy-MM-dd HH:mm:ss} {line}\r\n"), ct);
        return line;
    }

    /// <summary>
    /// The canary's file: one line a sender, its mail of the last week, how much of it a leads file names, and its state:
    /// EMPTY when it sent mail and none of it is harvested, silent when it sent none (check_empty_runs.py puts both on EMPTY-RUNS.md).
    /// </summary>
    public static string CanaryText(IReadOnlyList<(string Board, string Sender, IReadOnlyList<string> Ids)> senders, IReadOnlySet<string> harvested, DateTime local)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"# {local:yyyy-MM-dd HH:mm:ss} Central, each alert sender's mail of the last {Days} days and how much of it is harvested\r\n");
        text.Append("Sender\tBoard\tMail\tHarvested\tState\r\n");
        foreach (var (board, sender, ids) in senders)
        {
            int done = ids.Count(harvested.Contains);
            text.AppendJoin('\t', new[] { sender, board, ids.Count.ToString(CultureInfo.InvariantCulture), done.ToString(CultureInfo.InvariantCulture), ids.Count == 0 ? "silent" : done == 0 ? "EMPTY" : "ok" }).Append("\r\n");
        }
        return text.ToString();
    }

    /// <summary>
    /// Every Gmail id the last week's leads files and the seen list name: an alert named there is harvested, wherever
    /// Gmail filed it, so it is never read into a leads file twice. A file that is missing names none.
    /// </summary>
    private async Task<HashSet<string>> SeenAsync(DateTime local, CancellationToken ct)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string path in Enumerable.Range(0, Days + 2).Select(day => LeadsFile(local.AddDays(-day))).Append(SeenList))
        {
            if (await store.ExistsAsync(path, ct))
            {
                seen.UnionWith(GmailId().Matches(TrackerCsvText.Decode(await store.ReadAsync(path, ct))).Select(m => m.Value));
            }
        }
        return seen;
    }

    private const string Inbox = "INBOX";

    [GeneratedRegex(@"\b[0-9a-f]{16}\b")]
    private static partial Regex GmailId();

    /// <summary>The pass's section of the day's leads file: one table an alert, in the records run's columns plus the filter's verdict.</summary>
    public static string Section(IReadOnlyList<Alert> ready, IReadOnlyDictionary<string, string?> verdicts, DateTime local)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"\n# Leads harvested from board alerts, the 30-minute inbox pass (func-jobhunt-ss, AtsSweep), appended {local:yyyy-MM-dd HH:mm} Central\n\n");
        text.Append("Read from the alerts' plain text by code (functions/JobHunt.Domain/Features/Leads). A listing proves a req existed when the mail was sent, never that it is open now; the apply lane verifies live. Filter: remote, not applied to, clear of RULE 50. Each alert below that was still in the inbox was archived after this section was written; one Gmail had filed elsewhere was left there.\n\n");
        text.Append(CultureInfo.InvariantCulture, $"Total: {ready.Sum(a => a.Leads.Count)} requisitions from {ready.Count} alerts.\n");
        foreach (var alert in ready)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n## {alert.Message.Id} | {alert.Board}, {alert.Message.Address} | {CentralClock.Local(alert.Message.At):yyyy-MM-dd HH:mm} Central | {Cell(alert.Message.Subject)} | {alert.Leads.Count} requisitions\n\n");
            text.Append("| Company | Title | Location / remote line as written | Link | Source Gmail id | Filter |\n|---|---|---|---|---|---|\n");
            foreach (var lead in alert.Leads)
            {
                string verdict = verdicts.TryGetValue(lead.Link, out var failed) && failed is not null ? "no: " + failed : "pass";
                string where = (lead.Band, lead.Estimate) switch
                {
                    ({ } band, _) => $"{lead.Location}; band {band}",
                    (null, { } guess) => $"{lead.Location}; board's estimate {guess}, not a posted band: confirm on the employer's posting",
                    _ => lead.Location,
                };
                text.Append(CultureInfo.InvariantCulture, $"| {Cell(lead.Company)} | {Cell(lead.Title)} | {Cell(where)} | {lead.Link} | {lead.MessageId} | {Cell(verdict)} |\n");
            }
        }
        return text.ToString();
    }

    private static string Flat(string text) => text.Replace('\t', ' ').Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);

    private static string Cell(string text) => Flat(text).Replace("|", "/", StringComparison.Ordinal).Trim();

    /// <summary>One alert as the pass read it.</summary>
    /// <param name="Message">The mail.</param>
    /// <param name="Leads">The requisitions read out of it.</param>
    /// <param name="Unread">The blocks that did not read as a requisition.</param>
    /// <param name="Alone">True when every message in its thread is from the alert sender.</param>
    public sealed record Alert(InboxMessage Message, IReadOnlyList<Lead> Leads, int Unread, bool Alone)
    {
        /// <summary>The board that sent it, as BoardAlerts names it.</summary>
        public string Board { get; init; } = "LinkedIn digest";

        /// <summary>Harvest and archive only an alert that read whole, holds a job, and has no other sender in its thread.</summary>
        public bool Ready => Alone && Unread == 0 && Leads.Count > 0;
    }
}
