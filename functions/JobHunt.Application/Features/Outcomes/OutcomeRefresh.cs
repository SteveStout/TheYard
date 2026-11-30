using System.Globalization;
using JobHunt.Domain.Features.Outcomes;

namespace JobHunt.Application.Features.Outcomes;

/// <summary>
/// The refresh step of the outcomes pass (ADR: Outcomes and reasons: the model proposes rows, code admits them): draws the
/// three Sheet tabs and the stats file from the views, hashes them, and writes only what changed since the last pass, so
/// most hours make no Google call and write no file. A tab written is read back once the write has returned and compared
/// cell for cell; a mismatch keeps the old hash, so the next pass tries again, and the call says "blocked: mismatch".
/// With no tabs port (OUTCOME_SHEET off) only the stats file is kept.
/// </summary>
public sealed class OutcomeRefresh(IOutcomeStore store, IMergeStore share, IOutcomeTabs? tabs, TimeProvider time)
{
    /// <summary>Refreshes what changed and returns the call's line.</summary>
    public async Task<string> RunAsync(CancellationToken ct)
    {
        var report = await store.ReportAsync(ct);
        var now = time.GetUtcNow();
        var grids = new[] { OutcomeTabs.Opportunities(report), OutcomeTabs.Reasons(report), OutcomeTabs.Stats(report, now) };
        string sheetHash = OutcomeTabs.Hash(grids[0], grids[1], grids[2].Skip(1));
        string statsHash = OutcomeTabs.Hash(grids[2].Skip(1));
        string sheet = "off", stats = "unchanged";
        string? keptSheet = report.SheetHash, keptStats = report.StatsHash;
        if (tabs is not null)
        {
            sheet = "unchanged";
            if (sheetHash != report.SheetHash)
            {
                sheet = await WriteTabsAsync(tabs, grids, ct);
                keptSheet = sheet == "written" ? sheetHash : report.SheetHash;
            }
        }
        if (statsHash != report.StatsHash)
        {
            string text = OutcomeTabs.StatsFile(report, now);
            await OutcomeShare.WriteAsync(share, OutcomePaths.Stats, text, ct);
            bool same = TrackerCsvText.Decode(await share.ReadAsync(OutcomePaths.Stats, ct)) == text;
            stats = same ? "written" : "mismatch";
            keptStats = same ? statsHash : report.StatsHash;
        }
        if (keptSheet != report.SheetHash || keptStats != report.StatsHash)
        {
            await store.SaveHashesAsync(keptSheet, keptStats, now, ct);
        }
        string line = string.Create(CultureInfo.InvariantCulture, $"refresh tabs {sheet} stats {stats} opportunities {report.Opportunities.Count} reasons {report.Reasons.Count} | {OutcomeTabs.Headline(report, DateOnly.FromDateTime(CentralClock.Local(now)))}");
        if (sheet == "unchanged" || sheet == "off")
        {
            line = stats == "unchanged" ? "unchanged " + line : line;
        }
        if (sheet == "mismatch" || stats == "mismatch")
        {
            line = "blocked: mismatch " + line;
        }
        await OutcomeShare.LogAsync(share, now, line, ct);
        return line;
    }

    private static async Task<string> WriteTabsAsync(IOutcomeTabs tabs, IReadOnlyList<List<IReadOnlyList<string>>> grids, CancellationToken ct)
    {
        for (int i = 0; i < OutcomeTabs.Names.Count; i++)
        {
            string name = OutcomeTabs.Names[i];
            await tabs.EnsureAsync(name, ct);
            await tabs.ReplaceAsync(name, grids[i], ct);
            var back = OutcomeTabs.Trimmed(await tabs.ReadAsync(name, ct));
            var sent = OutcomeTabs.Trimmed(grids[i]);
            if (back.Count != sent.Count || back.Zip(sent).Any(pair => !pair.First.SequenceEqual(pair.Second, StringComparer.Ordinal)))
            {
                return "mismatch";
            }
        }
        return "written";
    }
}
