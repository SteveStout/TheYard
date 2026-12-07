using System.Globalization;
using JobHunt.Domain.Features.Outcomes;

namespace JobHunt.Application.Features.Outcomes;

/// <summary>
/// The call watch's hand-off to the outcomes pass (ADR: Outcomes and reasons: the model proposes rows, code admits them,
/// the addendum on the call watch's hand-off): for one cancel notice, the line CancelHandoff makes, written to
/// outcomes/inbox/ through the share by a temp file and one rename, so the hourly ingest at minute 33 judges it like any
/// model line; one line on outcomes/outcomes.log either way. It reads the outcome tables and the master and writes
/// nothing else: no table, no tracker row.
/// </summary>
public sealed class OutcomeHandoff(IOutcomeStore store, IMergeStore share, TimeProvider time)
{
    /// <summary>Writes the line for one cancel notice and returns its path, or null when the notice makes no line.</summary>
    /// <param name="message">The notice as the reply pass read it.</param>
    /// <param name="booked">True when its sender was on a call the calendar held.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<string?> CancelAsync(InboxMessage message, bool booked, CancellationToken ct)
    {
        var (path, why) = await WriteAsync(message, booked, ct);
        await OutcomeShare.LogAsync(share, time.GetUtcNow(), $"handoff {message.Id} {(path is null ? "none: " + why : path + " " + why)}", ct);
        return path;
    }

    private async Task<(string? Path, string Why)> WriteAsync(InboxMessage message, bool booked, CancellationToken ct)
    {
        if (string.Equals(message.Address, HumanSenderRule.Steve, StringComparison.OrdinalIgnoreCase))
        {
            return (null, "the notice is Steve's");
        }
        if (CancelHandoff.Reason(MessageText.New(message.Text)) is not { } reason)
        {
            return (null, "no sentence says the role ended");
        }
        var snapshot = await store.ReadAsync(ct);
        var rows = (await OutcomeShare.MasterAsync(share, ct)).Concat(await OutcomeShare.MovedOutAsync(share, ct))
            .Select(OutcomeRow.Read).OfType<OutcomeRow>().GroupBy(r => r.Count).Select(g => g.First()).ToList();
        if (CancelHandoff.Opportunity(message.Address, message.ThreadId, message.Id, rows, snapshot.Events, snapshot.Opportunities) is not { } opp)
        {
            return (null, "no one open opportunity holds the sender or the thread");
        }
        var held = rows.ToDictionary(r => r.Count);
        var counts = snapshot.Events.Where(e => e.OpportunityKey == opp.Key && held.ContainsKey(e.TrackerCount)).Select(e => e.TrackerCount).Distinct().Order().ToList();
        string? bookedRow = counts.Select(c => held[c]).Where(r => r.IsBooked && r.Day is { } day && TrackerTime.DateAndTime(r.Notes, day) is not null)
            .Select(r => r.Count.ToString(CultureInfo.InvariantCulture)).LastOrDefault();
        string stamp = time.GetUtcNow().UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "Z";
        string path = $"{OutcomePaths.Inbox}/{stamp}-call-{message.Id}.jsonl";
        await OutcomeShare.WriteAsync(share, path, CancelHandoff.Line(opp, counts, booked, reason, message.Id, bookedRow) + "\n", ct);
        return (path, $"key {opp.Key} {reason.Code}");
    }
}
