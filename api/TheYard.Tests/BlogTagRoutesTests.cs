using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TheYard.Application.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// The Blog tags card's routes through the host (ADR: Tags and synonyms are data): the read needs no key and carries
/// every sentence the card shows; each write refuses a missing key, says why it refuses a bad tag or synonym, and once
/// it keeps one the blog's own routes show the change at once, with no release and no restart.
/// </summary>
public sealed class BlogTagRoutesTests(BlogTagRoutesTests.TagsHost host) : IClassFixture<BlogTagRoutesTests.TagsHost>
{
    /// <summary>A host with the operator's key set, its memory store filled by the starter before it starts.</summary>
    public sealed class TagsHost : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            var store = new MemoryBlogStore("in memory, for the test");
            store.SeedAsync(KeywordRules.Starter(), CancellationToken.None).GetAwaiter().GetResult();
            builder.UseSetting("Admin:Key", BlogEndpointsTests.KeyedHost.Key);
            builder.UseSetting("Cosmos:AccountEndpoint", "");
            builder.ConfigureTestServices(services => services.AddSingleton<IBlogStore>(store));
        }
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body = null, string? key = BlogEndpointsTests.KeyedHost.Key)
    {
        using var request = new HttpRequestMessage(method, path);
        if (body is not null)
        {
            request.Content = body as HttpContent ?? JsonContent.Create(body);
        }
        if (key is not null)
        {
            request.Headers.Add(AdminKey.HeaderName, key);
        }
        return await host.CreateClient().SendAsync(request);
    }

    private async Task<JsonElement> Json(string path)
    {
        using var answer = await host.CreateClient().GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return JsonDocument.Parse(await answer.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    [Fact]
    [Covers("GET", "/api/admin/blog/tags", 200)]
    public async Task The_card_s_read_needs_no_key_and_carries_every_sentence_the_card_shows()
    {
        using var answer = await host.CreateClient().GetAsync("/api/admin/blog/tags");
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        var report = JsonDocument.Parse(await answer.Content.ReadAsStringAsync()).RootElement;
        Assert.True(report.GetProperty("available").GetBoolean());
        Assert.Matches(@"^\d+ tags on \d+ posts?: \d+ topics, \d+ keywords\. \d+ added as data, \d+ from the starter list\.$", report.GetProperty("count_line").GetString());
        Assert.Matches(@"^\d+ words widen a search\. \d+ added as data, \d+ from the starter list\.$", report.GetProperty("synonyms_line").GetString());
        var tags = report.GetProperty("tags").EnumerateArray().ToList();
        Assert.Equal("ai", tags[0].GetProperty("key").GetString());
        Assert.Equal(("Topic", "Saved on a post", "Starter list"), (tags[0].GetProperty("kind_label").GetString(), tags[0].GetProperty("found_by").GetString(), tags[0].GetProperty("from").GetString()));
        var microsoft = tags.Single(t => t.GetProperty("key").GetString() == "microsoft");
        Assert.Equal("microsoft, msft · 3 or more mentions", microsoft.GetProperty("found_by").GetString());
        Assert.Equal(["microsoft", "msft"], microsoft.GetProperty("aliases").EnumerateArray().Select(a => a.GetString()));
        var ms = report.GetProperty("synonyms").EnumerateArray().Single(s => s.GetProperty("word").GetString() == "ms");
        Assert.Equal(("microsoft (stand-in only)", true), (ms.GetProperty("also_finds").GetString(), ms.GetProperty("stand_in_only").GetBoolean()));
    }

    [Fact]
    [Covers("POST", "/api/admin/blog/tags", 401)]
    [Covers("DELETE", "/api/admin/blog/tags/{key}", 401)]
    [Covers("POST", "/api/admin/blog/synonyms", 401)]
    [Covers("DELETE", "/api/admin/blog/synonyms/{word}", 401)]
    public async Task Every_write_refuses_a_missing_or_wrong_key()
    {
        var tag = new { label = "Locked out", kind = "topic" };
        await Problem.Is(await Send(HttpMethod.Post, "/api/admin/blog/tags", tag, key: null), HttpStatusCode.Unauthorized);
        await Problem.Is(await Send(HttpMethod.Post, "/api/admin/blog/tags", tag, key: "not-the-key"), HttpStatusCode.Unauthorized);
        await Problem.Is(await Send(HttpMethod.Delete, "/api/admin/blog/tags/ai", key: null), HttpStatusCode.Unauthorized);
        await Problem.Is(await Send(HttpMethod.Post, "/api/admin/blog/synonyms", new { word = "win11", terms = new[] { "windows 11" } }, key: null), HttpStatusCode.Unauthorized);
        await Problem.Is(await Send(HttpMethod.Delete, "/api/admin/blog/synonyms/ms", key: null), HttpStatusCode.Unauthorized);
        var report = await Json("/api/admin/blog/tags");
        Assert.DoesNotContain(report.GetProperty("tags").EnumerateArray(), t => t.GetProperty("key").GetString() == "locked-out");
        Assert.Contains(report.GetProperty("synonyms").EnumerateArray(), s => s.GetProperty("word").GetString() == "ms");
    }

    [Fact]
    [Covers("POST", "/api/admin/blog/tags", 400)]
    [Covers("POST", "/api/admin/blog/tags", 200)]
    [Covers("DELETE", "/api/admin/blog/tags/{key}", 404)]
    [Covers("DELETE", "/api/admin/blog/tags/{key}", 200)]
    [Covers("POST", "/api/admin/blog/synonyms", 400)]
    [Covers("POST", "/api/admin/blog/synonyms", 200)]
    [Covers("DELETE", "/api/admin/blog/synonyms/{word}", 404)]
    [Covers("DELETE", "/api/admin/blog/synonyms/{word}", 200)]
    public async Task A_write_says_why_it_refuses_and_keeps_what_the_rules_admit()
    {
        await Problem.Is(await Send(HttpMethod.Post, "/api/admin/blog/tags", new StringContent("{not json", System.Text.Encoding.UTF8, "application/json")), HttpStatusCode.BadRequest);
        using var kind = await Send(HttpMethod.Post, "/api/admin/blog/tags", new { label = "Edge tag", kind = "category" });
        Assert.Equal(HttpStatusCode.BadRequest, kind.StatusCode);
        Assert.Contains("the kind is topic or keyword", await kind.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var kept = await Send(HttpMethod.Post, "/api/admin/blog/tags", new { label = "Edge tag", kind = "topic", after = "Azure" });
        Assert.Equal(HttpStatusCode.OK, kept.StatusCode);
        Assert.Equal("edge-tag", JsonDocument.Parse(await kept.Content.ReadAsStringAsync()).RootElement.GetProperty("key").GetString());
        var tags = (await Json("/api/admin/blog/tags")).GetProperty("tags").EnumerateArray().Select(t => t.GetProperty("key").GetString()).ToList();
        Assert.Equal(tags.IndexOf("azure") + 1, tags.IndexOf("edge-tag"));
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Delete, "/api/admin/blog/tags/edge-tag")).StatusCode);
        await Problem.Is(await Send(HttpMethod.Delete, "/api/admin/blog/tags/edge-tag"), HttpStatusCode.NotFound);

        await Problem.Is(await Send(HttpMethod.Post, "/api/admin/blog/synonyms", new { word = "edgeword", terms = new[] { "edgeword" } }), HttpStatusCode.BadRequest);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, "/api/admin/blog/synonyms", new { word = "edgeword", terms = new[] { "edge tag" }, stand_in_only = true })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Delete, "/api/admin/blog/synonyms/edgeword")).StatusCode);
        await Problem.Is(await Send(HttpMethod.Delete, "/api/admin/blog/synonyms/edgeword"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_saved_tag_a_new_keyword_and_a_stand_in_synonym_reach_the_blog_at_once()
    {
        var post = new
        {
            slug = "my-pc-went-without-a-patch",
            title = "My PC went without a patch",
            summary = "Two lines about it.",
            body = "Windows 11 came late. Windows 11 again, and Windows 11 at last.",
            published_at = "2026-11-27T14:00:00Z",
            linkedin_url = "https://www.linkedin.com/posts/my-pc",
            tags = new[] { "DevOps", "security" },
        };
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, "/api/admin/blog/posts", post)).StatusCode);
        Assert.Contains(new BlogFacetRow("devops", "DevOps"), Facets(await Json("/api/blog/posts"), "topics"));

        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, "/api/admin/blog/tags", new { label = "Windows 11", kind = "keyword", aliases = new[] { "windows 11" }, minimum = 3, after = "Microsoft" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Send(HttpMethod.Post, "/api/admin/blog/synonyms", new { word = "win11", terms = new[] { "windows 11" }, stand_in_only = true })).StatusCode);

        var found = await Json("/api/blog/posts?q=win11");
        Assert.Equal(["my-pc-went-without-a-patch"], found.GetProperty("cards").EnumerateArray().Select(c => c.GetProperty("slug").GetString()));
        Assert.Contains(new BlogFacetRow("windows-11", "Windows 11"), Facets(await Json("/api/blog/posts"), "keywords"));
        var page = await Json("/api/blog/posts/my-pc-went-without-a-patch");
        Assert.Equal(["security", "devops"], page.GetProperty("topics").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal(["windows-11"], page.GetProperty("keywords").EnumerateArray().Select(t => t.GetString()));
        Assert.Equal(["windows-11"], (await Json("/api/blog/posts?keyword=windows-11")).GetProperty("cards").EnumerateArray().Select(c => c.GetProperty("keywords")[0].GetString()));
        var line = (await Json("/api/admin/blog/tags")).GetProperty("count_line").GetString()!;
        Assert.Matches(new Regex(@"\b2 added as data\b"), line);
    }

    private sealed record BlogFacetRow(string? Key, string? Label);

    private static List<BlogFacetRow> Facets(JsonElement list, string row) =>
        [.. list.GetProperty(row).EnumerateArray().Select(f => new BlogFacetRow(f.GetProperty("key").GetString(), f.GetProperty("label").GetString()))];
}
