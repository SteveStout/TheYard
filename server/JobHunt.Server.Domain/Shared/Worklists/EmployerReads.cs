using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>One accepted connection's profile read: the current employer and title on the Experience section, and the verdict.</summary>
/// <param name="Person">The person as the read wrote them.</param>
/// <param name="Employer">The current employer, empty when the profile names none.</param>
/// <param name="Title">The current title, empty when the profile names none.</param>
/// <param name="ReadDate">The day of the read, yyyy-mm-dd.</param>
/// <param name="Closed">True when the person is not a target and is closed for good.</param>
/// <param name="Why">The verdict's reason ("a peer below Senior Manager (Senior .NET Engineer)").</param>
/// <param name="Profile">The profile read, https://www.linkedin.com/in/&lt;name&gt;/, empty when no profile was found.</param>
/// <param name="Purpose">A target's purpose: applied (an application in 60 days), signal (hiring-signal.tsv), research (the research list) or none.</param>
public sealed record EmployerRead(string Person, string Employer, string Title, string ReadDate, bool Closed, string Why, string Profile = "", string Purpose = "");

/// <summary>
/// The employer reads of accepted connections the reply lane could only hold as "company unread" (nightly/accept-employers.tsv:
/// Person, Profile, Employer, Title, ReadDate, Verdict, Why, Purpose; written by J:\dispatch\employers\employers.py after one profile read
/// a person). A closed verdict (no employer on the profile, a recruiter, a vendor, a peer below Senior Manager) turns the hold
/// into a settled one, so the person is retired once and never carried again, and so is a target whose company has no purpose
/// (the reply lane's NETWORK ONLY). A target at a company on hiring-signal.tsv or the research list gets SAMPLE 73 Version A, the
/// approved first message for a person not applied to (<see cref="VersionA"/>), that morning: their one message (RULE 25 as
/// amended). A target at a company with an application is held with the company read until the reply lane drafts Version B.
/// </summary>
public static partial class EmployerReads
{
    /// <summary>The file on the share.</summary>
    public const string Path = "nightly/accept-employers.tsv";

    /// <summary>The reads by person (PersonGate.Name); a later line for the same person replaces an earlier one.</summary>
    /// <param name="tsv">The file's text, or null when it is missing.</param>
    public static IReadOnlyDictionary<string, EmployerRead> Parse(string? tsv)
    {
        var reads = new Dictionary<string, EmployerRead>(StringComparer.Ordinal);
        foreach (string line in (tsv ?? string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n'))
        {
            string[] cells = line.Split('\t');
            if (cells.Length < 7 || cells[0].Trim().Length == 0 || cells[0].Trim() == "Person" || cells[5].Trim() is not ("target" or "closed"))
            {
                continue;
            }
            reads[PersonGate.Name(cells[0])] = new EmployerRead(cells[0].Trim(), cells[2].Trim(), cells[3].Trim(), cells[4].Trim(), cells[5].Trim() == "closed", cells[6].Trim(),
                cells[1].Trim(), cells.Length > 7 ? cells[7].Trim() : string.Empty);
        }
        return reads;
    }

    /// <summary>True when a held reason is the reply lane's "company unread".</summary>
    /// <param name="held">The reason as the reply lane wrote it.</param>
    public static bool Unread(string held) => CompanyUnread().IsMatch(held ?? string.Empty);

    /// <summary>
    /// The hold the read gives: settled for good when closed (LeftOut.Permanent reads "thread closed"), else the company
    /// read, open until the reply lane drafts the follow-up.
    /// </summary>
    /// <param name="read">The read.</param>
    public static string Held(EmployerRead read) => read.Closed
        ? $"not a target: {read.Why}, read on the profile {read.ReadDate}; thread closed"
        : read.Purpose == "none"
            ? $"network only, no purpose: {read.Title} at {read.Employer}, read on the profile {read.ReadDate}, no application in 60 days and not on hiring-signal.tsv or the research list; thread closed"
            : $"company read on the profile {read.ReadDate}: {read.Title} at {read.Employer}; the reply lane drafts the one follow-up on its next run";

    /// <summary>True when the program writes the person's first message itself: a target at a hiring-signal or research company with a profile.</summary>
    /// <param name="read">The read.</param>
    public static bool Writes(EmployerRead read) => !read.Closed && read.Purpose is "signal" or "research" && read.Profile.StartsWith("https://www.linkedin.com/in/", StringComparison.Ordinal);

    /// <summary>
    /// SAMPLE 73 Version A as amended (the Check my work line leads, one link): the approved first message after an accept for a
    /// person not applied to, with the first name and the code left for the program.
    /// </summary>
    /// <param name="person">The person's full name.</param>
    public static string VersionA(string person) =>
        $"{person.Trim().Split(' ')[0]},\n\nThanks for connecting; I appreciate it.\n\nI build with AI and gate it so quality never slides. You can check my work in two minutes:\n\n"
        + "https://theyard.stevenstout.biz/?view=review&r=[code]\n\nI am a Lead / Staff .NET Engineer; I consolidated four apps onto one .NET platform on Azure and cut release cycle time 50%.\n\n"
        + "What is the biggest problem your team is stuck on right now that nobody has been hired to fix yet?\n\nThanks,\nSteve\n";

    [GeneratedRegex(@"\bcompany unread\b", RegexOptions.IgnoreCase)]
    private static partial Regex CompanyUnread();
}
