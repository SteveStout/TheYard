using System.Text;

namespace JobHunt.Application.Features.Ats;

/// <summary>The placer's decided nos: a decline file beside a marker goes to ReplyDeclines before any draft is placed.</summary>
public sealed partial class ReplyDraftPlacer
{
    /// <summary>
    /// One message whose item wrote a decline file. Shadow waits for the item's draft, writes the would-send, and answers
    /// false so the draft is placed as today. On sends it, or, held, writes the message again as a draft item; it answers
    /// true, so no draft is placed beside it this pass.
    /// </summary>
    private async Task<bool> DeclineAsync(string id, bool drafted, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        if (!Declines!.On && !drafted)
        {
            return true;  // shadow: the item drafts too; the would-send is written beside its draft
        }
        await ensureFolder(ct);
        if (await DeclineTargetAsync(id, ct) is not { } target)
        {
            if (Declines.On)
            {
                await HoldDeclineAsync(id, "the decline file does not read", log, now, ct);
            }
            return Declines.On;
        }
        return await AfterDeclineAsync(id, target.To.Thread, await Declines.TryAsync(target, now, ct), log, now, ct);
    }

    /// <summary>
    /// The decided nos still pending from earlier passes, `on` only: one read back is stamped and closes its message, a
    /// retry that went is pending again, and a second miss or a gate that holds the retry becomes the draft item. A RED
    /// one has no item and is only logged.
    /// </summary>
    public async Task SettleDeclinesAsync(StringBuilder log, DateTimeOffset now, CancellationToken ct)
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
            await AfterDeclineAsync(id, null, result, log, now, ct);
        }
    }

    private async Task<bool> AfterDeclineAsync(string id, string? thread, DeclineResult result, StringBuilder log, DateTimeOffset now, CancellationToken ct)
    {
        string at = CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        string what = $"{DeclineTemplate.Version} ({result.Class})";
        switch (result.Outcome)
        {
            case DeclineOutcome.Sent:
                await store.WriteAsync(ReplyDraft.PlacedPath(id), TrackerCsvText.Encode($"declined {what} {now:O}\n"), ct);
                await NoteAsync(new ReplyDraftRow(id, thread, ReplyDraftRow.Placed, ReplyDraft.Clip($"declined: {what}, read back in Sent")), now, ct);
                log.Append($"{at} sent the polite no {what} for {id}, read back in Sent; no draft\n");
                return true;
            case DeclineOutcome.Would:
                log.Append($"{at} would send the polite no {what} for {id} (REPLY_DECLINE shadow); the draft is placed as today\n");
                return false;
            case DeclineOutcome.Pending:
                log.Append($"{at} sent the polite no {what} for {id}, not in Sent yet; the next pass settles it\n");
                return true;
            case DeclineOutcome.Already:
                return Declines!.On;
            default:
                if (!Declines!.On)
                {
                    log.Append($"{at} would hold the polite no for {id}: {result.Reason} (REPLY_DECLINE shadow); the draft is placed as today\n");
                    return false;
                }
                await HoldDeclineAsync(id, result.Reason, log, now, ct);
                return true;
        }
    }

    /// <summary>A decided no held in `on`: the message is written again as a draft item, once, and the row stays queued for its draft.</summary>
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
        await store.EnsureFolderAsync(ReplyDraft.Ready, ct);
        await store.WriteAsync(ReplyDraft.HeldTempPath(id), TrackerCsvText.Encode(ReplyDraft.Item(waiting, live: true, now, held: reason)), ct);
        await store.ReplaceAsync(ReplyDraft.HeldTempPath(id), ReplyDraft.HeldReadyPath(id), ct);
        await NoteAsync(new ReplyDraftRow(id, waiting.ThreadId, ReplyDraftRow.Queued, ReplyDraft.Clip($"decline held: {reason}")), now, ct);
        log.Append($"{at} decline held for {id}: {reason}; {ReplyDraft.HeldReadyPath(id)} drafts it for Steve's send\n");
    }

    /// <summary>The message a marker and its drafter's decline file describe, or null when either does not read.</summary>
    private async Task<DeclineTarget?> DeclineTargetAsync(string id, CancellationToken ct)
    {
        string marker = TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.Marker(id), ct));
        return ReplyDraft.ReadMarker(marker) is { } to && ReplyDraft.ReadWaiting(marker) is { } waiting
            && DeclineRequest.Read(TrackerCsvText.Decode(await store.ReadAsync(DeclineRequest.Path(id), ct))) is { } request
            ? new DeclineTarget(id, to, waiting.Name, waiting.Text, request)
            : null;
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
