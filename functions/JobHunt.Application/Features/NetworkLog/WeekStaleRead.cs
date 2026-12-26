namespace JobHunt.Application.Features.NetworkLog;

/// <summary>
/// The stale-nudge read both the week's pass and its re-read ask (thread 19f3e503f85d70c3, 12/26): a nudge that would
/// repeat one of Steve's earlier messages, one inside the person's out-of-office window (their newest message read whole
/// when its opening words do not say), and one where their newest message is the thread's newest and the reply lane
/// already drafted its answer (inbox-pass/reply-drafts/&lt;Gmail id&gt;.placed) is stale; the answer is why, or null.
/// </summary>
public sealed class WeekStaleRead(IThreadReader gmail, IShareReader share)
{
    /// <summary>Why a nudge on the thread is stale at the clock, or null when it is not.</summary>
    /// <param name="thread">The thread's messages, drafts left out.</param>
    /// <param name="before">Steve's messages before this count as nudges already sent: the draft's own time, or now.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">Cancels the reads.</param>
    public async Task<string?> WhyAsync(ThreadSummary thread, DateTimeOffset before, DateTimeOffset now, CancellationToken ct)
    {
        if (WeekStale.Repeats(thread.Messages, before))
        {
            return "repeats Steve's earlier nudge in the thread";
        }
        if (WeekStale.TheirNewest(thread.Messages) is not { } theirs)
        {
            return null;
        }
        var today = DateOnly.FromDateTime(CentralClock.Local(now));
        var until = WeekStale.AwayUntil(theirs.Snippet, theirs.At);
        if (until is null && theirs.GmailId is { Length: > 0 } read)
        {
            until = WeekStale.AwayUntil(await gmail.ReadTextAsync(read, ct), theirs.At);
        }
        if (until is { } end && today <= end)
        {
            return $"out of office until {end:yyyy-MM-dd} (their newest message)";
        }
        bool newest = thread.Messages.Where(m => WeekRule.Ours(m) || HumanSenderRule.IsHuman(m.From)).All(m => m.At <= theirs.At);
        if (newest && theirs.GmailId is { Length: > 0 } id && await share.ExistsAsync(WeekFiles.ReplyPlaced(id), ct))
        {
            return "a reply is drafted for their newest message (the reply lane's)";
        }
        return null;
    }
}
