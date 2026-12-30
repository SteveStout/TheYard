using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TheYard.Tests;

/// <summary>
/// GET /api/factory/releases on the real host, over the repository's own files (ADR: The factory page leads with the
/// gates): it answers anonymously with every gate data/gates.json lists, a square for every card data/gate-cards.json
/// keeps, the newest page of cards newest first, older ones before a version, a release's card by ?release=, a stopped
/// run by ?run= and none for a run the list does not hold, and no lane's name anywhere in any of its answers.
/// </summary>
public sealed class FactoryReleasesTests(WebApplicationFactory<Program> host) : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Releases = "/api/factory/releases";

    private static JsonElement Data(string name) => JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo.Root(), "data", name))).RootElement.Clone();

    private async Task<(string Text, JsonElement Root)> Read(string query = "")
    {
        using var response = await host.CreateClient().GetAsync(Releases + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string text = await response.Content.ReadAsStringAsync();
        return (text, JsonDocument.Parse(text).RootElement.Clone());
    }

    [Fact]
    [Covers("GET", Releases, 200)]
    public async Task The_answer_holds_every_gate_a_square_a_release_and_the_newest_cards_first()
    {
        using var response = await host.CreateClient().GetAsync(Releases);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
        var cards = Data("gate-cards.json").GetProperty("rows");
        Assert.Equal(Data("gates.json").GetProperty("gates").GetArrayLength(), root.GetProperty("gates").GetArrayLength());
        Assert.Equal(cards.GetArrayLength(), root.GetProperty("squares").GetString()!.Length);
        Assert.Equal(cards.GetArrayLength(), root.GetProperty("counts").GetProperty("releases").GetInt32());
        var rows = root.GetProperty("rows");
        Assert.Equal(8, rows.GetArrayLength());
        Assert.Equal(cards[cards.GetArrayLength() - 1].GetProperty("version").GetString(), rows[0].GetProperty("version").GetString());
        Assert.True(root.GetProperty("more").GetBoolean());
        Assert.Contains("1.0.4.122", root.GetProperty("counts").GetProperty("failed").EnumerateArray().Select(v => v.GetString()));
        Assert.Equal(Data("gate-reds.json").GetProperty("rows").GetArrayLength(), root.GetProperty("stops").GetProperty("count").GetInt32());
        Assert.Equal(6, root.GetProperty("stops").GetProperty("latest").GetArrayLength());
        Assert.True(root.GetProperty("ratchet").GetProperty("numbers").GetArrayLength() >= 15);
    }

    [Fact]
    public async Task Older_cards_end_before_the_version_named_and_a_release_and_a_stop_are_read_by_their_own_keys()
    {
        var (_, first) = await Read();
        string eighth = first.GetProperty("rows")[7].GetProperty("version").GetString()!;
        var (_, older) = await Read($"?before={eighth}&count=20");
        Assert.Equal(20, older.GetProperty("rows").GetArrayLength());
        Assert.NotEqual(eighth, older.GetProperty("rows")[0].GetProperty("version").GetString());

        var (_, release) = await Read("?release=1.0.3.65");
        Assert.Equal("1.0.3.65", release.GetProperty("release").GetProperty("version").GetString());
        Assert.Equal(JsonValueKind.Null, release.GetProperty("release").GetProperty("suites").ValueKind);

        long run = Data("gate-reds.json").GetProperty("rows")[0].GetProperty("run").GetInt64();
        var (_, stop) = await Read($"?run={run}");
        Assert.Equal(run, stop.GetProperty("stop").GetProperty("run").GetInt64());
        var (_, unlisted) = await Read("?run=1");
        Assert.Equal(JsonValueKind.Null, unlisted.GetProperty("stop").ValueKind);
    }

    [Fact]
    public async Task The_ratchet_counts_its_run_from_its_first_version_and_names_the_number_that_went_up()
    {
        var (_, root) = await Read();
        var ratchet = root.GetProperty("ratchet");
        Assert.Equal(Data("quality-history.json").GetProperty("first_ratchet_version").GetString(), ratchet.GetProperty("first").GetString());
        Assert.True(ratchet.GetProperty("in_a_row").GetInt32() > 0);
        var headers = ratchet.GetProperty("numbers").EnumerateArray().Single(number => number.GetProperty("key").GetString() == "react_files_without_header");
        Assert.True(headers.GetProperty("rises").GetInt32() >= 9);
        Assert.Equal("1.0.5.0", headers.GetProperty("last_rise").GetString());
        Assert.All(ratchet.GetProperty("numbers").EnumerateArray(), number => Assert.InRange(number.GetProperty("line").GetArrayLength(), 1, 60));
        var weeks = root.GetProperty("stops").GetProperty("weeks").EnumerateArray().Sum(week => week.GetProperty("count").GetInt32());
        Assert.Equal(root.GetProperty("stops").GetProperty("count").GetInt32(), weeks);
        Assert.True(root.GetProperty("review").GetProperty("reviewed").GetInt32() > 0);
    }

    [Fact]
    public async Task A_page_of_cards_is_held_to_twenty_and_an_unknown_version_reads_the_newest()
    {
        var (_, many) = await Read("?count=500");
        Assert.Equal(20, many.GetProperty("rows").GetArrayLength());
        var (_, none) = await Read("?count=not-a-number&before=9.9.9.9");
        Assert.Equal(8, none.GetProperty("rows").GetArrayLength());
        var (_, unknown) = await Read("?release=9.9.9.9");
        Assert.Equal(JsonValueKind.Null, unknown.GetProperty("release").ValueKind);
        var (_, first) = await Read("?release=1.0.3.64");
        Assert.Equal("1.0.3.64", first.GetProperty("release").GetProperty("version").GetString());
        Assert.Equal("1.0.3.64", first.GetProperty("counts").GetProperty("first").GetString());
        Assert.Equal("1.0.5.88", first.GetProperty("counts").GetProperty("first_run").GetString());
    }

    [Fact]
    public async Task No_answer_names_a_lane()
    {
        var lanes = GateCardsTests.GateLanes();
        Assert.NotEmpty(lanes);
        long run = Data("gate-reds.json").GetProperty("rows")[0].GetProperty("run").GetInt64();
        foreach (string query in new[] { "", "?before=1.0.5.100&count=20", $"?run={run}", "?release=1.0.5.429" })
        {
            var (text, _) = await Read(query);
            var named = lanes.Where(lane => text.Contains(lane, StringComparison.Ordinal)).ToList();
            Assert.True(named.Count == 0, $"{Releases}{query} names these lanes: " + string.Join(", ", named));
            Assert.DoesNotContain("\"lane\"", text, StringComparison.Ordinal);
            Assert.DoesNotContain("\"sha\"", text, StringComparison.Ordinal);
        }
    }
}
