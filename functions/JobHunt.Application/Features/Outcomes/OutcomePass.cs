using System.Globalization;
using System.Text;
using System.Text.Json;
using JobHunt.Domain.Features.Outcomes;

namespace JobHunt.Application.Features.Outcomes;

/// <summary>
/// The outcomes pass's first two steps (ADR: Outcomes and reasons: the model proposes rows, code admits them). Plan: read
/// the master the way the Sheet mirror does, take the rows above the watermark, group and link them, apply code's
/// rules, write what code decided and mark the rest for the model; in shadow, write only outcomes/plan-shadow.tsv. Worklist:
/// for opportunities marked for the model, read the Gmail messages their rows name (at most a cap a call) and write two
/// JSON-lines files, the ones with any sign of a booked call apart from the rest. It writes no tracker row.
/// </summary>
public sealed class OutcomePass(IOutcomeStore store, IMergeStore share, IInboxReader inbox, TimeProvider time)
{
    /// <summary>The most tracker rows one plan call reads.</summary>
    public const int PlanMax = 1000;

    /// <summary>The most Gmail messages one call reads, the triage window's number.</summary>
    public const int ReadMax = 100;

    /// <summary>Plans the next rows and returns the call's line.</summary>
    public async Task<string> PlanAsync(OutcomeMode mode, int max, CancellationToken ct)
    {
        var master = await OutcomeShare.MasterAsync(share, ct);
        var snapshot = await store.ReadAsync(ct);
        var now = time.GetUtcNow();
        string batch = "plan-" + now.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var planner = new OutcomePlanner(snapshot.Opportunities, snapshot.Events, snapshot.Reasons, CompanyHints.From(master.Select(r => r[2])), batch, snapshot.PairedEmails);
        var plan = planner.Plan(master, snapshot.Watermark, mode == OutcomeMode.Shadow ? int.MaxValue : Math.Clamp(max, 1, PlanMax), DateOnly.FromDateTime(CentralClock.Local(now)));
        if (mode == OutcomeMode.Shadow)
        {
            await OutcomeShare.WriteAsync(share, OutcomePaths.Shadow, Shadow(plan), ct);
            return "shadow " + plan.Line();
        }
        if (plan.Read == 0 && plan.Touched.Count == 0)
        {
            return "unchanged " + plan.Line();
        }
        await store.WritePlanAsync(plan, now, ct);
        if (plan.Merges.Count > 0)
        {
            await share.AppendAsync(OutcomePaths.Merges, TrackerCsvText.Encode(string.Concat(plan.Merges.Select(m => $"{batch}\t{m}\n"))), ct);
        }
        string line = "plan " + plan.Line();
        await OutcomeShare.LogAsync(share, now, line, ct);
        return line;
    }

    /// <summary>Writes the worklists for opportunities marked for the model and returns the call's line.</summary>
    public async Task<string> WorklistAsync(int maxReads, CancellationToken ct)
    {
        var snapshot = await store.ReadAsync(ct);
        var asks = snapshot.Opportunities.Where(o => o.ModelState == "ask").OrderBy(o => o.FirstContact).ThenBy(o => o.Key, StringComparer.Ordinal).ToList();
        if (asks.Count == 0)
        {
            return "unchanged worklist 0";
        }
        var rows = (await OutcomeShare.MasterAsync(share, ct)).Select(OutcomeRow.Read).OfType<OutcomeRow>().GroupBy(r => r.Count).ToDictionary(g => g.Key, g => g.First());
        var byOpp = snapshot.Events.GroupBy(e => e.OpportunityKey).ToDictionary(g => g.Key, g => g.Select(e => e.TrackerCount).Order().ToList(), StringComparer.Ordinal);
        var booked = new StringBuilder();
        var rest = new StringBuilder();
        var done = new List<string>();
        int reads = 0, budget = Math.Clamp(maxReads, 0, ReadMax);
        foreach (var opp in asks)
        {
            var mine = byOpp.GetValueOrDefault(opp.Key, []).Where(rows.ContainsKey).Select(c => rows[c]).ToList();
            var ids = mine.SelectMany(r => r.GmailIds).Distinct(StringComparer.Ordinal).ToList();
            if (reads + ids.Count > budget && done.Count > 0)
            {
                break;
            }
            var messages = new List<object>();
            foreach (string id in ids.Take(Math.Max(0, budget - reads)))
            {
                reads++;
                messages.Add(await ReadForWorklistAsync(id, ct));
            }
            bool isBooked = mine.Any(r => r.IsBooked || r.HasBookingSign) || messages.OfType<WorklistMessage>().Any(m => m.CalendarStart is not null);
            (isBooked ? booked : rest).Append(JsonSerializer.Serialize(new
            {
                key = opp.Key,
                company = opp.Company,
                agency = opp.Agency,
                role = opp.RoleTitle,
                req = opp.ReqId,
                stage = OutcomeCodes.Stage(opp.StageId).Code,
                outcome = opp.OutcomeCode,
                candidates = mine.SelectMany(r => r.BareCounts).Where(c => !byOpp.GetValueOrDefault(opp.Key, []).Contains(c)).Distinct().ToList(),
                rows = mine.Select(r => new { count = r.Count, date = r.Cells[4], person = r.Person, company = r.Company, communication = r.Communication, notes = r.Notes }),
                messages,
            }, OutcomeShare.Json)).Append('\n');
            done.Add(opp.Key);
        }
        var now = time.GetUtcNow();
        string stamp = now.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "Z";
        await share.EnsureFolderAsync(OutcomePaths.Worklist, ct);
        if (booked.Length > 0)
        {
            await OutcomeShare.WriteAsync(share, $"{OutcomePaths.Worklist}/{stamp}-booked.jsonl", booked.ToString(), ct);
        }
        if (rest.Length > 0)
        {
            await OutcomeShare.WriteAsync(share, $"{OutcomePaths.Worklist}/{stamp}-rest.jsonl", rest.ToString(), ct);
        }
        await store.MarkAsync(done, "asked", now, ct);
        string line = string.Create(CultureInfo.InvariantCulture, $"worklist {stamp} opportunities {done.Count} booked {booked.ToString().Count(c => c == '\n')} rest {rest.ToString().Count(c => c == '\n')} reads {reads} left {asks.Count - done.Count}");
        await OutcomeShare.LogAsync(share, now, line, ct);
        return line;
    }

    private async Task<object> ReadForWorklistAsync(string id, CancellationToken ct)
    {
        try
        {
            var facts = OutcomeShare.Facts(await inbox.ReadAsync(id, ct));
            string text = facts.NewText.Length > MessageText.WorklistChars ? facts.NewText[..MessageText.WorklistChars] : facts.NewText;
            return new WorklistMessage(id, facts.From, facts.Sent.ToString("o", CultureInfo.InvariantCulture), facts.Subject, text, facts.Facts.CalendarStart?.ToString("o", CultureInfo.InvariantCulture), facts.Facts.CalendarMethod);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new WorklistMessage(id, "", "", "", "unreadable: " + ex.GetType().Name, null, null);
        }
    }

    private static string Shadow(OutcomePlan plan)
    {
        var text = new StringBuilder("# ").Append(plan.Line()).Append('\n').Append("key\tcompany\tstage\toutcome\tmodel\tcounts\n");
        var counts = plan.Events.GroupBy(e => e.OpportunityKey).ToDictionary(g => g.Key, g => string.Join(' ', g.Select(e => e.TrackerCount)), StringComparer.Ordinal);
        foreach (var opp in plan.Touched.OrderBy(o => o.Key, StringComparer.Ordinal))
        {
            text.Append(opp.Key).Append('\t').Append(opp.Company).Append('\t').Append(OutcomeCodes.Stage(opp.StageId).Code).Append('\t')
                .Append(opp.OutcomeCode).Append('\t').Append(opp.ModelState).Append('\t').Append(counts.GetValueOrDefault(opp.Key, "")).Append('\n');
        }
        return text.ToString();
    }
}

/// <summary>One message as a worklist line carries it: who, when, what, the new text and a calendar part's start and method.</summary>
/// <param name="Id">The Gmail id.</param>
/// <param name="From">The sender's address.</param>
/// <param name="Date">The Date header as an instant.</param>
/// <param name="Subject">The subject.</param>
/// <param name="Text">The new text, cut to the worklist's length.</param>
/// <param name="CalendarStart">DTSTART of a calendar part.</param>
/// <param name="CalendarMethod">Its METHOD.</param>
public sealed record WorklistMessage(string Id, string From, string Date, string Subject, string Text, string? CalendarStart, string? CalendarMethod);
