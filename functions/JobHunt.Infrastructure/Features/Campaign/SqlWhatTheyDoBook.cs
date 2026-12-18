using JobHunt.Application.Features.Campaign;
using Microsoft.Data.SqlClient;

namespace JobHunt.Infrastructure.Features.Campaign;

/// <summary>
/// The WhatTheyDo fill's reads and its one write (WhatTheyDoFill) on the campaign's connection string: the open leads with an
/// address, no real email and an empty clause, each with the clauses its company's other leads carry, and the clause
/// written onto a lead only while its own is still empty and it is not blocked.
/// </summary>
public sealed class SqlWhatTheyDoBook(string connectionString) : IWhatTheyDoBook
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<WaitingClause>> WaitingAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = SqlCommands.Build(connection, CampaignSql.WaitingClauses);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<(long Id, string Company, string Key, string Names, OtherClause? Other)>();
        while (await reader.ReadAsync(ct))
        {
            rows.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                reader.IsDBNull(4) ? null : new OtherClause(reader.GetInt64(4), reader.GetString(5))));
        }
        return [.. rows.GroupBy(r => r.Id).Select(g => new WaitingClause(g.Key, g.First().Company, g.First().Key,
            g.First().Names.Split(SqlCampaignStore.NameSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            [.. g.Where(r => r.Other is not null).Select(r => r.Other!)]))];
    }

    /// <inheritdoc />
    public async Task<bool> FillAsync(long leadId, string clause, DateTimeOffset at, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var command = SqlCommands.Build(connection, CampaignSql.FillClause, ("@clause", clause), ("@at", at), ("@id", leadId));
        return await command.ExecuteNonQueryAsync(ct) == 1;
    }
}
