// Settling an outcome nobody saw (ADR: LinkedIn posting through the self-serve API). LinkedIn's API cannot read a
// comment back, so a call whose answer never came back holds every publish of that post until a chat has read the
// live post and says what it saw: posted with the urn, not_posted, comment_added or comment_missing.
using TheYard.Application.Shared;
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>What a chat saw on the live post.</summary>
/// <param name="Slug">The blog post.</param>
/// <param name="Outcome">posted, not_posted, comment_added or comment_missing.</param>
/// <param name="Urn">The post's urn, for posted.</param>
public sealed record SettleLinkedInCommand(string Slug, string? Outcome, string? Urn);

/// <summary>Writes what a chat saw onto the row, so publish can carry on or start again.</summary>
/// <param name="store">Where the rows are kept.</param>
/// <param name="blog">The blog, for the narrow LinkedIn address write.</param>
/// <param name="tools">The clock and the status's copy.</param>
public sealed class SettleLinkedInHandler(ILinkedInStore store, IBlogStore blog, LinkedInTools tools) : ICommandHandler<SettleLinkedInCommand, LinkedInWrite>
{
    /// <summary>Settles the row, or says why not.</summary>
    /// <param name="command">What was seen.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<LinkedInWrite> HandleAsync(SettleLinkedInCommand command, CancellationToken cancellation)
    {
        if (!await store.ReadyAsync(cancellation) || !(await blog.AvailabilityAsync(cancellation)).Available)
        {
            return LinkedInWrite.Unavailable;
        }
        if (await blog.PostAsync(command.Slug, cancellation) is not { } post || await store.PartsAsync(post.Id, cancellation) is not { } parts)
        {
            return LinkedInWrite.Missing;
        }
        bool postUnknown = parts.Status == LinkedInPostParts.Unknown, commentUnknown = parts.CommentState == LinkedInPostParts.Unknown;
        var now = tools.Now;
        LinkedInPostParts? settled = command.Outcome switch
        {
            "posted" when postUnknown && command.Urn is { } urn && urn.StartsWith("urn:li:", StringComparison.Ordinal) =>
                parts with { Status = LinkedInPostParts.Posted, ShareUrn = urn, PostedAt = now, LastError = null },
            "not_posted" when postUnknown => parts with { Status = LinkedInPostParts.Draft, LastError = null },
            "comment_added" when commentUnknown => parts with { CommentState = LinkedInPostParts.Added },
            "comment_missing" when commentUnknown => parts with { CommentState = LinkedInPostParts.None },
            _ => null,
        };
        if (settled is null)
        {
            return command.Outcome is "posted" or "not_posted" or "comment_added" or "comment_missing" && (command.Outcome != "posted" || command.Urn?.StartsWith("urn:li:", StringComparison.Ordinal) == true)
                ? new LinkedInWrite("nothing", "Nothing of that kind is waiting to be settled on this post.")
                : new LinkedInWrite("wrong", "outcome is posted (with urn), not_posted, comment_added or comment_missing.");
        }
        await store.KeepPartsAsync(settled with { UpdatedAt = now }, cancellation);
        if (settled.ShareUrn is not null && parts.ShareUrn is null)
        {
            await blog.SetLinkedInAsync(post.Id, LinkedInApi.PostAddress(settled.ShareUrn), now, cancellation);
        }
        tools.Statuses.Drop();
        return new LinkedInWrite("kept");
    }
}
