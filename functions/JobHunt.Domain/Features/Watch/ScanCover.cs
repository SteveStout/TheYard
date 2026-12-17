using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Watch;

/// <summary>
/// How much of the watchlist the night's board scan read, from campaign/pass.log: the 1 AM "scan:" line's boards and
/// answered, plus every "scan carry:" line's answered (the carry hours read only boards the night had not read). Judged
/// once a line of the day at 8 AM or later is in the file (the campaign's pass), so the carry hours have had their turn;
/// a night that read under <see cref="Floor"/> of its boards is one DARK line, first on NOT-WORKING.md and the card. A day
/// with no 1 AM line is the run line's to report (W12), not this one's.
/// </summary>
public static partial class ScanCover
{
    /// <summary>The share of the boards a night must read.</summary>
    public const int Floor = 80;

    /// <summary>The DARK line for <paramref name="today"/>, or null when the night read enough, has no scan line, or 8 AM has not written.</summary>
    /// <param name="passLog">campaign/pass.log.</param>
    /// <param name="today">The Central day.</param>
    public static string? Line(string passLog, DateOnly today)
    {
        string day = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var lines = (passLog ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith(day + " ", StringComparison.Ordinal)).ToList();
        if (lines.LastOrDefault(l => Night().IsMatch(l)) is not { } night || !lines.Any(l => l.Length >= 13 && int.TryParse(l.AsSpan(11, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int hour) && hour >= 8))
        {
            return null;
        }
        var m = Night().Match(night);
        int total = Count(m, "boards"), read = Count(m, "answered") + lines.Select(l => Carry().Match(l)).Where(c => c.Success).Sum(c => Count(c, "answered"));
        if (total == 0 || read * 100 >= Floor * total)
        {
            return null;
        }
        return $"{DarkLanes.Prefix}The night's board scan read {read} of {total} boards ({read * 100 / total}%), under {Floor}%. "
            + $"Why: {total - read} boards were left at the 8-minute budget or did not answer. "
            + "Fix: the unread boards are read first at the next 1 AM scan, and its carry hours, 2 to 5 AM, read on past the budget.";
    }

    private static int Count(Match m, string name) => int.Parse(m.Groups[name].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^\S+ \d{2}:\d{2}:\d{2} scan: (?:FAILED: every board skipped, )?(?<boards>\d+) boards, (?<answered>\d+) answered")]
    private static partial Regex Night();

    [GeneratedRegex(@"^\S+ \d{2}:\d{2}:\d{2} scan carry: (?:FAILED: every board skipped, )?\d+ of \d+ boards unread tonight, (?<answered>\d+) answered")]
    private static partial Regex Carry();
}
