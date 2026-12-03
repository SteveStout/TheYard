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
                    MatchScore = Number(reader, 18), MatchTier = Number(reader, 19), OutreachArm = Text(reader, 20), PairedAt = At(reader, 21),
                    PairedTrackerCount = Number(reader, 22), PairedLate = reader.GetBoolean(23), BumpDue = reader.IsDBNull(24) ? null : DateOnly.FromDateTime(reader.GetDateTime(24)),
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
        var emails = await RowsAsync(connection, OutreachSql.PairedEmails, r => new PairedEmail(r.GetInt32(0), Text(r, 1), r.GetDateTimeOffset(2), DateOnly.FromDateTime(r.GetDateTime(3))), ct);
        return new OutcomeSnapshot(opportunities, events, reasons, watermark, emails);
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

    /// <inheritdoc />
    public async Task<OutcomeReport> ReportAsync(CancellationToken ct)
    {
        await using var connection = await ConnectAsync(ct);
        var opportunities = await RowsAsync(connection, OutcomeSql.ReportOpportunities, r => new OpportunityView
        {
            Company = r.GetString(0), Agency = Text(r, 1), Role = Text(r, 2), Req = Text(r, 3), Source = Text(r, 4), FirstContact = DateOnly.FromDateTime(r.GetDateTime(5)),
            Stage = r.GetString(6), OutcomeCode = r.GetString(7), Outcome = r.GetString(8), ClosedAt = At(r, 9), ReasonCode = Text(r, 10), ReasonCategory = Text(r, 11),
            Quote = Text(r, 12), Evidence = r.IsDBNull(13) ? null : $"{r.GetString(13)} {r.GetString(14)}", Confidence = Text(r, 15), BookedCall = At(r, 16), PulledAt = At(r, 17),
            LeadMinutes = r.IsDBNull(18) ? null : r.GetInt32(18), PulledAfterBooking = r.GetInt32(19) == 1, LastMinute = r.GetInt32(20) == 1, Counts = Text(r, 21),
            MatchScore = Number(r, 22), MatchTier = Number(r, 23), OutreachArm = Text(r, 24), PairedAt = At(r, 25), PairedTrackerCount = Number(r, 26),
            PairedLate = r.GetBoolean(27), BumpDue = r.IsDBNull(28) ? null : DateOnly.FromDateTime(r.GetDateTime(28)),
        }, ct);
        var reasons = await RowsAsync(connection, OutcomeSql.ReportReasons, r => new ReasonView(r.GetString(0), Text(r, 1), r.GetString(2), r.GetString(3), r.GetString(4), Text(r, 5),
            r.GetString(6), r.GetString(7), r.GetBoolean(8), r.GetString(9), r.GetDateTimeOffset(10)), ct);
        var stats = await RowsAsync(connection, OutcomeSql.ReportStats, r => new StatsView(DateOnly.FromDateTime(r.GetDateTime(0)), r.GetString(1), r.GetString(2), Text(r, 3), Text(r, 4),
            r.GetInt32(5), r.GetInt32(6), r.GetInt32(7)), ct);
        var coverage = await RowsAsync(connection, OutcomeSql.ReportCoverage, r => (r.GetString(0), r.GetInt32(1)), ct);
        var state = await RowsAsync(connection, OutcomeSql.ReportState, r => (r.GetInt32(0), Text(r, 1)?.Trim(), Text(r, 2)?.Trim()), ct);
        var (through, sheet, file) = state.Count > 0 ? state[0] : (0, null, null);
        return new OutcomeReport(opportunities, reasons, stats, coverage, through, sheet, file);
    }

    /// <inheritdoc />
    public async Task SaveHashesAsync(string? sheetHash, string? statsHash, DateTimeOffset at, CancellationToken ct) =>
        await InTransactionAsync((connection, tx) => ExecAsync(connection, tx, OutcomeSql.SaveHashes, ct, ("@sheet", sheetHash), ("@stats", statsHash), ("@at", at)), ct);

    private static async Task<List<T>> RowsAsync<T>(SqlConnection connection, string sql, Func<SqlDataReader, T> row, CancellationToken ct)
    {
        await using var command = SqlCommands.Build(connection, sql);
        command.CommandTimeout = 120;
        await using var reader = await command.ExecuteReaderAsync(ct);
        var rows = new List<T>();
        while (await reader.ReadAsync(ct))
        {
            rows.Add(row(reader));
        }
        return rows;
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
        match_score = o.MatchScore, match_tier = o.MatchTier, outreach_arm = o.OutreachArm, paired_at = o.PairedAt, paired_count = o.PairedTrackerCount,
        paired_late = o.PairedLate, bump_due = o.BumpDue?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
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

    private static int? Number(SqlDataReader reader, int column) => reader.IsDBNull(column) ? null : Convert.ToInt32(reader.GetValue(column), CultureInfo.InvariantCulture);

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
