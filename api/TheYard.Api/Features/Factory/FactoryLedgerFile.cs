// What the gate's checked-in files say about every version (ADR: The software factory is a page of its own): the
// review log names every ship, the test record holds the last thirty runs' tests, lines and push to live, the reds
// file and the test record's own reds name every stopped run, and the checked-in list names the versions shown by
// title. The lane a stopped run's branch named is dropped here, at the read, so it never reaches the board.
using System.Globalization;
using System.Text.Json;
using TheYard.Application.Features.Factory;
using TheYard.Domain.Features.Factory;

namespace TheYard.Api.Features.Factory;

/// <summary>Reads data/coderabbit-findings.json, data/test-results.json, data/gate-reds.json and data/factory-public.json, again only when one changes.</summary>
/// <param name="dataFolder">The folder the four files sit in.</param>
public sealed class FactoryLedgerFile(string dataFolder) : IFactoryLedger
{
    /// <summary>The four files, by name.</summary>
    public static readonly IReadOnlyList<string> Files = ["coderabbit-findings.json", "test-results.json", "gate-reds.json", "factory-public.json"];

    private readonly object _gate = new();
    private string _stamp = "";
    private (IReadOnlyList<FactoryShip>, IReadOnlyList<FactoryRed>, IReadOnlyList<FactorySeed>) _read = ([], [], []);

    /// <inheritdoc/>
    public (IReadOnlyList<FactoryShip> Ships, IReadOnlyList<FactoryRed> Reds, IReadOnlyList<FactorySeed> Seeds) Read()
    {
        string stamp = string.Join("|", Files.Select(name => new FileInfo(Path.Combine(dataFolder, name))).Select(file => file.Exists ? $"{file.LastWriteTimeUtc.Ticks}:{file.Length}" : "-"));
        lock (_gate)
        {
            if (stamp != _stamp)
            {
                _read = Parse(Root("coderabbit-findings.json"), Root("test-results.json"), Root("gate-reds.json"), Root("factory-public.json"));
                _stamp = stamp;
            }
            return _read;
        }
    }

    /// <summary>The four files' roots as the board's input; a file that is missing or unreadable reads as empty.</summary>
    /// <param name="findings">The review log.</param>
    /// <param name="tests">The test record.</param>
    /// <param name="reds">The reds file.</param>
    /// <param name="listed">The checked-in list.</param>
    public static (IReadOnlyList<FactoryShip> Ships, IReadOnlyList<FactoryRed> Reds, IReadOnlyList<FactorySeed> Seeds) Parse(JsonElement? findings, JsonElement? tests, JsonElement? reds, JsonElement? listed)
    {
        var runs = new Dictionary<string, (DateTimeOffset? RanAt, int? Tests, int? Lines, int? Live)>(StringComparer.Ordinal);
        if (tests is { } t)
        {
            foreach (var row in Array(t, "history"))
            {
                if (Text(row, "version") is { } version)
                {
                    runs[version] = (Time(row, "ranAt"), Whole(row, "passed"), Whole(row, "changedLines"), Whole(row, "liveSeconds"));
                }
            }
            if (Text(t, "version") is { } newest)
            {
                int? passed = Array(t, "suites").Any() ? Array(t, "suites").Sum(suite => Whole(suite, "passed") ?? 0) : null;
                runs.TryGetValue(newest, out var known);
                runs[newest] = (Time(t, "ranAt") ?? known.RanAt, passed ?? known.Tests, Whole(t, "changedLines") ?? known.Lines, known.Live);
            }
        }
        var ships = new Dictionary<string, FactoryShip>(StringComparer.Ordinal);
        foreach (var row in findings is { } f ? Array(f, "rows") : [])
        {
            if (Text(row, "version") is not { } version || !FactoryRules.IsVersion(version) || Time(row, "at") is not { } at)
            {
                continue;
            }
            runs.TryGetValue(version, out var run);
            ships[version] = new FactoryShip(version, run.RanAt ?? at, ReviewOf(Text(row, "reviewed")), run.Tests, run.Lines, run.Live);
        }
        var stopped = new Dictionary<long, FactoryRed>();
        foreach (var row in (reds is { } r ? Array(r, "rows") : []).Concat(tests is { } tr ? Array(tr, "reds") : []))
        {
            if (row.ValueKind == JsonValueKind.Object && row.TryGetProperty("run", out var id) && id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out long number) && Time(row, "at") is { } at)
            {
                stopped.TryAdd(number, new FactoryRed(number, at, [.. Array(row, "failed").Where(job => job.ValueKind == JsonValueKind.String).Select(job => job.GetString()!)]));
            }
        }
        var seeds = (listed is { } l ? Array(l, "versions") : [])
            .Where(row => FactoryRules.IsVersion(Text(row, "version")) && FactoryRules.Words(Text(row, "title"), FactoryRules.TitleLength) is not null)
            .Select(row => new FactorySeed(Text(row, "version")!, Text(row, "commit"), FactoryRules.Words(Text(row, "title"), FactoryRules.TitleLength)!,
                FactoryRules.AreaOf(Text(row, "area")), FactoryRules.Words(Text(row, "note"), FactoryRules.NoteLength), Metric(row)))
            .ToList();
        return ([.. ships.Values], [.. stopped.Values], seeds);
    }

    /// <summary>A review row's words as the page names them.</summary>
    /// <param name="reviewed">The row's reviewed field.</param>
    public static FactoryReview ReviewOf(string? reviewed) =>
        reviewed == "full" ? FactoryReview.Reviewed : reviewed?.StartsWith("rate limited", StringComparison.Ordinal) == true ? FactoryReview.RateLimited : FactoryReview.NotReviewed;

    /// <summary>One file's root, or null when it is missing or not JSON.</summary>
    private JsonElement? Root(string name)
    {
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(dataFolder, name)));
            return document.RootElement.Clone();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static IEnumerable<JsonElement> Array(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static int? Whole(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int n) ? n : null;

    private static DateTimeOffset? Time(JsonElement element, string name) =>
        Text(element, name) is { } text && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at.ToUniversalTime() : null;

    private static FactoryMetric? Metric(JsonElement row) =>
        row.TryGetProperty("metric", out var metric) && metric.ValueKind == JsonValueKind.Object
        && Text(metric, "unit") is { } unit && metric.TryGetProperty("before", out var before) && before.ValueKind == JsonValueKind.Number && before.TryGetInt64(out long b)
        && metric.TryGetProperty("after", out var after) && after.ValueKind == JsonValueKind.Number && after.TryGetInt64(out long a)
            ? new FactoryMetric(unit, b, a)
            : null;
}
