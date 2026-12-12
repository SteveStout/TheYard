using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Sheet;

/// <summary>
/// Which Sheet rows a fix-&lt;Count&gt; file changed after the mirror placed them, and what each must read now. The merger
/// writes "FIXED Count N in place from fix-....csv" to merge.log once the master holds the fixed row. For each such Count
/// already on the Sheet the row is found by its place (sheet-procedure.md: Sheet row N+1 holds the master's Nth data row in
/// Count order) and columns B to G are rewritten from the master; column A, the display number, is never written. A row
/// is rewritten only when it is still that person at that company and every other Sheet row lines up with the master
/// at its place, so a rewrite can never land one row off: a Person or Company that differs is a MISMATCH and nothing is
/// written, and a Sheet that has drifted elsewhere holds every rewrite until the drift is cleared.
/// </summary>
public static partial class SheetFixes
{
    /// <summary>The Counts the merger's FIXED lines name, each once, in the order first named.</summary>
    /// <param name="log">Whole lines of merge.log.</param>
    public static IReadOnlyList<string> FixedCounts(string log) =>
        [.. Fixed().Matches(log).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)).Distinct()];

    /// <summary>
    /// The rewrites for the fixed Counts. A Count the master no longer holds, or one the Sheet has not reached yet (the
    /// append carries its fixed row), needs none; nor does a row that already reads as the master's.
    /// </summary>
    /// <param name="counts">The fixed Counts, from <see cref="FixedCounts"/>.</param>
    /// <param name="master">The master's data rows (no header).</param>
    /// <param name="grid">Sheet1 as read, the header row first.</param>
    public static SheetFixPlan Plan(IReadOnlyList<string> counts, IReadOnlyList<string[]> master, IReadOnlyList<IReadOnlyList<string>> grid)
    {
        var ordered = SheetPlan.Ordered(master);
        var places = new List<int>();
        for (int at = 1; at < grid.Count; at++)
        {
            if (grid[at].Any(cell => !string.IsNullOrWhiteSpace(cell)))
            {
                places.Add(at);
            }
        }
        var sheet = places.Select(at => grid[at]).ToList();
        var found = new List<(string Count, int Place)>();
        foreach (string count in counts)
        {
            int place = ordered.FindIndex(row => int.Parse(row[0].Trim(), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture) == count);
            if (place >= 0 && place < sheet.Count)
            {
                found.Add((count, place));
            }
        }
        if (found.Count == 0)
        {
            return new SheetFixPlan([], [], null);
        }
        if (sheet.Count > ordered.Count)
        {
            return new SheetFixPlan([], [], $"the Sheet holds {sheet.Count} rows and the master {ordered.Count}");
        }
        if (SheetPlan.Misaligned(ordered, sheet, found.Select(f => f.Place).ToHashSet()) is { } drift)
        {
            return new SheetFixPlan([], [], drift);
        }
        var rewrites = new List<SheetRewrite>();
        var mismatches = new List<string>();
        foreach (var (count, place) in found)
        {
            var row = ordered[place];
            var on = sheet[place];
            if (!SheetPlan.Same(SheetPlan.Cell(on, 1), row[1]) || !SheetPlan.Same(SheetPlan.Cell(on, 2), row[2]))
            {
                mismatches.Add($"fixed Count {count} is at Sheet display {place + 1}, which holds {SheetPlan.Cell(on, 1)} at {SheetPlan.Cell(on, 2)} where the master holds {row[1].Trim()} at {row[2].Trim()}, so it is not rewritten");
                continue;
            }
            string[] cells = [row[1], row[2], row[3], row[4], row[5], row[6]];
            if (cells.Select((cell, k) => SheetPlan.Same(SheetPlan.Cell(on, k + 1), cell)).All(same => same))
            {
                continue;
            }
            rewrites.Add(new SheetRewrite(count, places[place] + 1, cells));
        }
        return new SheetFixPlan(rewrites, mismatches, null);
    }

    /// <summary>The read-back after the rewrites: each rewritten row reads B to G as it was sent, and kept its display number.</summary>
    /// <param name="rewrites">The rewrites that were sent.</param>
    /// <param name="after">Sheet1 read after them, the header first.</param>
    public static string Check(IReadOnlyList<SheetRewrite> rewrites, IReadOnlyList<IReadOnlyList<string>> after)
    {
        foreach (var rewrite in rewrites)
        {
            int at = rewrite.SheetRow - 1;
            var row = at < after.Count ? after[at] : [];
            for (int k = 0; k < rewrite.Cells.Count; k++)
            {
                if (!string.Equals(SheetPlan.Cell(row, k + 1), (rewrite.Cells[k] ?? string.Empty).Trim(), StringComparison.Ordinal))
                {
                    return $"MISMATCH: fixed Count {rewrite.Count} column {(char)('B' + k)} at Sheet row {rewrite.SheetRow} reads back differently";
                }
            }
        }
        return $"REWROTE {rewrites.Count} fixed (Counts {string.Join(", ", rewrites.Select(r => r.Count))}), B to G read back cell for cell";
    }

    [GeneratedRegex(@"\bFIXED Count (\d+) in place from ")]
    private static partial Regex Fixed();
}

/// <summary>What the fixed Counts need on the Sheet.</summary>
/// <param name="Rewrites">The rows to rewrite, in the order their fixes were logged.</param>
/// <param name="Mismatches">One sentence for each fixed row whose Person or Company no longer reads as the master's.</param>
/// <param name="Held">Why no rewrite may run yet (the Sheet does not line up with the master elsewhere), or null.</param>
public sealed record SheetFixPlan(IReadOnlyList<SheetRewrite> Rewrites, IReadOnlyList<string> Mismatches, string? Held);

/// <summary>One Sheet row to rewrite from the master.</summary>
/// <param name="Count">The master Count the row holds.</param>
/// <param name="SheetRow">The row's number on Sheet1, the header being row 1.</param>
/// <param name="Cells">Columns B to G as the master holds them: Person, Company, Communication, Date, Phone/Email, Notes.</param>
public sealed record SheetRewrite(string Count, int SheetRow, IReadOnlyList<string> Cells);
