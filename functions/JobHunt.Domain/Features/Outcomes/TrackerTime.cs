using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// Times a lane wrote into a tracker row, read as Central and only from the row's own text: every date with a clock
/// time in it ("Tue 12/1 11:30 AM CST", "1:50 PM CST 11/30", "WED 2026-09-02, 11:00 to 11:30 AM CT"). A booked call lies
/// ahead of the row that logs it, so the call's time is the first one after the row's own day; the time of a thing that
/// happened is the first one on the row's own day.
/// </summary>
public static partial class TrackerTime
{
    /// <summary>The booked call's time a row writes: the first date and time after the row's day, else the first at all; null for none.</summary>
    public static DateTimeOffset? DateAndTime(string? text, DateOnly rowDay)
    {
        var all = Candidates(text, rowDay);
        return all.Where(at => DateOnly.FromDateTime(OutcomeClock.Local(at)) > rowDay).Cast<DateTimeOffset?>().FirstOrDefault() ?? all.Cast<DateTimeOffset?>().FirstOrDefault();
    }

    /// <summary>The time a thing happened on the row's day: the first date and time on that day, else a clock time with a Central zone word; null for none.</summary>
    public static DateTimeOffset? OnDay(string? text, DateOnly rowDay)
    {
        var same = Candidates(text, rowDay).Where(at => DateOnly.FromDateTime(OutcomeClock.Local(at)) == rowDay).Cast<DateTimeOffset?>().FirstOrDefault();
        return same ?? (TimeOnlyCentral().Match(text ?? string.Empty) is { Success: true } t
            ? At(rowDay, rowDay.Month.ToString(CultureInfo.InvariantCulture), rowDay.Day.ToString(CultureInfo.InvariantCulture), rowDay.Year.ToString(CultureInfo.InvariantCulture), t.Groups["h"].Value, t.Groups["mi"].Value, t.Groups["ap"].Value)
            : null);
    }

    /// <summary>Every date with a clock time the text writes, in the order it writes them.</summary>
    public static IReadOnlyList<DateTimeOffset> Candidates(string? text, DateOnly rowDay)
    {
        string value = text ?? string.Empty;
        return [.. ((Regex[])[DayThenTime(), TimeThenDay(), IsoThenTime()]).SelectMany(pattern => pattern.Matches(value))
            .OrderBy(m => m.Index)
            .Select(m => At(rowDay, m.Groups["mo"].Value, m.Groups["d"].Value, m.Groups["y"].Value, m.Groups["h"].Value, m.Groups["mi"].Value, m.Groups["ap"].Value))
            .OfType<DateTimeOffset>()];
    }

    private static DateTimeOffset? At(DateOnly rowDay, string month, string day, string year, string hour, string minute, string half)
    {
        int mo = int.Parse(month, CultureInfo.InvariantCulture), d = int.Parse(day, CultureInfo.InvariantCulture);
        int y = year.Length == 4 ? int.Parse(year, CultureInfo.InvariantCulture) : rowDay.Year + (mo < rowDay.Month - 6 ? 1 : 0);
        int h = int.Parse(hour, CultureInfo.InvariantCulture) % 12 + (half.Equals("PM", StringComparison.OrdinalIgnoreCase) ? 12 : 0);
        if (mo is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo))
        {
            return null;
        }
        return OutcomeClock.AtCentral(new DateTime(y, mo, d, h, int.Parse(minute, CultureInfo.InvariantCulture), 0));
    }

    [GeneratedRegex(@"\b(?<mo>\d{1,2})/(?<d>\d{1,2})(?:/(?<y>\d{4}))?,?\s+(?:at\s+)?(?<h>\d{1,2}):(?<mi>\d{2})(?:\s*(?:to|-)\s*\d{1,2}:\d{2})?\s*(?<ap>AM|PM)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DayThenTime();

    [GeneratedRegex(@"\b(?<h>\d{1,2}):(?<mi>\d{2})\s*(?<ap>AM|PM)\s*(?:CST|CDT|Central)?,?\s+(?:on\s+)?(?:\w{3}\s+)?(?<mo>\d{1,2})/(?<d>\d{1,2})(?:/(?<y>\d{4}))?\b", RegexOptions.IgnoreCase)]
    private static partial Regex TimeThenDay();

    [GeneratedRegex(@"\b(?<y>\d{4})-(?<mo>\d{2})-(?<d>\d{2}),?\s+(?:at\s+)?(?<h>\d{1,2}):(?<mi>\d{2})(?:\s*(?:to|-)\s*\d{1,2}:\d{2})?\s*(?<ap>AM|PM)\b", RegexOptions.IgnoreCase)]
    private static partial Regex IsoThenTime();

    [GeneratedRegex(@"\b(?<h>\d{1,2}):(?<mi>\d{2})\s*(?<ap>AM|PM)\s*(?:CST|CDT|Central)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TimeOnlyCentral();
}
