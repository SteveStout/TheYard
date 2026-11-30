// The LinkedIn posting ports (ADR: LinkedIn posting through the self-serve API): where the connection, the connects in
// flight and each post's LinkedIn parts are kept, read through one port and written through another; and LinkedIn
// itself, every call through one port so the suite answers in its place with a scripted fake and nothing in a test
// reaches the real LinkedIn.

using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

// #region linkedin-store
/// <summary>The read side of LinkedIn posting's store.</summary>
public interface ILinkedInReader
{
    /// <summary>Whether the three tables are there; false before the schema is published, when status reads not_set_up.</summary>
    /// <param name="cancellation">The request's cancellation.</param>
    Task<bool> ReadyAsync(CancellationToken cancellation);

    /// <summary>The one connection, or null.</summary>
    /// <param name="cancellation">The request's cancellation.</param>
    Task<LinkedInConnection?> ConnectionAsync(CancellationToken cancellation);

    /// <summary>A blog post's LinkedIn parts, or null when none are saved.</summary>
    /// <param name="postId">The blog post.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    Task<LinkedInPostParts?> PartsAsync(int postId, CancellationToken cancellation);

    /// <summary>The newest post the API sent, with its blog post's title; null for none.</summary>
    /// <param name="cancellation">The request's cancellation.</param>
    Task<LinkedInLastPost?> LastPostAsync(CancellationToken cancellation);
}

/// <summary>LinkedIn posting's store: the reader, and the writes.</summary>
public interface ILinkedInStore : ILinkedInReader
{
    /// <summary>Keeps the one connection, replacing the row there.</summary>
    /// <param name="connection">The row.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    Task KeepConnectionAsync(LinkedInConnection connection, CancellationToken cancellation);

    /// <summary>Keeps a connect in flight, removing every row past its life first.</summary>
    /// <param name="state">The attempt.</param>
    /// <param name="now">The instant rows are judged against.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    Task KeepStateAsync(LinkedInState state, DateTimeOffset now, CancellationToken cancellation);

    /// <summary>Takes the attempt with this hash away and answers it, or null when there is none or it is past its life: a state is used once.</summary>
    /// <param name="stateHash">SHA-256 of the state LinkedIn handed back.</param>
    /// <param name="now">The instant its life is judged against.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    Task<LinkedInState?> TakeStateAsync(byte[] stateHash, DateTimeOffset now, CancellationToken cancellation);

    /// <summary>Keeps a post's LinkedIn parts, replacing the row there.</summary>
    /// <param name="parts">The row.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    Task KeepPartsAsync(LinkedInPostParts parts, CancellationToken cancellation);
}
// #endregion linkedin-store

// #region linkedin-client
/// <summary>
/// One LinkedIn call's answer: the value when it worked, the HTTP status, and whether the outcome is unknown (a timeout
/// or a 5xx after the body was sent), which is never read as a failure.
/// </summary>
/// <typeparam name="T">What the call answers.</typeparam>
/// <param name="Value">The answer when the call worked.</param>
/// <param name="Status">The HTTP status; 0 when none came back.</param>
/// <param name="Unknown">True when the call may or may not have taken effect.</param>
/// <param name="Error">LinkedIn's status and code in plain words, for LastError.</param>
public sealed record LinkedInAnswer<T>(T? Value, int Status, bool Unknown = false, string? Error = null)
{
    /// <summary>True when the call worked.</summary>
    public bool Worked => Value is not null && Status is >= 200 and < 300;

    /// <summary>True when LinkedIn said the token is not good.</summary>
    public bool Unauthorized => Status == 401;

    /// <summary>True when LinkedIn said the app may not do this.</summary>
    public bool Forbidden => Status == 403;

    /// <summary>True when LinkedIn said the version header names a retired version.</summary>
    public bool VersionRetired => Status == 426 || (Status == 400 && Error?.Contains("VERSION", StringComparison.OrdinalIgnoreCase) == true);
}

/// <summary>The 60-day token as the token call answers it.</summary>
/// <param name="AccessToken">The token; never logged, never answered by a route.</param>
/// <param name="ExpiresIn">Seconds it lives, from LinkedIn.</param>
/// <param name="Scope">The scopes granted.</param>
public sealed record LinkedInToken(string AccessToken, long ExpiresIn, string Scope);

/// <summary>The member a token belongs to.</summary>
/// <param name="Sub">The member's id for this app.</param>
/// <param name="Name">The member's name.</param>
public sealed record LinkedInMember(string Sub, string Name);

/// <summary>Where a document's bytes go, and the document's urn.</summary>
/// <param name="UploadUrl">The address the bytes are PUT to.</param>
/// <param name="Document">urn:li:document:...</param>
public sealed record LinkedInUploadSlot(Uri UploadUrl, string Document);

/// <summary>Port: LinkedIn's API. One HTTP adapter; a scripted fake in the suite.</summary>
public interface ILinkedInClient
{
    /// <summary>Trades a code for the token.</summary>
    /// <param name="code">The code LinkedIn handed back.</param>
    /// <param name="redirect">The callback address, exactly as the authorize address carried it.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    Task<LinkedInAnswer<LinkedInToken>> TokenAsync(string code, string redirect, CancellationToken cancellation);

    /// <summary>The member the token belongs to.</summary>
    /// <param name="token">The token.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    Task<LinkedInAnswer<LinkedInMember>> MemberAsync(string token, CancellationToken cancellation);

    /// <summary>Asks for an upload slot for a document the member owns.</summary>
    /// <param name="token">The token.</param>
    /// <param name="owner">urn:li:person:...</param>
    /// <param name="cancellation">The call's cancellation.</param>
    Task<LinkedInAnswer<LinkedInUploadSlot>> InitializeUploadAsync(string token, string owner, CancellationToken cancellation);

    /// <summary>PUTs the PDF's bytes to the slot.</summary>
    /// <param name="token">The token.</param>
    /// <param name="slot">The slot's address.</param>
    /// <param name="pdf">The file.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    Task<LinkedInAnswer<string>> UploadAsync(string token, Uri slot, byte[] pdf, CancellationToken cancellation);

    /// <summary>A document's status: AVAILABLE, PROCESSING, PROCESSING_FAILED or WAITING_UPLOAD.</summary>
    /// <param name="token">The token.</param>
    /// <param name="document">urn:li:document:...</param>
    /// <param name="cancellation">The call's cancellation.</param>
    Task<LinkedInAnswer<string>> DocumentStatusAsync(string token, string document, CancellationToken cancellation);

    /// <summary>Makes the post; answers its urn from x-restli-id.</summary>
    /// <param name="token">The token.</param>
    /// <param name="body">The /rest/posts body as JSON.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    Task<LinkedInAnswer<string>> CreatePostAsync(string token, string body, CancellationToken cancellation);

    /// <summary>Adds a comment by one route, rest or v2; answers the comment's id.</summary>
    /// <param name="token">The token.</param>
    /// <param name="route">rest or v2.</param>
    /// <param name="post">The post's urn.</param>
    /// <param name="body">The comment body as JSON.</param>
    /// <param name="cancellation">The call's cancellation.</param>
    Task<LinkedInAnswer<string>> CommentAsync(string token, string route, string post, string body, CancellationToken cancellation);
}
// #endregion linkedin-client
