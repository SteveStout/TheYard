using System.Globalization;
using System.Text;
using JobHunt.Domain.Shared.Companies;

namespace JobHunt.Application.Features.NetworkLog;

/// <summary>What one day's FOLLOWUP7 pass did.</summary>
/// <param name="Lines">Every person it judged, drafted or not, for the day's list.</param>
/// <param name="Drafted">Drafts written into Gmail (on) or listed (shadow).</param>
/// <param name="Dropped">Yesterday's drafts taken back because the thread moved since.</param>
public sealed record WeekResult(IReadOnlyList<WeekLine> Lines, int Drafted, int Dropped);

/// <summary>
/// RULE 89, the week's follow-up: every email conversation of the network log quiet 7 to 13 days (older silences are
/// the 21-day reconnect's), its threads read now, judged by WeekRule (one per silence, a reply owed is not a follow-up)
/// and WeekGate (never.tsv, BLACKLIST.md, the reconnect's identity guards, a close on the tracker), and drafted in
/// FOLLOWUP7-v1 into its thread for Steve's tap. Nothing here can send: the draft port has no send. Before that, every
/// draft of earlier days still waiting is read against its thread and taken back when Steve or the person wrote since.
/// LinkedIn rows are listed, not drafted, until the box's LinkedIn inbox read is on.
/// </summary>
public sealed class WeekFollowUps(IConversationStore rows, IThreadReader gmail, IDraftWriter drafts, IMergeStore share, TimeProvider time)
{
    /// <summary>The oldest silence a draft says "a week" for; older ones wait for the 21-day reconnect.</summary>
    public const int LatestDay = 13;

    /// <summary>Runs the day: the re-read of waiting drafts, then the due rows, then the day's two files.</summary>
    public async Task<WeekResult> RunAsync(WeekMode mode, DateOnly day, IReadOnlyList<Conversation> open, DateTimeOffset now, CancellationToken ct)
    {
        if (mode == WeekMode.Off)
        {
            return new WeekResult([], 0, 0);
        }
        var lines = new List<WeekLine>();
        var texts = new StringBuilder();
        int dropped = mode == WeekMode.On ? await RereadAsync(open, lines, ct) : 0;
        var never = WeekGate.ReadNever(await TextAsync(WeekGate.NeverPath, ct));
        var blacklist = Blacklist.Read(await TextAsync(Blacklist.File, ct));
        var tracker = TrackerCsvText.Parse(await TextAsync(MergePaths.Master, ct)).Where(r => r.Length >= 7).ToList();
        var topics = TopicLineRule.Parse(await TextAsync(WeekFiles.Topics, ct), WeekFiles.Topics).GroupBy(t => t.PersonKey, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last().TopicLine, StringComparer.Ordinal);
        var taken = await new LinkCodes(share).TakenAsync(ct);
        var sender = new ReconnectSender(rows, drafts, new ReconnectFiles(share), time);
        int drafted = 0;
        foreach (var row in open.Where(r => r.State == ConversationState.Open && r.LastExchangeAt is { } at && Days(at, now) is >= WeekRule.Days and <= LatestDay).OrderBy(r => r.PersonKey, StringComparer.Ordinal))
        {
            bool live = ApplicationCap.Applications(row.Company ?? row.CompanyKey ?? string.Empty, tracker, day).Count > 0;
            int quiet = Days(row.LastExchangeAt!.Value, now);
            if (row.LastChannel == Channel.LinkedIn || row.ThreadIds.Count == 0 || row.Email is null)
            {
                lines.Add(Line("skipped", row, quiet, "LinkedIn: listed, not drafted, until LINKEDIN_INBOX_READ is on", row.ProfileUrl ?? string.Empty, live));
                continue;
            }
            var threads = await ReconnectJudge.ReadAsync(gmail, row, null, ct);
            string link = WeekFiles.GmailLink(row.ThreadIds[0]);
            var read = WeekRule.Read(threads.All.Messages, now);
            if (read.Verdict != WeekVerdict.Due)
            {
                lines.Add(Line("skipped", row, quiet, WeekRule.Reason(read.Verdict), link, live));
                continue;
            }
            var context = new WeekContext(threads.All, never, blacklist, tracker, now) { Subjects = threads.Subjects, Unread = threads.Unread };
            if (WeekGate.All(row, context) is { Count: > 0 } held)
            {
                lines.Add(Line("skipped", row, quiet, string.Join("; ", held), link, live));
                continue;
            }
            string subject = row.LastSubject ?? threads.First.Subject;
            string topic = string.IsNullOrWhiteSpace(row.TopicLine) ? topics.GetValueOrDefault(row.PersonKey, string.Empty) : row.TopicLine!;
            if (topic.Length == 0 || TopicLineRule.Fails(topic, subject) is not null)
            {
                lines.Add(Line("skipped", row, quiet, topic.Length == 0 ? "no topic yet (dispatch/followup7/topics.tsv or the 4 AM lane)" : $"topic: {TopicLineRule.Fails(topic, subject)}", link, live));
                continue;
            }
            string code = RefCodes.New(taken);
            var mail = WeekTemplate.Render(row.FirstName, topic, subject, code);
            if (WeekTemplate.Check(mail, row.FirstName, topic, code) is { Count: > 0 } checks)
            {
                lines.Add(Line("skipped", row, quiet, "check: " + string.Join(", ", checks), link, live));
                continue;
            }
            texts.Append(CultureInfo.InvariantCulture, $"## {row.FullName}, {row.Company ?? row.CompanyKey}, {row.Email}, quiet {quiet} days ({read.Shape} last)\n\n{link}\n\nSubject: {mail.Subject}\n\n{mail.Text}\n\n");
            if (mode == WeekMode.Shadow)
            {
                taken.Add(code);
                lines.Add(Line("would-draft", row, quiet, $"{read.Shape} last; code {code}", link, live));
                drafted++;
                continue;
            }
            string? newest = threads.First.Messages.LastOrDefault(m => m.RfcMessageId is not null)?.RfcMessageId;
            if (await sender.DraftAsync(row, mail, newest, ct) is not { } draftId)
            {
                lines.Add(Line("skipped", row, quiet, "draft not read back", link, live));
                continue;
            }
            await rows.SetDraftAsync(row.Id, draftId, Channel.Email, now, ct);
            await new LinkCodes(share).SpoolAsync(code, row.FullName, row.Company ?? row.CompanyKey ?? string.Empty, "Email", row.ThreadIds[0], "FollowUp7", time.GetUtcNow(), ct);
            await share.EnsureFolderAsync(WeekFiles.Folder, ct);
            await share.AppendAsync(WeekFiles.Ledger, TrackerCsvText.Encode($"{row.PersonKey}\t{draftId}\t{row.ThreadIds[0]}\t{now.ToString("o", CultureInfo.InvariantCulture)}\n"), ct);
            taken.Add(code);
            lines.Add(Line("drafted", row, quiet, $"Gmail draft {draftId}, {read.Shape} last, code {code}", link, live));
            drafted++;
        }
        await share.EnsureFolderAsync(WeekFiles.Folder, ct);
        await share.WriteAsync(WeekFiles.ListPath(day), TrackerCsvText.Encode(WeekFiles.ListText(lines)), ct);
        string head = $"# FOLLOWUP7 {day:yyyy-MM-dd} ({WeekTemplate.Version}, {(mode == WeekMode.On ? "on: Gmail drafts, nothing sent" : "shadow: nothing written to Gmail")})\n\n{WeekFiles.CardLine(lines) ?? "FOLLOW-UPS WAITING: 0"}\n\n";
        await share.WriteAsync(WeekFiles.TextPath(day), TrackerCsvText.Encode(head + texts), ct);
        return new WeekResult(lines, drafted, dropped);
    }

    /// <summary>
    /// The live-thread re-read (RULE 89 item 6: a draft re-reads its live thread before it reaches him): a draft of an earlier day still in
    /// Drafts, whose thread now holds a message after it was made, from Steve or the person, is deleted and its row opened
    /// again. A draft Steve sent shows as his message; it is left to the network log's quiet rule.
    /// </summary>
    private async Task<int> RereadAsync(IReadOnlyList<Conversation> open, List<WeekLine> lines, CancellationToken ct)
    {
        int dropped = 0;
        var byKey = open.ToDictionary(r => r.PersonKey, StringComparer.Ordinal);
        foreach (var cells in (await TextAsync(WeekFiles.Ledger, ct)).Split('\n').Select(l => l.TrimEnd('\r').Split('\t')).Where(c => c.Length >= 4))
        {
            if (!byKey.TryGetValue(cells[0], out var row) || row.State != ConversationState.Drafted || row.DraftId != cells[1]
                || !DateTimeOffset.TryParse(cells[3], CultureInfo.InvariantCulture, DateTimeStyles.None, out var made) || !await drafts.DraftExistsAsync(cells[1], ct))
            {
                continue;
            }
            var thread = await gmail.ReadSummaryAsync(cells[2], ct);
            if (thread.Messages.Any(m => m.At > made && (WeekRule.Ours(m) || HumanSenderRule.IsHuman(m.From))))
            {
                await drafts.DeleteDraftAsync(cells[1], ct);
                await rows.SetStateAsync(row.Id, ConversationState.Open, null, ct);
                lines.Add(Line("dropped", row, 0, "the thread moved since the draft was made", WeekFiles.GmailLink(cells[2]), false));
                dropped++;
            }
        }
        return dropped;
    }

    private static WeekLine Line(string status, Conversation row, int quiet, string detail, string link, bool live) =>
        new(status, row.FullName, row.Company ?? row.CompanyKey ?? string.Empty, row.LastChannel.ToString(), quiet, detail, link, live);

    private static int Days(DateTimeOffset at, DateTimeOffset now) => (int)Math.Floor((now - at).TotalDays);

    private async Task<string> TextAsync(string path, CancellationToken ct) =>
        await share.ExistsAsync(path, ct) ? TrackerCsvText.Decode(await share.ReadAsync(path, ct)) : string.Empty;
}
