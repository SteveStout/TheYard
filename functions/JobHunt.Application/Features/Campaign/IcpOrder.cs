using JobHunt.Domain.Shared.Companies;

namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The company-fit score's inputs from a lead's row and the research list, and its part of the pass line (IcpScore). The
/// leader point is the leaders lane's own mark: a Track A or posted row it wrote (TrackAFeed, PostedFeed) whose title is an
/// engineering leader's by its order (LeaderTitles.Rank), never an HR or talent backup. The size is the research list's
/// (leaders/remote-dotnet-companies.tsv), the one place the data holds a company's size, so no column is added for it.
/// </summary>
public static class IcpOrder
{
    /// <summary>The research list's sizes by domain, lower case; a row with no size is left out.</summary>
    /// <param name="tsv">The list's text, or null when it is not on the share.</param>
    public static IReadOnlyDictionary<string, int> Sizes(string? tsv) =>
        ResearchList.Parse(tsv).Where(c => c.Size > 0).GroupBy(c => c.Domain, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Size, StringComparer.OrdinalIgnoreCase);

    /// <summary>The score's facts for one lead.</summary>
    /// <param name="lead">The lead.</param>
    /// <param name="sizes">The research list's sizes (Sizes).</param>
    public static IcpInputs Inputs(LeadRecord lead, IReadOnlyDictionary<string, int> sizes) => new(
        lead.Track == 'A' && (TrackAFeed.IsLeadersRun(lead.CreatedBy) || PostedFeed.IsLeader(lead.CreatedBy)) && LeaderTitles.Rank(lead.ContactTitle) >= 0,
        sizes.GetValueOrDefault(lead.Company.Key),
        string.Equals(lead.Company.RemoteStance, nameof(RemoteStance.Remote), StringComparison.Ordinal),
        lead.Company.LastDotNetPostingAt);

    /// <summary>The pass line's part: how many eligible first touches were scored and how many of them went.</summary>
    public static string Line(int scored, int sent) => scored == 0 ? string.Empty : $" | icp: {scored} scored, top {sent} sent";
}
