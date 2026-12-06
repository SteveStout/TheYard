namespace JobHunt.Application.Features.Campaign;

/// <summary>One logged email as the 30-day rule reads it.</summary>
public sealed record LoggedEmail(long LeadId, string Key, string? ParentKey, string Company, DateOnly CentralDay, bool Shadow)
{
    /// <summary>The address it went to: a send to a shared box starts no 30 days for an email to a person.</summary>
    public string? To { get; init; }

    /// <summary>1 the first email, 2 the follow-up.</summary>
    public int Touch { get; init; } = 1;

    /// <summary>The template's id and version, "A-v2": whether the first email named a role (DaySeven.RoleTemplates).</summary>
    public string? Template { get; init; }

    /// <summary>The subject it went with; the follow-up's is "Re: " and this.</summary>
    public string? Subject { get; init; }

    /// <summary>Its Gmail thread, which the follow-up replies in.</summary>
    public string? ThreadId { get; init; }

    /// <summary>Its Message-Id header, for the follow-up's In-Reply-To.</summary>
    public string? RfcMessageId { get; init; }

    /// <summary>A delivery failure came back for it.</summary>
    public bool Bounced { get; init; }

    /// <summary>When a reply arrived in its thread, or null.</summary>
    public DateTimeOffset? ReplyAt { get; init; }

    /// <summary>When it went.</summary>
    public DateTimeOffset? SentAt { get; init; }
}
