using Microsoft.Data.SqlClient;

namespace JobHunt.Infrastructure.Features.Campaign;

/// <summary>
/// The record-first writes on campaign.EmailsSent (<see cref="ISendRecords"/>) over the campaign's connection string:
/// the rows still without Gmail ids, a row stamped, and a row turned not sent. SqlCampaignStore hands its three
/// members here so it stays one job a file; nothing here deletes.
/// </summary>
/// <param name="connectionString">The campaign database's connection string (managed identity, no secret).</param>
public sealed class SqlSendRecords(string connectionString) : ISendRecords
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<UnstampedEmail>> UnstampedAsync(DateTimeOffset since, CancellationToken ct)
    {
        await using var connection = await ConnectAsync(ct);
        await using var command = SqlCampaignStore.Command(connection, CampaignSql.Unstamped, ("@since", since));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var open = new List<UnstampedEmail>();
        while (await reader.ReadAsync(ct))
        {
            open.Add(new UnstampedEmail(reader.GetInt64(0), reader.GetInt64(1), reader.GetString(2), reader.GetString(3), reader.GetDateTimeOffset(4)));
        }
        return open;
    }

    /// <inheritdoc />
    public Task StampAsync(long emailId, SentMail sent, CancellationToken ct) =>
        ExecuteAsync(CampaignSql.Stamp, ct, ("@id", emailId), ("@message", sent.MessageId), ("@thread", sent.ThreadId), ("@rfc", sent.RfcMessageId));

    /// <inheritdoc />
    public Task MarkNotSentAsync(long emailId, string reason, CancellationToken ct) =>
        ExecuteAsync(CampaignSql.NotSent, ct, ("@id", emailId), ("@reason", reason.Length <= 400 ? reason : reason[..400]));

    private async Task<SqlConnection> ConnectAsync(CancellationToken ct)
    {
        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        return connection;
    }

    private async Task ExecuteAsync(string sql, CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var connection = await ConnectAsync(ct);
        await using var command = SqlCampaignStore.Command(connection, sql, parameters);
        await command.ExecuteNonQueryAsync(ct);
    }
}
