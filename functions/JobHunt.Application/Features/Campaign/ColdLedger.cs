namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The day's cold follow-up ledger, campaign/coldfu/&lt;day&gt;.tsv (ColdFollowUp.LedgerHeader): one line a follow-up that was
/// due, sent, written in shadow, queued for the box's LinkedIn run or held, appended by each pass. The 07:30 card reads the
/// day before's file (ColdFollowUp.CardLine), and the read-back lane reads it beside Gmail's Sent.
/// </summary>
public static class ColdLedger
{
    /// <summary>Appends the lines, writing the header first when the day's file is new; no line writes nothing.</summary>
    public static async Task AppendAsync(IMergeStore store, DateOnly day, IReadOnlyList<string> lines, CancellationToken ct)
    {
        if (lines.Count == 0)
        {
            return;
        }
        string path = ColdFollowUp.LedgerPath(day);
        await store.EnsureFolderAsync(ColdFollowUp.Folder, ct);
        string head = await store.ExistsAsync(path, ct) ? string.Empty : ColdFollowUp.LedgerHeader + "\n";
        await store.AppendAsync(path, new System.Text.UTF8Encoding(false).GetBytes(head + string.Join("\n", lines) + "\n"), ct);
    }
}

/// <summary>What the send pass knows of COLDFOLLOWUP: its mode, whether cold mail goes on a NO-EMAIL-DAY, and the thread read.</summary>
/// <param name="Mode">on, shadow or off (ColdFollowUp.Mode); off keeps the Day 7 one-liner as it was.</param>
/// <param name="EveryDay">COLD_EVERY_DAY: cold mail (first emails and cold follow-ups) goes on a NO-EMAIL-DAY too (OutgoingMail.Cold).</param>
/// <param name="Threads">Reads a follow-up's Gmail thread just before it goes; with none, every cold follow-up waits.</param>
public sealed record ColdSettings(string Mode, bool EveryDay, IThreadRead? Threads)
{
    /// <summary>COLDFOLLOWUP off, cold mail held on a NO-EMAIL-DAY like any other.</summary>
    public static ColdSettings Off { get; } = new("off", false, null);
}
