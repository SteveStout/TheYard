// Where a tag the operator adds or changes goes (ADR: Tags and synonyms are data): after the tag it names, or where
// it was, or after the last when it is new. Every tag is numbered again from 1 so the order has no gaps or ties,
// and only the rows whose place or content changed are handed back to be kept, so a starter row that only moved
// keeps saying it came from the starter list.
namespace TheYard.Domain.Features.Blog;

/// <summary>Places a tag among the others.</summary>
public static class TagOrder
{
    /// <summary>The rows to keep for one tag added or changed, or the one sentence why not.</summary>
    /// <param name="vocabulary">The tags now.</param>
    /// <param name="tag">The tag as it is to be kept; its SortOrder is ignored.</param>
    /// <param name="after">The key or label of the tag it goes after; null or blank to keep its place, or to go last when new.</param>
    public static (IReadOnlyList<BlogTag> Rows, string? Wrong) Place(BlogVocabulary vocabulary, BlogTag tag, string? after)
    {
        var order = vocabulary.Tags.ToList();
        int was = order.FindIndex(t => t.Key == tag.Key);
        if (was >= 0)
        {
            order.RemoveAt(was);
        }
        int at = was >= 0 ? was : order.Count;
        if (!string.IsNullOrWhiteSpace(after))
        {
            var anchor = vocabulary.Find(after);
            if (anchor is null || anchor.Key == tag.Key)
            {
                return ([], anchor is null ? $"no tag is called {after.Trim()}" : "a tag cannot go after itself");
            }
            at = order.FindIndex(t => t.Key == anchor.Key) + 1;
        }
        order.Insert(at, tag);
        var before = vocabulary.Tags.ToDictionary(t => t.Key, StringComparer.Ordinal);
        var rows = new List<BlogTag>();
        for (int i = 0; i < order.Count; i++)
        {
            var numbered = order[i] with { SortOrder = i + 1 };
            if (numbered.Key == tag.Key || !before.TryGetValue(numbered.Key, out var old) || old.SortOrder != numbered.SortOrder)
            {
                rows.Add(numbered);
            }
        }
        return (rows, null);
    }
}
