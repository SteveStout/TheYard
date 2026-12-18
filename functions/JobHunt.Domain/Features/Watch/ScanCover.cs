using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Watch;

/// <summary>
/// How much of the watchlist the night's board scan read, from campaign/pass.log: the 1 AM "scan:" line's boards and
/// answered, plus every "scan carry:" line's answered (the carry hours read only boards the night had not read). Judged
/// from 6 AM Central, once the last carry hour has had its turn, so the 07:30 card carries the verdict; a night that read under <see cref="Floor"/> of its boards is one DARK line, first on NOT-WORKING.md and the card. A night
/// whose 1 AM run wrote no line is judged from its carry lines, since W12 reads the newest run and a carry that ran passes it;
/// a day with neither is the run line's to report (W12), not this one's.
/// </summary>
public static partial class ScanCover
{
    /// <summary>The share of the boards a night must read.</summary>
    public const int Floor = 80;

    /// <summary>The Central hour the night is judged from: after the last carry hour, 5 AM, and before the 07:30 card.</summary>
    public const int JudgedFrom = 6;

    /// <summary>The DARK line for <paramref name="today"/>, or null when the night read enough, has no scan line, or is not yet judged.</summary>
    /// <param name="passLog">campaign/pass.log.</param>
    /// <param name="today">The Central day.</param>
    /// <param name="hour">The Central hour now; a line of the day written at <see cref="JudgedFrom"/> or later counts as that hour too.</param>
    public static string? Line(string passLog, DateOnly today, int hour = 0)
    {
        string day = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var lines = (passLog ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith(day + " ", StringComparison.Ordinal)).ToList();
        string? night = lines.LastOrDefault(l => Night().IsMatch(l));
        var carries = lines.Select(l => Carry().Match(l)).Where(c => c.Success).ToList();
        if ((night is null && carries.Count == 0)
            || (hour < JudgedFrom && !lines.Any(l => l.Length >= 13 && int.TryParse(l.AsSpan(11, 2), NumberStyles.None, CultureInfo.InvariantCulture, out int at) && at >= JudgedFrom)))
        {
            return null;
        }
        // With no 1 AM line (its run died), the first carry line gives the night's boards and those it found already read.
        int carried = carries.Sum(c => Count(c, "answered"));
        // A board the 1 AM run read but could not mark is unread to the carry, which reads it again: the 1 AM part counts no
        // more boards than the first carry found marked, so that board is counted once.
        int marked = carries.Count > 0 ? Count(carries[0], "of") - Count(carries[0], "unread") : int.MaxValue;
        var (total, read) = night is not null
            ? (Count(Night().Match(night), "boards"), Math.Min(Count(Night().Match(night), "answered"), marked) + carried)
            : (Count(carries[0], "of"), marked + carried);
        if (total == 0 || read * 100 >= Floor * total)
        {
            return null;
        }
        string why = night is not null
            ? $"Why: {total - read} boards were left at the 8-minute budget or did not answer. "
            : $"Why: the 1 AM scan wrote no line, so only the carry hours, 2 to 5 AM, read, and {total - read} boards were left unread. ";
        return $"{DarkLanes.Prefix}The night's board scan read {read} of {total} boards ({read * 100 / total}%), under {Floor}%. " + why
            + "Fix: the unread boards are read first at the next 1 AM scan, and its carry hours, 2 to 5 AM, read on past the budget.";
    }

    private static int Count(Match m, string name) => int.Parse(m.Groups[name].Value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^\S+ \d{2}:\d{2}:\d{2} scan: (?:FAILED: every board skipped, )?(?<boards>\d+) boards, (?<answered>\d+) answered")]
    private static partial Regex Night();

    [GeneratedRegex(@"^\S+ \d{2}:\d{2}:\d{2} scan carry: (?:FAILED: every board skipped, )?(?<unread>\d+) of (?<of>\d+) boards unread tonight, (?<answered>\d+) answered")]
    private static partial Regex Carry();
}
