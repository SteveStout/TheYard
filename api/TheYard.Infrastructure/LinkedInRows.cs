namespace TheYard.Infrastructure;

/// <summary>The row of blog.LinkedInConnection (ADR: LinkedIn posting through the self-serve API): the one connection, Id 1.</summary>
public sealed class LinkedInConnectionRow
{
    /// <summary>Always 1.</summary>
    public int Id { get; set; }

    /// <summary>LinkedIn's member id for this app.</summary>
    public required string OwnerSub { get; set; }

    /// <summary>The member's name.</summary>
    public required string OwnerName { get; set; }

    /// <summary>The token sealed with its tag; null once lapsed.</summary>
    public byte[]? SealedToken { get; set; }

    /// <summary>The seal's nonce.</summary>
    public byte[]? Nonce { get; set; }

    /// <summary>When the token stops working.</summary>
    public DateTimeOffset ExpiresAt { get; set; }

    /// <summary>The last connect or reconnect.</summary>
    public DateTimeOffset ConnectedAt { get; set; }

    /// <summary>The scopes granted.</summary>
    public required string Scopes { get; set; }

    /// <summary>null not checked, true allowed, false refused.</summary>
    public bool? DocumentsAllowed { get; set; }

    /// <summary>null not tried, rest, v2 or browser.</summary>
    public string? CommentRoute { get; set; }

    /// <summary>The row's last change.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>A row of blog.LinkedInState: one connect in flight, kept as hashes.</summary>
public sealed class LinkedInStateRow
{
    /// <summary>SHA-256 of the state.</summary>
    public required byte[] StateHash { get; set; }

    /// <summary>pin or reconnect.</summary>
    public required string Mode { get; set; }

    /// <summary>SHA-256 of a pin's cookie.</summary>
    public byte[]? CookieHash { get; set; }

    /// <summary>Ten minutes after it began.</summary>
    public DateTimeOffset ExpiresAt { get; set; }
}

/// <summary>A row of blog.LinkedInPost: a blog post's LinkedIn parts and how far a publish got.</summary>
public sealed class LinkedInPostRow
{
    /// <summary>The blog post.</summary>
    public int PostId { get; set; }

    /// <summary>The feed text, before escaping.</summary>
    public required string FeedText { get; set; }

    /// <summary>The first comment.</summary>
    public string? FirstComment { get; set; }

    /// <summary>The carousel's title.</summary>
    public string? DocumentTitle { get; set; }

    /// <summary>The PDF's Blob name.</summary>
    public string? CarouselPdf { get; set; }

    /// <summary>The PDF's page count.</summary>
    public int? CarouselPages { get; set; }

    /// <summary>True when the post tags a person.</summary>
    public bool TagsPeople { get; set; }

    /// <summary>draft, posted, refused or unknown.</summary>
    public required string Status { get; set; }

    /// <summary>The uploaded document's urn.</summary>
    public string? DocumentUrn { get; set; }

    /// <summary>The post's urn.</summary>
    public string? ShareUrn { get; set; }

    /// <summary>none, added, refused or unknown.</summary>
    public required string CommentState { get; set; }

    /// <summary>When the post was made.</summary>
    public DateTimeOffset? PostedAt { get; set; }

    /// <summary>The last refusal or failure.</summary>
    public string? LastError { get; set; }

    /// <summary>The row's last change.</summary>
    public DateTimeOffset UpdatedAt { get; set; }
}
