namespace JobHunt.Infrastructure.Features.Card;

/// <summary>
/// Reads the card's health lines' sources off the share, read-only: the newest run folder of each nightly lane in the
/// last 24 hours (today's and yesterday's nightly/&lt;day&gt;/ folders) with its DONE.md, campaign/pass.log,
/// dispatch/DARK-COUNTS.md, UNBLOCK-LIST.md, dispatch/policy.json, and the count of .md files directly in
/// dispatch/heal-shadow/. A file that is not there reads as empty, which the line prints as DID NOT RUN or not read.
/// </summary>
/// <param name="store">The share.</param>
public sealed class TodayHealthSource(IShareReader store)
{
    /// <summary>The campaign's pass log, which carries the 08:00 pass and the 1 AM board scan.</summary>
    public const string PassLog = "campaign/pass.log";

    /// <summary>The dispatcher's policy, whose heal_mode says whether repairs run or are only proposed.</summary>
    public const string Policy = "dispatch/policy.json";

    /// <summary>Every source of the health lines at a Central time.</summary>
    /// <param name="local">The card's Central time.</param>
    /// <param name="ct">Cancels the reads.</param>
    public async Task<HealthReads> ReadAsync(DateTime local, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(local);
        var folders = new List<(DateOnly, string)>();
        foreach (var day in new[] { today.AddDays(-1), today })
        {
            folders.AddRange((await store.ListFoldersAsync($"nightly/{day:yyyy-MM-dd}", ct)).Select(f => (day, f)));
        }
        var runs = new List<HealthRun>();
        foreach (var (day, folder) in TodayHealth.Wanted(folders, local))
        {
            runs.Add(new HealthRun(day, folder, await TextAsync($"nightly/{day:yyyy-MM-dd}/{folder}/DONE.md", ct)));
        }
        int shadow = (await store.ListFilesAsync(TodayHealth.ShadowFolder, ct)).Count(f => f.Name.EndsWith(".md", StringComparison.OrdinalIgnoreCase));
        string counts = await TextAsync(DarkCounts.Path, ct);
        return new HealthReads(runs, await TextAsync(PassLog, ct), counts.Length > 0 ? counts : null, await TextAsync(TodayUnblock.ListPath, ct), await TextAsync(Policy, ct), shadow);
    }

    private async Task<string> TextAsync(string path, CancellationToken ct) =>
        await store.ExistsAsync(path, ct) ? TrackerCsvText.Decode(await store.ReadAsync(path, ct)) : string.Empty;
}
