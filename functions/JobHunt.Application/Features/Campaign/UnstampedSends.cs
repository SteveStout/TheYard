namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The real sends CampaignSend recorded and then did not see go: a row is written before its email is sent and stamped
/// with Gmail's ids after, so a row with no ids is a send whose call threw or whose process stopped. Each is settled
/// from Gmail's Sent at the start of the next pass, before anything is counted.
/// </summary>
/// <param name="log">The campaign's email log.</param>
/// <param name="box">Gmail's Sent.</param>
public sealed class UnstampedSends(IEmailLog log, ISentSearch box)
{
    /// <summary>
    /// How long a recorded send with no Gmail ids may go unseen in Sent before it is taken as never sent. Gmail shows a
    /// sent message in Sent within seconds; thirty minutes leaves room for a slow answer and none for a second send
    /// the same morning.
    /// </summary>
    public static readonly TimeSpan NotSentAfter = TimeSpan.FromMinutes(30);

    /// <summary>How far back a recorded send with no ids is looked for: the campaign acts once a day, so two days covers the last pass.</summary>
    public static readonly TimeSpan SettleWindow = TimeSpan.FromDays(2);

    /// <summary>The reason a recorded send that never went carries on its row.</summary>
    public const string NotSentReason = "not sent: recorded, then none in Gmail Sent to that address with that subject";

    /// <summary>
    /// Sends one email whose row is already written, then stamps the row with Gmail's ids. Answers the send, or the
    /// no-email-day gate's reason when it refused: the gate refuses before it sends, so that email certainly did not
    /// go, and its row is freed at once. A send that throws leaves the row unstamped for <see cref="SettleAsync"/>.
    /// </summary>
    public static async Task<(SentMail? Sent, string? Refused)> SendAsync(IEmailLog log, IMailSender mail, long id, OutgoingMail outgoing, CancellationToken ct)
    {
        SentMail sent;
        try
        {
            sent = await mail.SendAsync(outgoing, ct);
        }
        catch (MailHeldException stopped)
        {
            await log.MarkNotSentAsync(id, $"not sent: {stopped.Reason}", ct);
            return (null, stopped.Reason);
        }
        await log.StampAsync(id, sent, ct);
        return (sent, null);
    }

    /// <summary>
    /// Each recent real send recorded with no Gmail ids, settled from Gmail's Sent before the pass counts anything: a
    /// message there to the same address with the same subject, sent since the row was written, stamps the row; none,
    /// once <see cref="NotSentAfter"/> has passed, marks it not sent and frees the lead. A message to that address
    /// under another subject, an unanswered search, or a row younger than that is left as it is, counted as sent:
    /// mailing a person twice is worse than missing one. Answers the pass line's tail, empty when there was nothing.
    /// </summary>
    public async Task<string> SettleAsync(DateTimeOffset now, CancellationToken ct)
    {
        int stamped = 0, notSent = 0, open = 0;
        foreach (var row in await log.UnstampedAsync(now - SettleWindow, ct))
        {
            IReadOnlyList<SentCopy> copies;
            try
            {
                copies = await box.SentToAsync(row.To, row.RecordedAt.AddMinutes(-1), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                open++;  // Sent did not answer: nothing is known, so the row stays as a send
                continue;
            }
            if (copies.FirstOrDefault(c => string.Equals(c.Subject.Trim(), row.Subject.Trim(), StringComparison.OrdinalIgnoreCase)) is { } copy)
            {
                await log.StampAsync(row.Id, copy.Mail, ct);
                stamped++;
            }
            else if (copies.Count == 0 && now - row.RecordedAt >= NotSentAfter)
            {
                await log.MarkNotSentAsync(row.Id, NotSentReason, ct);
                notSent++;
            }
            else
            {
                open++;
            }
        }
        return stamped + notSent + open == 0 ? string.Empty : $" | settled: {stamped} found in Sent, {notSent} not sent, {open} left";
    }
}
