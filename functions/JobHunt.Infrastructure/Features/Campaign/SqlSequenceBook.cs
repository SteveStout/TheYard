using Microsoft.Data.SqlClient;

namespace JobHunt.Infrastructure.Features.Campaign;

/// <summary>
/// campaign.SequenceTouch over the campaign's connection string (<see cref="ISequenceBook"/>): every row replaced in one
/// transaction, so a reader never sees half a pass.
/// </summary>
/// <param name="connectionString">The campaign database's connection string (managed identity, no secret).</param>
public sealed class SqlSequenceBook(string connectionString) : ISequenceBook
{
    /// <inheritdoc />
    public async Task ReplaceAsync(IReadOnlyList<SequenceTouchRow> rows, CancellationToken ct)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(ct);
        await using (var clear = SqlCampaignStore.Command(connection, CampaignSql.ClearSequence))
        {
            clear.Transaction = transaction;
            await clear.ExecuteNonQueryAsync(ct);
        }
        foreach (var row in rows)
        {
            await using var add = SqlCampaignStore.Command(connection, CampaignSql.AddSequenceTouch,
                ("@person", row.PersonKey), ("@company", row.CompanyKey), ("@role", row.RoleTitle), ("@no", (byte)Math.Min(row.TouchNo, 255)),
                ("@channel", row.Channel), ("@sent", row.SentAt), ("@count", row.TrackerCount));
            add.Transaction = transaction;
            await add.ExecuteNonQueryAsync(ct);
        }
        await transaction.CommitAsync(ct);
    }
}
