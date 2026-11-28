// The host's copy of the blog's tags and synonyms (ADR: Tags and synonyms are data), kept a minute like the blog's
// answers and dropped on any change, so the list, a post and a search read the vocabulary once a minute and not on
// every request, and a change made through this host is read at once. While the store holds no rows, or its tables
// are not published yet, the blog reads the code's starter in their place; that is the only time the starter is read.
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>The kept vocabulary, a minute at a time.</summary>
/// <param name="store">Where the tags and synonyms are kept.</param>
/// <param name="clock">The clock a kept copy is aged against.</param>
public sealed class BlogVocabularyCache(IBlogReader store, TimeProvider clock)
{
    /// <summary>How long a kept copy is read before the store is asked again: the blog's answers' minute.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

    private (BlogVocabulary Vocabulary, DateTimeOffset At)? _kept;

    /// <summary>The kept vocabulary, or the store's when the copy is older than a minute or was dropped.</summary>
    /// <param name="cancellation">The caller's cancellation.</param>
    public async Task<BlogVocabulary> GetAsync(CancellationToken cancellation)
    {
        var now = clock.GetUtcNow();
        if (_kept is { } kept && now - kept.At < Lifetime)
        {
            return kept.Vocabulary;
        }
        var read = await FreshAsync(cancellation);
        _kept = (read, now);
        return read;
    }

    /// <summary>The store's vocabulary now, past the kept copy: what a write decides against.</summary>
    /// <param name="cancellation">The caller's cancellation.</param>
    public async Task<BlogVocabulary> FreshAsync(CancellationToken cancellation) =>
        await store.VocabularyAsync(cancellation) ?? KeywordRules.Starter();

    /// <summary>Drops the kept copy: a tag or a synonym changed.</summary>
    public void Clear() => _kept = null;
}

/// <summary>Works every post out again under a vocabulary: what any change to a tag or a synonym sets off.</summary>
public static class BlogRederive
{
    /// <summary>Marks every post stale and derives each again with the vocabulary; returns how many were derived.</summary>
    /// <param name="store">Where the posts are kept.</param>
    /// <param name="vocabulary">The vocabulary after the change.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    public static async Task<int> AllAsync(IBlogStore store, BlogVocabulary vocabulary, CancellationToken cancellation)
    {
        await store.MarkStaleAsync(cancellation);
        var stale = await store.StaleAsync(KeywordRules.Version, cancellation);
        foreach (var (post, _) in stale)
        {
            await store.KeepDerivedAsync(post.Id, PostDerivation.Of(vocabulary, post.Title, post.Summary, post.Body), null, cancellation);
        }
        return stale.Count;
    }
}
