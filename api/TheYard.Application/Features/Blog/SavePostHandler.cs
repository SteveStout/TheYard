// The operator's one write path for a post, and the port that tells the search engines it changed (ADR: Search
// engines are told about every post, the addendum on the feed and the ping).
using TheYard.Application.Shared;
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>
/// Tells the search engines that read IndexNow that a post was published or changed, so a new post is crawled the
/// hour it goes up rather than at the next sitemap read. Never throws and never holds a save up: a ping that fails is
/// lost, and the sitemap still lists the post.
/// </summary>
public interface ISearchPing
{
    /// <summary>Sends the post's address, the blog's, the blog's sitemap and the feed.</summary>
    /// <param name="slug">The post saved.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    Task PostSavedAsync(string slug, CancellationToken cancellation);
}

/// <summary>
/// Adds a post or replaces the one with its slug, for the operator's one write path. Each saved tag is kept by its
/// tag's key: a tag the vocabulary does not know by key or label becomes a topic, its label as typed, placed after
/// the last (ADR: Tags and synonyms are data), so no tag is dropped for being new; a new tag works every post out again.
/// </summary>
/// <param name="store">Where the posts are kept.</param>
/// <param name="clock">The clock the row is stamped with.</param>
/// <param name="vocabularies">The kept tags and synonyms, dropped when a save adds a tag.</param>
/// <param name="ping">Tells the search engines a post was published or changed (IndexNow); none in a test or off production.</param>
public sealed class SavePostHandler(IBlogStore store, TimeProvider clock, BlogVocabularyCache? vocabularies = null, ISearchPing? ping = null) : ICommandHandler<SavePostCommand, (int? Id, string? Wrong, string? Unavailable)>
{
    private readonly BlogVocabularyCache _vocabularies = vocabularies ?? new(store, clock);

    /// <summary>The id kept under; or the one sentence wrong with the post; or the store's reason when it cannot keep posts now.</summary>
    /// <param name="command">The post.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<(int? Id, string? Wrong, string? Unavailable)> HandleAsync(SavePostCommand command, CancellationToken cancellation)
    {
        var post = command.Post;
        string? wrong = !BlogRules.IsSlug(post.Slug) ? "the slug is lower-case words joined by dashes, 3 to 120 characters"
            : post.Title.Trim().Length is 0 or > 200 ? "the title is 1 to 200 characters"
            : post.Summary.Trim().Length is 0 or > 400 ? "the summary is 1 to 400 characters"
            : post.Body.Trim().Length == 0 ? "the body is the post's text"
            : !post.LinkedInUrl.StartsWith("https://www.linkedin.com/", StringComparison.Ordinal) ? "the LinkedIn address starts https://www.linkedin.com/"
            : post.Images.Any(i => i.AltText.Trim().Length == 0) ? "every image says what it shows"
            : null;
        if (wrong is not null)
        {
            return (null, wrong, null);
        }
        var availability = await store.AvailabilityAsync(cancellation);
        if (!availability.Available)
        {
            return (null, null, availability.Reason);
        }
        var vocabulary = await _vocabularies.FreshAsync(cancellation);
        var (keys, added) = TagKeys.OfSave(vocabulary, post.Tags);
        if (added.Count > 0)
        {
            await store.KeepTagsAsync(added, cancellation);
            _vocabularies.Clear();
            vocabulary = await _vocabularies.FreshAsync(cancellation);
        }
        int id = await store.SaveAsync(post with { Tags = keys }, PostDerivation.Of(vocabulary, post.Title, post.Summary, post.Body), clock.GetUtcNow(), cancellation);
        if (added.Count > 0)
        {
            await BlogRederive.AllAsync(store, vocabulary, cancellation);
        }
        if (ping is not null)
        {
            await ping.PostSavedAsync(post.Slug, cancellation);
        }
        return (id, null, null);
    }
}

/// <summary>A post to add, or to replace the one with its slug.</summary>
/// <param name="Post">The post.</param>
public sealed record SavePostCommand(BlogPost Post);
