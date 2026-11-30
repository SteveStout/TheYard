using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TheYard.Application.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// LinkedIn posting's routes through the host (ADR: LinkedIn posting through the self-serve API): every status each
/// route declares, the key on every write, no-store on the connect routes, the limiter on the public two, and the
/// whole connect from the card's button to the card's result. Memory stores and a scripted LinkedIn; no real one.
/// </summary>
public sealed class LinkedInRoutesTests
{
    private const string Key = BlogEndpointsTests.KeyedHost.Key;
    private const string Root = "/api/admin/blog/posts/" + LinkedInKit.Slug + "/linkedin";

    /// <summary>A host over one kit: its stores, its scripted LinkedIn and its clock in place of the real ones.</summary>
    private sealed class Host(LinkedInKit kit) : WebApplicationFactory<Program>
    {
        public LinkedInKit Kit => kit;

        protected override void ConfigureWebHost(Microsoft.AspNetCore.Hosting.IWebHostBuilder builder)
        {
            builder.UseSetting("Admin:Key", Key);
            builder.UseSetting("Cosmos:AccountEndpoint", "");
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IBlogStore>(kit.Blog);
                services.AddSingleton<IBlogImageReader>(kit.Files);
                services.AddSingleton<IBlogImageWriter>(kit.Files);
                services.AddSingleton<ILinkedInStore>(kit.Store);
                services.AddSingleton<ILinkedInReader>(kit.Store);
                services.AddSingleton<ILinkedInClient>(kit.LinkedIn);
                services.AddSingleton(kit.Tools);
            });
        }

        public HttpClient Client() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

        public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, HttpContent? body = null, string? key = Key, string? cookie = null)
        {
            using var request = new HttpRequestMessage(method, path) { Content = body };
            if (key is not null)
            {
                request.Headers.Add(AdminKey.HeaderName, key);
            }
            if (cookie is not null)
            {
                request.Headers.Add("Cookie", cookie);
            }
            return await Client().SendAsync(request);
        }
    }

    private static Host Make(Action<LinkedInKit>? arrange = null, bool setUp = true, bool ready = true, string origin = "")
    {
        var kit = new LinkedInKit(setUp, ready, origin: origin);
        arrange?.Invoke(kit);
        return new Host(kit);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage answer) =>
        JsonDocument.Parse(await answer.Content.ReadAsStringAsync()).RootElement.Clone();

    private static HttpContent Parts(string feed = "Feed (text) #DevOps") =>
        JsonContent.Create(new { feed_text = feed, first_comment = "The first comment.", document_title = "A title", tags_people = false });

    private static HttpContent Pdf(byte[]? bytes = null, string type = "application/pdf")
    {
        var content = new ByteArrayContent(bytes ?? LinkedInKit.Pdf());
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(type);
        return content;
    }

    [Fact]
    [Covers("GET", "/api/linkedin/status", 200)]
    [Covers("GET", "/api/linkedin/reminder.ics", 404)]
    [Covers("GET", "/api/admin/linkedin/connect", 401)]
    [Covers("GET", "/api/admin/linkedin/connect", 409)]
    [Covers("GET", "/api/linkedin/connect", 302)]
    [Covers("GET", "/api/linkedin/callback", 302)]
    public async Task Before_the_hookup_every_route_says_not_set_up_and_nothing_throws()
    {
        using var host = Make(setUp: false);
        using var status = await host.Client().GetAsync("/api/linkedin/status");
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        var json = await Json(status);
        Assert.Equal(("not_set_up", "info"), (json.GetProperty("state").GetString(), json.GetProperty("tone").GetString()));
        Assert.Equal(10, json.GetProperty("facts").GetArrayLength());
        Assert.Equal(("Posts go out by", "The browser"), (json.GetProperty("facts")[0].GetProperty("reading").GetString(), json.GetProperty("facts")[0].GetProperty("now").GetString()));
        Assert.Equal("2026-11", json.GetProperty("api_version").GetString());

        using var ics = await host.Client().GetAsync("/api/linkedin/reminder.ics");
        Assert.Equal(HttpStatusCode.NotFound, ics.StatusCode);
        Assert.Equal("no-store", ics.Headers.CacheControl?.ToString());
        using var locked = await host.SendAsync(HttpMethod.Get, "/api/admin/linkedin/connect", key: null);
        Assert.Equal(HttpStatusCode.Unauthorized, locked.StatusCode);
        using var refused = await host.SendAsync(HttpMethod.Get, "/api/admin/linkedin/connect");
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("not set up", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using var reconnect = await host.Client().GetAsync("/api/linkedin/connect");
        Assert.Equal(HttpStatusCode.Found, reconnect.StatusCode);
        Assert.Equal("/?view=admin&card=linkedin&linkedin=error&reason=not_set_up", reconnect.Headers.Location!.OriginalString);
        Assert.Equal("no-store", reconnect.Headers.CacheControl?.ToString());
        using var callback = await host.Client().GetAsync("/api/linkedin/callback?code=x&state=y");
        Assert.Equal(HttpStatusCode.Found, callback.StatusCode);
        Assert.EndsWith("reason=not_set_up", callback.Headers.Location!.OriginalString, StringComparison.Ordinal);
        Assert.Empty(host.Kit.LinkedIn.Calls);
    }

    [Fact]
    [Covers("GET", "/api/admin/linkedin/connect", 200)]
    [Covers("GET", "/api/linkedin/reminder.ics", 200)]
    public async Task The_card_s_button_connects_and_the_callback_comes_back_to_the_card_connected()
    {
        using var host = Make();
        using var start = await host.SendAsync(HttpMethod.Get, "/api/admin/linkedin/connect");
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        Assert.Equal("no-store", start.Headers.CacheControl?.ToString());
        string setCookie = start.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("__Host-li-state=", StringComparison.Ordinal));
        Assert.StartsWith("__Host-li-state=", setCookie, StringComparison.Ordinal);
        Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", setCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", setCookie, StringComparison.OrdinalIgnoreCase);
        string authorize = (await Json(start)).GetProperty("authorize_url").GetString()!;
        string state = authorize.Split('&').Single(p => p.StartsWith("state=", StringComparison.Ordinal))["state=".Length..];

        using var back = await host.SendAsync(HttpMethod.Get, "/api/linkedin/callback?code=the-code&state=" + state, key: null, cookie: setCookie.Split(';')[0]);
        Assert.Equal(HttpStatusCode.Found, back.StatusCode);
        Assert.Equal("/?view=admin&card=linkedin&linkedin=ok", back.Headers.Location!.OriginalString);
        var status = await Json(await host.Client().GetAsync("/api/linkedin/status"));
        Assert.Equal(("connected", "Connected. 60 days left.", "Steven W. Stout"), (status.GetProperty("state").GetString(), status.GetProperty("line").GetString(), status.GetProperty("owner_name").GetString()));
        Assert.DoesNotContain("the-test-token", status.GetRawText(), StringComparison.Ordinal);
        Assert.DoesNotContain("sub-steve", status.GetRawText(), StringComparison.Ordinal);

        using var ics = await host.Client().GetAsync("/api/linkedin/reminder.ics");
        Assert.Equal(HttpStatusCode.OK, ics.StatusCode);
        Assert.Equal("text/calendar", ics.Content.Headers.ContentType?.MediaType);
        Assert.Contains("SUMMARY:Reconnect LinkedIn posting (one tap)", await ics.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_keyed_connect_reads_the_name_the_edge_says_the_visitor_typed()
    {
        // Behind the edge the Host header is the web app's own address; the visitor's name is in X-Yard-Host.
        using var host = Make(origin: "https://theyard.stevenstout.biz");
        using var site = host.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Sites:0:Host", "theyard.stevenstout.biz");
            builder.UseSetting("Sites:0:Store", "sql");
            builder.UseSetting("Sites:1:Host", "theyard-cosmos.stevenstout.biz");
            builder.UseSetting("Sites:1:Store", "cosmos");
        });
        var client = site.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        async Task<HttpResponseMessage> Connect(string name)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/linkedin/connect");
            request.Headers.Add(AdminKey.HeaderName, Key);
            request.Headers.Add("X-Yard-Host", name);
            return await client.SendAsync(request);
        }
        using var canonical = await Connect("theyard.stevenstout.biz");
        Assert.Equal(HttpStatusCode.OK, canonical.StatusCode);
        Assert.StartsWith("https://www.linkedin.com/oauth/v2/authorization?", (await Json(canonical)).GetProperty("authorize_url").GetString(), StringComparison.Ordinal);
        using var other = await Connect("theyard-cosmos.stevenstout.biz");
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);
        Assert.Contains("Connect from https://theyard.stevenstout.biz.", await other.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    [Covers("GET", "/api/linkedin/connect", 429)]
    [Covers("GET", "/api/linkedin/callback", 429)]
    public async Task The_public_link_and_its_callback_take_ten_a_minute_from_one_address()
    {
        using var host = Make();
        var answers = new List<HttpStatusCode>();
        for (int i = 0; i < 11; i++)
        {
            using var answer = await host.Client().GetAsync(i % 2 == 0 ? "/api/linkedin/connect" : "/api/linkedin/callback?state=x");
            answers.Add(answer.StatusCode);
        }
        Assert.Equal(10, answers.Count(s => s == HttpStatusCode.Found));
        Assert.Equal(HttpStatusCode.TooManyRequests, answers[^1]);
        using var callback = await host.Client().GetAsync("/api/linkedin/callback?state=x");
        Assert.Equal(429, (int)callback.StatusCode);
        Assert.Contains("Wait a minute", await callback.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin", 200)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin", 400)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin", 401)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin", 404)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/carousel", 200)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/carousel", 400)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/carousel", 401)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/carousel", 404)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/dryrun", 200)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/dryrun", 401)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/dryrun", 404)]
    public async Task A_chat_saves_the_parts_and_the_carousel_and_reads_the_dry_run_before_any_secret()
    {
        using var host = Make(kit => kit.PostAsync().GetAwaiter().GetResult(), setUp: false);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsync(HttpMethod.Post, Root, Parts(), key: "wrong")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await host.SendAsync(HttpMethod.Post, Root, new StringContent("not json"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.SendAsync(HttpMethod.Post, "/api/admin/blog/posts/no-such-post/linkedin", Parts())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.SendAsync(HttpMethod.Post, Root + "/dryrun")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.SendAsync(HttpMethod.Post, Root, Parts())).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsync(HttpMethod.Post, Root + "/carousel", Pdf(), key: null)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await host.SendAsync(HttpMethod.Post, Root + "/carousel", Pdf("GIF89a"u8.ToArray()))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await host.SendAsync(HttpMethod.Post, Root + "/carousel", Pdf(type: "image/png"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.SendAsync(HttpMethod.Post, "/api/admin/blog/posts/no-such-post/linkedin/carousel", Pdf())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.SendAsync(HttpMethod.Post, Root + "/carousel", Pdf())).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsync(HttpMethod.Post, Root + "/dryrun", key: null)).StatusCode);
        using var dry = await host.SendAsync(HttpMethod.Post, Root + "/dryrun");
        Assert.Equal(HttpStatusCode.OK, dry.StatusCode);
        var run = await Json(dry);
        Assert.Equal(@"Feed \(text\) {hashtag|\#|DevOps}", run.GetProperty("commentary").GetString());
        Assert.Equal(("The first comment.", "A title", 5), (run.GetProperty("comment_text").GetString(), run.GetProperty("document_title").GetString(), run.GetProperty("pages").GetInt32()));
        Assert.Equal("not_set_up", run.GetProperty("refusals")[0].GetProperty("reason").GetString());
        Assert.Matches("^[0-9a-f]{64}$", run.GetProperty("body_hash").GetString());
        Assert.Empty(host.Kit.LinkedIn.Calls);
    }

    [Fact]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/publish", 200)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/publish", 401)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/publish", 404)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/publish", 409)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin", 409)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/carousel", 409)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/settle", 200)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/settle", 400)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/settle", 401)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/settle", 404)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/settle", 409)]
    public async Task Publish_goes_only_with_the_dry_run_s_hash_and_settle_records_what_a_chat_saw()
    {
        using var host = Make(kit =>
        {
            kit.ConnectAsync().GetAwaiter().GetResult();
            kit.DraftAsync().GetAwaiter().GetResult();
            kit.LinkedIn.Comments["rest"] = new(null, 0, Unknown: true);
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsync(HttpMethod.Post, Root + "/publish", JsonContent.Create(new { body_hash = "x" }), key: null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.SendAsync(HttpMethod.Post, "/api/admin/blog/posts/no-such-post/linkedin/publish", JsonContent.Create(new { body_hash = "x" }))).StatusCode);
        using var stale = await host.SendAsync(HttpMethod.Post, Root + "/publish", JsonContent.Create(new { body_hash = "not-the-dry-run" }));
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);
        Assert.Equal("changed_since_dry_run", (await Json(stale)).GetProperty("reason").GetString());
        Assert.Empty(host.Kit.LinkedIn.Calls);

        string hash = (await Json(await host.SendAsync(HttpMethod.Post, Root + "/dryrun"))).GetProperty("body_hash").GetString()!;
        using var published = await host.SendAsync(HttpMethod.Post, Root + "/publish", JsonContent.Create(new { body_hash = hash }));
        Assert.Equal(HttpStatusCode.OK, published.StatusCode);
        var done = await Json(published);
        Assert.Equal(("https://www.linkedin.com/feed/update/urn:li:share:7600000000000000001/", "unknown"), (done.GetProperty("url").GetString(), done.GetProperty("comment").GetString()));
        Assert.Equal(HttpStatusCode.Conflict, (await host.SendAsync(HttpMethod.Post, Root, Parts())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await host.SendAsync(HttpMethod.Post, Root + "/carousel", Pdf())).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await host.SendAsync(HttpMethod.Post, Root + "/settle", JsonContent.Create(new { outcome = "comment_added" }), key: null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await host.SendAsync(HttpMethod.Post, "/api/admin/blog/posts/no-such-post/linkedin/settle", JsonContent.Create(new { outcome = "comment_added" }))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await host.SendAsync(HttpMethod.Post, Root + "/settle", JsonContent.Create(new { outcome = "maybe" }))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await host.SendAsync(HttpMethod.Post, Root + "/settle", JsonContent.Create(new { outcome = "not_posted" }))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await host.SendAsync(HttpMethod.Post, Root + "/settle", JsonContent.Create(new { outcome = "comment_added" }))).StatusCode);
        Assert.Single(host.Kit.LinkedIn.Calls, c => c == "post");
    }

    [Fact]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin", 503)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/carousel", 503)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/dryrun", 503)]
    [Covers("POST", "/api/admin/blog/posts/{slug}/linkedin/publish", 503)]
    public async Task Before_the_schema_is_published_the_writes_say_so_and_the_status_reads_not_set_up()
    {
        using var host = Make(kit => kit.PostAsync().GetAwaiter().GetResult(), ready: false);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await host.SendAsync(HttpMethod.Post, Root, Parts())).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await host.SendAsync(HttpMethod.Post, Root + "/carousel", Pdf())).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await host.SendAsync(HttpMethod.Post, Root + "/dryrun")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await host.SendAsync(HttpMethod.Post, Root + "/publish", JsonContent.Create(new { body_hash = "x" }))).StatusCode);
        Assert.Equal("not_set_up", (await Json(await host.Client().GetAsync("/api/linkedin/status"))).GetProperty("state").GetString());
    }
}
