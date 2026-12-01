using System.Globalization;
using System.Text.RegularExpressions;
using JobHunt.Domain.Features.Outcomes;

namespace JobHunt.Application.Features.Outcomes;

/// <summary>
/// The ingest step of the outcomes pass (ADR: Outcomes and reasons: the model proposes rows, code admits them): each file
/// in outcomes/inbox/, oldest first, has every line staged as the model wrote it, every Gmail message its lines name read
/// by code itself (never the worklist's copy), every line judged by OutcomeAdmission, and what passes promoted with every
/// verdict in one transaction; the file then moves to outcomes/merged/ (or outcomes/rejected/ when no line read) and one
/// line goes to outcomes/outcomes.log. A call reads at most a cap of messages and leaves the rest for the next.
/// </summary>
public sealed partial class OutcomeIngest(IOutcomeStore store, IMergeStore share, IInboxReader inbox, TimeProvider time)
{
    /// <summary>Ingests what fits in one call and returns the call's line.</summary>
    public async Task<string> RunAsync(int maxReads, CancellationToken ct)
    {
        var files = (await share.ListFilesAsync(OutcomePaths.Inbox, ct)).Where(f => f.Name.EndsWith(".jsonl", StringComparison.Ordinal)).OrderBy(f => f.Name, StringComparer.Ordinal).ToList();
        if (files.Count == 0)
        {
            return "unchanged ingest 0";
        }
        var rows = (await OutcomeShare.MasterAsync(share, ct)).Concat(await OutcomeShare.MovedOutAsync(share, ct))
            .Select(OutcomeRow.Read).OfType<OutcomeRow>().GroupBy(r => r.Count).ToDictionary(g => g.Key, g => g.First());
        int reads = 0, budget = Math.Clamp(maxReads, 0, OutcomePass.ReadMax), admitted = 0, refused = 0, filesDone = 0;
        var why = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            string path = $"{OutcomePaths.Inbox}/{file.Name}";
            string batch = Cut(Path.GetFileNameWithoutExtension(file.Name), 40);
            var staged = TrackerCsvText.Decode(await share.ReadAsync(path, ct)).Split('\n').Select((text, i) => new StagedLine(i + 1, "opportunity", text.Trim()))
                .Where(l => l.Payload.Length > 0).ToList();
            var parsed = staged.Select(l => (Line: l, Parsed: OutcomeLine.Parse(l.Payload))).ToList();
            var ids = parsed.Where(p => p.Parsed.Line is not null).SelectMany(p => Ids(p.Parsed.Line!)).Distinct(StringComparer.Ordinal).ToList();
            if (reads + ids.Count > budget && filesDone > 0)
            {
                break;
            }
            await store.StageAsync(batch, staged, time.GetUtcNow(), ct);
            var messages = new Dictionary<string, MessageFacts>(StringComparer.Ordinal);
            foreach (string id in ids.Take(Math.Max(0, budget - reads)))
            {
                reads++;
                try
                {
                    messages[id] = OutcomeShare.Facts(await inbox.ReadAsync(id, ct)).Facts;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    why[$"read {ex.GetType().Name}"] = why.GetValueOrDefault($"read {ex.GetType().Name}") + 1;
                }
            }
            var snapshot = await store.ReadAsync(ct);
            var judged = Judge(parsed, snapshot, rows, messages, batch);
            await store.AdmitAsync(batch, judged, time.GetUtcNow(), ct);
            // A refused line is still a judged one: its opportunity leaves the model's list rather than coming back every night.
            var refusedKeys = parsed.Zip(judged).Where(p => !p.Second.Verdict.Admitted && p.First.Parsed.Line is { } l && snapshot.Opportunities.Any(o => o.Key == l.Key))
                .Select(p => p.First.Parsed.Line!.Key).Except(judged.Where(j => j.Verdict.Admitted).Select(j => j.Verdict.Updated!.Key), StringComparer.Ordinal).Distinct(StringComparer.Ordinal).ToList();
            await store.MarkAsync(refusedKeys, "done", time.GetUtcNow(), ct);
            foreach (var (_, verdict) in judged)
            {
                if (verdict.Admitted)
                {
                    admitted++;
                }
                else
                {
                    refused++;
                    string word = Check().Match(verdict.Why) is { Success: true } m ? m.Value : verdict.Why.Split(':')[0];
                    why[word] = why.GetValueOrDefault(word) + 1;
                }
            }
            string folder = parsed.Any(p => p.Parsed.Line is not null) ? OutcomePaths.Merged : OutcomePaths.Rejected;
            await share.EnsureFolderAsync(folder, ct);
            await share.MoveAsync(path, $"{folder}/{file.Name}", ct);
            filesDone++;
            await OutcomeShare.LogAsync(share, time.GetUtcNow(), string.Create(CultureInfo.InvariantCulture, $"ingest {file.Name} lines {judged.Count} admitted {judged.Count(j => j.Verdict.Admitted)} refused {judged.Count(j => !j.Verdict.Admitted)}"), ct);
        }
        string top = string.Join("; ", why.OrderByDescending(w => w.Value).Take(3).Select(w => $"{w.Key} {w.Value}"));
        return string.Create(CultureInfo.InvariantCulture, $"ingest files {filesDone} admitted {admitted} refused {refused} reads {reads} left {files.Count - filesDone}{(top.Length > 0 ? " top: " + top : "")}");
    }

    private static List<(StagedLine Line, Admission Verdict)> Judge(
        List<(StagedLine Line, (OutcomeLine? Line, string? Why) Parsed)> parsed, OutcomeSnapshot snapshot,
        IReadOnlyDictionary<int, OutcomeRow> rows, IReadOnlyDictionary<string, MessageFacts> messages, string batch)
    {
        var byKey = snapshot.Opportunities.ToDictionary(o => o.Key, StringComparer.Ordinal);
        var linkedTo = snapshot.Events.ToDictionary(e => e.TrackerCount, e => e.OpportunityKey);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var judged = new List<(StagedLine, Admission)>();
        foreach (var (staged, (line, why)) in parsed)
        {
            if (line is null)
            {
                judged.Add((staged, Admission.Refused(why ?? "does not read")));
                continue;
            }
            if (!seen.Add(line.Key))
            {
                judged.Add((staged, Admission.Refused("a second line for the same key in one file")));
                continue;
            }
            var opp = byKey.GetValueOrDefault(line.Key);
            var context = new AdmissionContext(
                opp,
                linkedTo.Where(l => l.Value == line.Key).Select(l => l.Key).ToHashSet(),
                linkedTo.Where(l => l.Value != line.Key).ToDictionary(l => l.Key, l => l.Value),
                rows, messages,
                [.. snapshot.Reasons.Where(r => r.OpportunityKey == line.Key)],
                address => string.Equals(address, HumanSenderRule.Steve, StringComparison.OrdinalIgnoreCase),
                batch, Cut("model:" + batch, 64));
            var verdict = OutcomeAdmission.Judge(line, context);
            judged.Add((staged, verdict));
            if (verdict.Admitted)
            {
                foreach (var link in verdict.Links)
                {
                    linkedTo[link.TrackerCount] = link.OpportunityKey;
                }
            }
        }
        return judged;
    }

    /// <summary>Every Gmail id a line names: its reasons' evidence, the booked call's and the pull's.</summary>
    public static IEnumerable<string> Ids(OutcomeLine line) =>
        line.Reasons.Where(r => r.Kind == "gmail").Select(r => r.Evidence)
            .Concat(new[] { line.BookedEvidence, line.PullEvidence }.OfType<string>().Where(e => e.Length > 0 && !Digits().IsMatch(e)));

    private static string Cut(string text, int most) => text.Length > most ? text[..most] : text;

    [GeneratedRegex(@"^\(\w+\)|^\(\d+\)")]
    private static partial Regex Check();

    [GeneratedRegex(@"^\d+$")]
    private static partial Regex Digits();
}
