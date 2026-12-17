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

    /// <summary>A below-range reply whose figure already went in its thread: nothing is sent and nothing is drafted.</summary>
    Quiet,

    /// <summary>A LinkedIn no checked and written for the box's sending lane, which sends it and writes the sent line.</summary>
    Queued,
}

/// <summary>One decided no's outcome and its reason.</summary>
/// <param name="Outcome">What it came to.</param>
/// <param name="Reason">The gate's reason, or a few words.</param>
/// <param name="Class">The class's letter.</param>
public sealed record DeclineResult(DeclineOutcome Outcome, string Reason, string Class = "")
{
    /// <summary>A held or missed no's own text, checked, for Steve's send; null when there is no decided no to hand him.</summary>
    public HeldReply? Reply { get; init; }

    /// <summary>What became of the message's read mark and its thread's label after a send, in a few words; empty when nothing was sent.</summary>
    public string Mark { get; init; } = "";
}

/// <summary>The class's fixed text a gate held back from sending, rendered and checked as a send's is.</summary>
/// <param name="Text">The plain text.</param>
/// <param name="Mail">The mail, or null on LinkedIn.</param>
/// <param name="Code">The code its link carries, or empty for a text with no link.</param>
public sealed record HeldReply(string Text, DeclineMail? Mail, string Code);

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
/// through every gate, and a second miss is a draft for Steve's send. A no a gate holds goes to Steve in the same checked
/// text (DeclineResult.Reply), never in a drafter's words. After an email send is read back, the message it answers is
/// marked read and its thread labelled (DeclineMarks).
/// </summary>
/// <param name="store">The job-hunt share.</param>
/// <param name="inbox">The inbox, read only, for the thread's senders.</param>
/// <param name="on">True when REPLY_DECLINE reads on.</param>
public sealed partial class ReplyDeclines(IMergeStore store, IInboxReader inbox, bool on)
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

    /// <summary>Sent or queued for LinkedIn this pass, and written as would-sends: the run line's count.</summary>
    public int Count => Sent + Queued + Would;

    /// <summary>Held by a gate this pass.</summary>
    public int Held { get; private set; }

    /// <summary>The target words targeting-criteria.md names, for the drafter's item.</summary>
    public Task<IReadOnlyList<string>> TargetsAsync(CancellationToken ct) => inputs.TargetsAsync(ct);

    /// <summary>One decided no through the gates, then the would-send or the send. A message the ledger holds is left alone.</summary>
    /// <param name="target">The message and its request.</param>
    /// <param name="now">The pass's clock.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<DeclineResult> TryAsync(DeclineTarget target, DateTimeOffset now, CancellationToken ct) =>
        DeclineLedger.Latest(await inputs.LedgerAsync(LiveFor(target), ct)).TryGetValue(target.Id, out var seen) && seen.Status != DeclineLedger.Held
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
                string mark = await RecordAsync(e with { At = now, Status = DeclineLedger.Sent }, ct);
                settled.Add((e.Id, new DeclineResult(DeclineOutcome.Sent, "read back in Sent a pass later", e.Class) { Mark = mark }));
            }
            else if (e.Status == DeclineLedger.Pending && await target(e.Id, e.Class, ct) is { } again)
            {
                settled.Add((e.Id, await GoAsync(again, now, true, ct)));
            }
            else
            {
                var reply = await target(e.Id, e.Class, ct) is { } twice ? await ReplyAsync(twice, now, ct) : null;
                await AppendAsync(e with { At = now, Status = DeclineLedger.Missed }, ct);  // after the text is built, so a failed read leaves the retry open
                settled.Add((e.Id, new DeclineResult(DeclineOutcome.Missed, "sent twice, not in Sent", e.Class) { Reply = reply }));
            }
        }
        return settled;
    }

    private async Task<DeclineResult> GoAsync(DeclineTarget t, DateTimeOffset now, bool retry, CancellationToken ct)
    {
        var day = Day(now);
        t = t with { Request = LowballRules.Named(t.Request, t.Text) };
        var request = t.Request;
        string letter = DeclineTemplate.Letter(request.Class);
        string relay = t.To.To.Trim().ToLowerInvariant();
        bool linkedIn = ReplyDraft.IsLinkedIn(relay);
        bool lowball = request.Class == DeclineClass.Rate;
        bool live = LiveFor(t);
        string address = linkedIn ? Key(t.Name, request) : relay;
        var tracker = await inputs.TrackerAsync(ct);
        var companies = ReplyScreen.Companies(relay, t.Name, tracker);
        string company = ReplyScreen.CompanyOf(relay, t.Name, companies);
        var blacklist = await inputs.BlacklistAsync(ct);
        bool blacklisted = blacklist.HitAddress(relay) is not null || companies.Any(c => blacklist.Hit(c, t.Name) is not null);
        bool steve = await SteveAsync(t, linkedIn, ct);
        string? classWhy = await ClassAsync(t, linkedIn, companies, tracker, day, ct);
        string code = linkedIn && !lowball ? "" : RefCodes.New(await inputs.TakenAsync(ct));
        var (text, checks, mail) = Render(t, linkedIn, lowball, steve, code, now);
        var outgoing = mail is null ? null : new OutgoingMail(address, mail.Subject, mail.Text, mail.Html) { ThreadId = t.To.Thread, InReplyTo = t.To.InReplyTo.Length > 0 ? t.To.InReplyTo : null };
        var ledger = await inputs.LedgerAsync(live, ct);
        var read = new DeclineCase(t.Id, address, t.To.Subject, company, blacklisted, !lowball && steve, DeclineRules.History(relay, t.Name, tracker), classWhy,
            checks, ledger, day, live && outgoing is not null ? Mail?.HeldReason(outgoing) : null)
        {
            LinkedIn = linkedIn, LiveProcess = PoliteNoRules.LiveProcess(companies, tracker, day, t.To.Thread), Referral = PoliteNoRules.Referral(t.Name, await inputs.RespondersAsync(ct), tracker),
            Lowball = lowball, Thread = t.To.Thread, Top = LowballRules.Top(request.Figure, request.Quote)?.Top ?? 0, Person = Person(request, t.Name),
        };
        string? why = DeclineGates.First(read);
        if (why == DeclineGates.SameFigure)
        {
            return new DeclineResult(DeclineOutcome.Quiet, why, letter);
        }
        if (why is not null)
        {
            Held++;
            return new DeclineResult(DeclineOutcome.Held, why, letter) { Reply = DeclineGates.Answerable(read) ? new HeldReply(text, mail, code) : null };
        }
        string status = !live ? DeclineLedger.Would : linkedIn ? DeclineLedger.Queued : retry ? DeclineLedger.Retry : DeclineLedger.Pending;
        var entry = new DeclineEntry(now, t.Id, t.To.Thread, address, Person(request, t.Name), company, letter, status, "", code) { Figure = lowball ? request.Figure.Trim() : "" };
        if (linkedIn)
        {
            return await QueueAsync(entry, text, live, day, ct);
        }
        if (!live)
        {
            await store.EnsureFolderAsync($"{DeclineLedger.WouldFolder}/{day:yyyy-MM-dd}", ct);
            await store.WriteAsync(DeclineLedger.WouldHtml(day, t.Id), TrackerCsvText.Encode($"<!-- {VersionOf(letter, false)} ({letter}, {DeclineTemplate.Label(request.Class)}) to {address}, subject {mail!.Subject}, would send {CentralClock.Local(now):yyyy-MM-dd HH:mm} Central -->\n{mail.Html}\n"), ct);
            await AppendAsync(entry, false, ct);
            Would++;
            return new DeclineResult(DeclineOutcome.Would, "would send (shadow)", letter);
        }
        return await SendAsync(entry, outgoing!, ct);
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
            return new DeclineResult(DeclineOutcome.Held, held.Reason, entry.Class) { Reply = new HeldReply(outgoing.Text, new DeclineMail(outgoing.Subject, outgoing.Text, outgoing.Html), entry.Code) };
        }
        var pending = entry with { MessageId = result.MessageId };
        await AppendAsync(pending, ct);
        if (!await box.InSentAsync(result.MessageId, ct))
        {
            return new DeclineResult(DeclineOutcome.Pending, "not in Sent yet", entry.Class);
        }
        string mark = await RecordAsync(pending with { Status = DeclineLedger.Sent }, ct);
        return new DeclineResult(DeclineOutcome.Sent, "read back in Sent", entry.Class) { Mark = mark };
    }

    /// <summary>A send read back: the sent line, the code's spool row and the tracker-inbox fragment, then the read mark and the label, whose words it answers.</summary>
    private async Task<string> RecordAsync(DeclineEntry sent, CancellationToken ct)
    {
        await AppendAsync(sent, ct);
        await new LinkCodes(store).SpoolAsync(sent.Code, sent.Name, sent.Company, "Email", sent.Thread, DeclineLedger.Lane, sent.At, ct);
        var local = CentralClock.Local(sent.At);
        var inv = CultureInfo.InvariantCulture;
        string label = DeclineTemplate.LabelOf(sent.Class);
        string what = sent.Class == "B" ? $"below-range reply {Lowball.EmailVersion} (B, their figure \"{sent.Figure}\")" : $"polite no {VersionOf(sent.Class, false)} ({sent.Class}, {label})";
        string note = $"SENT by {DeclineLedger.Lane} {local.ToString("h:mm tt", inv)} CST {local.ToString("M/d", inv)}: {what}, Gmail msg {sent.MessageId}, thread {sent.Thread}, code {sent.Code}, read back in Sent.";
        string stamp = sent.At.UtcDateTime.ToString("yyyyMMdd-HHmmss", inv) + "Z";
        await store.EnsureFolderAsync(AtsSweep.Spool, ct);
        await store.WriteAsync($"{AtsSweep.Spool}/{stamp}-replydecline-{sent.Id}.csv", TrackerCsvText.Encode(
            "Person,Company,Communication,Date,Phone/Email,Notes\r\n" + TrackerCsvText.Line([sent.Name, sent.Company, "Email", local.ToString("M/d/yyyy", inv), sent.Address, note]) + "\r\n"), ct);
        Sent++;
        return await MarkAsync(sent, ct);
    }

    private Task AppendAsync(DeclineEntry entry, CancellationToken ct) => AppendAsync(entry, on, ct);

    private async Task AppendAsync(DeclineEntry entry, bool live, CancellationToken ct)
    {
        var day = Day(entry.At);
        await store.EnsureFolderAsync(live ? DeclineLedger.SentFolder : DeclineLedger.WouldFolder, ct);
        await store.AppendAsync(live ? DeclineLedger.SentPath(day) : DeclineLedger.WouldPath(day), TrackerCsvText.Encode(DeclineLedger.Line(entry)), ct);
        inputs.Add(entry);
    }

    /// <summary>The name the card and the tracker show: the display name, else the first name.</summary>
    private static string Person(DeclineRequest request, string name) => name.Trim().Length > 0 ? name.Trim() : request.FirstName;

    private static DateOnly Day(DateTimeOffset at) => DateOnly.FromDateTime(CentralClock.Local(at));
}
