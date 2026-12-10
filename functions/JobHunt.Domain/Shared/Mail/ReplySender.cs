using System.Text.RegularExpressions;

namespace JobHunt.Domain.Shared.Mail;

/// <summary>
/// Mail no reply is drafted to, by who sent it: a job board or an ATS writing for itself (seekerteam@ and phil@ziprecruiter.com,
/// scheduling@ats.rippling.com), a marketing host (linkedin@em.linkedin.com), or a system message (systemmessage@paycomonline.com,
/// "Password Reset Request"). Their domains reach the tracker through an application or an alert, so the job-thread test
/// passes them; on 11/29 the card listed drafts to all four. A relay that carries a person's words (hit-reply@linkedin.com,
/// a recruiter's own address) is not one of them.
/// </summary>
public static partial class ReplySender
{
    /// <summary>The job boards and ATS hosts whose mail is the product's own, keyed the way CompanyKey keys them.</summary>
    public static readonly IReadOnlySet<string> Boards = new HashSet<string>(StringComparer.Ordinal)
    {
        "ziprecruiter.com", "paycomonline.com", "myworkday.com", "myworkdayjobs.com", "icims.com", "jobvite.com", "smartrecruiters.com",
        "workablemail.com", "glassdoor.com", "dice.com", "monster.com", "careerbuilder.com", "simplyhired.com",
    };

    /// <summary>
    /// The relays that carry a person's words under the relay's own address (hit-reply@linkedin.com): the address names
    /// the relay, never the person, so a send to the person is found by the name the line gives, not by the address.
    /// </summary>
    public static readonly IReadOnlySet<string> Relays = new HashSet<string>(StringComparer.Ordinal) { "linkedin.com", "indeedemail.com" };

    /// <summary>Whether the address is a relay's (<see cref="Relays"/>), keyed the way CompanyKey keys it.</summary>
    /// <param name="address">The address.</param>
    public static bool IsRelay(string address) =>
        (address ?? string.Empty).Contains('@', StringComparison.Ordinal) && Relays.Contains(CompanyKey.Of(address!.Trim().ToLowerInvariant()));

    /// <summary>Why no reply is drafted to this sender, or null for a person.</summary>
    /// <param name="address">The address the message came from.</param>
    /// <param name="subject">The message's subject.</param>
    public static string? Of(string address, string subject)
    {
        string from = (address ?? string.Empty).Trim().ToLowerInvariant();
        int at = from.LastIndexOf('@');
        string local = at > 0 ? from[..at] : from;
        string host = at >= 0 ? from[(at + 1)..] : string.Empty;
        if (SystemLocal().IsMatch(local) || SystemSubject().IsMatch(subject ?? string.Empty))
        {
            return "a system message";
        }
        if (Boards.Contains(CompanyKey.Of(host)) || host.StartsWith("ats.", StringComparison.Ordinal))
        {
            return "a job board's or an ATS's mail";
        }
        string first = host.Split('.')[0];
        return host.Count(c => c == '.') >= 2 && MarketingHosts.Contains(first) ? "a marketing sender" : null;
    }

    private static readonly HashSet<string> MarketingHosts = new(StringComparer.Ordinal) { "em", "email", "e", "news", "marketing", "mkt", "mailer", "comms" };

    [GeneratedRegex(@"^(system|systemmessage|do-?not-?reply|postmaster|mailer-daemon|security|verify|password)", RegexOptions.IgnoreCase)]
    private static partial Regex SystemLocal();

    [GeneratedRegex(@"\b(password reset|reset your password|verification code|verify your (email|account)|security code|one-time (passcode|code))\b", RegexOptions.IgnoreCase)]
    private static partial Regex SystemSubject();
}
