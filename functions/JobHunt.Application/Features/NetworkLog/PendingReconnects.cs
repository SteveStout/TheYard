namespace JobHunt.Application.Features.NetworkLog;

/// <summary>
/// The reconnects marked pending and then not seen go: Reconnects marks a row just before its send and stamps it after,
/// so a row still pending is a send whose call threw or whose process stopped. Each is settled from its own thread at
/// the start of the next run in `on`.
/// </summary>
/// <param name="rows">The conversation rows.</param>
/// <param name="gmail">The thread reader.</param>
public sealed class PendingReconnects(IConversationStore rows, IThreadReader gmail)
{
    /// <summary>How long a pending reconnect may go unseen in its thread before it is taken as never sent (the campaign's thirty minutes).</summary>
    public static readonly TimeSpan NotSentAfter = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Each pending reconnect, settled from its thread: a message of Steve's there since it was marked stamps the row
    /// with that message; none after <see cref="NotSentAfter"/> puts the row back to open with no draft, so it is due
    /// again; younger than that, it is left pending. A thread that will not read leaves it pending: mailing a person twice
    /// is worse than waiting a day.
    /// </summary>
    public async Task SettleAsync(IReadOnlyList<Conversation> all, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var row in all.Where(r => r.DraftId == Reconnects.Pending && r.DraftedAt is not null && r.ThreadIds.Count > 0))
        {
            ThreadSummary thread;
            try
            {
                thread = await gmail.ReadSummaryAsync(row.ThreadIds[0], ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                continue;
            }
            var marked = row.DraftedAt!.Value;
            if (thread.Messages.LastOrDefault(m => m.Outbound && m.At >= marked.AddMinutes(-1)) is { } mine)
            {
                await rows.SetDraftAsync(row.Id, Reconnects.SentPrefix + (mine.RfcMessageId ?? "found-in-thread"), Channel.Email, mine.At, ct);
            }
            else if (now - marked >= NotSentAfter)
            {
                await rows.UpsertAsync(row with { State = ConversationState.Open, DraftId = null, DraftedAt = null }, now, ct);
            }
        }
    }
}
