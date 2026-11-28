// The Blog tags card's handlers (ADR: Tags and synonyms are data): the tags and synonyms with each tag's posts, and
// the operator's four writes. A write is decided against the store's vocabulary now, not the kept copy; any change
// drops the kept copy and works every post out again at once, so the next read shows it with no release and no
// restart. KeywordRules.Version is for a change to the rules' code only and does not move.
using TheYard.Application.Shared;
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>What the Blog tags card reads: the vocabulary, each tag's published posts, and how many posts there are.</summary>
/// <param name="Vocabulary">The tags and synonyms.</param>
/// <param name="PerTag">How many published posts have each tag, saved or found.</param>
/// <param name="Posts">How many published posts there are.</param>
public sealed record BlogTagsReport(BlogVocabulary Vocabulary, IReadOnlyDictionary<string, int> PerTag, int Posts);

/// <summary>What a write answers: the key or word kept, or the one sentence wrong, or the store's reason, or that nothing had the name.</summary>
/// <param name="Kept">The tag's key or the synonym's word as kept; null when nothing was.</param>
/// <param name="Wrong">The one sentence wrong with what was sent.</param>
/// <param name="Unavailable">The store's reason when it cannot be written now.</param>
/// <param name="Derived">How many posts were worked out again.</param>
public sealed record BlogVocabularyWrite(string? Kept, string? Wrong = null, string? Unavailable = null, int Derived = 0);

/// <summary>The card's tags and synonyms; there is nothing to ask beyond the asking.</summary>
public sealed record ReadBlogTagsQuery;

/// <summary>Adds a tag or replaces the one its label or key names.</summary>
/// <param name="Label">What the chip shows, as typed.</param>
/// <param name="Kind">topic or keyword.</param>
/// <param name="Aliases">The words or two-word phrases that count as a mention; none for a tag only a save puts on a post.</param>
/// <param name="Minimum">The mentions needed; null for 3.</param>
/// <param name="CaseMatters">True when only capitals count.</param>
/// <param name="After">The key or label of the tag it goes after; null to keep its place, or last when new.</param>
public sealed record KeepTagCommand(string Label, string Kind, IReadOnlyList<string> Aliases, int? Minimum, bool CaseMatters, string? After);

/// <summary>Removes a tag, by its key or label, with every post's row of it.</summary>
/// <param name="Named">The key or label.</param>
public sealed record RemoveTagCommand(string Named);

/// <summary>Adds a synonym word or replaces its rows.</summary>
/// <param name="Word">The word typed.</param>
/// <param name="Terms">What it also finds.</param>
/// <param name="StandInOnly">True when it is never matched as itself.</param>
public sealed record KeepSynonymCommand(string Word, IReadOnlyList<string> Terms, bool StandInOnly);

/// <summary>Removes a synonym word.</summary>
/// <param name="Word">The word typed.</param>
public sealed record RemoveSynonymCommand(string Word);

/// <summary>The tags and synonyms with each tag's posts, for the Blog tags card.</summary>
/// <param name="store">Where they are kept.</param>
/// <param name="vocabularies">The kept vocabulary.</param>
public sealed class ReadBlogTagsHandler(IBlogReader store, BlogVocabularyCache vocabularies) : IQueryHandler<ReadBlogTagsQuery, (BlogTagsReport? Report, string? Unavailable)>
{
    /// <summary>The report, or the store's reason when it cannot read now.</summary>
    /// <param name="query">The card's read.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<(BlogTagsReport? Report, string? Unavailable)> HandleAsync(ReadBlogTagsQuery query, CancellationToken cancellation)
    {
        var availability = await store.AvailabilityAsync(cancellation);
        if (!availability.Available)
        {
            return (null, availability.Reason);
        }
        var (perTag, posts) = await store.TagCountsAsync(cancellation);
        return (new BlogTagsReport(await vocabularies.GetAsync(cancellation), perTag, posts), null);
    }
}

/// <summary>Adds or replaces a tag, placed as asked, and works every post out again.</summary>
/// <param name="store">Where the tags are kept.</param>
/// <param name="vocabularies">The kept vocabulary, dropped on the change.</param>
public sealed class KeepTagHandler(IBlogStore store, BlogVocabularyCache vocabularies) : ICommandHandler<KeepTagCommand, BlogVocabularyWrite>
{
    /// <summary>The key kept, or why not.</summary>
    /// <param name="command">The tag.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<BlogVocabularyWrite> HandleAsync(KeepTagCommand command, CancellationToken cancellation)
    {
        string label = TagKeys.LabelOf(command.Label ?? "");
        string kind = (command.Kind ?? "").Trim().ToLowerInvariant();
        var aliases = TagKeys.Words(command.Aliases);
        if (TagKeys.WrongTag(label, kind, aliases, command.Minimum) is { } wrong)
        {
            return new(null, wrong);
        }
        return await BlogVocabularyChange.RunAsync(store, vocabularies, async vocabulary =>
        {
            string key = vocabulary.Find(label)?.Key ?? TagKeys.Of(label);
            var (rows, misplaced) = TagOrder.Place(vocabulary, new BlogTag(key, label, kind, 0, aliases, command.Minimum, command.CaseMatters, BlogVocabulary.Data), command.After);
            if (misplaced is not null)
            {
                return new(null, misplaced);
            }
            await store.KeepTagsAsync(rows, cancellation);
            return new(key);
        }, cancellation);
    }
}

/// <summary>Removes a tag and its posts' rows, and works every post out again.</summary>
/// <param name="store">Where the tags are kept.</param>
/// <param name="vocabularies">The kept vocabulary, dropped on the change.</param>
public sealed class RemoveTagHandler(IBlogStore store, BlogVocabularyCache vocabularies) : ICommandHandler<RemoveTagCommand, BlogVocabularyWrite>
{
    /// <summary>The key removed, or why not.</summary>
    /// <param name="command">The tag's key or label.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public Task<BlogVocabularyWrite> HandleAsync(RemoveTagCommand command, CancellationToken cancellation) =>
        BlogVocabularyChange.RunAsync(store, vocabularies, async vocabulary =>
            vocabulary.Find(command.Named ?? "") is { } tag && await store.RemoveTagAsync(tag.Key, cancellation)
                ? new(tag.Key)
                : new(null, $"no tag is called {(command.Named ?? "").Trim()}"), cancellation);
}

/// <summary>Adds or replaces a synonym word, and works every post out again.</summary>
/// <param name="store">Where the synonyms are kept.</param>
/// <param name="vocabularies">The kept vocabulary, dropped on the change.</param>
public sealed class KeepSynonymHandler(IBlogStore store, BlogVocabularyCache vocabularies) : ICommandHandler<KeepSynonymCommand, BlogVocabularyWrite>
{
    /// <summary>The word kept, or why not.</summary>
    /// <param name="command">The word, its terms and whether it is a stand-in only.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<BlogVocabularyWrite> HandleAsync(KeepSynonymCommand command, CancellationToken cancellation)
    {
        string word = (command.Word ?? "").Trim().ToLowerInvariant();
        var terms = TagKeys.Words(command.Terms);
        if (TagKeys.WrongSynonym(word, terms) is { } wrong)
        {
            return new(null, wrong);
        }
        return await BlogVocabularyChange.RunAsync(store, vocabularies, async _ =>
        {
            await store.KeepSynonymAsync(new BlogSynonym(word, terms, command.StandInOnly, BlogVocabulary.Data), cancellation);
            return new(word);
        }, cancellation);
    }
}

/// <summary>Removes a synonym word, and works every post out again.</summary>
/// <param name="store">Where the synonyms are kept.</param>
/// <param name="vocabularies">The kept vocabulary, dropped on the change.</param>
public sealed class RemoveSynonymHandler(IBlogStore store, BlogVocabularyCache vocabularies) : ICommandHandler<RemoveSynonymCommand, BlogVocabularyWrite>
{
    /// <summary>The word removed, or why not.</summary>
    /// <param name="command">The word.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public Task<BlogVocabularyWrite> HandleAsync(RemoveSynonymCommand command, CancellationToken cancellation)
    {
        string word = (command.Word ?? "").Trim().ToLowerInvariant();
        return BlogVocabularyChange.RunAsync(store, vocabularies, async _ => await store.RemoveSynonymAsync(word, cancellation) ? new(word) : new(null, $"no synonym is kept for {word}"), cancellation);
    }
}

/// <summary>What every write to the tags and synonyms shares.</summary>
public static class BlogVocabularyChange
{
    /// <summary>A write against the store's vocabulary now; when it keeps something, the kept copy goes and every post is worked out again.</summary>
    /// <param name="store">Where the posts and the vocabulary are kept.</param>
    /// <param name="vocabularies">The kept vocabulary.</param>
    /// <param name="write">The write, handed the store's vocabulary now.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public static async Task<BlogVocabularyWrite> RunAsync(IBlogStore store, BlogVocabularyCache vocabularies, Func<BlogVocabulary, Task<BlogVocabularyWrite>> write, CancellationToken cancellation)
    {
        var availability = await store.AvailabilityAsync(cancellation);
        if (!availability.Available)
        {
            return new(null, null, availability.Reason);
        }
        var done = await write(await vocabularies.FreshAsync(cancellation));
        if (done.Kept is null)
        {
            return done;
        }
        vocabularies.Clear();
        return done with { Derived = await BlogRederive.AllAsync(store, await vocabularies.FreshAsync(cancellation), cancellation) };
    }
}
