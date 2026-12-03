using System.Globalization;
using System.Text.RegularExpressions;
using JobHunt.Domain.Shared.Tracker;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>RULE 87's tag on one application, the seven columns jobhunt.Opportunity gains for it.</summary>
/// <param name="MatchScore">The MATCH score its row carries, 1 to 10, or null.</param>
/// <param name="MatchTier">Its tier, 1 to 3, or null when the row carries no MATCH marker (sent before the markers).</param>
/// <param name="OutreachArm">applied_plus_manager or applied_only.</param>
/// <param name="PairedAt">When the same-day paired touch went, or null.</param>
/// <param name="PairedTrackerCount">That touch's tracker Count, or null.</param>
/// <param name="PairedLate">True when the only verified paired touch came on a later day.</param>
/// <param name="BumpDue">A tier 1 application's fifth business day, a record only: no bump text is approved and none is sent.</param>
public sealed record OutreachTag(int? MatchScore, int? MatchTier, string OutreachArm, DateTimeOffset? PairedAt, int? PairedTrackerCount, bool PairedLate, DateOnly? BumpDue);

/// <summary>
/// RULE 87 item 5's derivation (answer A8), the only code that sets OutreachArm: "applied_plus_manager" only when a tracker
/// row (a) carries "| PAIRED:" for the application's own posting, (b) reads as a verified send (never UNVERIFIED, a draft,
/// a NOT SENT record or a shadow), (c) for an invite, was seen Pending on the sent page ("Verified on the sent page"), and
/// (d) is dated the same Central day as the application. A later day's touch sets PairedLate and leaves "applied_only".
/// The markers are the 6 AM program's (server Pairing), written at the end of Notes; nobody else writes them.
/// </summary>
public static partial class OutreachArms
{
    /// <summary>The arm with a verified, same-day paired touch.</summary>
    public const string Plus = "applied_plus_manager";

    /// <summary>The arm without one.</summary>
    public const string Only = "applied_only";

    /// <summary>The tag for an application row, read against every tracker row.</summary>
    /// <param name="application">The application's seven cells.</param>
    /// <param name="rows">Every tracker row, seven cells each.</param>
    public static OutreachTag Derive(string[] application, IReadOnlyList<string[]> rows)
    {
        DateOnly? day = Day(application[4]);
        Match mark = Mark().Match(application[6]);
        int? score = mark.Success && int.TryParse(mark.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null;
        int? tier = mark.Success ? int.Parse(mark.Groups[2].Value, CultureInfo.InvariantCulture) : null;
        Match posting = Posting().Match(application[6]);
        string key = posting.Success ? $"{posting.Groups[1].Value}/{posting.Groups[2].Value}" : application[2].Trim();
        var touches = rows.Where(row => row.Length >= 7 && Paired().Match(row[6]) is { Success: true } paired
                && string.Equals(paired.Groups[1].Value, key, StringComparison.OrdinalIgnoreCase) && Verified(row[6]))
            .Select(row => (Row: row, Day: Day(row[4])))
            .Where(touch => touch.Day is not null && day is not null && touch.Day >= day)
            .ToList();
        var same = touches.FirstOrDefault(touch => touch.Day == day);
        DateOnly? bump = tier == 1 && day is { } applied ? BusinessDay(applied, 5) : null;
        if (same.Row is null)
        {
            return new OutreachTag(score, tier, Only, null, null, touches.Count > 0, bump);
        }
        return new OutreachTag(score, tier, Plus, At(same.Day!.Value, same.Row[6]), int.TryParse(same.Row[0], NumberStyles.None, CultureInfo.InvariantCulture, out int count) ? count : null, false, bump);
    }

    /// <summary>True for a touch the program verified: never UNVERIFIED, a draft, a NOT SENT record or a shadow; an invite seen Pending on the sent page.</summary>
    /// <param name="notes">The row's Notes.</param>
    public static bool Verified(string notes)
    {
        string opening = notes.TrimStart()[..Math.Min(TrackerRows.OpeningLength, notes.TrimStart().Length)];
        if (notes.Contains("UNVERIFIED", StringComparison.Ordinal) || !notes.Contains("Verified", StringComparison.Ordinal) || NotASend().IsMatch(opening))
        {
            return false;
        }
        return !Invite().IsMatch(opening) || notes.Contains("Verified on the sent page", StringComparison.Ordinal);
    }

    /// <summary>The day <paramref name="count"/> business days after <paramref name="start"/>.</summary>
    /// <param name="start">The first day.</param>
    /// <param name="count">Business days to count.</param>
    public static DateOnly BusinessDay(DateOnly start, int count)
    {
        DateOnly day = start;
        while (count > 0)
        {
            day = day.AddDays(1);
            count -= day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 0 : 1;
        }
        return day;
    }

    private static DateTimeOffset At(DateOnly day, string notes)
    {
        TimeOnly time = Clock().Match(notes) is { Success: true } clock ? new TimeOnly(int.Parse(clock.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(clock.Groups[2].Value, CultureInfo.InvariantCulture)) : TimeOnly.MinValue;
        DateTime local = day.ToDateTime(time);
        return new DateTimeOffset(local, TimeZoneInfo.FindSystemTimeZoneById("America/Chicago").GetUtcOffset(local));
    }

    private static DateOnly? Day(string cell) =>
        DateOnly.TryParseExact((cell ?? string.Empty).Trim(), ["M/d/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    [GeneratedRegex(@"\| MATCH:(\d{1,2}|none) T([123])\b")]
    private static partial Regex Mark();

    [GeneratedRegex(@"\| PAIRED:(\S+)")]
    private static partial Regex Paired();

    [GeneratedRegex(@"(?:https?://)?((?:job-boards|boards)\.greenhouse\.io|jobs\.ashbyhq\.com|jobs\.lever\.co)/([\w.-]+/(?:jobs/)?[\w-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex Posting();

    [GeneratedRegex(@"\b(DRAFT(ED)?|NOT SENT|SHADOW|DRY)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NotASend();

    [GeneratedRegex(@"CONNECTION REQUEST|INVITE", RegexOptions.IgnoreCase)]
    private static partial Regex Invite();

    [GeneratedRegex(@"\b(\d{2}):(\d{2}) Central\b")]
    private static partial Regex Clock();
}
