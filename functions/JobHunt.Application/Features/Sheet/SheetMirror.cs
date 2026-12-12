using System.Globalization;
using System.Text;

namespace JobHunt.Application.Features.Sheet;

/// <summary>
/// One pass of the Sheet mirror: the master CSV on the share against Sheet1, the plan SheetPlan makes,
/// written to sheet-mirror/last-plan.tsv every pass and logged to sheet-mirror/mirror.log. In shadow
/// it stops there, so its plan can be set beside the records run's sheet-plan.tsv; on, it appends the
/// planned rows, reads the grid back and checks the count, the numbering and every added cell; an append
/// or read-back that throws is logged as FAILED and the next pass plans from the Sheet as it then reads.
/// Before it plans, it reads merge.log's FIXED lines it has not read (SheetFixLog) and, on, writes columns B to G of each
/// fixed row the Sheet already holds again from the master and reads them back (SheetFixes), so a fix-&lt;Count&gt; file
/// merged after a row was placed reaches the Sheet too. Those are its only two writes: ISheetGrid.AppendAsync and
/// ISheetGrid.RewriteAsync; no display number is written, no cell cleared and no row deleted.
/// </summary>
public sealed class SheetMirror(IMergeStore store, ISheetGrid grid, TimeProvider time)
{
    /// <summary>The mirror's folder on the share.</summary>
    public const string Folder = "sheet-mirror";

    /// <summary>One line a pass.</summary>
    public const string Log = Folder + "/mirror.log";

    /// <summary>The last pass's plan, replaced every pass.</summary>
    public const string LastPlan = Folder + "/last-plan.tsv";

    /// <summary>Runs one pass and returns its log line.</summary>
    /// <param name="mode">Shadow plans only; On appends and checks.</param>
    /// <param name="ct">Stops the pass.</param>
    public async Task<string> RunAsync(SheetMode mode, CancellationToken ct)
    {
        // merge.log first, then the master: every fix a FIXED line names is already in the master read after it.
        var fixLog = new SheetFixLog(store);
        var fixes = await fixLog.ReadAsync(ct);
        var master = TrackerCsvText.ParseExact(TrackerCsvText.Decode(await store.ReadAsync(MergePaths.Master, ct)));
        var before = await grid.ReadAsync(ct);
        await store.EnsureFolderAsync(Folder, ct);
        var fixPlan = SheetFixes.Plan(fixes.Counts, master, before);
        string fixLine = string.Join(" | ", fixPlan.Mismatches.Select(why => "MISMATCH: " + why));
        if (fixPlan.Rewrites.Count > 0 && mode == SheetMode.On)
        {
            try
            {
                foreach (var rewrite in fixPlan.Rewrites)
                {
                    await grid.RewriteAsync(rewrite.SheetRow, rewrite.Cells, ct);
                }
                before = await grid.ReadAsync(ct);
                fixLine = Join(SheetFixes.Check(fixPlan.Rewrites, before), fixLine);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The offset is not kept, so the next pass reads the same FIXED lines and rewrites what still differs.
                await store.AppendAsync(Log, TrackerCsvText.Encode($"{Now():yyyy-MM-dd HH:mm:ss} {(mode == SheetMode.On ? "ON" : "SHADOW")} | FAILED rewriting fixed rows: {ex.GetType().Name}: {ex.Message}; the next pass reads the same fixes again\r\n"), ct);
                throw;
            }
        }
        else if (fixPlan.Rewrites.Count > 0)
        {
            fixLine = Join($"would rewrite {fixPlan.Rewrites.Count} fixed (Counts {string.Join(", ", fixPlan.Rewrites.Select(r => r.Count))})", fixLine);
        }
        if (fixPlan.Held is null)
        {
            await fixLog.KeepAsync(fixes, ct);
        }
        else
        {
            fixLine = Join($"fixed rows held, the offset kept for the next pass: {fixPlan.Held}", fixLine);
        }
        var plan = SheetPlan.Plan(master, before);
        await store.WriteAsync(LastPlan, TrackerCsvText.Encode(Tsv(plan, mode, Now())), ct);
        string line = $"{(mode == SheetMode.On ? "ON" : "SHADOW")} sheet {plan.SheetRows} master {plan.MasterRows} add {plan.Appends.Count}"
            + (plan.Counts.Count > 0 ? $" (Counts {plan.Counts[0]} to {plan.Counts[^1]})" : "")
            + (plan.Reason is null ? "" : $" STOPPED at {plan.StoppedAt?.ToString(CultureInfo.InvariantCulture) ?? "the start"}: {plan.Reason}");
        if (mode == SheetMode.On && plan.Appends.Count > 0)
        {
            try
            {
                await grid.AppendAsync(plan.Appends, ct);
                line += " | " + Check(plan, await grid.ReadAsync(ct));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Some, all or none of the rows may have landed. Nothing is sent again here: the next pass reads the Sheet first
                // and plans from the rows it really holds, so no row can be appended twice.
                await store.AppendAsync(Log, TrackerCsvText.Encode($"{Now():yyyy-MM-dd HH:mm:ss} {line}{(fixLine.Length > 0 ? " | " + fixLine : "")} | FAILED after the plan: {ex.GetType().Name}: {ex.Message}; the next pass reads the Sheet again before it adds anything\r\n"), ct);
                throw;
            }
        }
        line += fixLine.Length > 0 ? " | " + fixLine : "";
        await store.AppendAsync(Log, TrackerCsvText.Encode($"{Now():yyyy-MM-dd HH:mm:ss} {line}\r\n"), ct);
        return line;
    }

    /// <summary>
    /// The read-back after an append: the Sheet holds exactly the rows it held plus the added ones,
    /// numbered 1..N without a gap, and each added row reads back cell for cell as it was sent.
    /// </summary>
    /// <param name="plan">The plan that was appended.</param>
    /// <param name="after">Sheet1 read after the append, the header first.</param>
    public static string Check(SheetPlanResult plan, IReadOnlyList<IReadOnlyList<string>> after)
    {
        var rows = after.Skip(1).Where(row => row.Any(cell => !string.IsNullOrWhiteSpace(cell))).ToList();
        int want = plan.SheetRows + plan.Appends.Count;
        if (rows.Count != want)
        {
            return $"MISMATCH: the Sheet reads {rows.Count} rows after the append, {want} expected";
        }
        for (int i = 0; i < rows.Count; i++)
        {
            if (Cell(rows[i], 0) != (i + 1).ToString(CultureInfo.InvariantCulture))
            {
                return $"MISMATCH: display number {Cell(rows[i], 0)} at Sheet row {i + 2}";
            }
        }
        for (int k = 0; k < plan.Appends.Count; k++)
        {
            var sent = plan.Appends[k];
            var read = rows[plan.SheetRows + k];
            for (int c = 0; c < sent.Count; c++)
            {
                if (!string.Equals(Cell(read, c), (sent[c] ?? string.Empty).Trim(), StringComparison.Ordinal))
                {
                    return $"MISMATCH: Count {plan.Counts[k]} column {(char)('A' + c)} reads back differently";
                }
            }
        }
        return $"VERIFIED {want} rows, 1..{want}, the {plan.Appends.Count} added read back cell for cell";
    }

    /// <summary>The plan as a tab-separated file: a header line of facts, then one line a row to add.</summary>
    public static string Tsv(SheetPlanResult plan, SheetMode mode, DateTime local)
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"# {local:yyyy-MM-dd HH:mm:ss} Central, mode {mode}, sheet {plan.SheetRows}, master {plan.MasterRows}, add {plan.Appends.Count}");
        text.Append(plan.Reason is null ? "\r\n" : $", stopped: {plan.Reason}\r\n");
        text.Append("Count\tDisplay\tPerson\tCompany\tCommunication\tDate\tPhone/Email\tNotes\r\n");
        for (int k = 0; k < plan.Appends.Count; k++)
        {
            text.Append(plan.Counts[k]).Append('\t').Append(string.Join('\t', plan.Appends[k].Select(Flat))).Append("\r\n");
        }
        return text.ToString();
    }

    private static string Join(string first, string rest) => rest.Length == 0 ? first : first + " | " + rest;

    private DateTime Now() => CentralClock.Local(time.GetUtcNow());

    private static string Cell(IReadOnlyList<string> row, int at) => at < row.Count ? (row[at] ?? string.Empty).Trim() : string.Empty;

    private static string Flat(string? cell) => (cell ?? string.Empty).Replace('\t', ' ').Replace("\r", " ", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
}

/// <summary>How the mirror runs, from the SHEET_MIRROR setting.</summary>
public enum SheetMode
{
    /// <summary>The mirror does nothing.</summary>
    Off,

    /// <summary>The mirror reads both records and writes its plan, and adds nothing to the Sheet.</summary>
    Shadow,

    /// <summary>The mirror appends its plan and checks the read-back.</summary>
    On,
}
