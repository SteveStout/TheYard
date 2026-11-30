// A blog post's LinkedIn parts, saved by the chats and shown back as a dry run (ADR: LinkedIn posting through the
// self-serve API). Saving never sends anything to LinkedIn, and a row already posted refuses a change. The dry run
// answers the exact bodies, every reason a publish would stop now, and the hash publish checks.
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using TheYard.Application.Shared;
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>What a save answers: kept, wrong (with the sentence), missing, posted, or unavailable (with the store's reason).</summary>
/// <param name="Outcome">kept, wrong, missing, posted or unavailable.</param>
/// <param name="Detail">The sentence for anything but kept.</param>
public sealed record LinkedInWrite(string Outcome, string? Detail = null)
{
    /// <summary>The tables are not there yet.</summary>
    public static readonly LinkedInWrite Unavailable = new("unavailable", "The LinkedIn tables are not published to this database yet.");

    /// <summary>No published blog post has the slug.</summary>
    public static readonly LinkedInWrite Missing = new("missing", "No published blog post has that slug.");

    /// <summary>A row already posted keeps what went out.</summary>
    public static readonly LinkedInWrite Posted = new("posted", "This post already went to LinkedIn, so its LinkedIn parts no longer change.");
}

/// <summary>Saves a post's feed text, first comment, document title and whether it tags a person.</summary>
/// <param name="Slug">The blog post.</param>
/// <param name="FeedText">The feed text, before escaping.</param>
/// <param name="FirstComment">The first comment, plain; null for none.</param>
/// <param name="DocumentTitle">The carousel's title; null for the post's own.</param>
/// <param name="TagsPeople">True when it tags a person.</param>
public sealed record SaveLinkedInPostCommand(string Slug, string FeedText, string? FirstComment, string? DocumentTitle, bool TagsPeople);

/// <summary>Saves a post's carousel PDF.</summary>
/// <param name="Slug">The blog post.</param>
/// <param name="Pdf">The file.</param>
/// <param name="ContentType">The type it was sent as.</param>
public sealed record SaveLinkedInCarouselCommand(string Slug, byte[] Pdf, string? ContentType);

/// <summary>Saves the text parts of a post's LinkedIn row.</summary>
/// <param name="store">Where the row is kept.</param>
/// <param name="blog">The blog posts.</param>
/// <param name="tools">The clock.</param>
public sealed class SaveLinkedInPostHandler(ILinkedInStore store, IBlogReader blog, LinkedInTools tools) : ICommandHandler<SaveLinkedInPostCommand, LinkedInWrite>
{
    /// <summary>Keeps the parts, or says why not.</summary>
    /// <param name="command">The parts.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<LinkedInWrite> HandleAsync(SaveLinkedInPostCommand command, CancellationToken cancellation)
    {
        if (string.IsNullOrWhiteSpace(command.FeedText))
        {
            return new LinkedInWrite("wrong", "feed_text is empty.");
        }
        if (command.DocumentTitle is { Length: > LinkedInText.MostTitle })
        {
            return new LinkedInWrite("wrong", "document_title is over 58 characters.");
        }
        var (post, had, refused) = await LinkedInDraft.RowAsync(store, blog, command.Slug, cancellation);
        if (refused is not null)
        {
            return refused;
        }
        var now = tools.Now;
        await store.KeepPartsAsync(new LinkedInPostParts(post!.Id, command.FeedText, string.IsNullOrWhiteSpace(command.FirstComment) ? null : command.FirstComment,
            string.IsNullOrWhiteSpace(command.DocumentTitle) ? null : command.DocumentTitle.Trim(), had?.CarouselPdf, had?.CarouselPages, command.TagsPeople,
            LinkedInPostParts.Draft, had?.DocumentUrn, null, LinkedInPostParts.None, null, null, now), cancellation);
        return new LinkedInWrite("kept");
    }
}

/// <summary>Saves a post's carousel: a PDF of 20 MB at most, kept in Blob under linkedin/ by its own hash.</summary>
/// <param name="store">Where the row is kept.</param>
/// <param name="blog">The blog posts.</param>
/// <param name="files">Where the PDF is kept: the pictures' container.</param>
/// <param name="tools">The clock.</param>
public sealed class SaveLinkedInCarouselHandler(ILinkedInStore store, IBlogReader blog, IBlogImageWriter files, LinkedInTools tools) : ICommandHandler<SaveLinkedInCarouselCommand, LinkedInWrite>
{
    /// <summary>The most a carousel may weigh.</summary>
    public const int MostBytes = 20 * 1024 * 1024;

    /// <summary>Keeps the PDF and its page count, or says why not.</summary>
    /// <param name="command">The file.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<LinkedInWrite> HandleAsync(SaveLinkedInCarouselCommand command, CancellationToken cancellation)
    {
        if (command.ContentType?.Split(';')[0].Trim() != "application/pdf" || command.Pdf.Length > MostBytes || LinkedInPostBody.Pages(command.Pdf) is not { } pages)
        {
            return new LinkedInWrite("wrong", "The carousel is one PDF, sent as application/pdf, starting %PDF, of 20 MB at most.");
        }
        var (post, had, refused) = await LinkedInDraft.RowAsync(store, blog, command.Slug, cancellation);
        if (refused is not null)
        {
            return refused;
        }
        string name = "linkedin/" + Convert.ToHexStringLower(SHA256.HashData(command.Pdf)) + ".pdf";
        await files.PutAsync(name, new BlogImageFile(command.Pdf, "application/pdf"), cancellation);
        var now = tools.Now;
        var row = had ?? new LinkedInPostParts(post!.Id, "", null, null, null, null, false, LinkedInPostParts.Draft, null, null, LinkedInPostParts.None, null, null, now);
        await store.KeepPartsAsync(row with { CarouselPdf = name, CarouselPages = pages, DocumentUrn = null, Status = LinkedInPostParts.Draft, LastError = null, UpdatedAt = now }, cancellation);
        return new LinkedInWrite("kept");
    }
}

/// <summary>Asks for a post's dry run.</summary>
/// <param name="Slug">The blog post.</param>
public sealed record DryRunLinkedInQuery(string Slug);

/// <summary>A dry run: what would go out, and what would stop it.</summary>
/// <param name="Body">The /rest/posts body, the document urn to come.</param>
/// <param name="Comment">The first comment, plain, or empty.</param>
/// <param name="Title">The document title.</param>
/// <param name="Pages">The PDF's page count.</param>
/// <param name="Refusals">Every reason a publish would stop now.</param>
/// <param name="CommentPlan">How the first comment will go.</param>
/// <param name="BodyHash">What publish must be handed.</param>
public sealed record LinkedInDryRun(JsonObject Body, string Comment, string Title, int? Pages, IReadOnlyList<string> Refusals, string CommentPlan, string BodyHash);

/// <summary>The dry run; sends nothing to LinkedIn and works before any secret exists.</summary>
/// <param name="reader">Where the rows are kept.</param>
/// <param name="blog">The blog posts.</param>
/// <param name="files">Where the PDF is kept.</param>
/// <param name="tools">The app, the seal and the clock.</param>
public sealed class DryRunLinkedInHandler(ILinkedInReader reader, IBlogReader blog, IBlogImageReader files, LinkedInTools tools) : IQueryHandler<DryRunLinkedInQuery, (LinkedInDryRun? Run, LinkedInWrite? Refused)>
{
    /// <summary>The dry run, or why there is none.</summary>
    /// <param name="query">The post.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<(LinkedInDryRun? Run, LinkedInWrite? Refused)> HandleAsync(DryRunLinkedInQuery query, CancellationToken cancellation)
    {
        var draft = await LinkedInDraft.ReadAsync(reader, blog, files, tools, query.Slug, cancellation);
        if (draft.Refused is not null)
        {
            return (null, draft.Refused);
        }
        string plan = string.IsNullOrWhiteSpace(draft.Parts!.FirstComment) ? "No first comment is saved."
            : draft.Connection?.CommentRoute switch
            {
                "browser" => LinkedInDraft.CommentByBrowser,
                "rest" or "v2" => "By the API, by the route that worked last time.",
                _ => "By the API: the versioned route first, then the older one once; if LinkedIn refuses both, the post still goes and the comment goes by the browser.",
            };
        return (new LinkedInDryRun(draft.Body(LinkedInPostBody.DocumentToCome), draft.Parts.FirstComment ?? "", draft.Title, draft.Parts.CarouselPages, draft.Refusals, plan, draft.Hash), null);
    }
}
