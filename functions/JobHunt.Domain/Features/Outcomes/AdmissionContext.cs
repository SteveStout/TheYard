namespace JobHunt.Domain.Features.Outcomes;

/// <summary>What admission reads beside the line: the opportunity, its rows, the messages code read, and who Steve is.</summary>
/// <param name="Opportunity">The opportunity the line's key names, or null.</param>
/// <param name="LinkedCounts">The Counts already linked to it.</param>
/// <param name="LinkedElsewhere">Counts linked to another opportunity, with its key.</param>
/// <param name="Rows">Tracker rows by Count, the master and the moved-out file.</param>
/// <param name="Messages">The Gmail messages the line names, as code read them.</param>
/// <param name="ExistingReasons">The opportunity's reasons already in the table.</param>
/// <param name="IsSteve">True for one of Steve's own addresses.</param>
/// <param name="Batch">The inbox file's stem.</param>
/// <param name="By">Who proposed the line.</param>
public sealed record AdmissionContext(
    OpportunityDraft? Opportunity, IReadOnlySet<int> LinkedCounts, IReadOnlyDictionary<int, string> LinkedElsewhere,
    IReadOnlyDictionary<int, OutcomeRow> Rows, IReadOnlyDictionary<string, MessageFacts> Messages, IReadOnlyList<ReasonRow> ExistingReasons,
    Func<string, bool> IsSteve, string Batch, string By);

/// <summary>What code decided about one line: admitted with what it writes, or refused with the check that failed.</summary>
/// <param name="Admitted">True when every check passed.</param>
/// <param name="Why">"admitted", or the failed check.</param>
/// <param name="Updated">The opportunity as it is written.</param>
/// <param name="Links">The new links the line makes.</param>
/// <param name="Reasons">The reasons it adds.</param>
/// <param name="Primary">The opportunity's primary reason after it.</param>
public sealed record Admission(bool Admitted, string Why, OpportunityDraft? Updated, IReadOnlyList<EventLink> Links, IReadOnlyList<ReasonRow> Reasons, ReasonRow? Primary)
{
    /// <summary>A refusal with its reason.</summary>
    public static Admission Refused(string why) => new(false, why, null, [], [], null);
}
