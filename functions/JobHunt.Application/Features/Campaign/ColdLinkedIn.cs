using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Application.Features.Campaign;

/// <summary>One LinkedIn person the tracker proves cold and quiet: the one message, its day, and what the follow-up needs.</summary>
/// <param name="Name">The person as the tracker names them.</param>
/// <param name="Company">The company, its parenthesised title taken off.</param>
/// <param name="First">The greeting's name.</param>
/// <param name="Role">The role the message named, or null for none.</param>
/// <param name="Day">The Central day the one message went.</param>
/// <param name="Profile">Their LinkedIn page, from the message row.</param>
public sealed record ColdLinkedInPerson(string Name, string Company, string First, string? Role, DateOnly Day, string Profile);

/// <summary>
/// The LinkedIn half of COLDFOLLOWUP outside the campaign: the exec, leader, research and paired-touch
/// people the 6 AM program invited with a note, who accepted, and who got the program's one follow-up message. A person is
/// cold only when the tracker proves it: every row of theirs is that invite, that accept or that one verified message, the
/// invite came first, nobody wrote in, the message was no follow-up of its own, their title reads as no recruiter, and the
/// company is on no never list, no former employer, no rejection or close and no live thread. Anything else is left out:
/// when in doubt about a person, nothing goes.
/// </summary>
public static partial class ColdLinkedIn
{
    /// <summary>The former employers whose people are old coworkers, never cold (RULE 25 as amended 12/5, UNCHANGED).</summary>
    public static readonly IReadOnlyList<string> FormerEmployers = ["Conway", "Storee"];

    /// <summary>The people due a follow-up today, 7 to 13 days after their one message.</summary>
    /// <param name="master">The tracker's rows.</param>
    /// <param name="today">The Central day.</param>
    /// <param name="never">Companies and people that never get one (followup7 never.tsv, BLACKLIST.md), lower-cased.</param>
    public static IReadOnlyList<ColdLinkedInPerson> Due(IReadOnlyList<string[]> master, DateOnly today, IReadOnlySet<string> never)
    {
        var found = new List<ColdLinkedInPerson>();
        foreach (var group in master.Where(r => r.Length >= 7 && r[1].Trim().Length > 0).GroupBy(r => Key(r[1]), StringComparer.Ordinal))
        {
            var rows = group.ToList();
            var messages = rows.Where(r => Opening(r).StartsWith("FOLLOW-UP MESSAGE SENT by Claude", StringComparison.Ordinal)).ToList();
            if (messages.Count != 1 || rows.Any(r => !Allowed(r)))
            {
                continue;
            }
            var message = messages[0];
            if (Day(message[4]) is not { } day || !ColdFollowUp.InWindow(day, today) || !Verified(message[6]) || FollowUpText().IsMatch(Sent(message[6])))
            {
                continue;
            }
            var invites = rows.Where(r => Opening(r).StartsWith("CONNECTION REQUEST SENT by Claude", StringComparison.Ordinal)).Select(r => Day(r[4])).OfType<DateOnly>().ToList();
            if (invites.Count == 0 || invites.Min() > day || rows.Any(r => Day(r[4]) is { } d && d < invites.Min()))
            {
                continue;
            }
            string company = Company(message[2]);
            string name = message[1].Trim();
            if (company.Length == 0 || Recruiter().IsMatch(TitleAsRead(message[6]) + " " + message[2]) || Never(never, name, company)
                || master.Any(r => r.Length >= 7 && ApplicationCap.Same(Company(r[2]), company) && Ended().IsMatch(Opening(r)))
                || !LiveThreadRule.Check([company], [.. master.Where(r => Key(r[1]) != group.Key)], today).Allowed)
            {
                continue;
            }
            string head = name.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
            string greeting = Greeting().Match(Sent(message[6])) is { Success: true } g ? g.Groups[1].Value : head;
            if (ColdFollowUp.First(head, name) is not { } first || !string.Equals(first, greeting, StringComparison.OrdinalIgnoreCase)
                || ProfileLink().Match(message[6]) is not { Success: true } profile)
            {
                continue;
            }
            string? role = RoleNamed().Match(Sent(message[6])) is { Success: true } r ? r.Groups[1].Value.Trim() : null;
            found.Add(new ColdLinkedInPerson(name, company, first, role, day, "https://www." + profile.Value.TrimEnd('/') + "/"));
        }
        return [.. found.OrderBy(p => p.Day).ThenBy(p => p.Name, StringComparer.Ordinal)];
    }

    /// <summary>The never list's lower-cased names: followup7's never.tsv values and BLACKLIST.md's names and companies.</summary>
    public static IReadOnlySet<string> NeverNames(string? neverTsv, string? blacklist)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (string line in (neverTsv ?? string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n'))
        {
            string[] cells = line.Split('\t');
            if (!line.StartsWith('#') && cells.Length >= 2 && cells[1].Trim().Length > 0)
            {
                names.Add(cells[1].Trim().ToLowerInvariant());
            }
        }
        foreach (string line in (blacklist ?? string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n'))
        {
            string[] cells = line.Split('|').Select(c => c.Trim()).ToArray();
            if (cells.Length > 5 && cells[1].Length >= 4 && char.IsDigit(cells[1][0]))
            {
                foreach (string cell in new[] { cells[2], cells[4].Split(',')[0] })
                {
                    string value = Regex.Replace(cell, @"\(.*?\)|ALL OF", string.Empty).Trim().ToLowerInvariant();
                    if (value.Length > 2)
                    {
                        names.Add(value);
                    }
                }
            }
        }
        return names;
    }

    /// <summary>The company as the tracker names it, a "(title)" after it taken off.</summary>
    public static string Company(string cell) => Regex.Replace(cell ?? string.Empty, @"\s*\(.*\)\s*$", string.Empty).Trim();

    private static bool Never(IReadOnlySet<string> never, string name, string company) =>
        never.Contains(name.ToLowerInvariant()) || never.Any(n => ApplicationCap.Same(n, company))
        || FormerEmployers.Any(f => ApplicationCap.Same(f, company));

    private static bool Allowed(string[] row) =>
        row[3].Trim().StartsWith("LinkedIn", StringComparison.OrdinalIgnoreCase)
        && (Opening(row).StartsWith("CONNECTION REQUEST SENT by Claude", StringComparison.Ordinal) || Opening(row).StartsWith("INVITE ACCEPTED", StringComparison.Ordinal)
            || Opening(row).StartsWith("FOLLOW-UP MESSAGE SENT by Claude", StringComparison.Ordinal));

    private static bool Verified(string notes) => notes.Contains("Verified", StringComparison.Ordinal) && !notes.Contains("UNVERIFIED", StringComparison.Ordinal);

    private static string Sent(string notes) => notes.IndexOf("Text sent:", StringComparison.Ordinal) is int at and >= 0 ? notes[(at + 10)..].Trim() : string.Empty;

    private static string TitleAsRead(string notes) => TitleLine().Match(notes) is { Success: true } m ? m.Groups[1].Value : string.Empty;

    private static string Opening(string[] row) => row[6].TrimStart();

    private static string Key(string name) => string.Join(' ', name.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static DateOnly? Day(string cell) =>
        DateOnly.TryParseExact((cell ?? string.Empty).Trim(), ["M/d/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    [GeneratedRegex(@"following up|follow up on|have you already filled it|is it a bad idea to stay in contact|SEQUENCE: day 7", RegexOptions.IgnoreCase)]
    private static partial Regex FollowUpText();

    [GeneratedRegex(@"recruit|talent|sourc(er|ing)|human resources|\bHR\b|people (partner|operations|ops)|staffing|acquisition", RegexOptions.IgnoreCase)]
    private static partial Regex Recruiter();

    [GeneratedRegex(@"^\W*(REJECTION|ATS REJECT|STATUS: CLOSED|WITHDR|DECLINE|POLITE ?NO)", RegexOptions.IgnoreCase)]
    private static partial Regex Ended();

    [GeneratedRegex(@"Title as read: ([^.]*)")]
    private static partial Regex TitleLine();

    [GeneratedRegex(@"^([A-Za-z][A-Za-z'\-]*[A-Za-z]),")]
    private static partial Regex Greeting();

    [GeneratedRegex(@"\bon the ([A-Z][^.?!]{2,90}?) role\b")]
    private static partial Regex RoleNamed();

    [GeneratedRegex(@"linkedin\.com/in/[\w%-]+/?")]
    private static partial Regex ProfileLink();
}
