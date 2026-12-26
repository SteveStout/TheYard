using System.Globalization;

namespace JobHunt.Application.Features.NetworkLog;

/// <summary>
/// The live-thread re-read of FOLLOWUP7's drafts (RULE 89 item 6), first in every pass that runs on: each draft of the
/// last 30 days the ledger names that is still in Drafts is taken back (deleted, never sent) when its thread holds a
/// message after it was made, from Steve or the person; when its row has stopped, closed or gone quiet (a "please remove
/// me", a bounce); when the person is held to a later day in holds.tsv; when it has sat unsent for 7 Central days, which
/// is his answer; or when WeekStaleRead finds it stale (it repeats Steve's earlier nudge, the person is out of office, or
/// their newest message already has a reply drafted). A row still Drafted on that draft goes back
/// to Open, so the network log's own clock takes it from there. A draft still waiting is listed again, so the card shows
/// every draft that waits, not only today's. A draft no longer in Drafts was sent or deleted: the quiet rule owns it.
/// </summary>
public sealed class WeekReread(IConversationStore rows, IThreadReader gmail, IDraftWriter drafts, IMergeStore share)
{
    /// <summary>The days a draft may wait unsent before it is taken back.</summary>
    public const int WaitDays = 7;

    /// <summary>How far back the ledger is read.</summary>
    public const int LedgerDays = 30;

    /// <summary>Reads the ledger's drafts, adds a line for each one taken back or still waiting, and answers how many it took back.</summary>
    public async Task<int> RunAsync(List<WeekLine> lines, DateTimeOffset now, CancellationToken ct)
    {
        int dropped = 0;
        string ledger = await share.ExistsAsync(WeekFiles.Ledger, ct) ? TrackerCsvText.Decode(await share.ReadAsync(WeekFiles.Ledger, ct)) : string.Empty;
        var holds = DatedHolds.Read(await share.ExistsAsync(DatedHolds.Path, ct) ? TrackerCsvText.Decode(await share.ReadAsync(DatedHolds.Path, ct)) : string.Empty);
        foreach (var cells in ledger.Split('\n').Select(l => l.TrimEnd('\r').Split('\t')).Where(c => c.Length >= 4))
        {
            if (!DateTimeOffset.TryParse(cells[3], CultureInfo.InvariantCulture, DateTimeStyles.None, out var made) || now - made > TimeSpan.FromDays(LedgerDays))
            {
                continue;
            }
            try
            {
                dropped += await OneAsync(cells[0], cells[1], cells[2], made, holds, lines, now, ct) ? 1 : 0;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lines.Add(new WeekLine("skipped", cells[0], string.Empty, "Email", 0, $"re-read failed: {ex.GetType().Name}, tried again tomorrow", WeekFiles.GmailLink(cells[2])));
            }
        }
        return dropped;
    }

    private async Task<bool> OneAsync(string key, string draftId, string threadId, DateTimeOffset made, IReadOnlyList<DatedHold> holds, List<WeekLine> lines, DateTimeOffset now, CancellationToken ct)
    {
        if (await rows.FindAsync(key, ct) is not { } row || !await drafts.DraftExistsAsync(draftId, ct))
        {
            return false;
        }
        string link = WeekFiles.GmailLink(threadId);
        var thread = await gmail.ReadSummaryAsync(threadId, ct);
        string? why = thread.Messages.Any(m => m.At > made && (WeekRule.Ours(m) || HumanSenderRule.IsHuman(m.From))) ? "the thread moved since the draft was made"
            : row.State is ConversationState.Stopped or ConversationState.Closed or ConversationState.Quiet ? $"the row is {row.State.ToString().ToLowerInvariant()}{(row.CloseReason is { } reason ? " (" + reason + ")" : string.Empty)}"
            : DatedHolds.For(row, holds, Day(now)) is { } hold ? $"held until {hold.Until:yyyy-MM-dd} (holds.tsv)"
            : Day(now).DayNumber - Day(made).DayNumber >= WaitDays ? "unsent for 7 days" : null;
        why ??= await new WeekStaleRead(gmail, share).WhyAsync(thread, made, now, ct);
        int quiet = row.LastExchangeAt is { } at ? (int)Math.Floor((now - at).TotalDays) : 0;
        if (why is null)
        {
            lines.Add(Line("drafted", row, quiet, $"Gmail draft {draftId}, waiting since {CentralClock.Local(made):yyyy-MM-dd}", link, false));
            return false;
        }
        await drafts.DeleteDraftAsync(draftId, ct);
        if (row.State == ConversationState.Drafted && row.DraftId == draftId)
        {
            await rows.SetStateAsync(row.Id, ConversationState.Open, null, ct);
        }
        lines.Add(Line("dropped", row, quiet, $"taken back: {why}", link, false));
        return true;
    }

    private static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(CentralClock.Local(at));

    /// <summary>One line of the day's list for a row.</summary>
    public static WeekLine Line(string status, Conversation row, int quiet, string detail, string link, bool live) =>
        new(status, row.FullName, row.Company ?? row.CompanyKey ?? string.Empty, row.LastChannel.ToString(), quiet, detail, link, live);
}
