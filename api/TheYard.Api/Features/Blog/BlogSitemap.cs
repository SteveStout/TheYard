using System.Globalization;
using System.Xml.Linq;
using TheYard.Application.Features.Blog;

namespace TheYard.Api.Features.Blog;

/// <summary>
/// The blog's own sitemap at /sitemap-blog.xml (ADR: Search engines are told about every post): the blog's address and
/// every published post at its canonical address, each with the day it was published, read from the store at request
/// time, so a post saved by the operator is listed with no commit. A root path because a sitemap may list only the
/// addresses at or under its own; robots.txt names it beside the static sitemap of the documents. /sitemap.xml is that
/// static sitemap as the build stamped it with the same entries added after its own, so the sitemap a search engine reads
/// first lists every post too, and still answers with the documents when the store cannot be read.
/// </summary>
public static class BlogSitemap
{
    /// <summary>The blog's own address, every post (ADR: Posts live at /blog/slug).</summary>
    public const string BlogPath = "/blog";

    private static readonly XNamespace Urls = "http://www.sitemaps.org/schemas/sitemap/0.9";

    /// <summary>Maps the sitemap's route.</summary>
    public static IEndpointRouteBuilder MapBlogSitemap(this IEndpointRouteBuilder app)
    {
        // #region blog-sitemap
        app.MapGet("/sitemap-blog.xml", Sitemap)
            .WithName("GetBlogSitemap").WithTags("Blog")
            .WithSummary("The blog's address and every published post at its canonical address, as a sitemap")
            .Produces<string>(StatusCodes.Status200OK, "application/xml")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        // #endregion blog-sitemap
        // #region main-sitemap
        app.MapGet(ResponseKeeping.SitemapPath, MainSitemap)
            .WithName("GetSitemap").WithTags("Blog")
            .WithSummary("The documents' sitemap as built, with the blog's address and every published post added after them")
            .Produces<string>(StatusCodes.Status200OK, "application/xml");
        // #endregion main-sitemap
        return app;
    }

    private static async Task<IResult> MainSitemap(HostPaths paths, CanonicalSite site, ReadFeedHandler handler, CancellationToken cancellation)
    {
        string documents = await File.ReadAllTextAsync(paths.DocumentsSitemapPath, cancellation);
        var (posts, unavailable) = await handler.HandleAsync(new ReadFeedQuery(), cancellation);
        return Results.Text(Merge(documents, unavailable is null ? posts : null, site.Origin), "application/xml; charset=utf-8");
    }

    private static async Task<IResult> Sitemap(CanonicalSite site, ReadFeedHandler handler, CancellationToken cancellation)
    {
        var (posts, unavailable) = await handler.HandleAsync(new ReadFeedQuery(), cancellation);
        return unavailable is { } reason
            ? Results.Problem(detail: reason, statusCode: 503, title: "The blog cannot be read now")
            : Results.Text(Write(posts, site.Origin), "application/xml; charset=utf-8");
    }

    /// <summary>A post's canonical address, as the page's head names it: the slug escaped as a path segment under the blog, never a tagged code.</summary>
    /// <param name="site">The canonical origin, with no trailing slash.</param>
    /// <param name="slug">The post's slug.</param>
    public static string PostAddress(string site, string slug) => $"{site}{BlogPath}/{Uri.EscapeDataString(slug)}";

    /// <summary>The sitemap's text: the blog first, dated by its newest post, then each post once, in the order given.</summary>
    /// <param name="posts">The published posts, newest first.</param>
    /// <param name="site">The canonical origin, with no trailing slash.</param>
    public static string Write(IReadOnlyList<BlogPost> posts, string site)
    {
        var set = new XElement(Urls + "urlset");
        set.Add(Entries(posts, site));
        return Text(new XDocument(set));
    }

    /// <summary>The main sitemap: the documents' entries as they are, then the blog's entries that they do not already list.</summary>
    /// <param name="documents">public/sitemap.xml as the build stamped it.</param>
    /// <param name="posts">The published posts, newest first; null when the store could not be read, which adds nothing.</param>
    /// <param name="site">The canonical origin, with no trailing slash.</param>
    public static string Merge(string documents, IReadOnlyList<BlogPost>? posts, string site)
    {
        var sitemap = XDocument.Parse(documents);
        if (posts is not null)
        {
            var listed = sitemap.Descendants(Urls + "loc").Select(loc => loc.Value.Trim()).ToHashSet(StringComparer.Ordinal);
            sitemap.Root!.Add(Entries(posts, site).Where(entry => listed.Add(entry.Element(Urls + "loc")!.Value)));
        }
        return Text(sitemap);
    }

    private static IEnumerable<XElement> Entries(IReadOnlyList<BlogPost> posts, string site)
    {
        static string Day(DateTimeOffset at) => at.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var blog = new XElement(Urls + "url", new XElement(Urls + "loc", site + BlogPath));
        if (posts.Count > 0)
        {
            blog.Add(new XElement(Urls + "lastmod", Day(posts.Max(post => post.PublishedAt))));
        }
        yield return blog;
        foreach (var post in posts.DistinctBy(post => post.Slug, StringComparer.Ordinal))
        {
            yield return new XElement(Urls + "url", new XElement(Urls + "loc", PostAddress(site, post.Slug)), new XElement(Urls + "lastmod", Day(post.PublishedAt)));
        }
    }

    private static string Text(XDocument sitemap) => new XDeclaration("1.0", "UTF-8", null) + "\n" + string.Concat(sitemap.Nodes().Select(node => node.ToString() + "\n")).TrimEnd('\n');
}
