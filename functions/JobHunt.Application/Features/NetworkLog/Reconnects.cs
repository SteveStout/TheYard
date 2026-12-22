using JobHunt.Application.Shared.Walls;

namespace JobHunt.Application.Features.NetworkLog;

/// <summary>NETWORK_SEND: whether an email reconnect sends itself. Shadow, the default, sends nothing.</summary>
public enum SendMode
{
    /// <summary>Each reconnect is written as a Gmail draft for Steve, and as the HTML that would send under networklog/would-sends.</summary>
    Shadow,

    /// <summary>Each reconnect goes out through the campaign's mail port, read back from Sent before it counts.</summary>
    On,
}

/// <summary>What one Monday's email reconnects did.</summary>
/// <param name="Sent">Sent and read back from Sent.</param>
/// <param name="Drafted">Written as drafts, in shadow.</param>
/// <param name="Held">Held by a guard, by the guard.</param>
/// <param name="Failed">Rows whose render failed a check or whose send did not read back, each with the reason.</param>
public sealed record ReconnectResult(int Sent, int Drafted, IReadOnlyDictionary<string, int> Held, IReadOnlyList<string> Failed);

/// <summary>
/// The week's email reconnects in RECONNECT-v2, which send themselves once NETWORK_SEND reads on. Each due email row passes the guards with its thread read now, gets one code the
/// make_ref.py way, and is rendered with the second question its tracker rows call for. In shadow it is written as a
/// draft into its thread, as before, and as the HTML that would send; in `on` it goes out through the campaign's
/// mail port into its thread, counts only once Gmail shows it under Sent, and is recorded: the row marked with the
/// send, the code's spool row, a tracker-inbox fragment and the day's sent file the 07:30 card reads. The code is
/// spooled only for a draft that was written or a send that read back.
/// </summary>
public sealed class Reconnects(IConversationStore rows, IThreadReader gmail, IDraftWriter drafts, IMergeStore share, TimeProvider time)
{
    /// <summary>The prefix a sent reconnect's DraftId carries, before the Gmail message id.</summary>
    public const string SentPrefix = "sent:";

    /// <summary>
    /// The DraftId a reconnect carries from just before its send until Gmail answers. It starts with the sent prefix, so
    /// while the outcome is unknown the row counts as sent: no second email goes to the person or the company.
    /// </summary>
    public const string Pending = SentPrefix + "pending";

    /// <summary>NETWORK_SEND's mode.</summary>
    public SendMode Mode { get; init; } = SendMode.Shadow;

    /// <summary>The campaign's sender, which `on` reaches; shadow is never handed one that can send.</summary>
    public IMailSender? Mail { get; init; }

    /// <summary>The Sent read-back.</summary>
    public ISentReader? SentBox { get; init; }

    /// <summary>The wait between two real sends, the campaign's five seconds; the tests set it to nothing.</summary>
    public TimeSpan Spacing { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>The DraftId of a row put back to open after its first send was not seen: no guard reads it as sent, and its next send is its retry.</summary>
    public const string Retried = "retry:1";

    /// <summary>The DraftId a retry carries until Gmail answers; a retry not seen either becomes a draft and a not-working line.</summary>
    public const string RetryPending = Pending + ":retry";

    private readonly ReconnectFiles _files = new(share);

    private ReconnectSender? _sender;

    /// <summary>The send and the draft, built once from the ports this sender was given.</summary>
    private ReconnectSender Sender => _sender ??= new ReconnectSender(rows, drafts, _files, time) { Mail = Mail, SentBox = SentBox };

    /// <summary>Runs the due email rows of a Central day, after settling the sends still pending.</summary>
    public async Task<ReconnectResult> RunAsync(DateOnly day, IReadOnlyList<Conversation> due, IReadOnlyList<Conversation> all, DateTimeOffset now, CancellationToken ct)
    {
        var pass = Mode == SendMode.On ? await SettleOnlyAsync(day, all, now, ct) : null;
        if (due.Count == 0)
        {
            return pass is null ? new ReconnectResult(0, 0, new Dictionary<string, int>(), []) : await CloseAsync(day, pass, ct);
        }
        pass ??= await StartAsync(all, now, ct);
        foreach (var row in due)
        {
            if (await TryAsync(day, row, all, pass, row.DraftId == Retried, now, ct) == ReconnectOutcome.Stopped)
            {
                break;
            }
        }
        return await CloseAsync(day, pass, ct);
    }

    /// <summary>
    /// The day's settling, run every day sending is on: each pending send is stamped from its thread, a first send that
    /// was not seen is sent once more now through every guard with a fresh code, and a retry that was not seen either
    /// becomes a draft in its thread and one not-working line for the card.
    /// </summary>
    public async Task<ReconnectResult> SettleAsync(DateOnly day, IReadOnlyList<Conversation> all, DateTimeOffset now, CancellationToken ct) =>
        await CloseAsync(day, await SettleOnlyAsync(day, all, now, ct), ct);

    private async Task<ReconnectPass> SettleOnlyAsync(DateOnly day, IReadOnlyList<Conversation> all, DateTimeOffset now, CancellationToken ct)
    {
        var settled = await new PendingReconnects(rows, gmail).SettleAsync(all, now, ct);  // first, so a row freed here counts as free and one stamped counts as sent
        var pass = await StartAsync(all, now, ct);
        foreach (var row in settled.Missed)
        {
            await MissedAsync(day, row, pass, now, ct);
        }
        foreach (var row in settled.Freed)
        {
            if (await TryAsync(day, row, all, pass, true, now, ct) == ReconnectOutcome.Stopped)
            {
                break;
            }
        }
        return pass;
    }

    private async Task<ReconnectPass> StartAsync(IReadOnlyList<Conversation> all, DateTimeOffset now, CancellationToken ct) =>
        new(await _files.InputsAsync(ct), [.. all.Where(r => r.DraftId?.StartsWith(SentPrefix, StringComparison.Ordinal) == true && r.DraftedAt is { } at && now - at < TimeSpan.FromDays(ReconnectGuards.CompanyDays)).Select(Company)]);

    private async Task<ReconnectResult> CloseAsync(DateOnly day, ReconnectPass pass, CancellationToken ct)
    {
        await _files.HeldAsync(day, pass.Lines, ct);
        return new ReconnectResult(pass.Sent, pass.Drafted, pass.Held, pass.Failed);
    }

    /// <summary>
    /// One row through the guards, the topic's checks, the render and its checks, then the send or the draft. A row a
    /// shared-inbox or red-flag guard holds is closed; every other held or failed row stays as it was and is written to
    /// the day's held file with every reason.
    /// </summary>
    private async Task<ReconnectOutcome> TryAsync(DateOnly day, Conversation row, IReadOnlyList<Conversation> all, ReconnectPass pass, bool retry, DateTimeOffset now, CancellationToken ct)
    {
        var threads = await ReconnectJudge.ReadAsync(gmail, row, null, ct);
        string company = Company(row);
        var context = new ReconnectContext(threads.All, pass.Inputs.Blacklist, pass.SentTo.Count(c => c.Length > 0 && c == company), pass.Sent, now)
        {
            Subjects = threads.Subjects,
            CompanyToday = ReconnectJudge.CompanyToday(row, day, all, pass.GoneTo, null),
            Unread = threads.Unread,
            Tracker = pass.Inputs.Tracker,
            Holds = pass.Inputs.Holds,
        };
        var reasons = ReconnectGuards.All(row, context);
        if (reasons.Count > 0)
        {
            pass.Held[reasons[0]] = pass.Held.GetValueOrDefault(reasons[0]) + 1;
            pass.Lines.Add((row, reasons));
            if (ReconnectGuards.Closing.FirstOrDefault(reasons.Contains) is { } closing)
            {
                await rows.SetStateAsync(row.Id, ConversationState.Closed, closing, ct);
            }
            return ReconnectOutcome.Held;
        }
        if (TopicLineRule.Fails(row.TopicLine ?? "", row.LastSubject ?? threads.First.Subject) is { } topic)
        {
            return pass.Fail(row, $"topic: {topic}");
        }
        string code = RefCodes.New(pass.Inputs.Taken);
        var question = ReconnectTemplate.QuestionFor(row.Company ?? row.CompanyKey, pass.Inputs.Tracker, day);
        var mail = ReconnectTemplate.Render(row.FirstName, row.TopicLine ?? "", row.LastSubject ?? threads.First.Subject, question, code);
        if (ReconnectTemplate.Check(mail, code) is { Count: > 0 } checks)
        {
            return pass.Fail(row, string.Join(", ", checks));
        }
        string? newest = threads.First.Messages.LastOrDefault(m => m.RfcMessageId is not null)?.RfcMessageId;
        if (Mode == SendMode.On)
        {
            if (pass.Sent > 0)
            {
                await Task.Delay(Spacing, time, ct);
            }
            bool went;
            try
            {
                went = await Sender.SendAsync(day, row, mail, code, question, newest, retry ? RetryPending : Pending, ct);
            }
            catch (MailHeldException stopped)
            {
                // A no-email day (NoEmailDayGate): the row is left as it was, so the next open day sends it.
                pass.Held[stopped.Reason] = pass.Held.GetValueOrDefault(stopped.Reason) + 1;
                return ReconnectOutcome.Stopped;
            }
            if (!went && retry)
            {
                await Sender.SecondMissAsync(day, row, mail, code, newest, now, ct);
                return pass.Fail(row, "sent twice, not in Sent");
            }
            if (!went)
            {
                return pass.Fail(row, "not in Sent");
            }
            pass.SentTo.Add(company);
            pass.GoneTo.Add(company);
            pass.Sent++;
            return ReconnectOutcome.Sent;
        }
        await _files.WouldSendAsync(day, row, mail, ct);
        if (await Sender.DraftAsync(row, mail, newest, ct) is not { } draftId)
        {
            return pass.Fail(row, "draft not read back");
        }
        await rows.SetDraftAsync(row.Id, draftId, Channel.Email, now, ct);
        await _files.SpoolCodeAsync(row, code, row.ThreadIds[0], time.GetUtcNow(), ct);
        pass.GoneTo.Add(company);
        pass.Drafted++;
        return ReconnectOutcome.Drafted;
    }

    /// <summary>
    /// A retry Sent never showed, settled a day later: the reconnect is rendered again and handed to Steve as a draft.
    /// A stored topic the rule now refuses writes no draft: the row is closed, so it never sends itself again.
    /// </summary>
    private async Task MissedAsync(DateOnly day, Conversation row, ReconnectPass pass, DateTimeOffset now, CancellationToken ct)
    {
        var thread = await gmail.ReadSummaryAsync(row.ThreadIds[0], ct);
        if (TopicLineRule.Fails(row.TopicLine ?? "", row.LastSubject ?? thread.Subject) is { } topic)
        {
            await rows.SetStateAsync(row.Id, ConversationState.Closed, "missed twice, topic refused", ct);
            pass.Fail(row, $"sent twice, not in Sent; topic: {topic}");
            return;
        }
        string code = RefCodes.New(pass.Inputs.Taken);
        var mail = ReconnectTemplate.Render(row.FirstName, row.TopicLine ?? "", row.LastSubject ?? thread.Subject, ReconnectTemplate.QuestionFor(row.Company ?? row.CompanyKey, pass.Inputs.Tracker, day), code);
        await Sender.SecondMissAsync(day, row, mail, code, thread.Messages.LastOrDefault(m => m.RfcMessageId is not null)?.RfcMessageId, now, ct);
        pass.Fail(row, "sent twice, not in Sent");
    }

    /// <summary>
    /// A bounced reconnect sent again to the address Hunter verified instead: the same text with a
    /// fresh code, into the same thread, read back from Sent. Only `on` sends; in shadow, under a dated hold, or with a
    /// stored topic the rule now refuses, it answers false.
    /// </summary>
    /// <param name="day">The Central day.</param>
    /// <param name="row">The row, its Email the new address.</param>
    /// <param name="question">The second question the first send asked.</param>
    public async Task<bool> ResendAsync(DateOnly day, Conversation row, ReconnectQuestion question, CancellationToken ct)
    {
        if (Mode != SendMode.On)
        {
            return false;
        }
        var thread = await gmail.ReadSummaryAsync(row.ThreadIds[0], ct);
        if (TopicLineRule.Fails(row.TopicLine ?? "", row.LastSubject ?? thread.Subject) is not null
            || DatedHolds.For(row, await _files.HoldsAsync(ct), day) is not null)
        {
            return false;
        }
        string code = RefCodes.New(await _files.TakenAsync(ct));
        var mail = ReconnectTemplate.Render(row.FirstName, row.TopicLine ?? "", row.LastSubject ?? thread.Subject, question, code);
        return ReconnectTemplate.Check(mail, code).Count == 0
            && await Sender.SendAsync(day, row, mail, code, question, thread.Messages.LastOrDefault(m => m.RfcMessageId is not null)?.RfcMessageId, Pending, ct);
    }

    /// <summary>
    /// A reconnect that bounced: Hunter is asked once for the person at the address's domain, and an address it verifies
    /// that differs from the one that bounced gets the same reconnect, sent again, and becomes the row's. Otherwise the
    /// row closes as bounced and the answer is false.
    /// </summary>
    public async Task<bool> BouncedAsync(Conversation row, IAddressFinder? finder, DateTimeOffset now, CancellationToken ct)
    {
        string domain = row.Email is { } address && address.Contains('@', StringComparison.Ordinal) ? address[(address.IndexOf('@', StringComparison.Ordinal) + 1)..] : row.CompanyKey ?? "";
        FoundAddress? found = null;
        try
        {
            found = finder is null || domain.Length == 0 ? null : await finder.FindAsync(row.FullName, domain, ct);
        }
        catch (FinderRefusedException)
        {
            found = null;
        }
        if (found is not { } other || string.Equals(other.Address, row.Email, StringComparison.OrdinalIgnoreCase)
            || !await ResendAsync(DateOnly.FromDateTime(CentralClock.Local(now)), row with { Email = other.Address }, ReconnectQuestion.Remote, ct))
        {
            await rows.SetStateAsync(row.Id, ConversationState.Closed, "bounce", ct);
            return false;
        }
        await rows.UpsertAsync((await rows.FindAsync(row.PersonKey, ct) ?? row) with { Email = other.Address }, now, ct);
        return true;
    }

    /// <summary>The company a row's sends count against: its registrable domain, else its name, lower case.</summary>
    public static string Company(Conversation row) => (row.CompanyKey ?? row.Company ?? string.Empty).Trim().ToLowerInvariant();
}
