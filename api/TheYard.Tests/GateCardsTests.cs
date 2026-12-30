using System.Text.Json;
using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// data/gate-cards.json as it ships (ADR: The factory page leads with the gates): one card a release from 1.0.3.64,
/// oldest first and with no gap, every one the changelog names; 1.0.3.65 has no record of its own and is kept so;
/// 1.0.4.122's record shows its one failed test and 1.0.5.291 is in, though its subject names no "TheYard"; a card with
/// a record carries the record's sha256; a carried pass names the release it was carried from; and no card holds a
/// lane's name. The file may run behind the changelog's newest lines only until the promote writes them.
/// </summary>
public sealed partial class GateCardsTests
{
    private static readonly JsonElement File_ = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo.Root(), "data", "gate-cards.json"))).RootElement.Clone();

    private static List<JsonElement> Cards => [.. File_.GetProperty("rows").EnumerateArray()];

    private static (int, int, int, int) Order(string version) => TheYard.Api.Features.Factory.GateLedgerFile.Order(version);

    [GeneratedRegex(@"^- \*\*(\d+\.\d+\.\d+\.\d+)\*\*", RegexOptions.Multiline)]
    private static partial Regex VersionLine();

    private static List<string> Releases() =>
        [.. VersionLine().Matches(File.ReadAllText(Path.Combine(Repo.Root(), "docs", "CHANGELOG.md"))).Select(m => m.Groups[1].Value)
            .Where(v => Order(v).CompareTo(Order("1.0.3.64")) >= 0).Distinct().OrderBy(Order)];

    [Fact]
    public void There_is_one_card_a_release_from_the_first_oldest_first_with_no_gap()
    {
        var versions = Cards.Select(card => card.GetProperty("version").GetString()!).ToList();
        var releases = Releases();
        Assert.Equal("1.0.3.64", versions[0]);
        Assert.Equal(versions.OrderBy(Order), versions);
        Assert.Equal(versions.Count, versions.Distinct().Count());
        int newest = releases.IndexOf(versions[^1]);
        Assert.True(newest >= 0, $"the newest card, {versions[^1]}, is no release the changelog names");
        Assert.Equal(releases.Take(newest + 1), versions);
        Assert.True(releases.Count - versions.Count <= 20, $"the cards stop at {versions[^1]} and the changelog is at {releases[^1]}: the promote writes each release's card");
    }

    [Fact]
    public void The_edges_of_the_record_are_kept_as_they_are()
    {
        JsonElement Of(string version) => Cards.Single(card => card.GetProperty("version").GetString() == version);
        Assert.Equal(JsonValueKind.Null, Of("1.0.3.65").GetProperty("suites").ValueKind);
        Assert.Equal(JsonValueKind.Null, Of("1.0.3.65").GetProperty("recordSha256").ValueKind);
        Assert.Equal(1, Of("1.0.4.122").GetProperty("suites").EnumerateArray().Sum(suite => suite.GetProperty("failed").GetInt32()));
        Assert.Equal("65dd7cf3", Of("1.0.5.291").GetProperty("commit").GetString());
        Assert.Equal(52643987474, Of("1.0.5.429").GetProperty("runId").GetInt64());
        Assert.Contains(Of("1.0.5.434").GetProperty("suites").EnumerateArray(), suite => suite.GetProperty("id").GetString() == "xunit-cosmos" && suite.GetProperty("carried").GetString() == "1.0.5.433");
    }

    [Fact]
    public void A_card_with_a_record_carries_its_sha256_and_a_failure_is_shown_only_where_the_record_has_one()
    {
        var withRecord = Cards.Where(card => card.GetProperty("suites").ValueKind == JsonValueKind.Array).ToList();
        Assert.All(withRecord, card => Assert.Matches("^[0-9a-f]{64}$", card.GetProperty("recordSha256").GetString()));
        var failed = withRecord.Where(card => card.GetProperty("suites").EnumerateArray().Any(suite => suite.GetProperty("failed").GetInt32() > 0))
            .Select(card => card.GetProperty("version").GetString()).ToList();
        Assert.Equal(["1.0.4.122"], failed);
    }

    [Fact]
    public void No_card_names_a_lane()
    {
        string text = File.ReadAllText(Path.Combine(Repo.Root(), "data", "gate-cards.json"));
        var lanes = GateLanes();
        Assert.NotEmpty(lanes);
        var named = lanes.Where(lane => text.Contains(lane, StringComparison.Ordinal)).ToList();
        Assert.True(named.Count == 0, "data/gate-cards.json names these lanes: " + string.Join(", ", named));
    }

    /// <summary>Every lane the gate's own files name: the older rows of the reds file and the record's reds.</summary>
    public static List<string> GateLanes()
    {
        var lanes = new List<string>();
        foreach (string name in new[] { "gate-reds.json", "test-results.json" })
        {
            using var file = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo.Root(), "data", name)));
            var rows = file.RootElement.TryGetProperty("rows", out var r) ? r : file.RootElement.TryGetProperty("reds", out var d) ? d : default;
            if (rows.ValueKind != JsonValueKind.Array)
            {
                continue;
            }
            lanes.AddRange(rows.EnumerateArray().Where(row => row.TryGetProperty("lane", out var lane) && lane.ValueKind == JsonValueKind.String).Select(row => row.GetProperty("lane").GetString()!));
        }
        return [.. lanes.Distinct(StringComparer.Ordinal)];
    }
}
