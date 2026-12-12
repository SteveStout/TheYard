using System.Globalization;

namespace JobHunt.Domain.Features.Sheet;

/// <summary>
/// Which master rows the Sheet lacks and may take now (sheet-procedure.md, "SHEET COUNT IS
/// DISPLAY-ONLY"): Sheet row N+1 holds the master's Nth data row in Count order, column A is the
/// display number 1..N, and the next rows are appended numbered from N+1. The rules are the ones the
/// records run applied by hand. Every Sheet row must still line up with the master row at its place in
/// Person, Company, Communication and Date, so a row the merger moved out or fixed in place stops the
/// pass before anything is added one row off; a row the tracker gate bans, or whose Communication is
/// not a channel name, stops the append there, because the Sheet is in Count order and every later
/// row waits behind it.
/// </summary>
public static class SheetPlan
{
    /// <summary>
    /// The plan for one pass.
    /// </summary>
    /// <param name="master">The master's data rows (no header), each Count, Person, Company, Communication, Date, Phone/Email, Notes.</param>
    /// <param name="grid">Sheet1 as read, the header row first.</param>
    public static SheetPlanResult Plan(IReadOnlyList<string[]> master, IReadOnlyList<IReadOnlyList<string>> grid)
    {
        var ordered = Ordered(master);
        var sheet = DataRows(grid);
        int n = sheet.Count;
        if (n > ordered.Count)
        {
            return SheetPlanResult.Stop(n, ordered.Count, null, $"the Sheet holds {n} rows and the master {ordered.Count}: the Sheet is ahead of the master, so nothing is added");
        }
        if (Misaligned(ordered, sheet, new HashSet<int>()) is { } drift)
        {
            return SheetPlanResult.Stop(n, ordered.Count, null, drift);
        }
        var appends = new List<IReadOnlyList<string>>();
        var counts = new List<string>();
        for (int i = n; i < ordered.Count; i++)
        {
            var row = ordered[i];
            string? why = TrackerGate.Banned(row) is { } banned ? $"Count {row[0]} is banned by the tracker gate: {banned}"
                : !IsChannel(row[3]) ? $"Count {row[0]}'s Communication is not a channel name: '{Short(row[3])}'"
                : null;
            if (why is not null)
            {
                return new SheetPlanResult(n, ordered.Count, appends, counts, int.Parse(row[0].Trim(), CultureInfo.InvariantCulture), why);
            }
            appends.Add([(i + 1).ToString(CultureInfo.InvariantCulture), row[1], row[2], row[3], row[4], row[5], row[6]]);
            counts.Add(row[0].Trim());
        }
        return new SheetPlanResult(n, ordered.Count, appends, counts, null, null);
    }

    /// <summary>The master's data rows that carry a whole-number Count and seven cells, in Count order.</summary>
    /// <param name="master">The master's data rows (no header).</param>
    internal static List<string[]> Ordered(IReadOnlyList<string[]> master) => master
        .Where(row => row.Length >= 7 && int.TryParse(row[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out _))
        .OrderBy(row => int.Parse(row[0].Trim(), CultureInfo.InvariantCulture))
        .ToList();

    /// <summary>Sheet1's data rows as read, the header and any row with no text in it left out.</summary>
    /// <param name="grid">Sheet1 as read, the header row first.</param>
    internal static List<IReadOnlyList<string>> DataRows(IReadOnlyList<IReadOnlyList<string>> grid) =>
        grid.Skip(1).Where(row => row.Any(cell => !string.IsNullOrWhiteSpace(cell))).ToList();

    /// <summary>
    /// Why the Sheet's rows do not line up with the master's, or null when they do: the display numbers run 1..N, and every
    /// Sheet row but the places in <paramref name="skip"/> holds the master row at its place in Person, Company,
    /// Communication and Date. The Sheet must not be ahead of the master.
    /// </summary>
    /// <param name="ordered">The master's rows in Count order.</param>
    /// <param name="sheet">The Sheet's data rows.</param>
    /// <param name="skip">Places (0-based) not compared, the rows a fix changed after they were placed.</param>
    internal static string? Misaligned(List<string[]> ordered, List<IReadOnlyList<string>> sheet, ISet<int> skip)
    {
        for (int i = 0; i < sheet.Count; i++)
        {
            if (Cell(sheet[i], 0) != (i + 1).ToString(CultureInfo.InvariantCulture))
            {
                return $"Sheet row {i + 2} has display number '{Cell(sheet[i], 0)}' where {i + 1} belongs: the numbering is not 1..N, so nothing is added";
            }
        }
        for (int i = 0; i < sheet.Count; i++)
        {
            var row = ordered[i];
            if (!skip.Contains(i) && (!Same(Cell(sheet[i], 1), row[1]) || !Same(Cell(sheet[i], 2), row[2]) || !Same(Cell(sheet[i], 3), row[3]) || !SameDate(Cell(sheet[i], 4), row[4])))
            {
                return $"Sheet display {i + 1} ({Cell(sheet[i], 1)}, {Cell(sheet[i], 2)}, {Short(Cell(sheet[i], 3))}, {Cell(sheet[i], 4)}) is not master Count {row[0]} ({row[1]}, {row[2]}, {Short(row[3])}, {row[4]}): the two records have drifted (a row moved out, or one fixed in place in Person, Company, Communication or Date), so nothing is added";
            }
        }
        return null;
    }

    /// <summary>
    /// True when a Communication cell names a channel (LinkedIn, Email, Phone, an ATS and the like) and
    /// is not a sentence (TrackerChannel holds the rule). Anything else stops the append for a person or
    /// a lane to fix, never for the mirror to guess.
    /// </summary>
    /// <param name="cell">The Communication cell.</param>
    public static bool IsChannel(string? cell) => TrackerChannel.IsChannel(cell);

    /// <summary>The cell at a column, or empty when the grid's row is shorter.</summary>
    internal static string Cell(IReadOnlyList<string> row, int at) => at < row.Count ? (row[at] ?? string.Empty).Trim() : string.Empty;

    /// <summary>Two cells read as the same text: trimmed, case kept.</summary>
    internal static bool Same(string sheet, string? master) => string.Equals(sheet.Trim(), (master ?? string.Empty).Trim(), StringComparison.Ordinal);

    /// <summary>
    /// Two Date cells read as the same day: the same text, or the same date written M/d/yyyy on one side and
    /// yyyy-MM-dd on the other (older Sheet rows carry the second form for the master's first).
    /// </summary>
    private static bool SameDate(string sheet, string? master) =>
        Same(sheet, master) || (Day(sheet) is { } a && Day(master) is { } b && a == b);

    private static DateOnly? Day(string? cell) =>
        DateOnly.TryParseExact((cell ?? string.Empty).Trim(), ["M/d/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static string Short(string? cell) => (cell ?? string.Empty).Length <= 50 ? cell ?? string.Empty : cell![..50] + "...";
}

/// <summary>What one pass would add, and where it stopped if it stopped.</summary>
/// <param name="SheetRows">The Sheet's data rows when read.</param>
/// <param name="MasterRows">The master's data rows when read.</param>
/// <param name="Appends">The rows to add, each display number then Person, Company, Communication, Date, Phone/Email, Notes.</param>
/// <param name="Counts">The master Count of each row to add, in the same order.</param>
/// <param name="StoppedAt">The Count the append stopped at, or null.</param>
/// <param name="Reason">Why it stopped, in a sentence, or null.</param>
public sealed record SheetPlanResult(int SheetRows, int MasterRows, IReadOnlyList<IReadOnlyList<string>> Appends, IReadOnlyList<string> Counts, int? StoppedAt, string? Reason)
{
    /// <summary>A plan that adds nothing, with the reason.</summary>
    public static SheetPlanResult Stop(int sheet, int master, int? at, string reason) => new(sheet, master, [], [], at, reason);

    /// <summary>True when nothing stopped the plan and nothing is missing.</summary>
    public bool InStep => Reason is null && SheetRows + Appends.Count == MasterRows;
}
