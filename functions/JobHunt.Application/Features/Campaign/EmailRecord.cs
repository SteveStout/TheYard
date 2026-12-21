namespace JobHunt.Application.Features.Campaign;

/// <summary>One email to write: what went out, whole, so it can be rebuilt without the template.</summary>
public sealed record EmailRecord
{
    public required long LeadId { get; init; }
    public required string Key { get; init; }
    public string? ParentKey { get; init; }
    public required string Company { get; init; }
    public required string To { get; init; }
    public required string TemplateId { get; init; }
    public required string TemplateVersion { get; init; }
    public required string Subject { get; init; }
    public required string BodyText { get; init; }
    public required string BodyHtml { get; init; }
    public required DateTimeOffset SentAt { get; init; }
    public required DateOnly CentralDay { get; init; }
    public required int Touch { get; init; }
    public required bool Shadow { get; init; }
    public string? RefCode { get; init; }
    public string? GmailMessageId { get; init; }
    public string? GmailThreadId { get; init; }
    public string? RfcMessageId { get; init; }

    /// <summary>The lead's proof key as the send read it (ProofLines.Key): what chose the proof line, null for none or an unknown one.</summary>
    public string? ProofKey { get; init; }
}
