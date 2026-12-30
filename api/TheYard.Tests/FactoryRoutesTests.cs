using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TheYard.Tests;

/// <summary>
/// The software factory's two routes on the real host (ADR: The software factory is a page of its own, and
/// ADR: A lane is private until it is marked public): the reading is refused without the operator's key, a body that
/// is not a reading is a 400, an extra field and an over-long title are never stored, and the page's read answers anonymously with the
/// lane posted and the checked-in list's versions. Every name here is made up.
/// </summary>
public sealed class FactoryRoutesTests(FactoryRoutesTests.KeyedHost host) : IClassFixture<FactoryRoutesTests.KeyedHost>
{
    private const string Snapshot = "/api/factory/snapshot", Read = "/api/factory";

    /// <summary>The host with the operator's key set.</summary>
    public sealed class KeyedHost : WebApplicationFactory<Program>
    {
        /// <summary>The operator's key on this host.</summary>
        public const string Key = "the-factory-test-key";

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder) =>
            builder.UseSetting("Admin:Key", Key);
    }

    private async Task<HttpResponseMessage> Post(string body, string? key = KeyedHost.Key)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Snapshot) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
        if (key is not null)
        {
            request.Headers.Add(TheYard.Api.Shared.Auth.AdminKey.HeaderName, key);
        }
        return await host.CreateClient().SendAsync(request);
    }

    [Fact]
    [Covers("POST", Snapshot, 401)]
    public async Task A_reading_without_the_key_is_refused_before_its_body_is_read()
    {
        using var response = await Post("""{"lanes":[]}""", key: null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        using var wrong = await Post("""{"lanes":[]}""", key: "not-the-key");
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
    }

    [Fact]
    [Covers("POST", Snapshot, 400)]
    public async Task A_body_that_is_not_a_reading_says_so()
    {
        using var response = await Post("not json");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    [Covers("POST", Snapshot, 200)]
    [Covers("GET", Read, 200)]
    public async Task An_extra_field_and_a_long_title_are_never_stored_and_the_page_reads_the_lane_back()
    {
        string body = """
            {"private_running": 3, "lane": "example1230", "prompt": "Example Co", "lanes": [
              {"key": "9f2c1a0b", "title": "Search indexing", "area": "Search", "model": "Claude Opus 5.5", "state": "building",
               "step": 2, "steps": 6, "attempt": 1, "lane": "example1230", "company": "Example Co", "approved_by": "Example Person"},
              {"key": "0b1c2d3e", "title": "____________________________________________________________________ far too long a title"}
            ]}
            """;
        using var response = await Post(body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var kept = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal((1, 1), (kept.RootElement.GetProperty("kept").GetInt32(), kept.RootElement.GetProperty("dropped").GetInt32()));

        string page = await host.CreateClient().GetStringAsync(Read + "?window=all&lane=9f2c1a0b");
        Assert.DoesNotContain("example", page, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("0b1c2d3e", page, StringComparison.Ordinal);
        Assert.DoesNotContain("far too long", page, StringComparison.Ordinal);
        using var read = JsonDocument.Parse(page);
        var view = read.RootElement.GetProperty("view");
        Assert.Equal(3, view.GetProperty("private_running").GetInt32());
        Assert.Equal("Search indexing", view.GetProperty("running")[0].GetProperty("title").GetString());
        Assert.False(view.GetProperty("quiet").GetBoolean());
        Assert.Equal("Search indexing", read.RootElement.GetProperty("lane").GetProperty("title").GetString());
        Assert.Equal("all", view.GetProperty("window").GetString());
        // The checked-in list names past versions, so the page has cards before any lane ships.
        Assert.Contains(view.GetProperty("cards").EnumerateArray(), card => card.GetProperty("key").GetString() == "1.0.5.422");
    }

    [Fact]
    public async Task The_page_reads_seven_days_by_default_and_a_listed_version_opens_by_its_number()
    {
        using var read = JsonDocument.Parse(await host.CreateClient().GetStringAsync(Read + "?lane=1.0.5.422"));
        Assert.Equal("7d", read.RootElement.GetProperty("view").GetProperty("window").GetString());
        var lane = read.RootElement.GetProperty("lane");
        Assert.Equal(("Blog route speed budget", "Speed"), (lane.GetProperty("title").GetString(), lane.GetProperty("area").GetString()));
        Assert.Equal(143_475, lane.GetProperty("metric").GetProperty("after").GetInt64());
        Assert.Contains(lane.GetProperty("review").GetString(), new[] { "reviewed", "rate_limited", "not_reviewed" });
    }
}
