using System.Globalization;
using System.Xml.Linq;
using TheYard.Application.Features.Blog;

namespace TheYard.Api.Features.Blog;

/// <summary>
/// The blog as an RSS 2.0 feed (ADR: Every LinkedIn post is also a blog post): every published post,
/// newest first, each with its address on the blog, its date and its two-line summary, so a reader can
/// follow the blog without LinkedIn. Read by its own query, the feed's handler, over the same store the page reads.
/// The feed readers and crawlers look for sits at the root, /feed.xml (ADR: Search engines are told about every post,
/// the addendum on the feed and the ping): the newest twenty at their canonical addresses, read per request like
/// sitemap-blog.xml, and /rss.xml answers 301 to it. Every page's head names it.
/// </summary>
public static class BlogFeed
{
    /// <summary>The root feed's address.</summary>
    public const string FeedPath = "/feed.xml";

    /// <summary>How many posts the root feed carries, newest first.</summary>
    public const int Newest = 20;

    /// <summary>The feed's name, as every page's head and the feed's channel give it.</summary>
    public const string Name = "Steven Stout's blog";


    /// <summary>Maps the feed's routes.</summary>
    public static IEndpointRouteBuilder MapBlogFeed(this IEndpointRouteBuilder app)
    {
        // #region blog-feed
        app.MapGet("/api/blog/rss.xml", Feed)
            .WithName("GetBlogFeed").WithTags("Blog")
            .WithSummary("Every published post as an RSS 2.0 feed, newest first")
            .Produces<string>(StatusCodes.Status200OK, "application/rss+xml")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        app.MapGet(FeedPath, RootFeed)
            .WithName("GetRootFeed").WithTags("Blog")
            .WithSummary("The newest twenty posts at their canonical addresses, as an RSS 2.0 feed")
            .Produces<string>(StatusCodes.Status200OK, "application/rss+xml")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        app.MapGet("/rss.xml", RssMoved)
            .WithName("GetRssMoved").WithTags("Blog")
            .WithSummary("Moved for good to /feed.xml")
            .Produces(StatusCodes.Status301MovedPermanently);
        // #endregion blog-feed
        return app;
    }

    private static IResult RssMoved() => Results.Redirect(FeedPath, permanent: true);

    private static async Task<IResult> RootFeed(CanonicalSite site, ReadFeedHandler handler, CancellationToken cancellation)
    {
        var (posts, unavailable) = await handler.HandleAsync(new ReadFeedQuery(), cancellation);
        return unavailable is { } reason
            ? Results.Problem(detail: reason, statusCode: 503, title: "The blog cannot be read now")
            : Results.Text(Canonical(posts, site.Origin), "application/rss+xml; charset=utf-8");
    }

    /// <summary>The root feed's text: the newest twenty posts, each once, at its canonical address.</summary>
    /// <param name="posts">The published posts, newest first.</param>
    /// <param name="site">The canonical origin, with no trailing slash.</param>
    public static string Canonical(IReadOnlyList<BlogPost> posts, string site) =>
        Write([.. posts.DistinctBy(post => post.Slug, StringComparer.Ordinal).OrderByDescending(post => post.PublishedAt).Take(Newest)], site, Name, slug => BlogSitemap.PostAddress(site, slug));

    private static async Task<IResult> Feed(HttpContext http, SiteHosts hosts, ReadFeedHandler handler, CancellationToken cancellation)
    {
        var (posts, unavailable) = await handler.HandleAsync(new ReadFeedQuery(), cancellation);
        return unavailable is { } reason
            ? Results.Problem(detail: reason, statusCode: 503, title: "The blog cannot be read now")
            : Results.Text(Write(posts, hosts.LinkOrigin(http)), "application/rss+xml; charset=utf-8");
    }

    /// <summary>The feed's text for these posts, in the order given.</summary>
    /// <param name="posts">The posts, newest first.</param>
    /// <param name="site">The origin the links point at: the Yard site the request arrived on.</param>
    public static string Write(IReadOnlyList<BlogPost> posts, string site) =>
        Write(posts, site, "TheYard blog, Steven Stout", slug => BlogSitemap.PostAddress(site, slug));

    private static string Write(IReadOnlyList<BlogPost> posts, string site, string title, Func<string, string> address)
    {
        var channel = new XElement(
            "channel",
            new XElement("title", title),
            new XElement("link", site + BlogSitemap.BlogPath),
            new XElement("description", "Every LinkedIn post Steven Stout publishes, kept in full with the code it talks about."),
            new XElement("language", "en-us"));
        foreach (var post in posts)
        {
            string link = address(post.Slug);
            channel.Add(new XElement(
                "item",
                new XElement("title", post.Title),
                new XElement("link", link),
                new XElement("guid", new XAttribute("isPermaLink", "true"), link),
                new XElement("pubDate", post.PublishedAt.ToUniversalTime().ToString("r", CultureInfo.InvariantCulture)),
                new XElement("description", post.Summary),
                post.Tags.Select(tag => new XElement("category", tag))));
        }
        var feed = new XDocument(new XDeclaration("1.0", "utf-8", null), new XElement("rss", new XAttribute("version", "2.0"), channel));
        return feed.Declaration + "\n" + feed.Root!.ToString();
    }
}
