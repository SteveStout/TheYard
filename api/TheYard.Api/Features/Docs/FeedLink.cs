using System.Net;

namespace TheYard.Api.Features.Docs;

/// <summary>The blog's root feed as every page's head names it; the Blog slice serves it at the same path (BlogFeed.FeedPath).</summary>
public static class FeedLink
{
    /// <summary>The feed's address on the site.</summary>
    public const string Path = "/feed.xml";

    /// <summary>The feed's name.</summary>
    public const string Title = "Steven Stout's blog";

    /// <summary>The head line a reader or crawler finds the feed by, against the canonical origin.</summary>
    /// <param name="origin">The canonical origin, with no trailing slash.</param>
    public static string Html(string origin) =>
        $"<link rel=\"alternate\" type=\"application/rss+xml\" title=\"{WebUtility.HtmlEncode(Title)}\" href=\"{WebUtility.HtmlEncode(origin + Path)}\">";
}
