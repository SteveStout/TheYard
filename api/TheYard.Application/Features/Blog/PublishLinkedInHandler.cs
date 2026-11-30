// Publish (ADR: LinkedIn posting through the self-serve API), called only on the operator's "Post that" in a chat, with
// the hash of the dry run he was shown. Each step is recorded on the row before the next: the PDF uploaded, the post
// made, the blog post's LinkedIn address written by its own narrow method, the first comment once. A row with a
// ShareUrn is never posted again; a retry after a crash carries on from the first step not recorded; a call whose
// answer never came back is marked unknown and holds everything until a chat settles it.
using TheYard.Application.Shared;
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>Publishes a post's LinkedIn parts.</summary>
/// <param name="Slug">The blog post.</param>
/// <param name="BodyHash">The dry run's hash.</param>
public sealed record PublishLinkedInCommand(string Slug, string? BodyHash);

/// <summary>What a publish answers.</summary>
/// <param name="Url">The live post's address, once there is one.</param>
/// <param name="ShareUrn">The post's urn.</param>
/// <param name="Comment">none, added, refused or unknown.</param>
/// <param name="Sentence">What happened, in plain words.</param>
/// <param name="Steps">Each step done in this call, with its time.</param>
/// <param name="Refusals">Why nothing more was sent, the first reason first; empty when it went.</param>
/// <param name="Refused">Why there was nothing to publish, or null.</param>
public sealed record LinkedInPublished(
    string? Url, string? ShareUrn, string Comment, string Sentence, IReadOnlyList<KeyValuePair<string, DateTimeOffset>> Steps, IReadOnlyList<string> Refusals, LinkedInWrite? Refused = null);

/// <summary>Uploads, posts, links the blog post and adds the first comment, each step once.</summary>
/// <param name="store">Where the rows are kept.</param>
/// <param name="blog">The blog, for the narrow LinkedIn address write.</param>
/// <param name="files">Where the PDF is kept.</param>
/// <param name="linkedIn">LinkedIn.</param>
/// <param name="tools">The app, the seal, the clock, the status's copy and the pause between polls.</param>
public sealed class PublishLinkedInHandler(ILinkedInStore store, IBlogStore blog, IBlogImageReader files, ILinkedInClient linkedIn, LinkedInTools tools) : ICommandHandler<PublishLinkedInCommand, LinkedInPublished>
{
    /// <summary>How long the document may take to become available.</summary>
    public static readonly TimeSpan MostWait = TimeSpan.FromMinutes(2);

    /// <summary>The gap between document polls.</summary>
    public static readonly TimeSpan Poll = TimeSpan.FromSeconds(3);

    /// <summary>Carries the publish as far as it can go, recording each step.</summary>
    /// <param name="command">The post and the dry run's hash.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<LinkedInPublished> HandleAsync(PublishLinkedInCommand command, CancellationToken cancellation)
    {
        var draft = await LinkedInDraft.ReadAsync(store, blog, files, tools, command.Slug, cancellation);
        if (draft.Refused is not null)
        {
            return new LinkedInPublished(null, null, LinkedInPostParts.None, draft.Refused.Detail!, [], [], draft.Refused);
        }
        var parts = draft.Parts!;
        var post = draft.Post!;
        bool linked = LinkedInRefusals.IsLivePost(post.LinkedInUrl);
        bool commentDue = !string.IsNullOrWhiteSpace(parts.FirstComment) && parts.CommentState == LinkedInPostParts.None;
        // A row LinkedIn already made the post for carries on from its first step not recorded; only a row with
        // nothing left, or a post that went out by the browser, is already_posted.
        bool carryOn = parts.ShareUrn is not null && (!linked || commentDue);
        var refusals = draft.Refusals.Where(r => !(carryOn && r == "already_posted")).ToList();
        if (command.BodyHash != draft.Hash)
        {
            refusals.Add("changed_since_dry_run");
        }
        if (refusals.Count > 0)
        {
            return await RefuseAsync(parts, refusals, null, cancellation);
        }
        var steps = new List<KeyValuePair<string, DateTimeOffset>>();
        string token = draft.Token!;
        var connection = draft.Connection!;
        if (parts.ShareUrn is null && parts.DocumentUrn is null)
        {
            var (document, refusal, error) = await UploadAsync(token, LinkedInApi.Person(connection.OwnerSub), draft.Pdf, cancellation);
            if (refusal is not null)
            {
                return await RefuseAsync(parts, [refusal], error, cancellation, refusal == "lapsed" ? connection : null);
            }
            parts = parts with { DocumentUrn = document, UpdatedAt = tools.Now };
            await store.KeepPartsAsync(parts, cancellation);
            steps.Add(new("document", tools.Now));
        }
        if (parts.ShareUrn is null)
        {
            var made = await linkedIn.CreatePostAsync(token, draft.Body(parts.DocumentUrn!).ToJsonString(), cancellation);
            if (!made.Worked)
            {
                string refusal = made.Unknown ? "outcome_unknown" : made.Unauthorized ? "lapsed" : made.VersionRetired ? "version_retired" : "post_refused";
                parts = parts with { Status = made.Unknown ? LinkedInPostParts.Unknown : refusal == "post_refused" ? LinkedInPostParts.Refused : parts.Status };
                return await RefuseAsync(parts, [refusal], made.Error, cancellation, refusal == "lapsed" ? connection : null);
            }
            var at = tools.Now;
            parts = parts with { ShareUrn = made.Value, PostedAt = at, Status = LinkedInPostParts.Posted, LastError = null, UpdatedAt = at };
            await store.KeepPartsAsync(parts, cancellation);
            tools.Statuses.Drop();
            steps.Add(new("post", at));
        }
        if (!linked)
        {
            await blog.SetLinkedInAsync(post.Id, LinkedInApi.PostAddress(parts.ShareUrn!), parts.PostedAt ?? tools.Now, cancellation);
            steps.Add(new("blog", tools.Now));
        }
        if (commentDue)
        {
            parts = await CommentAsync(token, connection, parts, cancellation);
            steps.Add(new("comment", tools.Now));
        }
        string sentence = parts.CommentState switch
        {
            LinkedInPostParts.Added => "The post is live and the first comment is on it.",
            LinkedInPostParts.Refused => LinkedInDraft.CommentByBrowser,
            LinkedInPostParts.Unknown => "The post is live. The first comment's answer never came back, so read the live post and settle it.",
            _ => "The post is live.",
        };
        return new LinkedInPublished(LinkedInApi.PostAddress(parts.ShareUrn!), parts.ShareUrn, parts.CommentState, sentence, steps, []);
    }

    /// <summary>Uploads the PDF and waits for it: the document's urn, or the refusal and LinkedIn's words.</summary>
    private async Task<(string? Document, string? Refusal, string? Error)> UploadAsync(string token, string owner, byte[] pdf, CancellationToken cancellation)
    {
        static string Refusal<T>(LinkedInAnswer<T> answer) => answer.Unauthorized ? "lapsed" : answer.VersionRetired ? "version_retired" : "document_refused";
        var slot = await linkedIn.InitializeUploadAsync(token, owner, cancellation);
        if (!slot.Worked)
        {
            return (null, Refusal(slot), slot.Error);
        }
        var put = await linkedIn.UploadAsync(token, slot.Value!.UploadUrl, pdf, cancellation);
        if (!put.Worked)
        {
            return (null, Refusal(put), put.Error);
        }
        for (var waited = TimeSpan.Zero; waited <= MostWait; waited += Poll)
        {
            var status = await linkedIn.DocumentStatusAsync(token, slot.Value.Document, cancellation);
            if (status.Value == "AVAILABLE")
            {
                return (slot.Value.Document, null, null);
            }
            if (status.Value == "PROCESSING_FAILED" || (!status.Worked && !status.Unknown))
            {
                return (null, Refusal(status), status.Error ?? "LinkedIn could not process the PDF (PROCESSING_FAILED).");
            }
            await tools.Pause(Poll, cancellation);
        }
        return (null, "document_refused", "LinkedIn did not finish processing the PDF in 2 minutes.");
    }

    /// <summary>The first comment, once, by the connection's route; both routes refused moves it to the browser for good.</summary>
    private async Task<LinkedInPostParts> CommentAsync(string token, LinkedInConnection connection, LinkedInPostParts parts, CancellationToken cancellation)
    {
        string state = LinkedInPostParts.Refused;
        string? route = connection.CommentRoute;
        string? error = null;
        if (route != "browser")
        {
            string body = LinkedInPostBody.Comment(LinkedInApi.Person(connection.OwnerSub), parts.ShareUrn!, parts.FirstComment!).ToJsonString();
            route = "browser";
            foreach (string tried in connection.CommentRoute == "v2" ? new[] { "v2" } : new[] { "rest", "v2" })
            {
                var answer = await linkedIn.CommentAsync(token, tried, parts.ShareUrn!, body, cancellation);
                if (answer.Worked || answer.Unknown)
                {
                    (state, route) = (answer.Worked ? LinkedInPostParts.Added : LinkedInPostParts.Unknown, answer.Worked ? tried : connection.CommentRoute);
                    break;
                }
                error = answer.Error;
                if (!answer.Unauthorized && !answer.Forbidden)
                {
                    route = connection.CommentRoute;
                    break;
                }
            }
        }
        parts = parts with { CommentState = state, LastError = state == LinkedInPostParts.Refused ? error : parts.LastError, UpdatedAt = tools.Now };
        await store.KeepPartsAsync(parts, cancellation);
        if (route != connection.CommentRoute)
        {
            await store.KeepConnectionAsync(connection with { CommentRoute = route, UpdatedAt = tools.Now }, cancellation);
            tools.Statuses.Drop();
        }
        return parts;
    }

    /// <summary>Records the first refusal on the row, marks the connection lapsed when LinkedIn said so, and answers the refusals.</summary>
    private async Task<LinkedInPublished> RefuseAsync(LinkedInPostParts parts, IReadOnlyList<string> refusals, string? error, CancellationToken cancellation, LinkedInConnection? lapse = null)
    {
        var now = tools.Now;
        string sentence = LinkedInRefusals.Sentence(refusals[0]);
        await store.KeepPartsAsync(parts with { LastError = Clip(error is null ? sentence : $"{sentence} {error}"), UpdatedAt = now }, cancellation);
        if (lapse is not null)
        {
            await store.KeepConnectionAsync(lapse with { SealedToken = null, Nonce = null, ExpiresAt = lapse.ExpiresAt < now ? lapse.ExpiresAt : now, UpdatedAt = now }, cancellation);
            tools.Statuses.Drop();
        }
        return new LinkedInPublished(parts.ShareUrn is null ? null : LinkedInApi.PostAddress(parts.ShareUrn), parts.ShareUrn, parts.CommentState, sentence, [], refusals);
    }

    /// <summary>LastError holds 400 characters.</summary>
    private static string Clip(string text) => text.Length <= 400 ? text : text[..400];
}
