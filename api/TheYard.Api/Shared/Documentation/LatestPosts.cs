namespace TheYard.Api.Shared.Documentation;

/// <summary>
/// The newest posts as the server-drawn pages show them (ADR: Search engines are told about every post, the addendum on
/// the feed and the ping): the Blog slice reads them from its store per request and the Docs slice draws them on /about,
/// so a page a crawler reads without JavaScript carries the newest writing with no release.
/// </summary>
public interface ILatestPosts
{
    /// <summary>The newest <paramref name="count"/> published posts, newest first; empty when the blog cannot be read now.</summary>
    /// <param name="count">How many.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    Task<IReadOnlyList<LatestPost>> NewestAsync(int count, CancellationToken cancellation);
}

/// <summary>One post as a server-drawn list shows it.</summary>
/// <param name="Title">Its title.</param>
/// <param name="Path">Its canonical path, /?view=blog&amp;post=&lt;slug&gt;, the slug escaped.</param>
/// <param name="PublishedAt">When it was published.</param>
/// <param name="Line">Its summary's first sentence, the one line under the title.</param>
public sealed record LatestPost(string Title, string Path, DateTimeOffset PublishedAt, string Line);
