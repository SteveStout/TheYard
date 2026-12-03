using TheYard.Application.Features.Blog;

namespace TheYard.Api.Features.Blog;

/// <summary>
/// IndexNow, the open protocol Bing, Yandex, Seznam and Naver read (ADR: Search engines are told about every post, the
/// addendum on the feed and the ping): one POST to api.indexnow.org, which shares it with each of them, carrying the
/// post's canonical address, the blog's, the blog's sitemap and the feed. The key proves the site is ours by a file the
/// site serves at /<key>.txt (public/), so it is not a secret: no account, no spend. Google does not read IndexNow and
/// reads sitemap-blog.xml instead. Wired on production only, so no test and no developer's machine calls out.
/// </summary>
/// <param name="site">The canonical origin the addresses are written against.</param>
public sealed class IndexNowPing(CanonicalSite site) : ISearchPing
{
    /// <summary>The key, which public/&lt;key&gt;.txt holds as its whole text.</summary>
    public const string Key = "a5afbfdcbcf097153f30078d97ef15a7";

    /// <summary>Where the ping goes.</summary>
    public const string Endpoint = "https://api.indexnow.org/indexnow";

    /// <summary>The addresses a saved post's ping names, in the order sent.</summary>
    /// <param name="origin">The canonical origin, with no trailing slash.</param>
    /// <param name="slug">The post.</param>
    public static string[] Addresses(string origin, string slug) =>
        [BlogSitemap.PostAddress(origin, slug), origin + BlogSitemap.BlogPath, origin + "/sitemap-blog.xml", origin + BlogFeed.FeedPath];

    /// <summary>The body IndexNow takes: the host, the key, where the key file is, and the addresses.</summary>
    /// <param name="origin">The canonical origin, with no trailing slash.</param>
    /// <param name="slug">The post.</param>
    public static object Body(string origin, string slug) => new
    {
        host = new Uri(origin).Host,
        key = Key,
        keyLocation = $"{origin}/{Key}.txt",
        urlList = Addresses(origin, slug),
    };

    /// <inheritdoc/>
    public async Task PostSavedAsync(string slug, CancellationToken cancellation)
    {
        try
        {
            using var http = OutboundHttp.Client(TimeSpan.FromSeconds(5));
            using var answer = await http.SendAsync(new HttpRequestMessage(HttpMethod.Post, Endpoint) { Content = JsonContent.Create(Body(site.Origin, slug)) }, cancellation);
        }
        catch (Exception failed) when (failed is HttpRequestException or TaskCanceledException)
        {
            // A ping that fails is lost; the sitemap still lists the post.
        }
    }
}
