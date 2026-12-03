namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// One opportunity as the outcomes pass holds it while it decides: the columns of jobhunt.Opportunity, the day of its
/// latest linked row, and whether this pass changed it. Built from the table, or new from a tracker row.
/// </summary>
public sealed class OpportunityDraft
{
    /// <summary>The table's id, or null for one this pass made.</summary>
    public int? Id { get; init; }

    /// <summary>The key code built; never changes once written.</summary>
    public required string Key { get; init; }

    /// <summary>The employer's name.</summary>
    public required string Company { get; set; }

    /// <summary>The employer's key.</summary>
    public required string CompanyKey { get; init; }

    /// <summary>The agency that brought it, when there is one.</summary>
    public string? Agency { get; set; }

    /// <summary>The role as the rows name it.</summary>
    public string? RoleTitle { get; set; }

    /// <summary>The role normalised, as the key holds it; empty for a requisition key.</summary>
    public string RoleKey { get; init; } = "";

    /// <summary>The requisition id, when a row names one.</summary>
    public string? ReqId { get; init; }

    /// <summary>The first row's channel.</summary>
    public string? Source { get; init; }

    /// <summary>The day of the first linked row.</summary>
    public required DateOnly FirstContact { get; init; }

    /// <summary>The day of the latest linked row.</summary>
    public DateOnly LastEvent { get; set; }

    /// <summary>The furthest stage reached.</summary>
    public int StageId { get; set; } = 2;

    /// <summary>The outcome's id.</summary>
    public int OutcomeTypeId { get; set; } = 1;

    /// <summary>When it closed.</summary>
    public DateTimeOffset? OutcomeAt { get; set; }

    /// <summary>A booked call still ahead.</summary>
    public DateTimeOffset? NextEventAt { get; set; }

    /// <summary>When they ended it, for a pull.</summary>
    public DateTimeOffset? PulledAt { get; set; }

    /// <summary>The booked call a pull cancelled.</summary>
    public DateTimeOffset? PulledEventAt { get; set; }

    /// <summary>Where that call's time came from: ics or tracker.</summary>
    public string? PulledEventSource { get; set; }

    /// <summary>none, ask, asked or done.</summary>
    public string ModelState { get; set; } = "none";

    /// <summary>RULE 87's MATCH score on its application row, 1 to 10, or null.</summary>
    public int? MatchScore { get; set; }

    /// <summary>RULE 87's tier, 1 to 3, or null for an application sent before the markers.</summary>
    public int? MatchTier { get; set; }

    /// <summary>Null with no application, else applied_only or applied_plus_manager (OutreachArms.Derive only).</summary>
    public string? OutreachArm { get; set; }

    /// <summary>When the verified, same-day paired touch went.</summary>
    public DateTimeOffset? PairedAt { get; set; }

    /// <summary>That touch's tracker Count.</summary>
    public int? PairedTrackerCount { get; set; }

    /// <summary>True when the only verified paired touch came on a later day.</summary>
    public bool PairedLate { get; set; }

    /// <summary>A tier 1 application's fifth business day; a record, never a send.</summary>
    public DateOnly? BumpDue { get; set; }

    /// <summary>The pass that last wrote it.</summary>
    public required string BatchId { get; set; }

    /// <summary>True when this pass changed it, so it is written.</summary>
    public bool Changed { get; set; }

    /// <summary>The outcome's code.</summary>
    public string OutcomeCode => OutcomeCodes.Outcomes.First(o => o.Id == OutcomeTypeId).Code;

    /// <summary>True when the outcome is OPEN.</summary>
    public bool IsOpen => OutcomeTypeId == 1;
}

/// <summary>One tracker row linked to an opportunity, by its Count, and the rule that linked it.</summary>
/// <param name="TrackerCount">The row's Count.</param>
/// <param name="OpportunityKey">The opportunity's key.</param>
/// <param name="LinkRule">application, requisition, backref, thread, only-open, start or model.</param>
public sealed record EventLink(int TrackerCount, string OpportunityKey, string LinkRule);

/// <summary>One reason row as the pass writes it.</summary>
/// <param name="OpportunityKey">The opportunity's key.</param>
/// <param name="ReasonCode">The reason's code.</param>
/// <param name="StatedBy">Them, Steve or Inferred.</param>
/// <param name="Quote">The speaker's words, or null for an inferred reason.</param>
/// <param name="EvidenceKind">gmail or tracker.</param>
/// <param name="EvidenceRef">A Gmail message id, or the tracker Count as digits.</param>
/// <param name="Confidence">High, Medium or Low.</param>
/// <param name="EvidenceAt">When the evidence was written, which orders the primary choice.</param>
/// <param name="CapturedBy">The lane or pass that proposed it.</param>
public sealed record ReasonRow(string OpportunityKey, string ReasonCode, string StatedBy, string? Quote, string EvidenceKind, string EvidenceRef, string Confidence, DateTimeOffset EvidenceAt, string CapturedBy)
{
    /// <summary>True for a reason someone stated, Them or Steve.</summary>
    public bool IsStated => StatedBy is "Them" or "Steve";
}
