using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Shared.Postings;

/// <summary>
/// The 1 AM board scan's line in campaign/pass.log ("scan: 310 boards, 306 answered, ..."), read by the watch's scan cover
/// and by the card's health line from this one pattern.
/// </summary>
public static partial class ScanLine
{
    /// <summary>The line's boards and answered, or null when the line is not the 1 AM scan's.</summary>
    /// <param name="line">One pass.log line.</param>
    public static (int Boards, int Answered)? Read(string line) =>
        Night().Match(line ?? string.Empty) is { Success: true } m
            ? (int.Parse(m.Groups["boards"].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups["answered"].Value, CultureInfo.InvariantCulture))
            : null;

    /// <summary>The 1 AM scan's line, with its boards and answered as named groups.</summary>
    [GeneratedRegex(@"^\S+ \d{2}:\d{2}:\d{2} scan: (?:FAILED: every board skipped, )?(?<boards>\d+) boards, (?<answered>\d+) answered")]
    public static partial Regex Night();
}
