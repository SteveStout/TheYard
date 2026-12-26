using System.Globalization;
using System.Text;
using JobHunt.Domain.Shared.Companies;

namespace JobHunt.Application.Features.NetworkLog;

/// <summary>What one day's FOLLOWUP7 pass did.</summary>
/// <param name="Lines">Every person it judged, drafted or not, and every earlier draft still waiting, for the day's list.</param>
/// <param name="Drafted">Drafts written into Gmail (on) or listed (shadow) this pass.</param>
/// <param name="Dropped">Earlier drafts taken back because the thread moved, the row stopped or a week passed unsent.</param>
public sealed record WeekResult(IReadOnlyList<WeekLine> Lines, int Drafted, int Dropped);

/// <summary>
/// RULE 89, the week's follow-up: every email conversation of the network log quiet 7 to 13 days (older silences are
/// the 21-day reconnect's), its threads read now, judged by WeekRule (one per silence, a reply owed is not a follow-up)
/// and WeekGate (never.tsv, BLACKLIST.md, the reconnect's identity guards, a close on the tracker), held back when
/// WeekStaleRead finds it stale (a repeat of Steve's earlier nudge, an out-of-office window, a reply already drafted), and drafted in
/// FOLLOWUP7-v1 into its thread for Steve's tap. Nothing here can send: the draft port has no send. Before that, every
/// earlier draft is read again (WeekReread). A row that fails is listed with its error and the rest go on. LinkedIn rows
/// are listed, not drafted, until the box's LinkedIn inbox read is on.
/// </summary>
public sealed class WeekFollowUps(IConversationStore rows, IThreadReader gmail, IDraftWriter drafts, IMergeStore share, TimeProvider time)
{
    /// <summary>The oldest silence a draft says "a week" for; older ones wait for the 21-day reconnect.</summary>
    public const int LatestDay = 13;

    /// <summary>Runs the day: the re-read of earlier drafts, then the due rows, then the day's two files.</summary>
    public async Task<WeekResult> RunAsync(WeekMode mode, DateOnly day, IReadOnlyList<Conversation> open, DateTimeOffset now, CancellationToken ct)
    {
        if (mode == WeekMode.Off)
        {
            return new WeekResult([], 0, 0);
        }
        var lines = new List<WeekLine>();
        var texts = new StringBuilder();
        int dropped = mode == WeekMode.On ? await new WeekReread(rows, gmail, drafts, share).RunAsync(lines, now, ct) : 0;
        var never = WeekGate.ReadNever(await TextAsync(WeekGate.NeverPath, ct));
        var blacklist = Blacklist.Read(await TextAsync(Blacklist.File, ct));
        var tracker = TrackerCsvText.Parse(await TextAsync(MergePaths.Master, ct)).Where(r => r.Length >= 7).ToList();
        var topics = TopicLineRule.Parse(await TextAsync(WeekFiles.Topics, ct), WeekFiles.Topics).GroupBy(t => t.PersonKey, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last().TopicLine, StringComparer.Ordinal);
        var pass = new WeekPass(never, blacklist, tracker, topics, await new LinkCodes(share).TakenAsync(ct)) { Holds = DatedHolds.Read(await TextAsync(DatedHolds.Path, ct)) };
        var sender = new ReconnectSender(rows, drafts, new ReconnectFiles(share), time);
        foreach (var row in open.Where(r => r.State == ConversationState.Open && r.LastExchangeAt is { } at && Days(at, now) is >= WeekRule.Days and <= LatestDay).OrderBy(r => r.PersonKey, StringComparer.Ordinal))
        {
            bool live = ApplicationCap.Applications(row.Company ?? row.CompanyKey ?? string.Empty, tracker, day).Count > 0;
            int quiet = Days(row.LastExchangeAt!.Value, now);
            try
            {
                lines.Add(await OneAsync(mode, row, pass, sender, texts, quiet, live, now, ct));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lines.Add(WeekReread.Line("skipped", row, quiet, $"error: {ex.GetType().Name}, tried again tomorrow", row.ThreadIds.Count > 0 ? WeekFiles.GmailLink(row.ThreadIds[0]) : string.Empty, live));
            }
        }
        await share.EnsureFolderAsync(WeekFiles.Folder, ct);
        await share.WriteAsync(WeekFiles.ListPath(day), TrackerCsvText.Encode(WeekFiles.ListText(lines)), ct);
        string head = $"# FOLLOWUP7 {day:yyyy-MM-dd} ({WeekTemplate.Version}, {(mode == WeekMode.On ? "on: Gmail drafts, nothing sent" : "shadow: nothing written to Gmail")})\n\n{WeekFiles.CardLine(lines) ?? "FOLLOW-UPS WAITING: 0"}\n\n";
        await share.WriteAsync(WeekFiles.TextPath(day), TrackerCsvText.Encode(head + texts), ct);
        return new WeekResult(lines, pass.Drafted, dropped);
    }

    /// <summary>One due row: its threads, the rule, the gate, the topic, the render and its checks, then the draft or the listing.</summary>
    private async Task<WeekLine> OneAsync(WeekMode mode, Conversation row, WeekPass pass, ReconnectSender sender, StringBuilder texts, int quiet, bool live, DateTimeOffset now, CancellationToken ct)
    {
        if (row.LastChannel == Channel.LinkedIn || row.ThreadIds.Count == 0 || row.Email is null)
        {
            return WeekReread.Line("skipped", row, quiet, "LinkedIn: listed, not drafted, until LINKEDIN_INBOX_READ is on", row.ProfileUrl ?? string.Empty, live);
        }
        string link = WeekFiles.GmailLink(row.ThreadIds[0]);
        if (row.DraftId?.StartsWith(Reconnects.SentPrefix, StringComparison.Ordinal) == true && row.DraftedAt is { } sent && now - sent < TimeSpan.FromDays(ReconnectGuards.CompanyDays))
        {
            // The reconnect's company count reads sent rows from DraftId; a draft id written over it would free a send.
            return WeekReread.Line("skipped", row, quiet, "a reconnect went out in the last 60 days", link, live);
        }
        var threads = await ReconnectJudge.ReadAsync(gmail, row, null, ct);
        var read = WeekRule.Read(threads.All.Messages, now);
        if (read.Verdict != WeekVerdict.Due)
        {
            return WeekReread.Line("skipped", row, quiet, WeekRule.Reason(read.Verdict), link, live);
        }
        var context = new WeekContext(threads.All, pass.Never, pass.Blacklist, pass.Tracker, now) { Subjects = threads.Subjects, Unread = threads.Unread, Holds = pass.Holds };
        if (WeekGate.All(row, context) is { Count: > 0 } held)
        {
            return WeekReread.Line("skipped", row, quiet, string.Join("; ", held), link, live);
        }
        if (await new WeekStaleRead(gmail, share).WhyAsync(threads.All, now, now, ct) is { } stale)
        {
            return WeekReread.Line("skipped", row, quiet, stale, link, live);
        }
        // The draft goes into the newest thread, so it carries that thread's subject: a row's LastSubject can be an older thread's.
        string subject = threads.First.Subject.Trim().Length > 0 ? threads.First.Subject : row.LastSubject ?? string.Empty;
        string topic = string.IsNullOrWhiteSpace(row.TopicLine) ? pass.Topics.GetValueOrDefault(row.PersonKey, string.Empty) : row.TopicLine!;
        if (topic.Length == 0 || TopicLineRule.Fails(topic, subject) is { } bad)
        {
            return WeekReread.Line("skipped", row, quiet, topic.Length == 0 ? "no topic yet (dispatch/followup7/topics.tsv or the 4 AM lane)" : $"topic: {TopicLineRule.Fails(topic, subject)}", link, live);
        }
        string code = RefCodes.New(pass.Taken);
        var mail = WeekTemplate.Render(row.FirstName, topic, subject, code);
        if (WeekTemplate.Check(mail, row.FirstName, topic, code) is { Count: > 0 } checks)
        {
            return WeekReread.Line("skipped", row, quiet, "check: " + string.Join(", ", checks), link, live);
        }
        texts.Append(CultureInfo.InvariantCulture, $"## {row.FullName}, {row.Company ?? row.CompanyKey}, {row.Email}, quiet {quiet} days ({read.Shape} last)\n\n{link}\n\nSubject: {mail.Subject}\n\n{mail.Text}\n\n");
        pass.Taken.Add(code);
        if (mode == WeekMode.Shadow)
        {
            pass.Drafted++;
            return WeekReread.Line("would-draft", row, quiet, $"{read.Shape} last; code {code}", link, live);
        }
        string? newest = threads.First.Messages.LastOrDefault(m => m.RfcMessageId is not null)?.RfcMessageId;
        if (await sender.DraftAsync(row, mail, newest, ct) is not { } draftId)
        {
            return WeekReread.Line("skipped", row, quiet, "draft not read back", link, live);
        }
        // The ledger first: a draft it names is re-read and taken back by every later pass, whatever happens next.
        await share.EnsureFolderAsync(WeekFiles.Folder, ct);
        await share.AppendAsync(WeekFiles.Ledger, TrackerCsvText.Encode($"{row.PersonKey}\t{draftId}\t{row.ThreadIds[0]}\t{now.ToString("o", CultureInfo.InvariantCulture)}\n"), ct);
        await rows.SetDraftAsync(row.Id, draftId, Channel.Email, now, ct);
        await new LinkCodes(share).SpoolAsync(code, row.FullName, row.Company ?? row.CompanyKey ?? string.Empty, "Email", row.ThreadIds[0], "FollowUp7", time.GetUtcNow(), ct);
        pass.Drafted++;
        return WeekReread.Line("drafted", row, quiet, $"Gmail draft {draftId}, {read.Shape} last, code {code}", link, live);
    }

    private static int Days(DateTimeOffset at, DateTimeOffset now) => (int)Math.Floor((now - at).TotalDays);

    private async Task<string> TextAsync(string path, CancellationToken ct) =>
        await share.ExistsAsync(path, ct) ? TrackerCsvText.Decode(await share.ReadAsync(path, ct)) : string.Empty;
}

/// <summary>What one pass reads once and counts as it goes.</summary>
/// <param name="Never">never.tsv's rows.</param>
/// <param name="Blacklist">BLACKLIST.md.</param>
/// <param name="Tracker">The tracker's rows.</param>
/// <param name="Topics">The lane's own topic lines by PersonKey.</param>
/// <param name="Taken">Every code already taken, this pass's added.</param>
internal sealed record WeekPass(IReadOnlyList<NeverRow> Never, Blacklist Blacklist, IReadOnlyList<string[]> Tracker, IReadOnlyDictionary<string, string> Topics, HashSet<string> Taken)
{
    /// <summary>Drafts written or listed this pass.</summary>
    public int Drafted { get; set; }

    /// <summary>networklog/holds.tsv's rows.</summary>
    public IReadOnlyList<DatedHold> Holds { get; init; } = [];
}
