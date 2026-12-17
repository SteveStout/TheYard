namespace JobHunt.Application.Features.Ats;

/// <summary>
/// The inbox's marks after a polite no went out by itself: the message it answered made read, its thread labelled. The port
/// has no archive, no trash and no delete.
/// </summary>
public interface IDeclineMarks
{
    /// <summary>Marks the message read and puts the label on its thread, made once when absent; true when both read back.</summary>
    /// <param name="messageId">The message the no answered.</param>
    /// <param name="threadId">Its thread.</param>
    /// <param name="label">The label's name.</param>
    /// <param name="ct">The pass's cancellation.</param>
    Task<bool> MarkAsync(string messageId, string threadId, string label, CancellationToken ct);
}

/// <summary>What follows a no, or stands in for its send: the marks on the message it answered, and the class's own text for a held one.</summary>
public sealed partial class ReplyDeclines
{
    /// <summary>The inbox's marks, which MARK_READ_ON_DECLINE on hands over; null is shadow, which only says what it would mark.</summary>
    public IDeclineMarks? Marks { get; init; }

    /// <summary>Messages marked read and labelled this pass.</summary>
    public int Marked { get; private set; }

    /// <summary>The marks after a verified email send. A mark that fails never undoes or repeats the send: it is said and left.</summary>
    private async Task<string> MarkAsync(DeclineEntry sent, CancellationToken ct)
    {
        if (Marks is not { } marks)
        {
            return $"would mark it read and label it ({DeclineLedger.MarkSetting} shadow)";
        }
        try
        {
            if (!await marks.MarkAsync(sent.Id, sent.Thread, DeclineLedger.SentLabel, ct))
            {
                return "the read mark or the label did not read back";
            }
            Marked++;
            return $"marked read, labelled \"{DeclineLedger.SentLabel}\"";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return $"not marked: {ex.Message}";
        }
    }

    /// <summary>The class's text for a message whose own send was missed twice, checked; null when it fails its check.</summary>
    private async Task<HeldReply?> ReplyAsync(DeclineTarget t, DateTimeOffset now, CancellationToken ct)
    {
        bool linkedIn = ReplyDraft.IsLinkedIn(t.To.To);
        bool lowball = t.Request.Class == DeclineClass.Rate;
        t = t with { Request = LowballRules.Named(t.Request, t.Text) };
        string code = linkedIn && !lowball ? "" : RefCodes.New(await inputs.TakenAsync(ct));
        var (text, checks, mail) = Render(t, linkedIn, lowball, await SteveAsync(t, linkedIn, ct), code, now);
        return checks.Count == 0 ? new HeldReply(text, mail, code) : null;
    }

    /// <summary>Whether Steve wrote in the thread: read from Gmail now; a LinkedIn thread is not in Gmail, so the item that read it live says so in its file.</summary>
    private async Task<bool> SteveAsync(DeclineTarget t, bool linkedIn, CancellationToken ct) =>
        linkedIn ? t.Request.SteveWrote : (await inbox.ThreadSendersAsync(t.To.Thread, ct)).Any(from => global::JobHunt.Domain.Shared.Mail.Mail.Address(from) == HumanMail.Steve);
}
