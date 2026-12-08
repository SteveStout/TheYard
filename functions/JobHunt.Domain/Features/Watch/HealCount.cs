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
    /// The tries a failure signature has had in the given lines: its heal items opened and not withdrawn. A refusal
    /// ("| 4 refused") ran no repair and is never a try, as dispatch_heal.attempts counts (until 12/8 it was one, and two
    /// refusals for the day's budget used up a failure's two tries with nothing run).
    /// </summary>
    /// <param name="lines">HEALED.md's lines after the signature's last landing.</param>
    /// <param name="signature">The failure's signature, "watch:w12-merger".</param>
    public static int Tries(IEnumerable<string> lines, string signature) =>
        Standing(lines).Count(l => l.EndsWith($"sig={signature}", StringComparison.Ordinal) && l.Contains(Step, StringComparison.Ordinal));

    /// <summary>Whether a signature is a lane that sends: dark:, empty: and dropped:, as dispatch_heal.sending reads it.</summary>
    /// <param name="signature">A heal signature.</param>
    public static bool Sending(string signature) =>
        signature.StartsWith("dark:", StringComparison.Ordinal) || signature.StartsWith("empty:", StringComparison.Ordinal) || signature.StartsWith("dropped:", StringComparison.Ordinal);

    /// <summary>Whether a sending code heal was opened on the Central day and not withdrawn.</summary>
    /// <param name="lines">HEALED.md's lines.</param>
    /// <param name="day">The Central day, yyyy-MM-dd.</param>
    public static bool SendingOpened(IEnumerable<string> lines, string day) =>
        Standing(lines).Any(l => l.StartsWith($"- {day} ", StringComparison.Ordinal) && l.Contains("| 4 heal item (code", StringComparison.Ordinal)
            && l.LastIndexOf("sig=", StringComparison.Ordinal) is int at and >= 0 && Sending(l[(at + 4)..]));

    /// <summary>
    /// The hour ("12:00") the day's last code repair is kept to for a sending lane, when this watch failure may not take it
    /// now, else null: only one left, before policy.json's sending_heal_until, no sending heal opened today, and not W9 (the
    /// site down may take either), as dispatch_heal.kept_until reads it.
    /// </summary>
    /// <param name="until">policy.json's sending_heal_until, or null when it is absent.</param>
    /// <param name="local">The Central time now.</param>
    /// <param name="code">The code heals opened today.</param>
    /// <param name="budget">The code heals a day.</param>
    /// <param name="signature">The failure's signature.</param>
    /// <param name="lines">HEALED.md's lines with this tick's.</param>
    public static string? Kept(TimeOnly? until, DateTime local, int code, int budget, string signature, IEnumerable<string> lines) =>
        until is { } hour && budget - code == 1 && !Sending(signature) && signature != "watch:w9-theyard-up" && TimeOnly.FromDateTime(local) < hour
            && !SendingOpened(lines, local.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))
            ? hour.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) : null;

    /// <summary>A refusal's "Tried:" words on NOT-WORKING.md, said plainly; "N heals" is never written for refusals.</summary>
    /// <param name="refused">The refusal as HEALED.md holds it.</param>
    /// <param name="budget">The code heals a day.</param>
    public static string TriedWords(string refused, int budget) =>
        refused.StartsWith("past the budget", StringComparison.Ordinal) ? $"nothing yet, today's {budget} repairs were already used; it is tried again at the next check"
        : refused.StartsWith(KeptWords, StringComparison.Ordinal) ? $"nothing yet, today's last repair is kept for a sending lane until {refused[KeptWords.Length..].Replace(" CST", string.Empty, StringComparison.Ordinal)}; it is tried again at the next check"
        : refused;

    /// <summary>The HEALED.md words of a refusal for the kept repair, before its hour.</summary>
    public const string KeptWords = "the day's last repair is kept for a sending lane until ";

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
