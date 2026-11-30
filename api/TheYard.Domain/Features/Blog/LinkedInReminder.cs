// The day-50 calendar reminder (ADR: LinkedIn posting through the self-serve API): one iCalendar event at 08:00 Central
// on the day the reconnect window opens, carrying the one-tap link, with an alarm at its start. Built from the stored
// expiry, so it is right after every reconnect. Times are written in UTC; lines end CRLF and fold at 75 octets.
using System.Globalization;
using System.Text;

namespace TheYard.Domain.Features.Blog;

/// <summary>The .ics the card's calendar link answers.</summary>
public static class LinkedInReminder
{
    /// <summary>The event's title.</summary>
    public const string Title = "Reconnect LinkedIn posting (one tap)";

    /// <summary>The calendar for one connection.</summary>
    /// <param name="expiresAt">The token's expiry.</param>
    /// <param name="reconnect">The public reconnect link.</param>
    /// <param name="zone">Central time, where 08:00 is read.</param>
    /// <param name="now">The instant the file is made, its DTSTAMP.</param>
    public static string Calendar(DateTimeOffset expiresAt, string reconnect, TimeZoneInfo zone, DateTimeOffset now)
    {
        var day = TimeZoneInfo.ConvertTime(LinkedInClock.ReconnectFrom(expiresAt), zone).Date;
        var start = new DateTimeOffset(day.AddHours(8), zone.GetUtcOffset(day.AddHours(8))).ToUniversalTime();
        string description = $"Your LinkedIn posting connection runs out on {expiresAt.ToUniversalTime():yyyy-MM-dd}. Open this link on a phone signed in to LinkedIn and it renews in one tap: {reconnect}";
        string[] lines =
        [
            "BEGIN:VCALENDAR",
            "VERSION:2.0",
            "PRODID:-//TheYard//LinkedIn posting//EN",
            "CALSCALE:GREGORIAN",
            "METHOD:PUBLISH",
            "BEGIN:VEVENT",
            "UID:linkedin-reconnect-" + expiresAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture) + "@theyard",
            "DTSTAMP:" + Utc(now),
            "DTSTART:" + Utc(start),
            "DTEND:" + Utc(start.AddMinutes(15)),
            "SUMMARY:" + Text(Title),
            "DESCRIPTION:" + Text(description),
            "URL:" + reconnect,
            "BEGIN:VALARM",
            "ACTION:DISPLAY",
            "DESCRIPTION:" + Text(Title),
            "TRIGGER;RELATED=START:PT0S",
            "END:VALARM",
            "END:VEVENT",
            "END:VCALENDAR",
        ];
        var file = new StringBuilder();
        foreach (string line in lines)
        {
            Fold(file, line);
        }
        return file.ToString();
    }

    /// <summary>An instant as iCalendar's UTC form, 20270119T140000Z.</summary>
    private static string Utc(DateTimeOffset at) => at.ToUniversalTime().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    /// <summary>A TEXT value with its backslash, semicolon, comma and line breaks escaped.</summary>
    private static string Text(string value) =>
        value.Replace(@"\", @"\\", StringComparison.Ordinal).Replace(";", @"\;", StringComparison.Ordinal)
            .Replace(",", @"\,", StringComparison.Ordinal).Replace("\n", @"\n", StringComparison.Ordinal);

    /// <summary>Writes one content line, folded at 75 octets with CRLF and a space, never inside a character.</summary>
    private static void Fold(StringBuilder file, string line)
    {
        int octets = 0;
        foreach (char c in line)
        {
            int size = Encoding.UTF8.GetByteCount([c]);
            if (octets + size > 75)
            {
                file.Append("\r\n ");
                octets = 1;
            }
            file.Append(c);
            octets += size;
        }
        file.Append("\r\n");
    }
}
