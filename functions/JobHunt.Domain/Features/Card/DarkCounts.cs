// The morning card's first line (RULE 86 item 5): what each sending lane sent on its last day against its cap, and the
// week's booked calls against two, read from the count file dark_lanes.py writes every morning at 07:10. A lane at 0 is
// DARK in bold, and a file that is missing or more than 26 hours old prints UNKNOWN in bold: an unknown is never shown as fine.
using System.Globalization;
using System.Text.RegularExpressions;
using JobHunt.Domain.Shared.Clock;

namespace JobHunt.Domain.Features.Card;

/// <summary>The SENT YESTERDAY line, drawn from dispatch/DARK-COUNTS.md and the week's booked calls.</summary>
public static partial class DarkCounts
{
    /// <summary>The count file on the share, written whole by J:\dispatch\dark_lanes.py.</summary>
    public const string Path = "dispatch/DARK-COUNTS.md";

    /// <summary>The line's opening words.</summary>
    public const string Opening = "SENT YESTERDAY: ";

    /// <summary>The age past which the counts are not trusted: the file is written once a day, so a day and two hours.</summary>
    public static readonly TimeSpan Stale = TimeSpan.FromHours(26);

    /// <summary>The first calls a week the line measures against (RULE 58: two to three).</summary>
    public const int BookedTarget = 2;

    /// <summary>The line when no count file was read at all.</summary>
    public const string Missing = "**" + Opening + "UNKNOWN, counts not written since never: " + Path + " is missing**";

    /// <summary>Each lane as the count file names it, with the word the line gives it, in the line's order.</summary>
    private static readonly (string Key, string Word)[] Lanes = [("messages", "messages"), ("invites", "invites"), ("apply", "applications"), ("campaign", "emails")];

    /// <summary>
    /// RULE 87 item 5's count, drawn after the applications when the file carries it: the applications of the day a verified,
    /// same-day paired touch answered, against every application that day; under all of them **SHORT**, none of them **DARK**.
    /// </summary>
    public const string Paired = "paired";

    /// <summary>
    /// The decision makers reached on the day against the day's target, drawn after the emails when the file carries it: under
    /// the target **SHORT**, at 0 or where the file has its own "DARK: decision-makers" line **DARK**.
    /// </summary>
    public const string DecisionMakers = "decision-makers";

    private static string Mark(long n, string of) =>
        long.TryParse(of, NumberStyles.None, CultureInfo.InvariantCulture, out long all) && all > 0 && n < all ? (n == 0 ? "**DARK** " : "**SHORT** ") : string.Empty;

    /// <summary>When the file says it was written, or null when its title line is not there.</summary>
    /// <param name="text">The count file's text.</param>
    public static DateTimeOffset? Written(string text) =>
        WrittenLine().Match(text ?? string.Empty) is { Success: true } m
            ? DateTimeOffset.ParseExact(m.Groups[1].Value, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal)
            : null;

    /// <summary>
    /// The card's first line: each lane's count against its target, **DARK** before a lane at 0, then the week's booked
    /// calls, then after " || " the day's floors when the file carries a <see cref="Floors"/> line; or the bold UNKNOWN line when the file is missing, has no written time, or is older than <see cref="Stale"/>.
    /// </summary>
    /// <param name="text">The count file's text, or null when it is not on the share.</param>
    /// <param name="now">When the card is drawn.</param>
    /// <param name="booked">The calls booked this week, from the funnel log.</param>
    public static string Line(string? text, DateTimeOffset now, long booked)
    {
        if (text is null)
        {
            return Missing;
        }
        if (Written(text) is not { } written)
        {
            return $"**{Opening}UNKNOWN, counts not written since never: {Path} has no written time**";
        }
        if (now - written > Stale)
        {
            return $"**{Opening}UNKNOWN, counts not written since {CentralClock.Local(written).ToString("ddd M/d HH:mm", CultureInfo.InvariantCulture)} CST**";
        }
        var counts = Count().Matches(text).ToDictionary(m => m.Groups["lane"].Value, m => (N: long.Parse(m.Groups["n"].Value, CultureInfo.InvariantCulture), Cap: m.Groups["cap"].Value), StringComparer.Ordinal);
        var parts = Lanes.Select(l => counts.TryGetValue(l.Key, out var c)
            ? $"{l.Word} {(c.N == 0 ? "**DARK** " : string.Empty)}{c.N}/{c.Cap}"
            : $"{l.Word} **UNKNOWN**").ToList();
        if (counts.TryGetValue(Paired, out var p))
        {
            parts.Insert(Lanes.Length - 1, $"paired {Mark(p.N, p.Cap)}{p.N}/{p.Cap}");
        }
        if (counts.TryGetValue(DecisionMakers, out var d))
        {
            string mark = DarkLine().IsMatch(text) ? "**DARK** " : Mark(d.N, d.Cap);
            parts.Add($"decision makers {mark}{d.N}/{d.Cap}");
        }
        string floors = FloorLine().Match(text) is { Success: true } floor ? " || " + floor.Value.Trim() : string.Empty;
        return Opening + string.Join(" | ", parts) + $" | interviews booked this week {booked}/{BookedTarget}" + floors;
    }

    /// <summary>The opening of the day's floors line dark_lanes.py writes, drawn beside the counts when the file is fresh.</summary>
    public const string Floors = "TODAY BY 16:00: ";

    /// <summary>
    /// The reconnect source's report line when the count file carries one and is fresh: dark_lanes.py writes it on Thu 12/24 and
    /// every 14 days after, and the card prints it under the count line. Null on any other day.
    /// </summary>
    /// <param name="text">The count file's text, or null when it is not on the share.</param>
    /// <param name="now">When the card is drawn.</param>
    public static string? Report(string? text, DateTimeOffset now) =>
        text is not null && Written(text) is { } written && now - written <= Stale && ReportLine().Match(text) is { Success: true } line ? line.Value.Trim() : null;

    /// <summary>The card's head: <see cref="Line"/>, and under it, after a blank line, the reconnect report on its day.</summary>
    /// <param name="text">The count file's text, or null when it is not on the share.</param>
    /// <param name="now">When the card is drawn.</param>
    /// <param name="booked">The calls booked this week, from the funnel log.</param>
    public static string Head(string? text, DateTimeOffset now, long booked) =>
        Report(text, now) is { } report ? $"{Line(text, now, booked)}\n\n{report}" : Line(text, now, booked);

    /// <summary>Each lane's "yesterday n/target" from the count file, by the lane's key; empty when the file is missing.</summary>
    /// <param name="text">The count file's text, or null when it is not on the share.</param>
    public static IReadOnlyDictionary<string, (long N, string Cap)> Counts(string? text) =>
        Count().Matches(text ?? string.Empty).GroupBy(m => m.Groups["lane"].Value, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (long.Parse(g.First().Groups["n"].Value, CultureInfo.InvariantCulture), g.First().Groups["cap"].Value), StringComparer.Ordinal);

    /// <summary>The "SUPPLY 0: &lt;lane&gt; (&lt;why&gt;)" lines dark_lanes.py writes for a sending lane whose run had nothing it could send, by lane.</summary>
    /// <param name="text">The count file's text, or null when it is not on the share.</param>
    public static IReadOnlyDictionary<string, string> Supply(string? text) =>
        SupplyLine().Matches(text ?? string.Empty).GroupBy(m => m.Groups["lane"].Value, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Groups["why"].Value.Trim(), StringComparer.Ordinal);

    [GeneratedRegex(@"^SUPPLY 0: (?<lane>[a-z]+(?:-[a-z]+)*) \((?<why>[^\r\n]*)\)\s*$", RegexOptions.Multiline)]
    private static partial Regex SupplyLine();

    [GeneratedRegex(@"^# DARK COUNTS, written by dark_lanes\.py (\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z)", RegexOptions.Multiline)]
    private static partial Regex WrittenLine();

    [GeneratedRegex(@"^(?<lane>[a-z]+(?:-[a-z]+)*): yesterday (?<n>\d+)/(?<cap>\d+|\?)(?: \||\r?$)", RegexOptions.Multiline)]
    private static partial Regex Count();

    [GeneratedRegex(@"^DARK: decision-makers\b", RegexOptions.Multiline)]
    private static partial Regex DarkLine();

    [GeneratedRegex(@"^TODAY BY 16:00: [^\r\n]+", RegexOptions.Multiline)]
    private static partial Regex FloorLine();

    [GeneratedRegex(@"^Reconnect: \d+ sent, \d+ replies, \d+ calls booked since \d{1,2}/\d{1,2}; \d+ left\r?$", RegexOptions.Multiline)]
    private static partial Regex ReportLine();
}
