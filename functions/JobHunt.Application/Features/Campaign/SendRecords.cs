namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The writes that let a campaign email be recorded before it is sent: the row goes in with its Gmail ids empty, is
/// stamped once the send answers, and is turned to not sent when it never went. Why: a row written after the send can
/// be lost when the write throws, and the 30-day rule then mails the same person again.
/// </summary>
public interface ISendRecords
{
    /// <summary>The real sends recorded since a time that carry no Gmail ids yet: recorded, and not yet known to have gone.</summary>
    Task<IReadOnlyList<UnstampedEmail>> UnstampedAsync(DateTimeOffset since, CancellationToken ct);

    /// <summary>Gives a recorded send the ids Gmail answered, once it is known to have gone.</summary>
    Task StampAsync(long emailId, SentMail sent, CancellationToken ct);

    /// <summary>
    /// A recorded send that never went: the row is kept with its reason and turned to Shadow = 1, which takes it out of
    /// the day's cap, the 30 days, the touch count and the unique index, so the lead can be sent again.
    /// </summary>
    Task MarkNotSentAsync(long emailId, string reason, CancellationToken ct);
}

/// <summary>A real send recorded before it was made, still without its Gmail ids.</summary>
public sealed record UnstampedEmail(long Id, long LeadId, string To, string Subject, DateTimeOffset RecordedAt);
