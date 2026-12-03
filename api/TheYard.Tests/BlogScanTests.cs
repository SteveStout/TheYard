using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.AspNetCore.Mvc.Testing;
using TheYard.Api.Features.Blog;
using TheYard.Api.Features.Docs;
using TheYard.Application.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// The scanner pages carry the newest posts (ADR: Search engines are told about every post, the addendum on the feed and
/// the ping): /feed.xml with the newest twenty at their canonical addresses and /rss.xml moved to it, the feed named in
/// every page's head, /about's Latest writing block read from the store per request, llms.txt's Feed line, and the
/// IndexNow ping a save sends. An in-memory store and a recorded handler for the ping (no database, no outside call).
/// </summary>
public sealed class BlogScanTests(BlogSitemapTests.PostsHost host) : IClassFixture<BlogSitemapTests.PostsHost>
{
    private const string Site = "https://theyard.stevenstout.biz";

    private static BlogPost Post(int n, string summary = "One line. And a second.") =>
        new(0, $"post-{n:00}", $"Post {n}", summary, "The text.", new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero).AddDays(n), $"https://www.linkedin.com/posts/p{n}", null, [], ["dotnet", "azure"]);

    // #region the-feed
    [Fact]
    public void The_root_feed_carries_the_newest_twenty_at_their_canonical_addresses()
    {
        BlogPost[] posts = [.. Enumerable.Range(1, 25).Select(n => Post(n))];
        var feed = XDocument.Parse(BlogFeed.Canonical(posts, Site));
        var items = feed.Descendants("item").ToList();

        Assert.Equal("2.0", feed.Root!.Attribute("version")!.Value);
        Assert.Equal("Steven Stout's blog", feed.Descendants("channel").Single().Element("title")!.Value);
        Assert.Equal(20, items.Count);
        Assert.Equal(BlogSitemap.PostAddress(Site, "post-25"), items[0].Element("link")!.Value);
        Assert.Equal(BlogSitemap.PostAddress(Site, "post-06"), items[^1].Element("link")!.Value);
        Assert.All(items, item => Assert.Equal(item.Element("link")!.Value, item.Element("guid")!.Value));
        Assert.Equal(["dotnet", "azure"], items[0].Elements("category").Select(c => c.Value));
        Assert.Equal("One line. And a second.", items[0].Element("description")!.Value);
        Assert.Equal(posts[^1].PublishedAt.ToString("r", System.Globalization.CultureInfo.InvariantCulture), items[0].Element("pubDate")!.Value);
    }

    [Fact]
    [Covers("GET", "/feed.xml", 200)]
    public async Task The_root_feed_is_served_from_the_store()
    {
        var answer = await host.CreateClient().GetAsync("/feed.xml");

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal("application/rss+xml", answer.Content.Headers.ContentType?.MediaType);
        var links = XDocument.Parse(await answer.Content.ReadAsStringAsync()).Descendants("item").Select(item => item.Element("link")!.Value).ToList();
        Assert.Equal([BlogSitemap.PostAddress(Site, "the-newest-post"), BlogSitemap.PostAddress(Site, "a-middle-post"), BlogSitemap.PostAddress(Site, "the-first-post")], links);
    }

    [Fact]
    [Covers("GET", "/rss.xml", 301)]
    public async Task Rss_xml_moved_for_good_to_feed_xml()
    {
        var answer = await host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }).GetAsync("/rss.xml");

        Assert.Equal(HttpStatusCode.MovedPermanently, answer.StatusCode);
        Assert.Equal("/feed.xml", answer.Headers.Location!.OriginalString);
    }
    // #endregion the-feed

    // #region the-heads
    [Fact]
    public async Task Every_page_head_names_the_feed()
    {
        string link = FeedLink.Html(Site);
        Assert.Equal(BlogFeed.FeedPath, FeedLink.Path);
        Assert.Equal("<link rel=\"alternate\" type=\"application/rss+xml\" title=\"Steven Stout&#39;s blog\" href=\"https://theyard.stevenstout.biz/feed.xml\">", link);
        string about = await host.CreateClient().GetStringAsync("/about");
        Assert.Contains("type=\"application/rss+xml\"", about[..about.IndexOf("</head>", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("/feed.xml\">", DiagramPage.Render("A diagram", "<svg></svg>", "docs/a.svg", address: Site + "/api/docs/diagrams/a"), StringComparison.Ordinal);
        string index = File.ReadAllText(Path.Combine(Repo.Root(), "index.html"));
        Assert.Contains("rel=\"alternate\"\n      type=\"application/rss+xml\"\n      title=\"Steven Stout's blog\"\n      href=\"https://theyard.stevenstout.biz/feed.xml\"", index.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("<!-- latest-posts -->", index, StringComparison.Ordinal);
        Assert.Contains("- [Feed](https://theyard.stevenstout.biz/feed.xml)", await host.CreateClient().GetStringAsync("/llms.txt"), StringComparison.Ordinal);
    }
    // #endregion the-heads

    // #region about-latest
    [Fact]
    public async Task About_lists_the_newest_posts_after_why_i_write_read_from_the_store()
    {
        string about = await host.CreateClient().GetStringAsync("/about");

        int why = about.IndexOf("id=\"why-i-write\"", StringComparison.Ordinal);
        int latest = about.IndexOf("id=\"latest-writing\"", StringComparison.Ordinal);
        Assert.True(why > 0 && latest > why, "Latest writing sits after Why I write");
        Assert.True(latest < about.IndexOf("</article>", StringComparison.Ordinal), "inside the page's one card");
        Assert.Equal(3, about.Split("data-mock=\"latest-post\"").Length - 1);
        Assert.Contains("<a href=\"/?view=blog&amp;post=the-newest-post\">The newest &amp; best</a><time datetime=\"2026-11-19\">November 19, 2026</time><p>One line.</p>", about, StringComparison.Ordinal);
        Assert.True(about.IndexOf("post=the-newest-post", StringComparison.Ordinal) < about.IndexOf("post=a-middle-post", StringComparison.Ordinal));
        Assert.Contains("<a href=\"/feed.xml\">The RSS feed</a>", about, StringComparison.Ordinal);
    }

    [Fact]
    public void No_posts_draws_no_block_and_five_is_the_most()
    {
        Assert.Equal(string.Empty, AboutPage.LatestHtml([]));
        Assert.DoesNotContain("latest-writing", AboutPage.Render(Site, null), StringComparison.Ordinal);
        Assert.Equal(5, AboutPage.LatestCount);
        Assert.Equal("Mukesh Murugan says writing the code is one step out of eight.", LatestPostsReader.FirstSentence("Mukesh Murugan says writing the code is one step out of eight. Claude writes most of my code too,\nso here is the proof."));
        Assert.Equal("No stop at all", LatestPostsReader.FirstSentence("No stop at all"));
    }

    [Fact]
    public async Task The_reader_gives_the_newest_first_at_canonical_paths()
    {
        var store = new MemoryBlogStore("in memory, for the test");
        foreach (var post in Enumerable.Range(1, 7).Select(n => Post(n)))
        {
            await store.SaveAsync(post, PostDerivation.Of(TestVocabulary.Starter, post.Title, post.Summary, post.Body), post.PublishedAt, CancellationToken.None);
        }
        var newest = await new LatestPostsReader(new ReadFeedHandler(store)).NewestAsync(5, CancellationToken.None);

        Assert.Equal(["/?view=blog&post=post-07", "/?view=blog&post=post-06", "/?view=blog&post=post-05", "/?view=blog&post=post-04", "/?view=blog&post=post-03"], newest.Select(post => post.Path));
        Assert.All(newest, post => Assert.Equal("One line.", post.Line));
    }
    // #endregion about-latest

    // #region the-ping
    [Fact]
    public async Task A_save_pings_IndexNow_with_the_post_the_blog_the_sitemap_and_the_feed()
    {
        var recorded = new Recorded(HttpStatusCode.OK);
        using var route = OutboundHttp.RouteTo(recorded);
        await new IndexNowPing(new CanonicalSite(Site)).PostSavedAsync("a-new-post", CancellationToken.None);

        var request = Assert.Single(recorded.Asked);
        Assert.Equal((HttpMethod.Post, IndexNowPing.Endpoint), (request.Method, request.RequestUri!.ToString()));
        using var body = JsonDocument.Parse(recorded.Bodies[0]);
        Assert.Equal("theyard.stevenstout.biz", body.RootElement.GetProperty("host").GetString());
        Assert.Equal(IndexNowPing.Key, body.RootElement.GetProperty("key").GetString());
        Assert.Equal($"{Site}/{IndexNowPing.Key}.txt", body.RootElement.GetProperty("keyLocation").GetString());
        Assert.Equal(
            [$"{Site}/?view=blog&post=a-new-post", $"{Site}/?view=blog", $"{Site}/sitemap-blog.xml", $"{Site}/feed.xml"],
            body.RootElement.GetProperty("urlList").EnumerateArray().Select(url => url.GetString()));
        Assert.Equal(IndexNowPing.Key, File.ReadAllText(Path.Combine(Repo.Root(), "public", IndexNowPing.Key + ".txt")).Trim());
    }

    [Fact]
    public async Task A_ping_that_fails_never_fails_the_save()
    {
        using var route = OutboundHttp.RouteTo(new Recorded(HttpStatusCode.OK, fail: true));
        await new IndexNowPing(new CanonicalSite(Site)).PostSavedAsync("a-new-post", CancellationToken.None);

        var ping = new Pings();
        var store = new MemoryBlogStore("in memory, for the test");
        var handler = new SavePostHandler(store, TimeProvider.System, ping: ping);
        Assert.NotNull((await handler.HandleAsync(new SavePostCommand(Post(1)), CancellationToken.None)).Id);
        Assert.Null((await handler.HandleAsync(new SavePostCommand(Post(2) with { Slug = "Not A Slug" }), CancellationToken.None)).Id);
        Assert.Equal(["post-01"], ping.Slugs);
    }

    private sealed class Pings : ISearchPing
    {
        public List<string> Slugs { get; } = [];

        public Task PostSavedAsync(string slug, CancellationToken cancellation)
        {
            Slugs.Add(slug);
            return Task.CompletedTask;
        }
    }

    private sealed class Recorded(HttpStatusCode status, bool fail = false) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Asked { get; } = [];

        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request);
            Bodies.Add(request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken));
            return fail ? throw new HttpRequestException("refused") : new HttpResponseMessage(status);
        }
    }
    // #endregion the-ping
}

/// <summary>The root feed on a host whose store cannot be read: 503, as the sitemap says.</summary>
public sealed class BlogScanUnreadTests(BlogUnkeptTests.UnkeptHost host) : IClassFixture<BlogUnkeptTests.UnkeptHost>
{
    [Fact]
    [Covers("GET", "/feed.xml", 503)]
    public async Task The_root_feed_says_503_and_about_stands_without_the_block()
    {
        var client = host.CreateClient();
        await Problem.Is(await client.GetAsync("/feed.xml"), HttpStatusCode.ServiceUnavailable);
        string about = await client.GetStringAsync("/about");
        Assert.Contains("id=\"why-i-write\"", about, StringComparison.Ordinal);
        Assert.DoesNotContain("latest-writing", about, StringComparison.Ordinal);
    }
}
