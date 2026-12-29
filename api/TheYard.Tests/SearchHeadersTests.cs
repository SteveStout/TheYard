using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TheYard.Tests;

/// <summary>
/// One address for one page (ADR: Search engines are told about every post, the addendum on one address for one page):
/// a page answered on a name that is not the site carries noindex, the main site's and a guest's never do, an address
/// no page has answers 404 with noindex, every door and file keeps its status, and the two addresses the site does not
/// draw (the API reference and the resume's PDF) name themselves as canonical in a Link header.
/// </summary>
public sealed class SearchHeadersTests : IDisposable
{
    private const string Site = "theyard.stevenstout.biz";
    private const string Second = "theyard-cosmos.stevenstout.biz";
    private const string Guest = "theshed.example";

    /// <summary>A webroot of its own holding a page, so the fallback's body can be read; made and deleted with the run, because no fake serves a file.</summary>
    private readonly string _webRoot = Directory.CreateTempSubdirectory("theyard-search-").FullName;

    private readonly WebApplicationFactory<Program> _named;
    private readonly WebApplicationFactory<Program> _unnamed;

    public SearchHeadersTests()
    {
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), "<!doctype html><title>The page the app draws</title><div id=\"root\"></div>");
        _unnamed = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseSetting(WebHostDefaults.WebRootKey, _webRoot));
        _named = _unnamed.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Sites:0:Host", Site);
            builder.UseSetting("Sites:0:Store", "sql");
            builder.UseSetting("Sites:1:Host", Second);
            builder.UseSetting("Sites:1:Store", "cosmos");
            builder.UseSetting("Sites:2:Host", Guest);
            builder.UseSetting("Azure:Resources:PublicSite", $"https://{Site}/");
        });
    }

    public void Dispose()
    {
        _named.Dispose();
        _unnamed.Dispose();
        Directory.Delete(_webRoot, recursive: true);
    }

    private static async Task<HttpResponseMessage> GetAsync(WebApplicationFactory<Program> host, string path, string? name = null, string? accept = null)
    {
        var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (name is not null)
        {
            request.Headers.Add("X-Yard-Host", name);
        }
        if (accept is not null)
        {
            request.Headers.Accept.ParseAdd(accept);
        }
        return await client.SendAsync(request);
    }

    private static string? Robots(HttpResponseMessage answer) =>
        answer.Headers.TryGetValues("X-Robots-Tag", out var values) ? string.Join(",", values) : null;

    // #region the-rule
    private static HttpContext Arriving(string? host, string? said = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Host = new HostString(host ?? "app-theyard-one.azurewebsites.net");
        if (said is not null)
        {
            context.Request.Headers["X-Yard-Host"] = said;
        }
        return context;
    }

    [Fact]
    public void Only_a_name_that_is_not_the_site_is_kept_out_of_the_index()
    {
        var hosts = new SiteHosts([new Site(Site, "sql"), new Site(Second, "cosmos"), new Site(Guest, null)]);
        var canonical = new CanonicalSite($"https://{Site}");

        Assert.True(SearchHeaders.KeptOutOfTheIndex(hosts, canonical, Arriving(null)));
        Assert.True(SearchHeaders.KeptOutOfTheIndex(hosts, canonical, Arriving(null, "made-up.example")));
        Assert.True(SearchHeaders.KeptOutOfTheIndex(hosts, canonical, Arriving(null, Second)));
        Assert.False(SearchHeaders.KeptOutOfTheIndex(hosts, canonical, Arriving(null, Site)));
        Assert.False(SearchHeaders.KeptOutOfTheIndex(hosts, canonical, Arriving(Site)));
        // The Shed arrives by its Host header with no X-Yard-Host: a configured name, listed as it is.
        Assert.False(SearchHeaders.KeptOutOfTheIndex(hosts, canonical, Arriving(Guest)));
        // A test host and a developer's machine have no names, and nothing is ever marked there.
        Assert.False(SearchHeaders.KeptOutOfTheIndex(SiteHosts.None, canonical, Arriving(null)));
        // With no canonical origin configured, no Yard name can be told apart from the site, so none is marked.
        Assert.False(SearchHeaders.KeptOutOfTheIndex(hosts, new CanonicalSite(""), Arriving(null, Second)));
    }
    // #endregion the-rule

    // #region on-the-host
    [Fact]
    public async Task A_page_on_the_web_app_s_own_address_carries_noindex_and_the_main_site_s_does_not()
    {
        using var bare = await GetAsync(_named, "/about");
        using var main = await GetAsync(_named, "/about", Site);
        using var second = await GetAsync(_named, "/about", Second);
        using var unnamed = await GetAsync(_unnamed, "/about");

        Assert.Equal(HttpStatusCode.OK, bare.StatusCode);
        Assert.Equal("noindex", Robots(bare));
        Assert.Null(Robots(main));
        Assert.Equal("noindex", Robots(second));
        Assert.Null(Robots(unnamed));
    }

    [Fact]
    public async Task An_answer_that_is_not_a_page_never_carries_the_robots_header()
    {
        foreach (string path in new[] { "/api/version", "/llms.txt", "/feed.xml", "/sitemap-blog.xml", "/sitemap.xml", "/healthz" })
        {
            using var answer = await GetAsync(_named, path);
            Assert.True(Robots(answer) is null, $"{path} carries a robots header");
        }
    }

    [Fact]
    public async Task An_address_no_page_has_answers_404_with_noindex_and_the_page_the_app_draws()
    {
        foreach (string path in new[] { "/no-such-page-xyz", "/blog/no-such-post/deeper", "/a/b/c", "/api/no-such-route" })
        {
            using var answer = await GetAsync(_unnamed, path);
            Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
            Assert.Equal("noindex", Robots(answer));
            Assert.Equal("text/html", answer.Content.Headers.ContentType?.MediaType);
            Assert.Contains("The page the app draws", await answer.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
        // An address that looks like a file is still a bare 404, never the page dressed as a script.
        using var file = await GetAsync(_unnamed, "/assets/index-doesnotexist.js");
        Assert.Equal(HttpStatusCode.NotFound, file.StatusCode);
        Assert.DoesNotContain("The page the app draws", await file.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        // The page itself is a file and answers 200 at "/", with no robots header on a host with no names.
        using var home = await GetAsync(_unnamed, "/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.Null(Robots(home));
    }

    [Fact]
    public async Task The_blog_and_a_post_at_their_paths_answer_the_page_and_the_pictures_stay_the_api_s()
    {
        foreach (string path in new[] { "/blog", "/blog/", "/blog/cqrs-for-beginners", "/blog/cqrs-for-beginners?slide=3&r=zj5zah" })
        {
            using var answer = await GetAsync(_unnamed, path);
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            Assert.Null(Robots(answer));
            Assert.Contains("The page the app draws", await answer.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
        // A segment that is not a slug is no page, and a picture's address is the picture route's, never the page.
        using var notASlug = await GetAsync(_unnamed, "/blog/Not_A_Slug");
        Assert.Equal(HttpStatusCode.NotFound, notASlug.StatusCode);
        Assert.Equal("noindex", Robots(notASlug));
        using var picture = await GetAsync(_unnamed, "/blog/images/0123456789abcdef.png");
        Assert.Equal(HttpStatusCode.NotFound, picture.StatusCode);
        Assert.Equal("application/problem+json", picture.Content.Headers.ContentType?.MediaType);
    }

    [Theory]
    [InlineData("/about", HttpStatusCode.OK)]
    [InlineData("/review", HttpStatusCode.MovedPermanently)]
    [InlineData("/recommendations", HttpStatusCode.MovedPermanently)]
    [InlineData("/sitemap-blog.xml", HttpStatusCode.OK)]
    [InlineData("/sitemap.xml", HttpStatusCode.OK)]
    [InlineData("/llms.txt", HttpStatusCode.OK)]
    [InlineData("/feed.xml", HttpStatusCode.OK)]
    [InlineData("/rss.xml", HttpStatusCode.MovedPermanently)]
    [InlineData("/blog/images/not-a-name.webp", HttpStatusCode.NotFound)]
    [InlineData("/api/version", HttpStatusCode.OK)]
    public async Task Every_door_and_file_keeps_its_status(string path, HttpStatusCode status)
    {
        using var answer = await GetAsync(_named, path, Site);

        Assert.Equal(status, answer.StatusCode);
        Assert.Null(Robots(answer));
    }

    [Fact]
    public async Task The_resume_s_pdf_names_its_own_address_as_canonical_whatever_door_opened_it()
    {
        foreach (string path in new[] { "/resume?pdf=1", "/resume?pdf=1&src=linkedin", "/resume" })
        {
            using var answer = await GetAsync(_named, path, Site);
            Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
            Assert.Equal($"<https://{Site}{ResumeDoor.PdfAddress}>; rel=\"canonical\"", string.Join(",", answer.Headers.GetValues("Link")));
        }
        // A browser sent on to the review route is a redirect, and names nothing.
        using var browser = await GetAsync(_named, "/resume", Site, "text/html");
        Assert.Equal(HttpStatusCode.Found, browser.StatusCode);
        Assert.False(browser.Headers.Contains("Link"));
    }

    [Fact]
    public async Task The_api_reference_names_the_address_that_answers_200_as_its_canonical()
    {
        using var page = await GetAsync(_named, SearchHeaders.ReferencePage, Site);
        using var door = await GetAsync(_named, "/api/reference", Site);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal($"<https://{Site}/api/reference/>; rel=\"canonical\"", string.Join(",", page.Headers.GetValues("Link")));
        Assert.Equal(HttpStatusCode.Found, door.StatusCode);
        Assert.False(door.Headers.Contains("Link"));
    }
    // #endregion on-the-host
}
