// The blog's tags and synonyms kept in this process's memory (ADR: Tags and synonyms are data): the memory store's
// copy of blog.Tag and blog.SearchSynonym, with the same starter rule the relational store keeps. Its own type
// beside MemoryBlogStore, because the posts and the vocabulary change for different reasons.
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>The tags and synonyms in memory. Not thread-safe on its own: MemoryBlogStore calls it under its gate.</summary>
public sealed class MemoryBlogVocabulary
{
    private readonly Dictionary<string, BlogTag> _tags = new(StringComparer.Ordinal);
    private readonly Dictionary<string, BlogSynonym> _synonyms = new(StringComparer.Ordinal);

    /// <summary>The rows as a vocabulary; null while there are no tags, as a store with nothing kept answers.</summary>
    public BlogVocabulary? Read() => _tags.Count == 0 ? null : new BlogVocabulary(_tags.Values, _synonyms.Values);

    /// <summary>Adds each starter tag and word with no row, changing none that has one; returns how many it added.</summary>
    /// <param name="starter">The code's starter vocabulary.</param>
    public int Seed(BlogVocabulary starter)
    {
        int added = 0;
        int last = _tags.Count == 0 ? 0 : _tags.Values.Max(t => t.SortOrder);
        bool empty = _tags.Count == 0;
        foreach (var tag in starter.Tags.Where(t => !_tags.ContainsKey(t.Key)))
        {
            _tags[tag.Key] = empty ? tag : tag with { SortOrder = ++last };
            added++;
        }
        foreach (var synonym in starter.Synonyms.Where(s => !_synonyms.ContainsKey(s.Word)))
        {
            _synonyms[synonym.Word] = synonym;
            added++;
        }
        return added;
    }

    /// <summary>Adds each tag or replaces the one with its key.</summary>
    /// <param name="tags">The rows.</param>
    public void Keep(IEnumerable<BlogTag> tags)
    {
        foreach (var tag in tags)
        {
            _tags[tag.Key] = tag;
        }
    }

    /// <summary>Removes a tag; false when there was none.</summary>
    /// <param name="key">Its key.</param>
    public bool RemoveTag(string key) => _tags.Remove(key);

    /// <summary>Adds a word or replaces its row.</summary>
    /// <param name="synonym">The word's row.</param>
    public void Keep(BlogSynonym synonym) => _synonyms[synonym.Word] = synonym;

    /// <summary>Removes a word; false when there was none.</summary>
    /// <param name="word">The word.</param>
    public bool RemoveSynonym(string word) => _synonyms.Remove(word);
}
