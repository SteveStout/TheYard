using System.Globalization;

namespace JobHunt.Application.Features.Ats;

/// <summary>What one decided no came to.</summary>
public enum DeclineOutcome
{
    /// <summary>Sent and read back from Sent.</summary>
    Sent,

    /// <summary>Shadow: written as the HTML that would send.</summary>
    Would,

    /// <summary>A gate held it; the reason says which.</summary>
    Held,

    /// <summary>Sent, not yet seen in Sent: the next pass settles it.</summary>
    Pending,

    /// <summary>Sent twice and seen neither time: it becomes a draft for Steve.</summary>
    Missed,

    /// <summary>The ledger already holds it.</summary>
    Already,
}

/// <summary>One decided no's outcome and its reason.</summary>
/// <param name="Outcome">What it came to.</param>
/// <param name="Reason">The gate's reason, or a few words.</param>
/// <param name="Class">The class's letter.</param>
public sealed record DeclineResult(DeclineOutcome Outcome, string Reason, string Class = "");

/// <summary>A message a decided no answers: where it goes, the sender, the message's text, and the request.</summary>
/// <param name="Id">The Gmail message id.</param>
/// <param name="To">The thread, address, subject and reply headers.</param>
/// <param name="Name">The sender's display name.</param>
/// <param name="Text">The message's text.</param>
/// <param name="Request">The class, the role, the first name and the quote.</param>
public sealed record DeclineTarget(string Id, ThreadReply To, string Name, string Text, DeclineRequest Request);

/// <summary>
/// A polite no the rules already decide, sent in DECLINE-v2 (DeclineTemplate). Each one passes DeclineGates with its
/// thread read now and the class check run by code, gets one code, and is rendered and checked. In shadow it is written
/// as the HTML that would send, and a would line; in `on` it is marked pending in the day's ledger, sent into its thread
/// through the campaign's mail port, and counts only once Gmail shows it under Sent: then the sent line, the code's
/// spool row and a tracker-inbox fragment. A send not seen is settled the next pass: read back, else sent once more
/// through every gate, and a second miss is a draft for Steve's send.
/// </summary>
/// <param name="store">The job-hunt share.</param>
/// <param name="inbox">The inbox, read only, for the thread's senders.</param>
/// <param name="on">True when REPLY_DECLINE reads on.</param>
public sealed class ReplyDeclines(IMergeStore store, IInboxReader inbox, bool on)
{
    private readonly DeclineInputs inputs = new(store);

    /// <summary>True when a decided no sends; false, shadow, when it is only written down.</summary>
    public bool On => on;

    /// <summary>The campaign's sender behind the no-email-day gate, which `on` reaches; shadow is never handed one.</summary>
    public IMailSender? Mail { get; init; }

    /// <summary>The Sent read-back.</summary>
    public ISentReader? SentBox { get; init; }

    /// <summary>Sent and read back this pass.</summary>
    public int Sent { get; private set; }

    /// <summary>Written as would-sends this pass.</summary>
    public int Would { get; private set; }

    /// <summary>Sent this pass when on, written as would-sends when shadow: the run line's count.</summary>
    public int Count => on ? Sent : Would;

    /// <summary>Held by a gate this pass.</summary>
    public int Held { get; private set; }

    /// <summary>The target words targeting-criteria.md names, for the drafter's item.</summary>
    public Task<IReadOnlyList<string>> TargetsAsync(CancellationToken ct) => inputs.TargetsAsync(ct);

    /// <summary>One decided no through the gates, then the would-send or the send. A message the ledger holds is left alone.</summary>
    /// <param name="target">The message and its request.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<DeclineResult> TryAsync(DeclineTarget target, DateTimeOffset now, CancellationToken ct) =>
        DeclineLedger.Latest(await inputs.LedgerAsync(on, ct)).TryGetValue(target.Id, out var seen) && seen.Status != DeclineLedger.Held
            ? new DeclineResult(DeclineOutcome.Already, "already in the ledger", DeclineTemplate.Letter(target.Request.Class))
            : await GoAsync(target, now, false, ct);

    /// <summary>
    /// The day's settling, `on` only: each send of today or yesterday still pending is stamped once Sent shows it; a first
    /// send not seen is sent once more through every gate; a retry not seen is missed.
    /// </summary>
    /// <param name="target">Builds a pending id's message again from its files, or null when they are gone.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<IReadOnlyList<(string Id, DeclineResult Result)>> SettleAsync(Func<string, string, CancellationToken, Task<DeclineTarget?>> target, DateTimeOffset now, CancellationToken ct)
    {
        var settled = new List<(string, DeclineResult)>();
        if (!on || SentBox is not { } box)
        {
            return settled;
        }
        var day = Day(now);
        var open = DeclineLedger.Latest(await inputs.DaysAsync([day.AddDays(-1), day], ct)).Values.Where(e => e.Status is DeclineLedger.Pending or DeclineLedger.Retry).ToList();
        foreach (var e in open)
        {
            if (e.MessageId.Length > 0 && await box.InSentAsync(e.MessageId, ct))
            {
                await RecordAsync(e with { At = now, Status = DeclineLedger.Sent }, ct);
                settled.Add((e.Id, new DeclineResult(DeclineOutcome.Sent, "read back in Sent a pass later", e.Class)));
            }
            else if (e.Status == DeclineLedger.Pending && await target(e.Id, e.Class, ct) is { } again)
            {
                settled.Add((e.Id, await GoAsync(again, now, true, ct)));
            }
            else
            {
                await AppendAsync(e with { At = now, Status = DeclineLedger.Missed }, ct);
                settled.Add((e.Id, new DeclineResult(DeclineOutcome.Missed, "sent twice, not in Sent", e.Class)));
            }
        }
        return settled;
    }

    /// <summary>
    /// A message the reply screen held red by a carried verdict or first-contact flags, handed here as class C: its first
    /// name from the display name and its role from a plain subject, else held; the pass's own decline file is written for
    /// the settling, then the gates. Answers the pass's log line.
    /// </summary>
    /// <param name="message">The message as read.</param>
    /// <param name="verdict">The screen's verdict.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<string> RedAsync(InboxMessage message, ScreenVerdict verdict, DateTimeOffset now, CancellationToken ct)
    {
        string at = CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        string? first = DeclineRules.FirstNameOf(message.Name);
        string? role = DeclineRules.RoleOf(message.Subject);
        string? not = DeclineRules.Red(verdict.Check) ?? (first is null ? "no plain first name" : role is null ? "no plain role title in the subject" : null);
        if (not is not null || first is null || role is null)
        {
            Held++;
            return $"{at} no RED decline for {message.Id}: {not}\n";
        }
        var request = new DeclineRequest(DeclineClass.Red, role, first, verdict.Reason ?? "red")
        {
            Subject = ReplyDraft.ReplySubject(message.Subject), InReplyTo = message.MessageId, Thread = message.ThreadId, To = message.Address, Name = message.Name,
        };
        var result = await TryAsync(RedTarget(message.Id, request), now, ct);
        if (result.Outcome is not (DeclineOutcome.Held or DeclineOutcome.Already))
        {
            await store.EnsureFolderAsync(ReplyDraft.Folder, ct);
            await store.WriteAsync(DeclineRequest.Path(message.Id), TrackerCsvText.Encode(request.Json()), ct);
        }
        return $"{at} RED decline for {message.Id}: {result.Outcome.ToString().ToLowerInvariant()}, {result.Reason}{(on ? "" : " (REPLY_DECLINE shadow)")}\n";
    }

    /// <summary>A RED decline's message from its request's own fields.</summary>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="red">The pass's request.</param>
    public static DeclineTarget RedTarget(string id, DeclineRequest red) =>
        new(id, new ThreadReply(red.Thread, red.To, red.Subject, red.InReplyTo, red.InReplyTo), red.Name, red.Quote, red);

    private async Task<DeclineResult> GoAsync(DeclineTarget t, DateTimeOffset now, bool retry, CancellationToken ct)
    {
        var day = Day(now);
        var request = t.Request;
        string letter = DeclineTemplate.Letter(request.Class);
        string address = t.To.To.Trim().ToLowerInvariant();
        var tracker = await inputs.TrackerAsync(ct);
        var companies = ReplyScreen.Companies(address, t.Name, tracker);
        string company = ReplyScreen.CompanyOf(address, t.Name, companies);
        var blacklist = await inputs.BlacklistAsync(ct);
        bool blacklisted = blacklist.HitAddress(address) is not null || companies.Any(c => blacklist.Hit(c, t.Name) is not null);
        bool steve = (await inbox.ThreadSendersAsync(t.To.Thread, ct)).Any(from => global::JobHunt.Domain.Shared.Mail.Mail.Address(from) == HumanMail.Steve);
        string? classWhy = request.Class switch
        {
            DeclineClass.OffTarget => DeclineRules.OffTarget(request, t.Text, await inputs.TargetsAsync(ct)),
            DeclineClass.Rate => DeclineRules.Rate(request, t.Text, await inputs.HourlyAsync(ct)),
            _ => null,
        };
        string code = RefCodes.New(await inputs.TakenAsync(ct));
        var mail = DeclineTemplate.Render(request.Class, request.FirstName, request.Role, t.To.Subject, code);
        var outgoing = new OutgoingMail(address, mail.Subject, mail.Text, mail.Html) { ThreadId = t.To.Thread, InReplyTo = t.To.InReplyTo.Length > 0 ? t.To.InReplyTo : null };
        var ledger = await inputs.LedgerAsync(on, ct);
        string? why = DeclineGates.First(new DeclineCase(t.Id, address, t.To.Subject, company, blacklisted, steve, DeclineRules.History(address, t.Name, tracker), classWhy,
            DeclineTemplate.Check(mail, request.Class, code), ledger, day, on ? Mail?.HeldReason(outgoing) : null));
        if (why is not null)
        {
            Held++;
            return new DeclineResult(DeclineOutcome.Held, why, letter);
        }
        var entry = new DeclineEntry(now, t.Id, t.To.Thread, address, Person(request, t.Name), company, letter, on ? (retry ? DeclineLedger.Retry : DeclineLedger.Pending) : DeclineLedger.Would, "", code);
        if (!on)
        {
            await store.EnsureFolderAsync($"{DeclineLedger.WouldFolder}/{day:yyyy-MM-dd}", ct);
            await store.WriteAsync(DeclineLedger.WouldHtml(day, t.Id), TrackerCsvText.Encode($"<!-- {DeclineTemplate.Version} ({letter}, {DeclineTemplate.Label(request.Class)}) to {address}, subject {mail.Subject}, would send {CentralClock.Local(now):yyyy-MM-dd HH:mm} Central -->\n{mail.Html}\n"), ct);
            await AppendAsync(entry, ct);
            Would++;
            return new DeclineResult(DeclineOutcome.Would, "would send (shadow)", letter);
        }
        return await SendAsync(entry, outgoing, ct);
    }

    /// <summary>The send: pending first, so a send whose outcome is unknown counts as gone, then the read-back and the record.</summary>
    private async Task<DeclineResult> SendAsync(DeclineEntry entry, OutgoingMail outgoing, CancellationToken ct)
    {
        if (Mail is not { } sender || SentBox is not { } box)
        {
            throw new InvalidOperationException("REPLY_DECLINE on was given no mail port");
        }
        await AppendAsync(entry, ct);
        SentMail result;
        try
        {
            result = await sender.SendAsync(outgoing, ct);
        }
        catch (MailHeldException held)
        {
            await AppendAsync(entry with { Status = DeclineLedger.Held }, ct);
            Held++;
            return new DeclineResult(DeclineOutcome.Held, held.Reason, entry.Class);
        }
        var pending = entry with { MessageId = result.MessageId };
        await AppendAsync(pending, ct);
        if (!await box.InSentAsync(result.MessageId, ct))
        {
            return new DeclineResult(DeclineOutcome.Pending, "not in Sent yet", entry.Class);
        }
        await RecordAsync(pending with { Status = DeclineLedger.Sent }, ct);
        return new DeclineResult(DeclineOutcome.Sent, "read back in Sent", entry.Class);
    }

    /// <summary>A send read back: the sent line, the code's spool row and the tracker-inbox fragment.</summary>
    private async Task RecordAsync(DeclineEntry sent, CancellationToken ct)
    {
        await AppendAsync(sent, ct);
        await new LinkCodes(store).SpoolAsync(sent.Code, sent.Name, sent.Company, "Email", sent.Thread, DeclineLedger.Lane, sent.At, ct);
        var local = CentralClock.Local(sent.At);
        var inv = CultureInfo.InvariantCulture;
        string label = sent.Class switch { "A" => "OFF-TARGET", "B" => "RATE", _ => "RED" };
        string note = $"SENT by {DeclineLedger.Lane} {local.ToString("h:mm tt", inv)} CST {local.ToString("M/d", inv)}: polite no {DeclineTemplate.Version} ({sent.Class}, {label}), Gmail msg {sent.MessageId}, thread {sent.Thread}, code {sent.Code}, read back in Sent.";
        string stamp = sent.At.UtcDateTime.ToString("yyyyMMdd-HHmmss", inv) + "Z";
        await store.EnsureFolderAsync(AtsSweep.Spool, ct);
        await store.WriteAsync($"{AtsSweep.Spool}/{stamp}-replydecline-{sent.Id}.csv", TrackerCsvText.Encode(
            "Person,Company,Communication,Date,Phone/Email,Notes\r\n" + TrackerCsvText.Line([sent.Name, sent.Company, "Email", local.ToString("M/d/yyyy", inv), sent.Address, note]) + "\r\n"), ct);
        Sent++;
    }

    private async Task AppendAsync(DeclineEntry entry, CancellationToken ct)
    {
        var day = Day(entry.At);
        await store.EnsureFolderAsync(on ? DeclineLedger.SentFolder : DeclineLedger.WouldFolder, ct);
        await store.AppendAsync(on ? DeclineLedger.SentPath(day) : DeclineLedger.WouldPath(day), TrackerCsvText.Encode(DeclineLedger.Line(entry)), ct);
        inputs.Add(entry);
    }

    /// <summary>The name the card and the tracker show: the display name, else the first name.</summary>
    private static string Person(DeclineRequest request, string name) => name.Trim().Length > 0 ? name.Trim() : request.FirstName;

    private static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(CentralClock.Local(at));
}
