namespace JobHunt.Domain.Features.Watch;

/// <summary>
/// How many code heals a Central day has opened, read from HEALED.md, so the ladder's budget and the watch's W18 read one
/// number. A heal item writes an open line, "| 4 heal item (code) | ready\&lt;name&gt;.md; sig=...", and when it is taken
/// back before it ran, a withdrawal line under the same step whose next cell starts with the word "withdrawn" and names
/// the item's file ("withdrawn before it started: J:\dispatch\done\&lt;day&gt;\&lt;name&gt;.withdrawn-&lt;who&gt;.md"). A
/// withdrawal line is written by hand, so only its first word and the item's name are relied on. Neither the withdrawal
/// nor the open it takes back is a heal: a withdrawn item spends none of the day's budget and is no attempt. An open line
/// that names no item counts as an item of its own, which can only over-count, the safe side of a budget.
/// </summary>
public static class HealCount
{
    private const string Step = "| 4 heal item";
    private const string Code = "| 4 heal item (code) |";

    /// <summary>
    /// The code heals opened on a Central day and not withdrawn: each standing open line dated that day under the code
    /// step. A red main's heal writes "(code, red main)" and stays outside the budget.
    /// </summary>
    /// <param name="lines">HEALED.md's lines, every day, so a withdrawal written after its open is seen.</param>
    /// <param name="day">The Central day, yyyy-MM-dd.</param>
    public static int CodeHealsToday(IEnumerable<string> lines, string day) =>
        Standing(lines).Count(l => l.StartsWith($"- {day} ", StringComparison.Ordinal) && l.Contains(Code, StringComparison.Ordinal));

    /// <summary>
    /// The lines in order with every withdrawal line left out and, for each one, the newest open line before it that names
    /// the same item. Walking in order is what lets an item opened again after its withdrawal count once more.
    /// </summary>
    /// <param name="lines">HEALED.md's lines, or the part of them an attempts count reads.</param>
    public static IReadOnlyList<string> Standing(IEnumerable<string> lines)
    {
        var kept = new List<string>();
        foreach (string line in lines)
        {
            if (!Withdrawal(line))
            {
                kept.Add(line);
                continue;
            }
            if (Stem(line) is { } stem && kept.FindLastIndex(l => Stem(l) == stem) is var at and >= 0)
            {
                kept.RemoveAt(at);
            }
        }
        return kept;
    }

    /// <summary>
    /// The item a heal line names, its file name without folder or extension: the cell after the step, cut at its first
    /// ";", then the text after its last backslash, cut at its first ".". So "ready\30-heal-x-20261128.md; sig=..." and a
    /// shadow line's "heal-shadow (heal_mode shadow)\30-heal-x-20261128.md; sig=..." and a withdrawal's
    /// "...\30-heal-x-20261128.withdrawn-y.md" all give 30-heal-x-20261128. Null when the line is no heal line or its cell
    /// names no file (the bare word "ready").
    /// </summary>
    /// <param name="line">One HEALED.md line.</param>
    public static string? Stem(string line)
    {
        if (Result(line) is not { } cell)
        {
            return null;
        }
        string path = cell.Split(';')[0];
        int slash = path.LastIndexOf('\\');
        if (slash < 0)
        {
            return null;
        }
        string name = path[(slash + 1)..];
        int dot = name.IndexOf('.', StringComparison.Ordinal);
        name = (dot < 0 ? name : name[..dot]).Trim();
        return name.Length > 0 ? name : null;
    }

    /// <summary>Whether a heal line takes its item back: the cell after the step starts with the word "withdrawn", any case.</summary>
    /// <param name="line">One HEALED.md line.</param>
    public static bool Withdrawal(string line) =>
        Result(line) is { } cell && new string(cell.TakeWhile(char.IsLetter).ToArray()).Equals("withdrawn", StringComparison.OrdinalIgnoreCase);

    /// <summary>The trimmed cell after a heal line's step cell, or null when the line is no heal line.</summary>
    private static string? Result(string line)
    {
        int at = (line ?? string.Empty).IndexOf(Step, StringComparison.Ordinal);
        int next = at < 0 ? -1 : line!.IndexOf('|', at + 1);
        return next < 0 ? null : line![(next + 1)..].Trim();
    }
}
