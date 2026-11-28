using System.Text.RegularExpressions;

namespace JobHunt.Domain.Shared.Tracker;

/// <summary>
/// What a tracker row's Communication cell may hold: a channel name (LinkedIn, Email, Phone, an ATS and the like), never a
/// sentence. The Sheet mirror stops at a row that breaks it, and the merger writes a sentence that opens with a channel word
/// as that word, so both read the one rule here.
/// </summary>
public static partial class TrackerChannel
{
    /// <summary>
    /// True when a Communication cell names a channel and is not a sentence: it opens with a channel word, holds no colon
    /// and is at most forty characters.
    /// </summary>
    /// <param name="cell">The Communication cell.</param>
    public static bool IsChannel(string? cell)
    {
        string value = (cell ?? string.Empty).Trim();
        return value.Length is > 0 and <= 40 && !value.Contains(':', StringComparison.Ordinal) && Channel().IsMatch(value) && !Narrative().IsMatch(value);
    }

    /// <summary>
    /// The channel a Communication sentence opens with ("Email sent: booking reply" reads "Email"), or null when the cell
    /// is already a channel name or opens with no channel word, which leaves it as written for a person or a lane to fix.
    /// </summary>
    /// <param name="cell">The Communication cell.</param>
    public static string? ChannelOf(string? cell)
    {
        string value = (cell ?? string.Empty).Trim();
        return IsChannel(value) || Channel().Match(value) is not { Success: true } lead ? null : lead.Value;
    }

    [GeneratedRegex(@"^(LinkedIn|LinkedId|Email|E-mail|Gmail|Company (Website|Email)|Phone|Video|Interview|Screening|Calendly|Application|Web|Greenhouse|Ashby|Lever|Workday|Workable|JazzHR|Rippling|iCIMS|Jobvite|Dayforce|SuccessFactors|Eightfold|Breezy|Paylocity|Avature|Gem|Dice|Oracle|ADP|SmartRecruiters|BambooHR|Teamtailor|Recruitee|Wellfound|Indeed|ZipRecruiter|Taleo|UKG|Paycom|Pinpoint|Comeet|Personio|Jobscore|Hired|Otta|Built In)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Channel();

    [GeneratedRegex(@"\b(sent|received|drafted|sweep|page \d|replied|by (steve|claude))\b", RegexOptions.IgnoreCase)]
    private static partial Regex Narrative();
}
