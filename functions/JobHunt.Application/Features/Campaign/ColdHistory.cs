using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// What the tracker says against a cold follow-up by email: the first email of the silence was not our first message to the
/// person (an email, InMail or LinkedIn message of ours went before it; an invite note is no message), or anyone at the
/// company ever rejected, closed or withdrew a process with Steve. Either holds it: cold means the first message to someone
/// with no history, and a company that said no is never chased.
/// </summary>
public static partial class ColdHistory
{
    /// <summary>The Count of an outbound message of ours to the person before the given day, or null when none went.</summary>
    public static string? EarlierOutbound(IReadOnlyList<string[]> master, LeadRecord lead, DateOnly firstEmail) =>
        EarlierOutbound(master, lead.ContactName, lead.CompanyName, firstEmail);

    /// <summary>The same by name and company, for a sequence line with no lead.</summary>
    public static string? EarlierOutbound(IReadOnlyList<string[]> master, string name, string company, DateOnly first) =>
        master.Where(row => row.Length >= 7 && ApplicationCap.Same(row[1], name) && ApplicationCap.Same(ColdLinkedIn.Company(row[2]), company)
                && Day(row[4]) is { } day && day < first && Outbound().IsMatch(row[6]))
            .Select(row => row[0].Trim()).FirstOrDefault();

    /// <summary>The Count of a row at the company that rejected, closed or withdrew, at any time, or null.</summary>
    public static string? CompanyEnded(IReadOnlyList<string[]> master, IReadOnlyList<string> names) =>
        master.Where(row => row.Length >= 7 && names.Any(name => ApplicationCap.Same(ColdLinkedIn.Company(row[2]), name)) && Ended().IsMatch(row[6]))
            .Select(row => row[0].Trim()).FirstOrDefault();

    private static DateOnly? Day(string cell) =>
        DateOnly.TryParseExact((cell ?? string.Empty).Trim(), ["M/d/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    [GeneratedRegex(@"^\W*(CAMPAIGN EMAIL SENT|CAMPAIGN FOLLOW-UP|EMAIL SENT|INMAIL SENT|LINKEDIN MESSAGE SENT|MESSAGE SENT|FOLLOW-UP (EMAIL|MESSAGE) SENT|SENT\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Outbound();

    [GeneratedRegex(@"^\W*(REJECTION|ATS REJECT|STATUS: CLOSED|WITHDR|DECLINE)", RegexOptions.IgnoreCase)]
    private static partial Regex Ended();
}
