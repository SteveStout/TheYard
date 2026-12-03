using System.Text.RegularExpressions;
using TheYard.Application.Features.Blog;

namespace TheYard.Api.Features.Blog;

/// <summary>
/// The newest posts for a server-drawn page (ILatestPosts), read from the store per request through the feed's own
/// query, the same read sitemap-blog.xml and llms.txt make, so a post saved by the operator is on /about at once.
/// </summary>
/// <param name="handler">The feed's handler.</param>
public sealed partial class LatestPostsReader(ReadFeedHandler handler) : ILatestPosts
{
    /// <inheritdoc/>
    public async Task<IReadOnlyList<LatestPost>> NewestAsync(int count, CancellationToken cancellation)
    {
        var (posts, _) = await handler.HandleAsync(new ReadFeedQuery(), cancellation);
        return [.. posts.DistinctBy(post => post.Slug, StringComparer.Ordinal).OrderByDescending(post => post.PublishedAt).Take(count)
            .Select(post => new LatestPost(post.Title, BlogSitemap.PostAddress(string.Empty, post.Slug), post.PublishedAt, FirstSentence(post.Summary)))];
    }

    /// <summary>A summary's first sentence, on one line: the one line a list shows under the title.</summary>
    /// <param name="summary">The post's summary.</param>
    public static string FirstSentence(string summary)
    {
        string line = Spaces().Replace(summary, " ").Trim();
        Match first = Sentence().Match(line);
        return first.Success ? first.Groups[1].Value : line;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(.+?[.!?])(?:\s|$)")]
    private static partial Regex Sentence();
}
