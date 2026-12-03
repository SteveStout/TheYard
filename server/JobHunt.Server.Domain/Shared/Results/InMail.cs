namespace JobHunt.Server.Domain.Shared.Results;

/// <summary>
/// RULE 87's InMail (answer A3, Steve's "boom that is the way to do it!"): a paired invite row whose Connect asks for the
/// person's email address goes as a Premium InMail instead, its subject the posting's title (the row's role cell) and its
/// body the note as the worklist holds it. The lane reports it as sent with evidence.confirmation opening with
/// <see cref="Mark"/> and the subject, and the message read back in the thread; the result's shape does not change. It is
/// held to a message's evidence, recorded as "INMAIL SENT" on channel "LinkedIn InMail", and counts as a message and an
/// action, never as an invite.
/// </summary>
public static class InMail
{
    /// <summary>The words evidence.confirmation opens with for an InMail.</summary>
    public const string Mark = "INMAIL:";

    /// <summary>The Communication cell of an InMail's tracker row.</summary>
    public const string Channel = "LinkedIn InMail";

    /// <summary>True when the lane reports this row as sent by InMail.</summary>
    /// <param name="result">What the model reported.</param>
    public static bool Sent(RowResult result) => result.Evidence?.Confirmation?.TrimStart().StartsWith(Mark, StringComparison.Ordinal) == true;
}
