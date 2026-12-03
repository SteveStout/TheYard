using JobHunt.Domain.Features.Outcomes;

namespace JobHunt.Application.Features.Outcomes;

/// <summary>
/// The outcomes tables as the pass sees them (ADR: Outcomes and reasons: the model proposes rows, code admits them): one
/// read of everything the planner and admission need, the plan written in one transaction with the watermark moved
/// last, the model state of opportunities, staged lines and their verdicts, and one admitted file in one transaction.
/// Nothing here deletes, and nothing here touches jobhunt.Tracker. The SQL adapter is the only one in production; tests
/// use a fake.
/// </summary>
public interface IOutcomeStore
{
    /// <summary>The opportunities, links, reasons and watermark as they stand.</summary>
    Task<OutcomeSnapshot> ReadAsync(CancellationToken ct);

    /// <summary>Writes the plan's opportunities, links, reasons and primaries, then moves the watermark, in one transaction.</summary>
    Task WritePlanAsync(OutcomePlan plan, DateTimeOffset at, CancellationToken ct);

    /// <summary>Sets the model state of the opportunities with these keys.</summary>
    Task MarkAsync(IReadOnlyCollection<string> keys, string state, DateTimeOffset at, CancellationToken ct);

    /// <summary>Writes one file's lines to staging as pending; a line already staged is left as it is.</summary>
    Task StageAsync(string batch, IReadOnlyList<StagedLine> lines, DateTimeOffset at, CancellationToken ct);

    /// <summary>Writes what one file's admitted lines change and every line's verdict, in one transaction.</summary>
    Task AdmitAsync(string batch, IReadOnlyList<(StagedLine Line, Admission Verdict)> judged, DateTimeOffset at, CancellationToken ct);

    /// <summary>The views as the refresh reads them, with the watermark and the hashes last written.</summary>
    Task<OutcomeReport> ReportAsync(CancellationToken ct);

    /// <summary>Keeps the hashes of the tabs and the stats file just written, and stamps the pass.</summary>
    Task SaveHashesAsync(string? sheetHash, string? statsHash, DateTimeOffset at, CancellationToken ct);
}

/// <summary>
/// The Sheet's three outcome tabs, and nothing else of the Sheet: make a tab when it is missing (after the last tab, so
/// Sheet1 keeps its place), replace a tab's whole grid, read a tab back. The Google adapter refuses any name but
/// Opportunities, Reasons and Stats, and OutcomeTabsTests holds the port to these three methods (ADR: Outcomes and
/// reasons: the model proposes rows, code admits them). SheetMirror's port is separate and append-only, and stays so.
/// </summary>
public interface IOutcomeTabs
{
    /// <summary>Adds the tab after the last tab when no tab has the name.</summary>
    Task EnsureAsync(string tab, CancellationToken ct);

    /// <summary>Clears the tab and writes the grid from its first cell.</summary>
    Task ReplaceAsync(string tab, IReadOnlyList<IReadOnlyList<string>> grid, CancellationToken ct);

    /// <summary>The tab's cells as the Sheet hands them back.</summary>
    Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(string tab, CancellationToken ct);
}

/// <summary>Everything the pass reads from the tables in one call.</summary>
/// <param name="Opportunities">Every opportunity.</param>
/// <param name="Events">Every link.</param>
/// <param name="Reasons">Every reason.</param>
/// <param name="Watermark">The highest Count planned.</param>
/// <param name="PairedEmails">The campaign's real sends of the last days that name an application's Count (RULE 87's tag).</param>
public sealed record OutcomeSnapshot(IReadOnlyList<OpportunityDraft> Opportunities, IReadOnlyList<EventLink> Events, IReadOnlyList<ReasonRow> Reasons, int Watermark, IReadOnlyList<PairedEmail>? PairedEmails = null);

/// <summary>One line of an inbox file, as the model wrote it.</summary>
/// <param name="Line">Its number in the file, from one.</param>
/// <param name="Kind">opportunity.</param>
/// <param name="Payload">The JSON as written.</param>
public sealed record StagedLine(int Line, string Kind, string Payload);

/// <summary>The three ways the pass can be switched: off, shadow (plans in memory and writes one file), on.</summary>
public enum OutcomeMode
{
    /// <summary>Does nothing.</summary>
    Off,

    /// <summary>Plans what it would write and writes outcomes/plan-shadow.tsv only.</summary>
    Shadow,

    /// <summary>Writes the tables.</summary>
    On,
}
