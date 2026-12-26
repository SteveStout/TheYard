using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.NetworkLog;

/// <summary>
/// What makes a week's nudge stale although the silence is a week old (thread 19f3e503f85d70c3, 12/26): the thread
/// already holds one of Steve's messages carrying the nudge's own lines, so a second would repeat it; or the person's
/// newest message says they are out of office and the window it names has not ended. A window with no end the reader
/// can find is held for <see cref="AwayDays"/> days, the whole of the week's quiet window.
/// </summary>
public static partial class WeekStale
{
    /// <summary>The days an out-of-office line with no end it names is held for.</summary>
    public const int AwayDays = 14;

    /// <summary>The nudge's fixed lines, FOLLOWUP7-v1's and the reconnect's: any one of them in Steve's message makes it a nudge already sent.</summary>
    public static readonly IReadOnlyList<string> NudgeLines = [WeekTemplate.Opening, ReconnectTemplate.StayInContact, ReconnectTemplate.StatusQuestion];

    /// <summary>True when one of Steve's messages before the point already carries a line of the nudge.</summary>
    /// <param name="messages">The thread's messages.</param>
    /// <param name="before">Only messages before this count (the draft's own time, or now).</param>
    public static bool Repeats(IEnumerable<ThreadMessage> messages, DateTimeOffset before) =>
        messages.Where(m => m.At < before && WeekRule.Ours(m)).Select(m => Plain(m.Snippet)).Any(text => NudgeLines.Any(line => text.Contains(Plain(line), StringComparison.Ordinal)));

    /// <summary>The person's newest message, whoever wrote after it; null when they never wrote.</summary>
    public static ThreadMessage? TheirNewest(IEnumerable<ThreadMessage> messages) =>
        messages.Where(m => !WeekRule.Ours(m) && HumanSenderRule.IsHuman(m.From)).OrderBy(m => m.At).LastOrDefault();

    /// <summary>
    /// The Central day an out-of-office line's window ends: a date it names ("until Monday, January 4", "through 12/31"),
    /// else the message's day plus the days or weeks it names ("for the next 10 days"), else <see cref="AwayDays"/> after it.
    /// Null when the text says nothing of being away.
    /// </summary>
    /// <param name="text">The message's words.</param>
    /// <param name="at">When it was sent.</param>
    public static DateOnly? AwayUntil(string text, DateTimeOffset at)
    {
        string words = Regex.Replace(text ?? string.Empty, @"\s+", " ").Replace('\u2019', '\'');
        if (!AwayWords().IsMatch(words))
        {
            return null;
        }
        var sent = DateOnly.FromDateTime(CentralClock.Local(at));
        if (NamedMonth().Match(words) is { Success: true } named
            && DateTime.TryParseExact(named.Groups["month"].Value[..3], "MMM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var month))
        {
            return Next(sent, month.Month, int.Parse(named.Groups["day"].Value, CultureInfo.InvariantCulture));
        }
        if (Numeric().Match(words) is { Success: true } numeric)
        {
            return Next(sent, int.Parse(numeric.Groups["month"].Value, CultureInfo.InvariantCulture), int.Parse(numeric.Groups["day"].Value, CultureInfo.InvariantCulture));
        }
        if (Span().Match(words) is { Success: true } span && Count(span.Groups["n"].Value) is { } n)
        {
            return sent.AddDays(span.Groups["unit"].Value.StartsWith("week", StringComparison.OrdinalIgnoreCase) ? n * 7 : n);
        }
        return sent.AddDays(AwayDays);
    }

    private static DateOnly? Next(DateOnly sent, int month, int day)
    {
        for (int year = sent.Year; year <= sent.Year + 1; year++)
        {
            if (month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(year, month) && new DateOnly(year, month, day) is var date && date >= sent)
            {
                return date;
            }
        }
        return sent.AddDays(AwayDays);
    }

    private static int? Count(string n)
    {
        if (int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out int count))
        {
            return count;
        }
        int word = Array.IndexOf(Words, n.ToLowerInvariant());
        return word > 0 ? word : null;
    }

    private static readonly string[] Words = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve", "thirteen", "fourteen"];

    private static string Plain(string s) => Regex.Replace((s ?? string.Empty).Replace('\u2019', '\'').ToLowerInvariant(), @"[^a-z0-9]+", " ").Trim();

    [GeneratedRegex(@"\b(out of (the )?office|OOO|on (vacation|holiday|leave|PTO|annual leave|parental leave)|away from (the )?office|limited access to (e-?mail|my email))\b", RegexOptions.IgnoreCase)]
    private static partial Regex AwayWords();

    [GeneratedRegex(@"\b(until|through|thru|till|back( in the office)?( on)?|returning( on)?|return( to the office)? on)\s+((mon|tues|wednes|thurs|fri|satur|sun)day,?\s+)?(?<month>jan(uary)?|feb(ruary)?|mar(ch)?|apr(il)?|may|june?|july?|aug(ust)?|sep(t|tember)?|oct(ober)?|nov(ember)?|dec(ember)?)\.?\s+(?<day>\d{1,2})(st|nd|rd|th)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex NamedMonth();

    [GeneratedRegex(@"\b(until|through|thru|till|back( in the office)?( on)?|returning( on)?|return( to the office)? on)\s+((mon|tues|wednes|thurs|fri|satur|sun)day,?\s+)?(?<month>\d{1,2})/(?<day>\d{1,2})(/\d{2,4})?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Numeric();

    [GeneratedRegex(@"\bfor (the next |about |roughly )?(?<n>\d{1,2}|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen) (?<unit>days?|weeks?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Span();
}
