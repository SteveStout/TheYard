namespace JobHunt.Application.Features.NetworkLog;

/// <summary>What settling found: rows whose first send never went, now open to be tried once more, and rows whose retry never went either.</summary>
/// <param name="Freed">Rows put back to open after a first send that was not seen, marked as retried.</param>
/// <param name="Missed">Rows whose retry was not seen either, left as they are for a draft and a not-working line.</param>
public sealed record Settled(IReadOnlyList<Conversation> Freed, IReadOnlyList<Conversation> Missed);

/// <summary>
/// The reconnects marked pending and then not seen go: Reconnects marks a row just before its send and stamps it after,
/// so a row still pending is a send whose call threw, whose process stopped, or which Sent did not show. Each is
/// settled from its own thread at the start of the next run in `on`, every day.
/// </summary>
/// <param name="rows">The conversation rows.</param>
/// <param name="gmail">The thread reader.</param>
public sealed class PendingReconnects(IConversationStore rows, IThreadReader gmail)
{
    /// <summary>How long a pending reconnect may go unseen in its thread before it is taken as never sent (the campaign's thirty minutes).</summary>
    public static readonly TimeSpan NotSentAfter = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Each pending reconnect, settled from its thread: a message of Steve's there since it was marked stamps the row
    /// with that message; none after <see cref="NotSentAfter"/> puts a first send's row back to open, marked retried,
    /// so the pass tries it once more, and answers a retry's row as missed; younger than that, it is left pending. A
    /// thread that will not read leaves it pending: mailing a person twice is worse than waiting a day.
    /// </summary>
    public async Task<Settled> SettleAsync(IReadOnlyList<Conversation> all, DateTimeOffset now, CancellationToken ct)
    {
        var freed = new List<Conversation>();
        var missed = new List<Conversation>();
        foreach (var row in all.Where(r => r.DraftId is Reconnects.Pending or Reconnects.RetryPending && r.DraftedAt is not null && r.ThreadIds.Count > 0))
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
            else if (now - marked >= NotSentAfter && row.DraftId == Reconnects.RetryPending)
            {
                missed.Add(row);
            }
            else if (now - marked >= NotSentAfter)
            {
                var open = row with { State = ConversationState.Open, DraftId = Reconnects.Retried, DraftedAt = null };
                await rows.UpsertAsync(open, now, ct);
                freed.Add(open);
            }
        }
        return new Settled(freed, missed);
    }
}
