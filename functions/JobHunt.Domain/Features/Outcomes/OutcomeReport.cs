using System.Globalization;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// What the views hold, as the refresh reads them: one row an opportunity (vw_OpportunityLatest), one row a reason, the
/// counts by month (vw_OutcomeStats), the coverage (vw_OutcomeCoverage), the watermark and the hashes last written.
/// </summary>
/// <param name="Opportunities">One row an opportunity.</param>
/// <param name="Reasons">One row a reason.</param>
/// <param name="Stats">The counts by month, outcome, stage and reason.</param>
/// <param name="Coverage">Tracker rows by kind.</param>
/// <param name="ThroughCount">The watermark.</param>
/// <param name="SheetHash">The hash of the tabs last written, or null.</param>
/// <param name="StatsHash">The hash of the stats file last written, or null.</param>
public sealed record OutcomeReport(
    IReadOnlyList<OpportunityView> Opportunities, IReadOnlyList<ReasonView> Reasons, IReadOnlyList<StatsView> Stats,
    IReadOnlyList<(string Kind, int Rows)> Coverage, int ThroughCount, string? SheetHash, string? StatsHash);

/// <summary>One row of vw_OpportunityLatest, the columns the tabs and the headline read.</summary>
public sealed record OpportunityView
{
    /// <summary>The employer.</summary>
    public required string Company { get; init; }

    /// <summary>The agency, when there is one.</summary>
    public string? Agency { get; init; }

    /// <summary>The role.</summary>
    public string? Role { get; init; }

    /// <summary>The requisition id.</summary>
    public string? Req { get; init; }

    /// <summary>The first row's channel.</summary>
    public string? Source { get; init; }

    /// <summary>The day of first contact.</summary>
    public DateOnly FirstContact { get; init; }

    /// <summary>The stage's name.</summary>
    public required string Stage { get; init; }

    /// <summary>The outcome's code.</summary>
    public required string OutcomeCode { get; init; }

    /// <summary>The outcome's label.</summary>
    public required string Outcome { get; init; }

    /// <summary>When it closed.</summary>
    public DateTimeOffset? ClosedAt { get; init; }

    /// <summary>The primary reason's code.</summary>
    public string? ReasonCode { get; init; }

    /// <summary>The primary reason's category.</summary>
    public string? ReasonCategory { get; init; }

    /// <summary>The primary reason's quote.</summary>
    public string? Quote { get; init; }

    /// <summary>The primary reason's evidence, kind and reference.</summary>
    public string? Evidence { get; init; }

    /// <summary>The primary reason's confidence.</summary>
    public string? Confidence { get; init; }

    /// <summary>The booked call a pull cancelled.</summary>
    public DateTimeOffset? BookedCall { get; init; }

    /// <summary>When they pulled it.</summary>
    public DateTimeOffset? PulledAt { get; init; }

    /// <summary>The lead time in minutes.</summary>
    public int? LeadMinutes { get; init; }

    /// <summary>True for a pull of a booked call.</summary>
    public bool PulledAfterBooking { get; init; }

    /// <summary>True for a last-minute pull.</summary>
    public bool LastMinute { get; init; }

    /// <summary>The tracker Counts, joined with spaces.</summary>
    public string? Counts { get; init; }

    /// <summary>RULE 87's MATCH score on the application row, or null.</summary>
    public int? MatchScore { get; init; }

    /// <summary>Its tier, or null.</summary>
    public int? MatchTier { get; init; }

    /// <summary>applied_only or applied_plus_manager, or null with no application.</summary>
    public string? OutreachArm { get; init; }

    /// <summary>When the verified, same-day paired touch went.</summary>
    public DateTimeOffset? PairedAt { get; init; }

    /// <summary>That touch's tracker Count.</summary>
    public int? PairedTrackerCount { get; init; }

    /// <summary>True when the only verified paired touch came on a later day.</summary>
    public bool PairedLate { get; init; }

    /// <summary>A tier 1 application's fifth business day, a record only.</summary>
    public DateOnly? BumpDue { get; init; }
}

/// <summary>One reason as the Reasons tab shows it.</summary>
/// <param name="Company">The employer.</param>
/// <param name="Role">The role.</param>
/// <param name="Code">The reason's code.</param>
/// <param name="Category">Its category.</param>
/// <param name="StatedBy">Them, Steve or Inferred.</param>
/// <param name="Quote">The words.</param>
/// <param name="EvidenceKind">gmail or tracker.</param>
/// <param name="Evidence">The message id or Count.</param>
/// <param name="Primary">True for the primary.</param>
/// <param name="Confidence">High, Medium or Low.</param>
/// <param name="Captured">When it was captured.</param>
public sealed record ReasonView(string Company, string? Role, string Code, string Category, string StatedBy, string? Quote, string EvidenceKind, string Evidence, bool Primary, string Confidence, DateTimeOffset Captured);

/// <summary>One row of vw_OutcomeStats.</summary>
/// <param name="Month">The month's first day.</param>
/// <param name="Outcome">The outcome's code.</param>
/// <param name="Stage">The stage's code.</param>
/// <param name="Category">The primary reason's category, or empty.</param>
/// <param name="Reason">The primary reason's code, or empty.</param>
/// <param name="Opportunities">How many.</param>
/// <param name="PulledAfterBooking">How many were pulls of a booked call.</param>
/// <param name="LastMinute">How many were last-minute pulls.</param>
public sealed record StatsView(DateOnly Month, string Outcome, string Stage, string? Category, string? Reason, int Opportunities, int PulledAfterBooking, int LastMinute);

/// <summary>Central text for the tabs and the stats file: a day, a time, an instant.</summary>
public static class CentralText
{
    /// <summary>An instant as "2026-11-30 13:50" Central, or empty.</summary>
    public static string At(DateTimeOffset? at) => at is { } a ? OutcomeClock.Local(a).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "";

    /// <summary>A day as "2026-11-30".</summary>
    public static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>A month as "2026-11".</summary>
    public static string Month(DateOnly day) => day.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>Hours to one decimal, or empty.</summary>
    public static string Hours(int? minutes) => LeadTime.Hours(minutes)?.ToString("0.0", CultureInfo.InvariantCulture) ?? "";
}
