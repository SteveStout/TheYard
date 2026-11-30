namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// How late a pull came: the minutes from the message that ended it to the booked call it cancelled, counted the way the
/// table's computed column counts them (minute boundaries crossed, DATEDIFF), and the one number that makes a pull last
/// minute. vw_OpportunityLatest repeats the number in one line, and a test holds the two equal.
/// </summary>
public static class LeadTime
{
    /// <summary>A pull this many hours or fewer before the call, or after its start, is last minute.</summary>
    public const int LastMinuteHours = 72;

    /// <summary>The same number in minutes, as the view writes it.</summary>
    public const int LastMinuteMinutes = LastMinuteHours * 60;

    /// <summary>Minutes from the pull to the call, negative when the pull came after the call's start; null without both.</summary>
    public static int? Minutes(DateTimeOffset? pulledAt, DateTimeOffset? eventAt)
    {
        if (pulledAt is not { } pulled || eventAt is not { } at)
        {
            return null;
        }
        long from = pulled.UtcTicks / TimeSpan.TicksPerMinute, to = at.UtcTicks / TimeSpan.TicksPerMinute;
        return (int)(to - from);
    }

    /// <summary>True for a pull of a booked call at or under the line, a pull after the call's start included.</summary>
    public static bool IsLastMinute(int? minutes) => minutes is { } m && m <= LastMinuteMinutes;

    /// <summary>The bucket a lead time falls in, as the view names it; null with no booked call.</summary>
    public static string? Bucket(int? minutes) => minutes switch
    {
        null => null,
        < 0 => "after the call time",
        < 24 * 60 => "under 24 h",
        <= LastMinuteMinutes => "24 to 72 h",
        <= 7 * 24 * 60 => "3 to 7 days",
        _ => "over 7 days",
    };

    /// <summary>Hours to one decimal, as the view shows them.</summary>
    public static decimal? Hours(int? minutes) => minutes is { } m ? Math.Round(m / 60.0m, 1) : null;
}
