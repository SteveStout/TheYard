using System.Globalization;
using System.Text;
using JobHunt.Domain.Features.Outcomes;

namespace JobHunt.Application.Features.Outcomes;

/// <summary>
/// The backfill's sweep for calendar cancel notices (ADR: Outcomes and reasons: the model proposes rows, code admits them):
/// the messages whose subject opens "Canceled:" or "Cancelled:" since a day, each read once (at most a cap a call), placed
/// against the opportunities: by its id or its thread in a linked tracker row, else by a company named in its subject,
/// else unmatched. It writes outcomes/cancel-sweep.tsv and admits nothing: a cancel only counts once a linked row names its
/// message, which the evidence rule requires.
/// </summary>
public sealed class OutcomeSweep(IOutcomeStore store, IMergeStore share, IInboxReader inbox, TimeProvider time)
{
    /// <summary>Where the sweep writes its list.</summary>
    public const string File = "outcomes/cancel-sweep.tsv";

    /// <summary>The subjects a cancel notice opens with.</summary>
    public static readonly IReadOnlyList<string> Subjects = ["Canceled:", "Cancelled:"];

    /// <summary>Reads the cancel notices since the day and returns the call's line.</summary>
    public async Task<string> RunAsync(DateTimeOffset since, int maxReads, CancellationToken ct)
    {
        var ids = await inbox.FindAsync(new MailSearch([], Subjects, After: since), 500, ct);
        var snapshot = await store.ReadAsync(ct);
        var rows = (await OutcomeShare.MasterAsync(share, ct)).Select(OutcomeRow.Read).OfType<OutcomeRow>().GroupBy(r => r.Count).ToDictionary(g => g.Key, g => g.First());
        var byId = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var link in snapshot.Events.Where(e => rows.ContainsKey(e.TrackerCount)))
        {
            foreach (string id in rows[link.TrackerCount].GmailIds)
            {
                byId.TryAdd(id, link.OpportunityKey);
            }
        }
        var text = new StringBuilder("id\tsent_central\tfrom\tsubject\tcalendar_start\tmethod\tplaced\topportunity\n");
        int read = 0, linked = 0, company = 0, unmatched = 0;
        foreach (string id in ids.Take(Math.Clamp(maxReads, 0, OutcomePass.ReadMax)))
        {
            read++;
            ReadMessage message;
            try
            {
                message = OutcomeShare.Facts(await inbox.ReadAsync(id, ct));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                text.Append(id).Append("\t\t\t\t\t\tunreadable\t").Append(ex.GetType().Name).Append('\n');
                unmatched++;
                continue;
            }
            var (placed, key) = Place(message, byId, snapshot.Opportunities);
            linked += placed == "linked" ? 1 : 0;
            company += placed == "company" ? 1 : 0;
            unmatched += placed == "unmatched" ? 1 : 0;
            text.Append(id).Append('\t').Append(CentralText.At(message.Sent)).Append('\t').Append(message.From).Append('\t').Append(Clean(message.Subject)).Append('\t')
                .Append(CentralText.At(message.Facts.CalendarStart)).Append('\t').Append(message.Facts.CalendarMethod ?? "").Append('\t').Append(placed).Append('\t').Append(key ?? "").Append('\n');
        }
        await OutcomeShare.WriteAsync(share, File, text.ToString(), ct);
        string line = string.Create(CultureInfo.InvariantCulture, $"sweep found {ids.Count} read {read} linked {linked} company {company} unmatched {unmatched}");
        await OutcomeShare.LogAsync(share, time.GetUtcNow(), line, ct);
        return line;
    }

    /// <summary>Where a cancel notice sits: linked (its id or thread is in a linked row), company (one opportunity's company is in its subject) or unmatched.</summary>
    public static (string Placed, string? Key) Place(ReadMessage message, IReadOnlyDictionary<string, string> byId, IReadOnlyList<OpportunityDraft> opportunities)
    {
        if (byId.TryGetValue(message.Facts.Id, out string? key) || byId.TryGetValue(message.Facts.ThreadId, out key))
        {
            return ("linked", key);
        }
        string subject = " " + ApplicationCap.Normal(message.Subject) + " ";
        var named = opportunities.Where(o => o.CompanyKey.Length >= 3 && subject.Contains(" " + o.CompanyKey + " ", StringComparison.Ordinal))
            .OrderByDescending(o => o.LastEvent).ToList();
        return named.Count > 0 ? ("company", named[0].Key) : ("unmatched", null);
    }

    private static string Clean(string text) => text.Replace('\t', ' ').Replace('\n', ' ');
}
