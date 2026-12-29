namespace JobHunt.Application.Shared.Mail;

/// <summary>One email for the mail port to send.</summary>
public sealed record OutgoingMail(string To, string Subject, string Text, string Html)
{
    /// <summary>The Gmail thread a reply goes into, null for a new thread (the campaign's first email).</summary>
    public string? ThreadId { get; init; }

    /// <summary>The Message-Id the reply answers, for In-Reply-To and References, null for none.</summary>
    public string? InReplyTo { get; init; }

    /// <summary>
    /// Cold outreach (a first message to someone who had no conversation with Steve, or its one follow-up): the no-email-day
    /// gate lets it go on a listed day. Every other mail stays held on a listed day.
    /// </summary>
    public bool Cold { get; init; }
}

/// <summary>What Gmail answered for a sent email: its ids, and the Message-Id a delivery failure quotes back.</summary>
public sealed record SentMail(string MessageId, string ThreadId, string? RfcMessageId);

/// <summary>Sends one email from Steve's Gmail. Only the campaign's `on` path reaches it; a test holds shadow away from it.</summary>
public interface IMailSender
{
    /// <summary>Sends the message and answers its ids.</summary>
    Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct);

    /// <summary>
    /// Why this sender would refuse the mail right now without sending it (a no-email day), or null. A caller that
    /// records a send before making it asks this first, so a held day writes no record it would then have to undo.
    /// </summary>
    string? HeldReason(OutgoingMail mail) => null;
}

/// <summary>A message in Gmail's Sent, with the subject it went under.</summary>
/// <param name="Mail">Its ids.</param>
/// <param name="Subject">Its Subject header as Gmail shows it.</param>
/// <param name="At">When Gmail recorded it.</param>
public sealed record SentCopy(SentMail Mail, string Subject, DateTimeOffset At);

/// <summary>
/// Gmail's Sent, searched by recipient. A send is recorded before it is made, so a record with no Gmail ids is a send
/// whose outcome is not known yet (the call threw, or the process stopped); this is how a later pass learns whether it
/// went.
/// </summary>
public interface ISentSearch
{
    /// <summary>The messages in Sent to this address since the given time, newest first.</summary>
    Task<IReadOnlyList<SentCopy>> SentToAsync(string to, DateTimeOffset after, CancellationToken ct);
}

/// <summary>What one Gmail thread holds, read just before a cold follow-up goes into it.</summary>
/// <param name="Ours">Messages Steve sent (label SENT).</param>
/// <param name="Theirs">Messages that are neither sent nor drafts: anyone writing in.</param>
/// <param name="Drafts">Drafts of any kind in the thread.</param>
public sealed record MailThreadState(int Ours, int Theirs, int Drafts)
{
    /// <summary>Why a cold follow-up may not go into this thread, or null: a draft, a reply, or more than our one first email.</summary>
    public string? Hold => Drafts > 0 ? "a draft waits in the thread" : Theirs > 0 ? "someone wrote in the thread" : Ours != 1 ? "the thread holds more than our first email" : null;
}

/// <summary>Reads one Gmail thread's labels, so a follow-up never lands on a draft, a reply or a second touch.</summary>
public interface IThreadRead
{
    /// <summary>The thread's counts.</summary>
    Task<MailThreadState> ReadAsync(string threadId, CancellationToken ct);
}

/// <summary>A send the no-email-day gate held: nothing was sent, and the caller tries again the next open day.</summary>
/// <param name="reason">The run line's word.</param>
public sealed class MailHeldException(string reason) : Exception($"mail held: {reason}")
{
    /// <summary>The run line's word.</summary>
    public string Reason { get; } = reason;
}

/// <summary>Reads a sent message back: a send counts only once Gmail shows it under Sent.</summary>
public interface ISentReader
{
    /// <summary>Whether the message carries Gmail's SENT label.</summary>
    Task<bool> InSentAsync(string messageId, CancellationToken ct);
}

/// <summary>
/// Where an address comes from when no public source published one. No third-party finder is used, so the one
/// adapter is NoFinder, which answers nothing. The port exists anyway, and that is the decision worth reading:
/// a finder is a question to settle on the shadow week's own numbers rather than on a guess, and keeping the
/// seam means settling it costs one adapter instead of a change to every caller.
/// </summary>
public interface IAddressFinder
{
    /// <summary>The finder's name for the card and the pass log.</summary>
    string Name { get; }

    /// <summary>An address with its source, or null with nothing spent.</summary>
    Task<FoundAddress?> FindAsync(string fullName, string domain, CancellationToken ct);
}

/// <summary>An address and the URL it was read from.</summary>
public sealed record FoundAddress(string Address, string SourceUrl);
