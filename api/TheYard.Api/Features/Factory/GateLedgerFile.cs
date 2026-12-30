// The gate's checked-in files as the releases route reads them (ADR: The factory page leads with the gates):
// data/gates.json, data/gate-cards.json, data/gate-reds.json, data/coderabbit-findings.json and the quality history
// from the ratchet's first version. A stopped run's lane and commit are dropped here, at the read, so neither can
// reach the answer.
using System.Globalization;
using System.Text.Json;
using TheYard.Application.Features.Factory;
using TheYard.Domain.Features.Factory;

namespace TheYard.Api.Features.Factory;

/// <summary>Reads the five files, again only when one changes; a file missing or unreadable reads as empty.</summary>
/// <param name="dataFolder">The folder the files sit in.</param>
public sealed class GateLedgerFile(string dataFolder) : IGateLedger
{
    /// <summary>The five files, by name.</summary>
    public static readonly IReadOnlyList<string> Files = ["gates.json", "gate-cards.json", "gate-reds.json", "coderabbit-findings.json", "quality-history.json"];

    private readonly object _gate = new();
    private string _stamp = "";
    private GateFiles _read = GateFiles.Empty;

    /// <inheritdoc/>
    public GateFiles Read()
    {
        string stamp = string.Join("|", Files.Select(name => new FileInfo(Path.Combine(dataFolder, name))).Select(file => file.Exists ? $"{file.LastWriteTimeUtc.Ticks}:{file.Length}" : "-"));
        lock (_gate)
        {
            if (stamp != _stamp)
            {
                _read = Parse(Root("gates.json"), Root("gate-cards.json"), Root("gate-reds.json"), Root("coderabbit-findings.json"), Root("quality-history.json"));
                _stamp = stamp;
            }
            return _read;
        }
    }

    /// <summary>The five files' roots as the board's input.</summary>
    /// <param name="gates">The gates.</param>
    /// <param name="cards">The release cards.</param>
    /// <param name="reds">The stopped runs.</param>
    /// <param name="findings">CodeRabbit's log.</param>
    /// <param name="quality">The quality history.</param>
    public static GateFiles Parse(JsonElement? gates, JsonElement? cards, JsonElement? reds, JsonElement? findings, JsonElement? quality) => new(
        [.. Rows(gates, "gates").Select(GateOf).OfType<GateRow>()],
        [.. Rows(cards, "rows").Select(CardOf).OfType<GateCard>().OrderBy(card => Order(card.Version))],
        [.. Rows(reds, "rows").Select(StopOf).OfType<GateStop>().DistinctBy(stop => stop.Run).OrderByDescending(stop => stop.At)],
        [.. Rows(findings, "rows").Select(ReviewOf).OfType<GateReviewRow>().OrderBy(row => row.At)],
        Quality(quality));

    private static GateRow? GateOf(JsonElement row)
    {
        if (Text(row, "id") is not { } id || Text(row, "name") is not { } name)
        {
            return null;
        }
        var from = row.TryGetProperty("from", out var f) ? f : default;
        return new GateRow(id, name, Text(row, "checks") ?? "", Text(from, "kind") ?? "none", Words(from, "jobs"), Words(from, "keys"),
            Text(row, "reading") ?? "none", Words(row, "count"), Text(row, "unit"), Text(row, "aside"), Text(row, "stops"),
            Whole(row, "line"), Whole(row, "tab"), Text(row, "record") ?? "", Blank(Text(row, "since")), Blank(Text(row, "retired")),
            [.. Array(row, "items").Select(ItemOf).OfType<GateItem>().OrderBy(item => item.At)]);
    }

    private static GateItem? ItemOf(JsonElement item) =>
        Whole(item, "at") is { } at && Text(item, "name") is { } name
            ? new GateItem(at, name, Text(item, "note") ?? "", Words(item, "checks"), Text(item, "suite"),
                Flag(item, "ratchet") ? "ratchet" : Flag(item, "review") ? "review" : Flag(item, "coverage") ? "coverage" : null)
            : null;

    private static GateCard? CardOf(JsonElement row)
    {
        if (!FactoryRules.IsVersion(Text(row, "version")))
        {
            return null;
        }
        var review = row.TryGetProperty("review", out var r) && r.ValueKind == JsonValueKind.Object
            ? new GateReview(Text(r, "said") ?? "not reviewed", Whole(r, "critical") ?? 0, Whole(r, "major") ?? 0, Whole(r, "minor") ?? 0, Whole(r, "trivial") ?? 0)
            : null;
        var ratchet = row.TryGetProperty("ratchet", out var q) && q.ValueKind == JsonValueKind.Object && Whole(q, "held") is { } held && Whole(q, "of") is { } of
            ? new GateRatchet(held, of)
            : null;
        var coverage = row.TryGetProperty("coverage", out var c) && c.ValueKind == JsonValueKind.Object && Number(c, "lines") is { } lines && Number(c, "branches") is { } branches
            ? new GateCoverage(lines, branches)
            : null;
        bool? attested = row.TryGetProperty("attested", out var a) && a.ValueKind is JsonValueKind.True or JsonValueKind.False ? a.GetBoolean() : null;
        return new GateCard(
            Text(row, "version")!,
            Text(row, "commit"),
            Long(row, "runId"),
            Time(row, "ranAt"),
            Whole(row, "gateSeconds"),
            row.TryGetProperty("checks", out var checks) && checks.ValueKind == JsonValueKind.Array
                ? [.. checks.EnumerateArray().Where(check => Text(check, "name") is not null).Select(check => new GateCheck(Text(check, "name")!, Flag(check, "passed"), Whole(check, "seconds")))]
                : null,
            row.TryGetProperty("suites", out var suites) && suites.ValueKind == JsonValueKind.Array
                ? [.. suites.EnumerateArray().Where(suite => Text(suite, "id") is not null).Select(suite => new GateSuite(Text(suite, "id")!, Whole(suite, "passed") ?? 0, Whole(suite, "failed") ?? 0, Whole(suite, "seconds"), Text(suite, "carried")))]
                : null,
            Text(row, "recordSha256"),
            review,
            ratchet,
            coverage,
            attested);
    }

    // The lane and the commit a row of the reds file holds are not read.
    private static GateStop? StopOf(JsonElement row) =>
        Long(row, "run") is { } run && Text(row, "version") is { } version && Time(row, "at") is { } at
            ? new GateStop(run, version, at, Words(row, "failed"))
            : null;

    private static GateReviewRow? ReviewOf(JsonElement row)
    {
        if (Text(row, "version") is not { } version || Time(row, "at") is not { } at)
        {
            return null;
        }
        string said = Text(row, "reviewed") ?? "";
        var found = row.TryGetProperty("findings", out var f) ? f : default;
        return new GateReviewRow(version, at, said == "full" ? "reviewed" : said.StartsWith("rate limited", StringComparison.Ordinal) ? "rate limited" : "not reviewed",
            Whole(found, "critical") ?? 0, Whole(found, "major") ?? 0, Whole(found, "minor") ?? 0, Whole(found, "trivial") ?? 0,
            Whole(row, "fixed"), Whole(row, "answered_as_wrong"));
    }

    /// <summary>The measured readings from the ratchet's first version on, oldest first.</summary>
    private static List<GateQualityRow> Quality(JsonElement? history)
    {
        string? first = history is { } h ? Text(h, "first_ratchet_version") : null;
        var rows = Rows(history, "rows").Where(row => Text(row, "source") == "quality.py" && FactoryRules.IsVersion(Text(row, "version")))
            .Select(row => new GateQualityRow(Text(row, "version")!, Text(row, "date") ?? "",
                row.TryGetProperty("numbers", out var n) && n.ValueKind == JsonValueKind.Object
                    ? n.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Number).ToDictionary(p => p.Name, p => p.Value.GetDouble(), StringComparer.Ordinal)
                    : new Dictionary<string, double>(StringComparer.Ordinal)))
            .ToList();
        int start = first is null ? 0 : Math.Max(0, rows.FindIndex(row => row.Version == first));
        return rows.Skip(start).ToList();
    }

    /// <summary>A version as four numbers, for ordering.</summary>
    public static (int, int, int, int) Order(string version)
    {
        var parts = version.Split('.').Select(part => int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0).ToArray();
        return parts.Length == 4 ? (parts[0], parts[1], parts[2], parts[3]) : (0, 0, 0, 0);
    }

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

    private static IEnumerable<JsonElement> Rows(JsonElement? root, string name) => root is { } r ? Array(r, name) : [];

    private static IEnumerable<JsonElement> Array(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];

    private static List<string> Words(JsonElement element, string name) =>
        [.. Array(element, name).Where(word => word.ValueKind == JsonValueKind.String).Select(word => word.GetString()!)];

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    private static bool Flag(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    private static int? Whole(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int n) ? n : null;

    private static long? Long(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long n) ? n : null;

    private static double? Number(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

    private static DateTimeOffset? Time(JsonElement element, string name) =>
        Text(element, name) is { } text && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at.ToUniversalTime() : null;
}
