namespace JobHunt.Application.Features.NetworkLog;

/// <summary>
/// A reconnect's one send through the campaign's mail port, counted only once Sent shows it and then recorded; the
/// Gmail draft that shadow writes instead; and the draft and not-working line a send that missed twice becomes.
/// </summary>
/// <param name="rows">The conversation rows.</param>
/// <param name="drafts">The draft port.</param>
/// <param name="files">The reconnects' files on the share.</param>
/// <param name="time">The clock.</param>
public sealed class ReconnectSender(IConversationStore rows, IDraftWriter drafts, ReconnectFiles files, TimeProvider time)
{
    /// <summary>The campaign's sender, which `on` reaches; shadow is never handed one that can send.</summary>
    public IMailSender? Mail { get; init; }

    /// <summary>The Sent read-back.</summary>
    public ISentReader? SentBox { get; init; }

    /// <summary>The label every draft carries, made once a run.</summary>
    private string? _label;

    /// <summary>One send into the row's thread, counted only once Sent shows it, then recorded.</summary>
    /// <param name="pending">The DraftId the row carries until Gmail answers: a first send's, or a retry's.</param>
    public async Task<bool> SendAsync(DateOnly day, Conversation row, FollowUpDraft mail, string code, ReconnectQuestion question, string? newest, string pending, CancellationToken ct)
    {
        if (Mail is not { } sender || SentBox is not { } box)
        {
            throw new InvalidOperationException("NETWORK_SEND on was given no mail port");
        }
        var outgoing = new OutgoingMail(row.Email!, mail.Subject, mail.Text, mail.Html) { ThreadId = row.ThreadIds[0], InReplyTo = newest };
        if (sender.HeldReason(outgoing) is { } held)
        {
            throw new MailHeldException(held);  // nothing is recorded on a held day, so there is nothing to undo
        }
        // The row is marked pending before the send and stamped after, the campaign's order: a send that throws, or a
        // process that stops between the two, leaves a row that counts as sent and that the next run settles from its
        // thread (PendingReconnects), never an email with no record of it.
        await rows.SetDraftAsync(row.Id, pending, Channel.Email, time.GetUtcNow(), ct);
        SentMail result;
        try
        {
            result = await sender.SendAsync(outgoing, ct);
        }
        catch (MailHeldException)
        {
            await rows.UpsertAsync(row, time.GetUtcNow(), ct);  // the gate refuses before it sends: the row goes back as it was
            throw;
        }
        if (!await box.InSentAsync(result.MessageId, ct))
        {
            return false;  // left pending: the next run looks for it in its thread
        }
        var at = time.GetUtcNow();
        await rows.SetDraftAsync(row.Id, Reconnects.SentPrefix + result.MessageId, Channel.Email, at, ct);
        await files.RecordAsync(day, row, code, question, result.ThreadId, result.MessageId, at, ct);
        return true;
    }

    /// <summary>The reconnect as a Gmail draft in the row's thread under Follow-up/Ready; its id once read back, else null.</summary>
    public async Task<string?> DraftAsync(Conversation row, FollowUpDraft mail, string? newest, CancellationToken ct)
    {
        if (_label is null)
        {
            await drafts.EnsureLabelAsync(MondayDrafts.Parent, ct);
            _label = await drafts.EnsureLabelAsync(MondayDrafts.Ready, ct);
        }
        var (draftId, messageId) = await drafts.CreateDraftAsync(new DraftMail(row.ThreadIds[0], row.Email!, mail.Subject, mail.Text, mail.Html, newest, newest), ct);
        await drafts.LabelAsync(messageId, _label, ct);
        return await drafts.DraftExistsAsync(draftId, ct) ? draftId : null;
    }

    /// <summary>The second miss: the same text as a draft in the thread under Follow-up/Ready, the row Drafted with it, and one not-working line.</summary>
    public async Task SecondMissAsync(DateOnly day, Conversation row, FollowUpDraft mail, string code, string? newest, DateTimeOffset now, CancellationToken ct)
    {
        if (await DraftAsync(row, mail, newest, ct) is { } draftId)
        {
            await rows.SetDraftAsync(row.Id, draftId, Channel.Email, now, ct);
            await files.SpoolCodeAsync(row, code, row.ThreadIds[0], time.GetUtcNow(), ct);
        }
        await files.NotWorkingAsync(day, row, ct);
    }
}
