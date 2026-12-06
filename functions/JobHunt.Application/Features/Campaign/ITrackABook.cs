namespace JobHunt.Application.Features.Campaign;

/// <summary>What the Track A feed and the posted feed read and write in the campaign's tables.</summary>
public interface ITrackABook
{
    /// <summary>The keys of the companies with a Track A lead applied to since <paramref name="since"/>.</summary>
    Task<IReadOnlyList<string>> TrackAKeysAsync(DateTimeOffset since, CancellationToken ct);

    /// <summary>
    /// The keys of the companies with a Track A lead applied to since <paramref name="since"/>, or a posted lead (PostedFeed)
    /// written since then: the companies that already have their one person by email.
    /// </summary>
    Task<IReadOnlyList<string>> PostedKeysAsync(DateTimeOffset since, CancellationToken ct);

    /// <summary>The company's id, the company written first when the book does not hold it.</summary>
    Task<int> CompanyIdAsync(SpoolCompany company, string run, DateTimeOffset at, CancellationToken ct);

    /// <summary>Writes a lead, as the lead import does.</summary>
    Task SaveLeadAsync(int companyId, SpoolLead lead, bool? mx, int strength, string inputsHash, string run, DateTimeOffset at, CancellationToken ct);
}
