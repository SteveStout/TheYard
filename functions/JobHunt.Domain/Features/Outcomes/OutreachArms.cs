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
    public static OutreachTag Derive(string[] application, IReadOnlyList<string[]> rows) => Derive(application, rows, []);

    /// <summary>The tag for an application row, read against every tracker row and the campaign's real sends.</summary>
    /// <param name="application">The application's seven cells.</param>
    /// <param name="rows">Every tracker row, seven cells each.</param>
    /// <param name="emails">The campaign emails sent for real (Shadow = 0) to a lead that names an application's Count.</param>
    public static OutreachTag Derive(string[] application, IReadOnlyList<string[]> rows, IReadOnlyList<PairedEmail> emails)
    {
        DateOnly? day = Day(application[4]);
        Match mark = Mark().Match(application[6]);
        int? score = mark.Success && int.TryParse(mark.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null;
        int? tier = mark.Success ? int.Parse(mark.Groups[2].Value, CultureInfo.InvariantCulture) : null;
        string key = PostingKey(application[6]) ?? application[2].Trim();
        var touches = rows.Where(row => row.Length >= 7 && Paired().Match(row[6]) is { Success: true } paired
                && string.Equals(Folded(paired.Groups[1].Value), key, StringComparison.OrdinalIgnoreCase) && Verified(row[6]))
            .Select(row => (Day: Day(row[4]), Row: row))
            .Where(touch => touch.Day is not null)
            .Select(touch => new Touch(touch.Day!.Value, At(touch.Day.Value, touch.Row[6]), Count(touch.Row[0])))
            .Concat(EmailTouches(application, rows, emails))
            .Where(touch => day is not null && touch.Day >= day)
            .ToList();
        DateOnly? bump = tier == 1 && day is { } applied ? BusinessDay(applied, 5) : null;
        if (touches.FirstOrDefault(touch => touch.Day == day) is not { } same)
        {
            return new OutreachTag(score, tier, Only, null, null, touches.Count > 0, bump);
        }
        return new OutreachTag(score, tier, Plus, same.At, same.Count, false, bump);
    }

    /// <summary>True for a touch the program verified: never UNVERIFIED, a draft, a NOT SENT record or a shadow; an invite seen Pending on the sent page.</summary>
    /// <param name="notes">The row's Notes.</param>
    public static bool Verified(string notes) => VerifiedTouch.Is(notes);

    /// <summary>RULE 87's words for an arm, as the Sheet and the scorecard show them; empty for no application.</summary>
    /// <param name="arm">applied_plus_manager, applied_only or null.</param>
    public static string Words(string? arm) => arm switch
    {
        Plus => "applied plus manager message",
        Only => "applied only",
        _ => "",
    };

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

    /// <summary>
    /// A campaign email counts the same way as a tracker row: a real send (never a shadow, never bounced) to a lead that
    /// names this application's Count, whose own tracker row the records run wrote ("CAMPAIGN EMAIL SENT", the Sent
    /// reconciliation, RULE 58) on the same day, found by the email's tagged code. That row's Count is the touch's.
    /// </summary>
    private static IEnumerable<Touch> EmailTouches(string[] application, IReadOnlyList<string[]> rows, IReadOnlyList<PairedEmail> emails)
    {
        if (emails.Count == 0 || Count(application[0]) is not { } applied)
        {
            yield break;
        }
        foreach (var email in emails.Where(e => e.AppliedCount == applied && !string.IsNullOrWhiteSpace(e.RefCode)))
        {
            string code = "r=" + email.RefCode!.Trim();
            var sent = rows.FirstOrDefault(row => row.Length >= 7 && Day(row[4]) == email.CentralDay && Count(row[0]) is { } count && count > applied
                && EmailSentOpening().IsMatch(row[6]) && !NotASend().IsMatch(row[6].TrimStart()[..Math.Min(TrackerRows.OpeningLength, row[6].TrimStart().Length)]) && NamesCode(row[6], code));
            if (sent is not null)
            {
                yield return new Touch(email.CentralDay, email.SentAt, Count(sent[0]));
            }
        }
    }

    private static bool NamesCode(string notes, string code)
    {
        for (int at = notes.IndexOf(code, StringComparison.OrdinalIgnoreCase); at >= 0; at = notes.IndexOf(code, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            if (at + code.Length == notes.Length || !char.IsLetterOrDigit(notes[at + code.Length]))
            {
                return true;
            }
        }
        return false;
    }

    private static int? Count(string cell) => int.TryParse((cell ?? string.Empty).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int count) ? count : null;

    private sealed record Touch(DateOnly Day, DateTimeOffset At, int? Count);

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

    /// <summary>
    /// The posting a row's Notes name, as the PAIRED mark writes it: a Greenhouse embed form
    /// (embed/job_app?for=&lt;board&gt;&amp;token=&lt;job&gt;) is &lt;board&gt;/jobs/&lt;job&gt;, and boards.greenhouse.io is
    /// job-boards.greenhouse.io, the one posting on either host (server Pairing.SamePosting). Null when none is named.
    /// </summary>
    private static string? PostingKey(string notes)
    {
        Match embed = Embed().Match(notes);
        if (embed.Success)
        {
            return $"job-boards.greenhouse.io/{embed.Groups[1].Value}/jobs/{embed.Groups[2].Value}";
        }
        Match posting = Posting().Match(notes);
        return posting.Success ? Folded($"{posting.Groups[1].Value}/{posting.Groups[2].Value}") : null;
    }

    private static string Folded(string posting) =>
        posting.StartsWith("boards.greenhouse.io/", StringComparison.OrdinalIgnoreCase) ? "job-" + posting : posting;

    [GeneratedRegex(@"(?:https?://)?((?:job-boards|boards)\.greenhouse\.io|jobs\.ashbyhq\.com|jobs\.lever\.co)/(?!embed/)([\w.-]+/(?:jobs/)?[\w-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex Posting();

    [GeneratedRegex(@"(?:job-boards|boards)\.greenhouse\.io/embed/job_app(?:/confirmation)?\?(?=\S*?\bfor=([\w-]+))(?=\S*?\btoken=(\d+))", RegexOptions.IgnoreCase)]
    private static partial Regex Embed();

    [GeneratedRegex(@"^\s*(?:CAMPAIGN )?EMAIL SENT\b", RegexOptions.IgnoreCase)]
    private static partial Regex EmailSentOpening();

    [GeneratedRegex(@"\b(DRAFT(ED)?|NOT SENT|SHADOW|DRY)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NotASend();

    [GeneratedRegex(@"\b(\d{2}):(\d{2}) Central\b")]
    private static partial Regex Clock();
}

/// <summary>One campaign email sent for real, as the outcomes pass reads it from campaign.EmailsSent.</summary>
/// <param name="AppliedCount">The tracker Count of the application the lead was written for (campaign.Leads.AppliedCount).</param>
/// <param name="RefCode">The tagged code its links carry, which its tracker row names ("r=code").</param>
/// <param name="SentAt">When it went.</param>
/// <param name="CentralDay">The Central day it counts against the cap.</param>
public sealed record PairedEmail(int AppliedCount, string? RefCode, DateTimeOffset SentAt, DateOnly CentralDay);
