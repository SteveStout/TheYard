// One post's LinkedIn parts read together for the dry run and for publish (ADR: LinkedIn posting through the
// self-serve API): the blog post, its row, the connection's state, the PDF's bytes, the escaped commentary, the title,
// every refusal and the hash. One copy, so the dry run and publish can never disagree about what would go out.

using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>A post's LinkedIn parts as a publish would send them now.</summary>
/// <param name="Post">The blog post.</param>
/// <param name="Parts">Its LinkedIn row.</param>
/// <param name="Connection">The connection, or null.</param>
/// <param name="Token">The opened token, or null.</param>
/// <param name="Commentary">The feed text escaped once.</param>
/// <param name="Title">The document title that would go out.</param>
/// <param name="Pdf">The PDF's bytes, or empty.</param>
/// <param name="Refusals">Every reason a publish would stop now.</param>
/// <param name="Hash">The dry run's hash.</param>
/// <param name="Refused">Why there is nothing to read, or null.</param>
public sealed record LinkedInDraft(
    BlogPost? Post, LinkedInPostParts? Parts, LinkedInConnection? Connection, string? Token, string Commentary, string Title, byte[] Pdf,
    IReadOnlyList<string> Refusals, string Hash, LinkedInWrite? Refused)
{
    /// <summary>The sentence a refused or browser-only first comment carries.</summary>
    public const string CommentByBrowser = "The post is live. LinkedIn would not take the first comment from this app, so add it by the browser (HOWTO section 2, step 8).";

    /// <summary>The /rest/posts body with a document urn.</summary>
    /// <param name="document">The document urn, or the dry run's stand-in.</param>
    public System.Text.Json.Nodes.JsonObject Body(string document) =>
        LinkedInPostBody.Post(LinkedInApi.Person(Connection?.OwnerSub ?? "(the connected member)"), Commentary, Title, document);

    /// <summary>The blog post and its row, or the refusal: unavailable, missing, or posted.</summary>
    /// <param name="reader">Where the rows are kept.</param>
    /// <param name="blog">The blog posts.</param>
    /// <param name="slug">The blog post.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public static async Task<(BlogPost? Post, LinkedInPostParts? Parts, LinkedInWrite? Refused)> RowAsync(ILinkedInReader reader, IBlogReader blog, string slug, CancellationToken cancellation)
    {
        if (!await reader.ReadyAsync(cancellation) || !(await blog.AvailabilityAsync(cancellation)).Available)
        {
            return (null, null, LinkedInWrite.Unavailable);
        }
        if (await blog.PostAsync(slug, cancellation) is not { } post)
        {
            return (null, null, LinkedInWrite.Missing);
        }
        var parts = await reader.PartsAsync(post.Id, cancellation);
        return parts is { ShareUrn: not null } || parts?.Status is LinkedInPostParts.Posted or LinkedInPostParts.Unknown
            ? (post, parts, LinkedInWrite.Posted)
            : (post, parts, null);
    }

    /// <summary>Everything a dry run or a publish reads about one post now.</summary>
    /// <param name="reader">Where the rows are kept.</param>
    /// <param name="blog">The blog posts.</param>
    /// <param name="files">Where the PDF is kept.</param>
    /// <param name="tools">The app, the seal and the clock.</param>
    /// <param name="slug">The blog post.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public static async Task<LinkedInDraft> ReadAsync(ILinkedInReader reader, IBlogReader blog, IBlogImageReader files, LinkedInTools tools, string slug, CancellationToken cancellation)
    {
        static LinkedInDraft None(LinkedInWrite why) => new(null, null, null, null, "", "", [], [], "", why);
        if (!await reader.ReadyAsync(cancellation) || !(await blog.AvailabilityAsync(cancellation)).Available)
        {
            return None(LinkedInWrite.Unavailable);
        }
        if (await blog.PostAsync(slug, cancellation) is not { } post)
        {
            return None(LinkedInWrite.Missing);
        }
        if (await reader.PartsAsync(post.Id, cancellation) is not { } parts)
        {
            return None(new LinkedInWrite("missing", "No LinkedIn parts are saved for that post yet."));
        }
        var connection = await reader.ConnectionAsync(cancellation);
        string? token = connection is null ? null : tools.Seal.Open(connection.SealedToken, connection.Nonce);
        string state = LinkedInClock.State(tools.App.SetUp, connection, token is not null, tools.Now);
        byte[] pdf = parts.CarouselPdf is null ? [] : (await files.OpenAsync(parts.CarouselPdf, cancellation))?.Bytes ?? [];
        string title = parts.DocumentTitle ?? post.Title;
        string commentary = LinkedInText.Commentary(parts.FeedText);
        var refusals = LinkedInRefusals.Of(new LinkedInPublishFacts(state, parts, post.LinkedInUrl, title, connection?.DocumentsAllowed));
        if (parts.CarouselPdf is not null && pdf.Length == 0 && !refusals.Contains("no_carousel"))
        {
            refusals = [.. refusals, "no_carousel"];
        }
        return new LinkedInDraft(post, parts, connection, token, commentary, title, pdf, refusals,
            LinkedInPostBody.Hash(commentary, parts.FirstComment ?? "", title, pdf), null);
    }
}
