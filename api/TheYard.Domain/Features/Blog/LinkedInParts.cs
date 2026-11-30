// The LinkedIn posting records (ADR: LinkedIn posting through the self-serve API): the one connection, a connect in
// flight, and a blog post's LinkedIn parts with every publish step recorded on them. Shapes only; the rules that
// read them are LinkedInClock, LinkedInRefusals and the Application ring's handlers.
namespace TheYard.Domain.Features.Blog;

/// <summary>The one LinkedIn connection the site posts with.</summary>
/// <param name="OwnerSub">LinkedIn's member id for this app, pinned by the keyed connect.</param>
/// <param name="OwnerName">The member's name, as userinfo gave it.</param>
/// <param name="SealedToken">The token sealed with its tag; null once lapsed.</param>
/// <param name="Nonce">The seal's nonce, fresh for every seal.</param>
/// <param name="ExpiresAt">When the token stops working, from LinkedIn's expires_in.</param>
/// <param name="ConnectedAt">The last connect or reconnect.</param>
/// <param name="Scopes">The scopes LinkedIn granted.</param>
/// <param name="DocumentsAllowed">null not checked, true allowed, false refused.</param>
/// <param name="CommentRoute">null not tried, rest, v2 or browser.</param>
/// <param name="UpdatedAt">The row's last change.</param>
public sealed record LinkedInConnection(
    string OwnerSub, string OwnerName, byte[]? SealedToken, byte[]? Nonce, DateTimeOffset ExpiresAt, DateTimeOffset ConnectedAt,
    string Scopes, bool? DocumentsAllowed, string? CommentRoute, DateTimeOffset UpdatedAt);

/// <summary>One connect in flight, kept as hashes.</summary>
/// <param name="StateHash">SHA-256 of the state sent to LinkedIn.</param>
/// <param name="Mode">pin or reconnect.</param>
/// <param name="CookieHash">SHA-256 of a pin's cookie; null for a reconnect.</param>
/// <param name="ExpiresAt">Ten minutes after it began.</param>
public sealed record LinkedInState(byte[] StateHash, string Mode, byte[]? CookieHash, DateTimeOffset ExpiresAt)
{
    /// <summary>A keyed connect: pins the account it comes back with.</summary>
    public const string Pin = "pin";

    /// <summary>The public link: keeps a token only for the pinned account.</summary>
    public const string Reconnect = "reconnect";

    /// <summary>How long an attempt lives.</summary>
    public static readonly TimeSpan Life = TimeSpan.FromMinutes(10);
}

/// <summary>A blog post's LinkedIn parts, and how far a publish got.</summary>
/// <param name="PostId">The blog post.</param>
/// <param name="FeedText">The feed text as written, before escaping.</param>
/// <param name="FirstComment">The first comment, plain text; null for none.</param>
/// <param name="DocumentTitle">The carousel's title, 58 characters at most; null for the post's own.</param>
/// <param name="CarouselPdf">The PDF's Blob name under linkedin/; null when none is saved.</param>
/// <param name="CarouselPages">The PDF's page count.</param>
/// <param name="TagsPeople">True when the post tags a person, which needs the browser.</param>
/// <param name="Status">draft, posted, refused or unknown.</param>
/// <param name="DocumentUrn">The uploaded document, once available.</param>
/// <param name="ShareUrn">The post, once LinkedIn made it.</param>
/// <param name="CommentState">none, added, refused or unknown.</param>
/// <param name="PostedAt">When the post was made.</param>
/// <param name="LastError">The last refusal or failure, in plain words.</param>
/// <param name="UpdatedAt">The row's last change.</param>
public sealed record LinkedInPostParts(
    int PostId, string FeedText, string? FirstComment, string? DocumentTitle, string? CarouselPdf, int? CarouselPages, bool TagsPeople,
    string Status, string? DocumentUrn, string? ShareUrn, string CommentState, DateTimeOffset? PostedAt, string? LastError, DateTimeOffset UpdatedAt)
{
    /// <summary>Saved, not sent.</summary>
    public const string Draft = "draft";

    /// <summary>LinkedIn made the post.</summary>
    public const string Posted = "posted";

    /// <summary>LinkedIn refused it.</summary>
    public const string Refused = "refused";

    /// <summary>A call whose answer never came back; held until a chat settles it.</summary>
    public const string Unknown = "unknown";

    /// <summary>No comment made yet.</summary>
    public const string None = "none";

    /// <summary>The first comment went on.</summary>
    public const string Added = "added";
}

/// <summary>The newest post the API sent, for the card's "Last post sent".</summary>
/// <param name="PostedAt">When it went out.</param>
/// <param name="Title">The blog post's title.</param>
public sealed record LinkedInLastPost(DateTimeOffset PostedAt, string Title);
