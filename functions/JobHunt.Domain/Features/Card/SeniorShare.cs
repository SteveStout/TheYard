using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Card;

/// <summary>
/// The senior third's one card line (about a third of each day's applications go to Senior roles that pay; ADR-125, its
/// addendum): of the applications the tracker dated in the seven days through the day before the card (a row whose
/// opening words say it was submitted), how many were Senior-titled, the title read from the row's "Title as read:" (or
/// "Title:") words, else from the first sentence of its Notes that names a seat, by <see cref="PostingLevel"/>. The
/// morning card and the Tuesday scorecard print it.
/// </summary>
public static partial class SeniorShare
{
    /// <summary>The line's opening words.</summary>
    public const string Opening = "SENIOR SHARE: ";

    /// <summary>The days the line counts, the last of them the day before the card.</summary>
    public const int Days = 7;

    /// <summary>The line for the seven days through <paramref name="through"/>.</summary>
    /// <param name="tracker">The tracker's rows.</param>
    /// <param name="through">The last day counted: the day before the card.</param>
    public static string Line(IEnumerable<string[]> tracker, DateOnly through)
    {
        var rows = tracker.Where(row => row.Length >= 7 && IsApplication(row[6]) && FunnelCount.Date(row[4]) is { } day
            && day <= through && through.DayNumber - day.DayNumber < Days).ToList();
        int senior = rows.Count(row => PostingLevel.Of(Title(row[6])) == PostingLevel.Senior);
        return string.Create(CultureInfo.InvariantCulture, $"{Opening}{senior} of {rows.Count} applications in {Days} days (target a third)");
    }

    /// <summary>
    /// True when a row's opening words record an application: "APPLICATION SUBMITTED" in its first <see cref="OpeningLength"/>
    /// characters, or Notes that open on "SUBMITTED" or "APPLIED". A message, receipt or rejection that mentions an
    /// application further in is not one.
    /// </summary>
    /// <param name="notes">The row's Notes.</param>
    public static bool IsApplication(string notes) =>
        Submitted().IsMatch(notes.TrimStart()[..Math.Min(OpeningLength, notes.TrimStart().Length)]);

    /// <summary>How far into a row's Notes the application words are looked for.</summary>
    public const int OpeningLength = 120;

    /// <summary>The applied title a row's Notes name, or empty when no sentence names a seat.</summary>
    /// <param name="notes">The row's Notes.</param>
    public static string Title(string notes)
    {
        if (TitleWords().Match(notes) is { Success: true } said)
        {
            return said.Groups["title"].Value;
        }
        return Sentence().Split(notes).FirstOrDefault(s => Seat().IsMatch(s)) ?? string.Empty;
    }

    [GeneratedRegex(@"\bTitle(?: as read)?: (?<title>.+?)(?:\. |\.$|$)")]
    private static partial Regex TitleWords();

    [GeneratedRegex(@"\bapplication submitted\b|^\W*(?:submitted|applied)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Submitted();

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex Sentence();

    [GeneratedRegex(@"\b(Engineer|Developer|Architect|Manager|Director|Lead|Head of)\b")]
    private static partial Regex Seat();
}
