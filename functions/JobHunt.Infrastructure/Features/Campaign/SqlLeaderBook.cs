using JobHunt.Application.Features.Campaign;
using Microsoft.Data.SqlClient;

namespace JobHunt.Infrastructure.Features.Campaign;

/// <summary>
/// The domain search's reads (LeaderSearch) and the fit line's posting texts (FitLine) over the campaign and jobhunt schemas,
/// on the campaign's connection string: the companies to ask about in their order, a posting's link once a company's domain
/// is known, the newest stored description of each posting the open leads were named for, and a found leader's row written by
/// the Track A feed's own statements (SqlTrackABook).
/// </summary>
public sealed class SqlLeaderBook(string connectionString) : ILeaderBook, IPostingTexts
{
    private readonly SqlTrackABook feeds = new(connectionString);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> TrackAKeysAsync(DateTimeOffset since, CancellationToken ct) => feeds.TrackAKeysAsync(since, ct);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> PostedKeysAsync(DateTimeOffset since, CancellationToken ct) => feeds.PostedKeysAsync(since, ct);

    /// <inheritdoc />
    public Task<int> CompanyIdAsync(SpoolCompany company, string run, DateTimeOffset at, CancellationToken ct) => feeds.CompanyIdAsync(company, run, at, ct);

    /// <inheritdoc />
    public Task SaveLeadAsync(int companyId, SpoolLead lead, bool? mx, int strength, string inputsHash, string run, DateTimeOffset at, CancellationToken ct) =>
        feeds.SaveLeadAsync(companyId, lead, mx, strength, inputsHash, run, at, ct);

    /// <inheritdoc />
    public async Task<IReadOnlyList<LeaderTarget>> TargetsAsync(DateTimeOffset now, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(CentralClock.Local(now));
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = SqlCommands.Build(connection, CampaignSql.LeaderTargets,
            ("@week", today.AddDays(-TrackAFeed.WindowDays)), ("@weekAt", now.AddDays(-TrackAFeed.WindowDays)), ("@fortnight", today.AddDays(-14)),
            ("@monthAt", now.AddDays(-PostedFeed.CompanyDays)), ("@monthDay", today.AddDays(-PostedFeed.CompanyDays)), ("@boxes", TrackAContacts.GeneralBoxes.Replace('|', ',')));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var targets = new List<LeaderTarget>();
        while (await reader.ReadAsync(ct))
        {
            var kind = (LeaderKind)reader.GetInt32(0);
            string company = reader.GetString(1).Split(SqlCampaignStore.NameSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "";
            DateTimeOffset? applied = kind == LeaderKind.Applied && !reader.IsDBNull(5)
                ? new DateTimeOffset(reader.GetDateTime(5).AddHours(6), CentralClock.Local(now) - now.UtcDateTime)
                : null;
            if (company.Length > 0)
            {
                targets.Add(new LeaderTarget(kind, company, Text(reader, 2), Text(reader, 3), Text(reader, 4), applied));
            }
        }
        return targets;
    }

    /// <inheritdoc />
    public async Task<string?> PostingUrlAsync(string domain, string roleTitle, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = SqlCommands.Build(connection, CampaignSql.LeaderPosting, ("@key", domain), ("@title", roleTitle));
        return await command.ExecuteScalarAsync(ct) as string;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> TextsAsync(IReadOnlyCollection<string> urls, CancellationToken ct)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        if (urls.Count == 0)
        {
            return texts;
        }
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = SqlCommands.Build(connection, CampaignSql.PostingTexts, ("@urls", string.Join('\n', urls)));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            texts.TryAdd(reader.GetString(0), reader.GetString(1));
        }
        return texts;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyDictionary<string, string>> StancesAsync(IReadOnlyCollection<string> urls, CancellationToken ct)
    {
        var stances = new Dictionary<string, string>(StringComparer.Ordinal);
        if (urls.Count == 0)
        {
            return stances;
        }
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = SqlCommands.Build(connection, CampaignSql.PostingStances, ("@urls", string.Join('\n', urls)));
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            stances.TryAdd(reader.GetString(0), reader.GetString(1));
        }
        return stances;
    }

    private static string? Text(SqlDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);
}
