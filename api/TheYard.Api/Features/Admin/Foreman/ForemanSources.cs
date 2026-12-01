// What the agent's four tools read (ADR: The Foreman gets a model): a card through the same reader the Admin tab's cards
// answer from, the failures through the incidents reader, a record or an incident from the build's docs folder, and a
// region of a file through the live samples' own reader, so the roots it may read are the one list the docs keep.
using System.Globalization;
using System.Text.Json;
using TheYard.Application.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Api.Features.Admin.Foreman;

// #region foreman-sources
/// <summary>The four tools' reads, read only.</summary>
/// <param name="cards">The Cloud infrastructure cards' reader.</param>
/// <param name="incidents">The failures' reader.</param>
/// <param name="regions">The live samples' region reader.</param>
/// <param name="repoRoot">The repository's root as this build carries it.</param>
public sealed class ForemanSources(ICloudCards cards, IIncidentsReader incidents, ICodeRegions regions, string repoRoot) : IForemanSources
{
    private static readonly TimeZoneInfo Central = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");

    /// <inheritdoc />
    public async Task<string?> CardAsync(string key, CancellationToken cancellation) =>
        cards.Knows(key) ? JsonSerializer.Serialize(await cards.ReadAsync(key, "24h", cancellation), ForemanNights.Json) : null;

    /// <inheritdoc />
    public async Task<string> FailuresAsync(TimeSpan window, CancellationToken cancellation)
    {
        var read = await incidents.FailuresAsync(window, cancellation);
        if (!read.Available)
        {
            return $"Application Insights was not read: {read.Note}";
        }
        return read.Rows.Count == 0
            ? "No failures in the window."
            : "role | what | where | count | newest, Central\n" + string.Concat(read.Rows.Select(row =>
                $"{row.Role} | {row.What} | {row.Where} | {row.Count} | {TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeMilliseconds(row.LastMs), Central).ToString("ddd d MMM HH:mm", CultureInfo.InvariantCulture)}\n"));
    }

    /// <inheritdoc />
    public async Task<string?> RecordAsync(string number, CancellationToken cancellation)
    {
        string folder = Path.Combine(repoRoot, "docs", number.StartsWith("INC-", StringComparison.Ordinal) ? "incidents" : "decisions");
        string? file = Directory.Exists(folder) ? Directory.EnumerateFiles(folder, $"{number}-*.md").Order(StringComparer.Ordinal).FirstOrDefault() : null;
        return file is null ? null : await File.ReadAllTextAsync(file, cancellation);
    }

    /// <inheritdoc />
    public Task<string?> SourceAsync(string path, string region, CancellationToken cancellation)
    {
        string read = regions.Read(path, region);
        return Task.FromResult<string?>(read.StartsWith("*Sample unavailable", StringComparison.Ordinal) ? null : read);
    }
}
// #endregion foreman-sources
