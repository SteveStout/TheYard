using System.Globalization;
using JobHunt.Domain.Shared.Clock;

namespace JobHunt.Domain.Shared.Tracker;

/// <summary>
/// A spool file's columns read by the names its header gives them, for a header that names Person and Company in a shape
/// other than the tracker's own. Person, Company, Communication (or Channel), Date, Phone/Email (or Phone, or Email) and
/// Notes go to their tracker columns; every other named cell with a value is carried into Notes as "Name: value", and a
/// Count is dropped because the merger numbers the row. A row with no Date takes the Central day of its Stamp
/// (yyyyMMdd-HHmmssZ) and is refused when it has none, so no row is merged with an empty Date.
/// </summary>
public sealed class SpoolColumns
{
    private static readonly string[] Tracker = ["Count", "Person", "Company", "Communication", "Date", "PhoneEmail", "Notes"];

    /// <summary>The tracker column each name fills, in the tracker's order; the first header cell to give a name wins it.</summary>
    private static readonly string[][] Names = [["Person"], ["Company"], ["Communication", "Channel"], ["Date"], ["PhoneEmail", "Phone", "Email"], ["Notes"]];

    private readonly string[] header;
    private readonly int[] columnOf;
    private readonly int stamp;

    private SpoolColumns(string[] header, int[] columnOf, int stamp)
    {
        this.header = header;
        this.columnOf = columnOf;
        this.stamp = stamp;
    }

    /// <summary>
    /// The columns a header names, or null when the row is no such header: it names no Person or no Company, or it is the
    /// tracker's own (with its Count or without), which the merger reads by position as it always has.
    /// </summary>
    /// <param name="header">The file's first row.</param>
    public static SpoolColumns? Of(string[] header)
    {
        string[] letters = header.Select(TrackerCsvText.Letters).ToArray();
        if (letters.SequenceEqual(Tracker, StringComparer.OrdinalIgnoreCase) || letters.SequenceEqual(Tracker[1..], StringComparer.OrdinalIgnoreCase)) { return null; }
        int[] columnOf = Names.Select(names => Array.FindIndex(letters, l => names.Contains(l, StringComparer.OrdinalIgnoreCase))).ToArray();
        if (columnOf[0] < 0 || columnOf[1] < 0) { return null; }
        return new SpoolColumns(header, columnOf, Array.FindIndex(letters, l => string.Equals(l, "Stamp", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>True when a row's Person, Company, Communication and Date are all empty: never a tracker row.</summary>
    /// <param name="row">A data row under the header.</param>
    public bool IsEmpty(string[] row) => columnOf.Take(4).All(i => Cell(row, i).Trim().Length == 0);

    /// <summary>The row's six tracker cells, or null with the reason it is refused (no Date and no Stamp to read the day from).</summary>
    /// <param name="row">A data row under the header.</param>
    /// <param name="refused">Why the row cannot be merged, when it cannot.</param>
    public string[]? Read(string[] row, out string? refused)
    {
        refused = null;
        string[] cells = columnOf.Select(i => Cell(row, i)).ToArray();
        if (cells[3].Trim().Length == 0)
        {
            if (Day(Cell(row, stamp)) is not { } day)
            {
                refused = "has no Date and no Stamp (yyyyMMdd-HHmmssZ) to read the day from";
                return null;
            }
            cells[3] = day;
        }
        string[] carried = Enumerable.Range(0, Math.Max(row.Length, header.Length))
            .Where(i => !columnOf.Contains(i) && Cell(row, i).Trim().Length > 0 && !string.Equals(TrackerCsvText.Letters(Cell(header, i)), "Count", StringComparison.OrdinalIgnoreCase))
            .Select(i => $"{(Cell(header, i).Trim() is { Length: > 0 } name ? name : $"Column {i + 1}")}: {Cell(row, i).Trim()}")
            .ToArray();
        if (carried.Length > 0) { cells[5] = string.Join("; ", cells[5].Trim() is { Length: > 0 } notes ? [notes, .. carried] : carried); }
        return cells;
    }

    /// <summary>The Central day of a stamp written yyyyMMdd-HHmmssZ, as the tracker writes a Date (M/d/yyyy), or null.</summary>
    /// <param name="stampCell">The row's Stamp cell.</param>
    public static string? Day(string? stampCell) =>
        DateTimeOffset.TryParseExact((stampCell ?? string.Empty).Trim(), "yyyyMMdd-HHmmss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out DateTimeOffset at)
            ? CentralClock.Local(at).ToString("M/d/yyyy", CultureInfo.InvariantCulture)
            : null;

    private static string Cell(string[] row, int i) => i >= 0 && i < row.Length ? row[i] : string.Empty;
}
