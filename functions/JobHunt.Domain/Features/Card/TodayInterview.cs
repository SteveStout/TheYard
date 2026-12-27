// An interview day's card (dispatch/INTERVIEW-DAYS.txt, the same form as NO-EMAIL-DAYS.txt): the interview from the
// calendar, the health lines, and only what expires that day; what else needs him waits a day and leads the next card.
// A calendar that was not read says so in those words and never reads as an empty one.
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Card;

/// <summary>The interview day's parts of the card, and the calendar's unread line.</summary>
public static partial class TodayInterview
{
    /// <summary>The list of interview days on the share, one Central yyyy-MM-dd a line, # for comments.</summary>
    public const string Path = "dispatch/INTERVIEW-DAYS.txt";

    /// <summary>What the card prints where a calendar it could not read would otherwise read as no call.</summary>
    public const string Unread = "calendar unread this run";

    /// <summary>The opening of the line CalendarWeek writes when it could not read the calendar.</summary>
    public const string NotRead = "Interviews: not read";

    /// <summary>Whether the card's day is listed.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static bool Is(TodayInputs inputs) => inputs.InterviewDays.Listed(DateOnly.FromDateTime(inputs.At));

    /// <summary>Whether the day before was listed, so this card leads with what that day held.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static bool HeldYesterday(TodayInputs inputs) => inputs.InterviewDays.Listed(DateOnly.FromDateTime(inputs.At).AddDays(-1));

    /// <summary>How many days back Left for you reads: two the morning after an interview day, so what that day held still shows.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static int LeftDays(TodayInputs inputs) => HeldYesterday(inputs) ? 2 : 1;

    /// <summary>Whether the calendar was not read this run: no call lines at all, or CalendarWeek's "not read" line.</summary>
    /// <param name="calls">The card's call lines.</param>
    public static bool CalendarUnread(IReadOnlyList<string> calls) =>
        calls.Count == 0 || calls.Any(c => c.StartsWith(NotRead, StringComparison.Ordinal));

    /// <summary>The interview section: today's calls from the calendar with who is on each, or why none is shown.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static string Section(TodayInputs inputs)
    {
        var text = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"## INTERVIEW TODAY ({Path} lists {inputs.At:ddd M/d}; Google Calendar)\n\n"));
        if (CalendarUnread(inputs.Calls))
        {
            string why = inputs.Calls.FirstOrDefault() ?? "no read";
            return text.Append(CultureInfo.InvariantCulture, $"- {Unread} ({why}). Open your calendar for the time and the way in.\n\n").ToString();
        }
        string day = inputs.At.ToString("ddd M/d ", CultureInfo.InvariantCulture);
        var today = inputs.Calls.Where(c => c.StartsWith(day, StringComparison.Ordinal) || c.StartsWith("STOP: " + day, StringComparison.Ordinal)).ToList();
        if (today.Count == 0)
        {
            return text.Append("- The calendar was read and holds no call today, though the day is listed: check the calendar yourself.\n\n").ToString();
        }
        foreach (string call in today)
        {
            var who = inputs.Bookings.Where(b => b.At.Date == inputs.At.Date && Names(call, b.At.ToString("h:mm tt", CultureInfo.InvariantCulture)))
                .SelectMany(b => b.Attendees).Distinct(StringComparer.Ordinal).ToList();
            text.Append("- ").Append(call).Append(who.Count > 0 ? $" With: {string.Join(", ", who)}." : string.Empty).Append('\n');
        }
        return text.Append('\n').ToString();
    }

    // Whether the call's own day and time, before its first comma, name the time whole: "11:30 AM" holds "1:30 AM", so a
    // digit before it is a longer time, and a time in the must-answers is another call's.
    private static bool Names(string call, string time)
    {
        string head = call.Contains(',', StringComparison.Ordinal) ? call[..call.IndexOf(',', StringComparison.Ordinal)] : call;
        for (int at = head.IndexOf(time, StringComparison.Ordinal); at >= 0; at = head.IndexOf(time, at + 1, StringComparison.Ordinal))
        {
            if (at == 0 || !char.IsAsciiDigit(head[at - 1]))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The blocks whose own words give today as their deadline ("by 12/18", "before noon today", "expires today"), and the call changes.</summary>
    /// <param name="inputs">The card's inputs.</param>
    /// <param name="blocks">The blocks that need him.</param>
    public static IReadOnlyList<string> Expiring(TodayInputs inputs, IEnumerable<string> blocks)
    {
        string day = inputs.At.ToString("M/d", CultureInfo.InvariantCulture);
        // A block's own words, not the text of a draft it quotes: an email that says "today" is not an ask that expires.
        static string Own(string block) => string.Join('\n', block.Split('\n').Where(l => !l.TrimStart().StartsWith('>')));
        return [.. inputs.CallChanges, .. blocks.Where(b => Deadline().Matches(Own(b)).Any(m => m.Groups["when"].Value is var w
            && (w.Equals("today", StringComparison.OrdinalIgnoreCase) || w.Equals("tonight", StringComparison.OrdinalIgnoreCase) || w == day)))];
    }

    /// <summary>The interview day's line naming what waits for the next morning's card.</summary>
    /// <param name="held">The names of the parts held.</param>
    public static string HeldLine(IReadOnlyList<string> held) => held.Count == 0
        ? "Held for tomorrow's card: nothing else needs you today."
        : $"Held for tomorrow's card, where it leads: {string.Join("; ", held)}.";

    /// <summary>The next morning's first line under the counts, naming the interview day whose items it carries first; null on any other day.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static string? HeldFrom(TodayInputs inputs) => HeldYesterday(inputs)
        ? $"HELD FROM YOUR INTERVIEW DAY ({inputs.At.AddDays(-1):ddd M/d}): what needed you then waited for this card and leads it, below."
        : null;

    [GeneratedRegex(@"\b(?:by|before|until|expires?|deadline|due|closes?)\b[^\n]{0,40}?\b(?<when>today|tonight|\d{1,2}/\d{1,2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex Deadline();
}
