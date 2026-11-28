// The parts of a list page both stores shape the same way once they have their counts: the page cut from the
// places in order, and the three rows of chips with their labels read from the vocabulary. The relational store counts in SQL and the
// memory store in LINQ; what the counts become is written once, here, so the two answers cannot drift apart.
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>Cuts a page from places in order, and labels the chips.</summary>
public static class BlogListShape
{
    /// <summary>The places after the cursor, a page of them, and the cursor of the next page when more follow.</summary>
    /// <param name="places">The places of every post that matches, in any order.</param>
    /// <param name="after">The previous page's last place; null for the first page.</param>
    public static (IReadOnlyList<BlogCursor> Page, string? Next) Page(IEnumerable<BlogCursor> places, BlogCursor? after)
    {
        var rest = BlogListRules.Ordered(places).Where(place => after is null || BlogListRules.After(place, after)).Take(BlogListRules.PageSize + 1).ToList();
        return Cut(rest);
    }

    /// <summary>A page from places already in order and already after the cursor, with one more read when there is one.</summary>
    /// <param name="rest">At most a page and one more.</param>
    public static (IReadOnlyList<BlogCursor> Page, string? Next) Cut(IReadOnlyList<BlogCursor> rest)
    {
        var page = rest.Take(BlogListRules.PageSize).ToList();
        return (page, rest.Count > BlogListRules.PageSize ? BlogListRules.Write(page[^1]) : null);
    }

    /// <summary>Every topic in the chips' order with its count.</summary>
    /// <param name="vocabulary">The tags.</param>
    /// <param name="counts">How many matching posts have each topic.</param>
    public static IReadOnlyList<BlogFacet> Topics(BlogVocabulary vocabulary, IReadOnlyDictionary<string, int> counts) =>
        [.. vocabulary.Topics.Select(t => new BlogFacet(t.Key, t.Label, counts.GetValueOrDefault(t.Key)))];

    /// <summary>The keywords some published post has, most posts first, each with its count among the matching posts.</summary>
    /// <param name="vocabulary">The tags.</param>
    /// <param name="havingAll">How many published posts have each keyword.</param>
    /// <param name="counts">How many matching posts have each keyword.</param>
    public static IReadOnlyList<BlogFacet> Keywords(BlogVocabulary vocabulary, IReadOnlyDictionary<string, int> havingAll, IReadOnlyDictionary<string, int> counts) =>
        [.. BlogListRules.KeywordChips(vocabulary, havingAll).Select(k => new BlogFacet(k.Key, k.Label, counts.GetValueOrDefault(k.Key)))];

    /// <summary>Every month a published post went out in, newest first, each with how many matching posts went out in it.</summary>
    /// <param name="published">When every published post went out.</param>
    /// <param name="matching">When each matching post went out.</param>
    public static IReadOnlyList<BlogFacet> Months(IEnumerable<DateTimeOffset> published, IEnumerable<DateTimeOffset> matching)
    {
        var counts = matching.GroupBy(BlogListRules.MonthOf).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        return [.. published.Select(BlogListRules.MonthOf).Distinct(StringComparer.Ordinal).OrderDescending(StringComparer.Ordinal)
            .Select(month => new BlogFacet(month, BlogListRules.MonthLabel(month), counts.GetValueOrDefault(month)))];
    }

    /// <summary>
    /// How many posts have each tag, from each post's saved tags (blog.PostTag) and found tags (blog.PostKeyword)
    /// together, so a tag both saved on a post and found in its words counts the post once.
    /// </summary>
    /// <param name="pairs">Each post's id with one of its saved or found tags' keys, in any order, repeats allowed.</param>
    public static Dictionary<string, int> PostsPerTag(IEnumerable<(int PostId, string Key)> pairs) =>
        pairs.Distinct().GroupBy(p => p.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
}
