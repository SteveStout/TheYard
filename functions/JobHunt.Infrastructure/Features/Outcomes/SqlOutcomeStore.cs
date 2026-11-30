using System.Globalization;
using System.Text.Json;
using JobHunt.Application.Features.Outcomes;
using JobHunt.Domain.Features.Outcomes;
using Microsoft.Data.SqlClient;

namespace JobHunt.Infrastructure.Features.Outcomes;

/// <summary>
/// The outcomes tables over the connection string the campaign uses (managed identity, no secret): one read of every
/// opportunity, link and reason, and each write as a few keyed set statements inside one transaction (OutcomeSql). The
/// watermark moves last, inside the plan's transaction, so it never runs ahead of what was written.
/// </summary>
public sealed class SqlOutcomeStore(string connectionString) : IOutcomeStore
{
    /// <inheritdoc />
    public async Task<OutcomeSnapshot> ReadAsync(CancellationToken ct)
    {
        await using var connection = await ConnectAsync(ct);
        var opportunities = new List<OpportunityDraft>();
        await using (var command = SqlCommands.Build(connection, OutcomeSql.Opportunities))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                string key = reader.GetString(1), companyKey = reader.GetString(3);
                var first = DateOnly.FromDateTime(reader.GetDateTime(8));
                opportunities.Add(new OpportunityDraft
                {
                    Id = reader.GetInt32(0), Key = key, Company = reader.GetString(2), CompanyKey = companyKey, Agency = Text(reader, 4), RoleTitle = Text(reader, 5),
                    RoleKey = OpportunityKeys.RoleOf(key, Text(reader, 5), companyKey), ReqId = Text(reader, 6), Source = Text(reader, 7),
                    FirstContact = first, LastEvent = first, StageId = reader.GetByte(9), OutcomeTypeId = reader.GetByte(10), OutcomeAt = At(reader, 11),
                    NextEventAt = At(reader, 12), PulledAt = At(reader, 13), PulledEventAt = At(reader, 14), PulledEventSource = Text(reader, 15),
                    ModelState = reader.GetString(16), BatchId = reader.GetString(17),
                });
            }
        }
        var events = new List<EventLink>();
        await using (var command = SqlCommands.Build(connection, OutcomeSql.Events))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                events.Add(new EventLink(reader.GetInt32(0), reader.GetString(1), reader.GetString(2)));
            }
        }
        var reasons = new List<ReasonRow>();
        await using (var command = SqlCommands.Build(connection, OutcomeSql.Reasons))
        await using (var reader = await command.ExecuteReaderAsync(ct))
        {
            while (await reader.ReadAsync(ct))
            {
                reasons.Add(new ReasonRow(reader.GetString(0), reader.GetString(1), reader.GetString(2), Text(reader, 3), reader.GetString(4), reader.GetString(5),
                    reader.GetString(6), reader.GetDateTimeOffset(7), reader.GetString(8)));
            }
        }
        await using var mark = SqlCommands.Build(connection, OutcomeSql.Watermark);
        int watermark = await mark.ExecuteScalarAsync(ct) is int n ? n : 0;
        return new OutcomeSnapshot(opportunities, events, reasons, watermark);
    }

    /// <inheritdoc />
    public async Task WritePlanAsync(OutcomePlan plan, DateTimeOffset at, CancellationToken ct)
    {
        string batch = plan.Touched.Select(o => o.BatchId).FirstOrDefault() ?? "plan";
        await InTransactionAsync(async (connection, tx) =>
        {
            await WriteAsync(connection, tx, plan.Touched, plan.Events, plan.Reasons, plan.Primaries.Values, batch, at, ct);
            await ExecAsync(connection, tx, OutcomeSql.MoveWatermark, ct, ("@n", plan.PlannedThrough), ("@at", at));
        }, ct);
    }

    /// <inheritdoc />
    public async Task MarkAsync(IReadOnlyCollection<string> keys, string state, DateTimeOffset at, CancellationToken ct)
    {
        if (keys.Count == 0)
        {
            return;
        }
        await InTransactionAsync((connection, tx) => ExecAsync(connection, tx, OutcomeSql.Mark, ct, ("@keys", JsonSerializer.Serialize(keys)), ("@state", state), ("@at", at)), ct);
    }

    /// <inheritdoc />
    public async Task StageAsync(string batch, IReadOnlyList<StagedLine> lines, DateTimeOffset at, CancellationToken ct)
    {
        string rows = JsonSerializer.Serialize(lines.Select(l => new { line = l.Line, kind = l.Kind, payload = l.Payload }));
        await InTransactionAsync((connection, tx) => ExecAsync(connection, tx, OutcomeSql.Stage, ct, ("@batch", batch), ("@rows", rows)), ct);
    }

    /// <inheritdoc />
    public async Task AdmitAsync(string batch, IReadOnlyList<(StagedLine Line, Admission Verdict)> judged, DateTimeOffset at, CancellationToken ct)
    {
        var admitted = judged.Where(j => j.Verdict.Admitted).Select(j => j.Verdict).ToList();
        string verdicts = JsonSerializer.Serialize(judged.Select(j => new { line = j.Line.Line, verdict = j.Verdict.Admitted ? "admitted" : "refused", why = Cut(j.Verdict.Why, 400) }));
        await InTransactionAsync(async (connection, tx) =>
        {
            await WriteAsync(connection, tx, [.. admitted.Select(a => a.Updated!)], [.. admitted.SelectMany(a => a.Links)], [.. admitted.SelectMany(a => a.Reasons)],
                [.. admitted.Select(a => a.Primary).OfType<ReasonRow>()], batch, at, ct);
            await ExecAsync(connection, tx, OutcomeSql.Verdicts, ct, ("@batch", batch), ("@rows", verdicts), ("@at", at));
        }, ct);
    }

    private static async Task WriteAsync(SqlConnection connection, SqlTransaction tx, IReadOnlyList<OpportunityDraft> opps, IReadOnlyList<EventLink> events,
        IReadOnlyList<ReasonRow> reasons, IEnumerable<ReasonRow> primaries, string batch, DateTimeOffset at, CancellationToken ct)
    {
        if (opps.Count > 0)
        {
            await ExecAsync(connection, tx, OutcomeSql.MergeOpportunities, ct, ("@rows", OpportunityJson(opps)), ("@at", at));
        }
        if (events.Count > 0)
        {
            string rows = JsonSerializer.Serialize(events.Select(e => new { count = e.TrackerCount, key = e.OpportunityKey, rule = e.LinkRule }));
            await ExecAsync(connection, tx, OutcomeSql.InsertEvents, ct, ("@rows", rows), ("@at", at), ("@batch", batch));
        }
        if (reasons.Count > 0)
        {
            string rows = JsonSerializer.Serialize(reasons.Select(r => new { key = r.OpportunityKey, code = r.ReasonCode, stated_by = r.StatedBy, quote = r.Quote, kind = r.EvidenceKind, @ref = r.EvidenceRef, confidence = r.Confidence, by = r.CapturedBy }));
            await ExecAsync(connection, tx, OutcomeSql.InsertReasons, ct, ("@rows", rows), ("@at", at), ("@batch", batch));
        }
        var primary = primaries.ToList();
        if (primary.Count > 0)
        {
            string rows = JsonSerializer.Serialize(primary.Select(p => new { key = p.OpportunityKey, code = p.ReasonCode, @ref = p.EvidenceRef }));
            await ExecAsync(connection, tx, OutcomeSql.SetPrimaries, ct, ("@rows", rows));
        }
    }

    /// <summary>The opportunities as the JSON array MergeOpportunities reads.</summary>
    public static string OpportunityJson(IEnumerable<OpportunityDraft> opps) => JsonSerializer.Serialize(opps.Select(o => new
    {
        key = o.Key, company = Cut(o.Company, 200), company_key = Cut(o.CompanyKey, 200), agency = o.Agency is null ? null : Cut(o.Agency, 200),
        role = o.RoleTitle is null ? null : Cut(o.RoleTitle, 200), req = o.ReqId is null ? null : Cut(o.ReqId, 64), source = o.Source,
        first = o.FirstContact.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), stage = o.StageId, outcome = o.OutcomeTypeId,
        outcome_at = o.OutcomeAt, next_event_at = o.NextEventAt, pulled_at = o.PulledAt, pulled_event_at = o.PulledEventAt,
        pulled_event_source = o.PulledEventSource, model = o.ModelState, batch = Cut(o.BatchId, 40),
    }));

    private static async Task ExecAsync(SqlConnection connection, SqlTransaction tx, string sql, CancellationToken ct, params (string Name, object? Value)[] parameters)
    {
        await using var command = SqlCommands.Build(connection, sql, parameters);
        command.Transaction = tx;
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync(ct);
    }

    private async Task InTransactionAsync(Func<SqlConnection, SqlTransaction, Task> work, CancellationToken ct)
    {
        await using var connection = await ConnectAsync(ct);
        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(ct);
        await work(connection, tx);
        await tx.CommitAsync(ct);
    }

    private static string? Text(SqlDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);

    private static DateTimeOffset? At(SqlDataReader reader, int column) => reader.IsDBNull(column) ? null : reader.GetDateTimeOffset(column);

    private static string Cut(string text, int most) => text.Length > most ? text[..most] : text;

    private async Task<SqlConnection> ConnectAsync(CancellationToken ct)
    {
        var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        return connection;
    }
}
