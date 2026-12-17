using System.Text;

namespace JobHunt.Application.Features.Ats;

/// <summary>The placer's decided nos: a decline file beside a marker goes to ReplyDeclines before any draft is placed.</summary>
public sealed partial class ReplyDraftPlacer
{
    /// <summary>
    /// One message whose item wrote a decline file. Email in shadow waits for the item's draft, writes the would-send, and
    /// answers false so the draft is placed as today; a LinkedIn no in shadow is written at once, since a decline-only item
    /// drafts nothing. On sends it (email) or queues it for the box (LinkedIn), or, held, puts the class's own text in
    /// Drafts for Steve's send; it answers true, so no drafter's draft is placed beside it this pass.
    /// </summary>
    private async Task<bool> DeclineAsync(IReplyDraftWriter writer, string id, bool drafted, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        bool linkedIn = ReplyDraft.ReadMarker(TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.Marker(id), ct))) is { } to && ReplyDraft.IsLinkedIn(to.To);
        var target = await DeclineTargetAsync(id, ct);
        bool on = target is null ? Declines!.OnFor(linkedIn) : Declines!.LiveFor(target);
        if (!on && !drafted && !linkedIn)
        {
            return true;  // shadow: the item drafts too; the would-send is written beside its draft
        }
        await ensureFolder(ct);
        if (target is null)
        {
            if (on)
            {
                await HoldDeclineAsync(id, "the decline file does not read", log, now, ct);
            }
            return on;
        }
        return await AfterDeclineAsync(writer, id, target.To.Thread, await Declines.TryAsync(target, now, ct), log, now, ct, linkedIn, on);
    }

    /// <summary>
    /// The decided nos still pending from earlier passes, `on` only: one read back is stamped and closes its message, a
    /// retry that went is pending again, and a second miss or a gate that holds the retry becomes the class's text in Drafts. A RED
    /// one has no item and is only logged.
    /// </summary>
    public async Task SettleDeclinesAsync(IReplyDraftWriter writer, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        if (Declines is not { On: true } declines)
        {
            return;
        }
        foreach (var (id, result) in await declines.SettleAsync(SettleTargetAsync, now, ct))
        {
            if (result.Class == "C")
            {
                log.Append($"{CentralClock.Local(now):yyyy-MM-dd HH:mm} RED decline for {id}: {result.Outcome.ToString().ToLowerInvariant()}, {result.Reason}\n");
                continue;
            }
            await ensureFolder(ct);
            await AfterDeclineAsync(writer, id, null, result, log, now, ct, false, declines.On);
        }
    }

    private async Task<bool> AfterDeclineAsync(IReplyDraftWriter writer, string id, string? thread, DeclineResult result, StringBuilder log, DateTimeOffset now, CancellationToken ct, bool linkedIn, bool on)
    {
        string at = CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        string what = $"{ReplyDeclines.VersionOf(result.Class, linkedIn)} ({result.Class})";
        string setting = result.Class == "B" ? ReplyDeclines.LowballSetting : linkedIn ? DeclineLedger.LinkedInSetting : DeclineLedger.Setting;
        switch (result.Outcome)
        {
            case DeclineOutcome.Quiet:
                await store.WriteAsync(ReplyDraft.SkippedPath(id), TrackerCsvText.Encode($"quiet {what}: {result.Reason} {now:O}\n"), ct);
                await NoteAsync(new ReplyDraftRow(id, thread, ReplyDraftRow.Skipped, ReplyDraft.Clip($"no reply: {result.Reason}")), now, ct);
                log.Append($"{at} no reply for {id}: {result.Reason}; nothing sent, no draft\n");
                return true;
            case DeclineOutcome.Queued:
                await store.WriteAsync(ReplyDraft.PlacedPath(id), TrackerCsvText.Encode($"declined {what} queued for LinkedIn {now:O}\n"), ct);
                await NoteAsync(new ReplyDraftRow(id, thread, ReplyDraftRow.Placed, ReplyDraft.Clip($"declined: {what}, queued for the box's LinkedIn lane")), now, ct);
                log.Append($"{at} queued the polite no {what} for {id} for the box's LinkedIn lane; no draft\n");
                return true;
            case DeclineOutcome.Sent:
                await store.WriteAsync(ReplyDraft.PlacedPath(id), TrackerCsvText.Encode($"declined {what} {now:O}\n"), ct);
                await NoteAsync(new ReplyDraftRow(id, thread, ReplyDraftRow.Placed, ReplyDraft.Clip($"declined: {what}, read back in Sent")), now, ct);
                log.Append($"{at} sent the polite no {what} for {id}, read back in Sent; {result.Mark}; no draft\n");
                return true;
            case DeclineOutcome.Would:
                log.Append($"{at} would send the polite no {what} for {id} ({setting} shadow); the draft is placed as today\n");
                return false;
            case DeclineOutcome.Pending:
                log.Append($"{at} sent the polite no {what} for {id}, not in Sent yet; the next pass settles it\n");
                return true;
            case DeclineOutcome.Already:
                return on;
            default:
                if (!on)
                {
                    log.Append($"{at} would hold the polite no for {id}: {result.Reason} ({setting} shadow); the draft is placed as today\n");
                    return false;
                }
                if (result.Reply is { } reply)
                {
                    await PlaceHeldAsync(writer, id, what, result.Reason, reply, log, now, ct);
                    return true;
                }
                await HoldDeclineAsync(id, result.Reason, log, now, ct);
                return true;
        }
    }

    /// <summary>Held nos whose own text this pass put into Gmail, or made ready for LinkedIn.</summary>
    public int HeldPlaced { get; private set; }

    /// <summary>
    /// A decided no a gate held in `on`: the class's own checked text goes into the thread's drafts (a LinkedIn one is made
    /// ready to paste) for Steve's send, with the gate named in its DONE note and on TODAY.md. No drafter writes it again. A
    /// thread he has answered, or that holds another draft, gets none.
    /// </summary>
    private async Task PlaceHeldAsync(IReplyDraftWriter writer, string id, string what, string reason, HeldReply reply, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        string at = CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        string marker = TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.Marker(id), ct));
        byte[] held = TrackerCsvText.Encode($"{reason} {now:O}\n");
        if (ReplyDraft.ReadMarker(marker) is not { } to || ReplyDraft.ReadWaiting(marker) is not { } waiting)
        {
            await store.WriteAsync(DeclineRequest.HeldPath(id), held, ct);
            log.Append($"{at} decline held for {id}: {reason}; the marker does not read, so no draft\n");
            return;
        }
        if (!InboxRead.IsId(id) && await StaleAsync(to.Thread, ct) is { } stale)
        {
            await store.WriteAsync(DeclineRequest.HeldPath(id), held, ct);
            await store.WriteAsync(ReplyDraft.StalePath(id), TrackerCsvText.Encode($"{stale} {now:O}\n"), ct);
            await NoteAsync(new ReplyDraftRow(id, to.Thread, ReplyDraftRow.Stale, stale), now, ct);
            log.Append($"{at} decline held for {id}: {reason}; no draft, {stale}\n");
            return;
        }
        log.Append($"{at} decline held for {id}: {reason}; its own text, {what}, goes to Drafts for Steve's send\n");
        await PutAsync(writer, id, marker, to, new ReplyMail(reply.Text, reply.Mail?.Html ?? ""), reply.Code, log, now, ct);
        HeldPlaced++;
        await store.WriteAsync(DeclineRequest.HeldPath(id), held, ct);  // after the draft, so one Gmail refused is tried again the next pass
        await store.WriteAsync(ReplyDraft.HeldNotePath(id, now), TrackerCsvText.Encode(ReplyDraft.HeldNote(waiting, what, reason, reply.Text)), ct);
        if (await store.ExistsAsync(ReplyDraft.Card, ct))
        {
            await store.AppendAsync(ReplyDraft.Card, TrackerCsvText.Encode(ReplyDraft.HeldLine(waiting, what, reason)), ct);
        }
    }

    /// <summary>A no that is no decided no after all (its class or render check failed): the message is written again as a draft item, once, and the row stays queued for its draft.</summary>
    private async Task HoldDeclineAsync(string id, string reason, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        string at = CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        string marker = TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.Marker(id), ct));
        await store.WriteAsync(DeclineRequest.HeldPath(id), TrackerCsvText.Encode($"{reason} {now:O}\n"), ct);
        if (ReplyDraft.ReadWaiting(marker) is not { } waiting)
        {
            log.Append($"{at} decline held for {id}: {reason}; the marker does not read, so no draft item\n");
            return;
        }
        if (InboxRead.IsId(id))
        {
            // A conversation the box read is never drafted: an item that did would open it, and opening marks it read.
            await store.WriteAsync(ReplyDraft.SkippedPath(id), TrackerCsvText.Encode($"not a decided no: {reason} {now:O}\n"), ct);
            await NoteAsync(new ReplyDraftRow(id, waiting.ThreadId, ReplyDraftRow.Skipped, ReplyDraft.Clip($"not a decided no: {reason}")), now, ct);
            log.Append($"{at} no item for {id}: {reason}; left unread for Steve\n");
            return;
        }
        await store.EnsureFolderAsync(ReplyDraft.Ready, ct);
        await store.WriteAsync(ReplyDraft.HeldTempPath(id), TrackerCsvText.Encode(ReplyDraft.Item(waiting, live: true, now, held: reason)), ct);
        await store.ReplaceAsync(ReplyDraft.HeldTempPath(id), ReplyDraft.HeldReadyPath(id), ct);
        await NoteAsync(new ReplyDraftRow(id, waiting.ThreadId, ReplyDraftRow.Queued, ReplyDraft.Clip($"decline held: {reason}")), now, ct);
        log.Append($"{at} decline held for {id}: {reason}; {ReplyDraft.HeldReadyPath(id)} drafts it for Steve's send\n");
    }

    /// <summary>
    /// The message a marker and its drafter's decline file describe, or null when either does not read. A LinkedIn
    /// message's text is the notice and the thread the item saved, read live, so the quote is checked against what was said.
    /// </summary>
    private async Task<DeclineTarget?> DeclineTargetAsync(string id, CancellationToken ct)
    {
        string marker = TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.Marker(id), ct));
        if (ReplyDraft.ReadMarker(marker) is not { } to || ReplyDraft.ReadWaiting(marker) is not { } waiting
            || DeclineRequest.Read(TrackerCsvText.Decode(await store.ReadAsync(DeclineRequest.Path(id), ct))) is not { } request)
        {
            return null;
        }
        string saved = $"{ReplyDraft.ThreadTexts}/{to.Thread}.txt";
        string text = ReplyDraft.IsLinkedIn(to.To) && await store.ExistsAsync(saved, ct) ? $"{waiting.Text}\n{TrackerCsvText.Decode(await store.ReadAsync(saved, ct))}" : waiting.Text;
        return new DeclineTarget(id, to, waiting.Name, text, request);
    }

    /// <summary>A pending decline's message again: A and B from the marker, C from the pass's own file.</summary>
    private async Task<DeclineTarget?> SettleTargetAsync(string id, string letter, CancellationToken ct)
    {
        if (letter != "C")
        {
            return await store.ExistsAsync(ReplyDraft.Marker(id), ct) && await store.ExistsAsync(DeclineRequest.Path(id), ct)
                ? await DeclineTargetAsync(id, ct) : null;
        }
        return await store.ExistsAsync(DeclineRequest.Path(id), ct)
            && DeclineRequest.Read(TrackerCsvText.Decode(await store.ReadAsync(DeclineRequest.Path(id), ct)), drafter: false) is { } red
            ? ReplyDeclines.RedTarget(id, red) : null;
    }
}
