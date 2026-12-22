using System.Text.RegularExpressions;
using JobHunt.Domain.Shared.Companies;

namespace JobHunt.Domain.Features.NetworkLog;

/// <summary>What a guard reads besides the row: its threads as Gmail has them now, the sends already counted, BLACKLIST.md and the tracker.</summary>
/// <param name="Thread">The messages of the row's threads together, oldest first, read at send time.</param>
/// <param name="Blacklist">BLACKLIST.md's rows.</param>
/// <param name="CompanySends">Reconnects sent to the row's company in the last 60 days, this pass's included.</param>
/// <param name="SentThisPass">Reconnects this pass has already sent.</param>
/// <param name="Now">The pass's clock.</param>
public sealed record ReconnectContext(ThreadSummary Thread, Blacklist Blacklist, int CompanySends, int SentThisPass, DateTimeOffset Now)
{
    /// <summary>The subject of every thread read, for the ticket marker a shared inbox's reply carries.</summary>
    public IReadOnlyList<string> Subjects { get; init; } = [];

    /// <summary>True when a reconnect already went to the row's company this Central day, by this pass or by Steve's hand.</summary>
    public bool CompanyToday { get; init; }

    /// <summary>True when one of the row's threads would not read, so the guards judged less than all of it.</summary>
    public bool Unread { get; init; }

    /// <summary>The tracker's rows, for a red flag verdict on the address or the company.</summary>
    public IReadOnlyList<string[]> Tracker { get; init; } = [];

    /// <summary>networklog/holds.tsv's rows: a person held to a Central day.</summary>
    public IReadOnlyList<DatedHold> Holds { get; init; } = [];
}

/// <summary>
/// The guards before an email reconnect is drafted or sent, in order; the first that holds is the reason logged and
/// nothing is written for the row: a name or company BLACKLIST.md blocks; a dated hold in holds.tsv before its day; a red flag verdict in the tracker; a former
/// employer; an ATS relay or a no-reply address; a shared mailbox, which is no person; a personal mail address; a
/// thread that would not read; a message from the person still unanswered in any of the row's threads, which is a
/// reply owed and not a reconnect; a reconnect or a draft to the person in the last 21 days, read from the row and
/// from the threads themselves, so one Steve sent by hand counts before any pass has read it; one to the company
/// already today; three to the company in 60 days; and fifteen in one pass.
/// </summary>
public static partial class ReconnectGuards
{
    /// <summary>The days after a reconnect, or a draft of one, before the person may get another.</summary>
    public const int RepeatDays = 21;

    /// <summary>The most reconnects to one company in <see cref="CompanyDays"/>.</summary>
    public const int CompanyCap = 3;

    /// <summary>The company cap's window, the application-limits rule's 60 days.</summary>
    public const int CompanyDays = 60;

    /// <summary>The most reconnects one pass sends: DueRule's Monday cap.</summary>
    public const int PassCap = DueRule.MondayCap;

    /// <summary>How far back a tracker row's red flag verdict holds a reconnect.</summary>
    public const int RedFlagDays = 180;

    /// <summary>The newest threads of a row the guards read; a row can hold more.</summary>
    public const int MaxThreads = 5;

    /// <summary>The verdict the red flag scan writes into a tracker row's Notes.</summary>
    public const string RedVerdict = "RED FLAG: RED";

    /// <summary>The reasons that close the row as well as hold it: no calendar turns a mailbox into a person, or undoes a verdict.</summary>
    public static readonly IReadOnlyList<string> Closing = ["red flag", "shared inbox"];

    /// <summary>The domains a shared inbox or a relay mails from besides the tracking systems of Mail.AtsDomains.</summary>
    public static readonly IReadOnlyList<string> RelayDomains =
    [
        "rippling.com", "breezy-mail.com", "breezy.hr", "ziprecruiter.com", "linkedin.com", "indeed.com", "indeedemail.com", "glassdoor.com",
        "dice.com", "paycomonline.com", "paylocity.com", "adp.com", "ukg.com", "ultipro.com", "applytojob.com", "jazzhr.com",
        "teamtailor.com", "recruitee.com", "bullhornmail.com", "calendly.com", "goodtime.io", "hirevue.com",
    ];

    /// <summary>The reason the row is held, or null when it may go: the first of <see cref="All"/>.</summary>
    /// <param name="row">A due email row.</param>
    /// <param name="c">What the guards read.</param>
    public static string? Hold(Conversation row, ReconnectContext c) => All(row, c).FirstOrDefault();

    /// <summary>Every guard that holds the row, in guard order; empty when it may go.</summary>
    /// <param name="row">A due email row.</param>
    /// <param name="c">What the guards read.</param>
    public static IReadOnlyList<string> All(Conversation row, ReconnectContext c)
    {
        var held = new List<string>();
        string address = row.Email ?? string.Empty;
        string domain = Mail.Domain(address);
        string company = row.Company ?? row.CompanyKey ?? domain;
        if (c.Blacklist.Hit(company, row.FullName) is not null || (row.CompanyKey is { Length: > 0 } key && c.Blacklist.Hit(key) is not null))
        {
            held.Add("blacklist");
        }
        if (DatedHolds.For(row, c.Holds, DateOnly.FromDateTime(CentralClock.Local(c.Now))) is not null)
        {
            held.Add(DatedHolds.Reason);
        }
        if (RedFlag(address, company, c.Tracker, DateOnly.FromDateTime(CentralClock.Local(c.Now))))
        {
            held.Add("red flag");
        }
        if (FormerEmployers.Of(row.Company, domain) is not null)
        {
            held.Add("former employer");
        }
        if (Relay().IsMatch(address))
        {
            held.Add("relay or no-reply");
        }
        if (SharedInbox(row, c.Subjects.Append(c.Thread.Subject)))
        {
            held.Add("shared inbox");
        }
        if (PersonalDomains.All.Contains(domain))
        {
            held.Add("personal address");
        }
        if (c.Unread)
        {
            held.Add("thread not read");
        }
        var steve = c.Thread.Messages.Where(m => m.Outbound || HumanSenderRule.IsSteve(m.From)).Select(m => (DateTimeOffset?)m.At).Max();
        if (c.Thread.Messages.Any(m => !m.Outbound && !HumanSenderRule.IsSteve(m.From) && HumanSenderRule.IsHuman(m.From) && (steve is null || m.At > steve)))
        {
            held.Add("reply owed");
        }
        var last = new[] { steve, row.DraftedAt }.Max();
        if (last is { } at && c.Now < at.AddDays(RepeatDays))
        {
            held.Add("within 21 days");
        }
        if (c.CompanyToday)
        {
            held.Add("company today");
        }
        if (c.CompanySends >= CompanyCap)
        {
            held.Add("company cap");
        }
        if (c.SentThisPass >= PassCap)
        {
            held.Add("pass cap");
        }
        return held;
    }

    /// <summary>
    /// True when the address is a shared mailbox and no person: a role's local part (hr, careers, press, scheduling and
    /// the like, any +tag set aside), a no-reply in the local part or its tag, an Exchange system sender, a tracking
    /// system's or a job board's domain, a ticket marker in a thread's subject, or a greeting that is a mailbox's name
    /// rather than a person's.
    /// </summary>
    /// <param name="row">The row, its address and the first name its greeting would carry.</param>
    /// <param name="subjects">The subjects of the row's threads.</param>
    public static bool SharedInbox(Conversation row, IEnumerable<string> subjects)
    {
        string address = (row.Email ?? string.Empty).Trim().ToLowerInvariant();
        int at = address.LastIndexOf('@');
        string full = at < 0 ? address : address[..at];
        string domain = Mail.Domain(address);
        int plus = full.IndexOf('+', StringComparison.Ordinal);
        string local = plus < 0 ? full : full[..plus];
        string tag = plus < 0 ? string.Empty : full[(plus + 1)..];
        string name = row.FirstName.Trim().TrimEnd(',').Trim();
        return RoleLocal().IsMatch(local)
            || NoReply().IsMatch(local) || NoReply().IsMatch(tag) || local.StartsWith("microsoftexchange", StringComparison.Ordinal)
            || Mail.AtsDomains.Concat(RelayDomains).Any(d => domain == d || domain.EndsWith("." + d, StringComparison.Ordinal))
            || subjects.Any(s => Ticket().IsMatch(s ?? string.Empty))
            || (name.Length > 0 && RoleLocal().IsMatch(name.ToLowerInvariant()))
            || string.Equals(name, row.CompanyKey, StringComparison.OrdinalIgnoreCase) || string.Equals(name, row.Company, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True when a tracker row of the last 180 days that names the address in its Phone/Email cell, or names the company,
    /// carries the red flag scan's RED verdict in its Notes.
    /// </summary>
    /// <param name="address">The row's address.</param>
    /// <param name="company">The row's company, or its domain.</param>
    /// <param name="tracker">The tracker's rows (Count, Person, Company, Communication, Date, Phone/Email, Notes).</param>
    /// <param name="today">The Central day.</param>
    public static bool RedFlag(string address, string company, IReadOnlyList<string[]> tracker, DateOnly today) =>
        tracker.Any(r => r.Length >= 7 && r[6].Contains(RedVerdict, StringComparison.OrdinalIgnoreCase)
            && ApplicationCap.Day(r[4]) is { } day && today.DayNumber - day.DayNumber is >= 0 and <= RedFlagDays
            && ((address.Length > 0 && r[5].Contains(address, StringComparison.OrdinalIgnoreCase)) || (company.Trim().Length > 0 && r[2].Trim().Length > 0 && ApplicationCap.Same(r[2], company))));

    [GeneratedRegex(@"(^|[@.+_-])(no-?reply|do-?not-?reply|lever|greenhouse|ashby(hq)?|workday|myworkday|icims|jobvite)([@.+_-]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex Relay();

    [GeneratedRegex(@"^(hr|hr-?connect|hr-?team|human-?resources|people|people-?ops|people-?team|team|info|hello|hi|contact|support|help|admin|office|press|media|sales|marketing|scheduling|schedule|interviews?|staffing|resumes?|cv|employment|recruit(er|ers|ing|ment)?|talent|talent-?(acquisition|team)|careers?|jobs?|hiring|applications?|apply|candidates?|mail|mailer|system|systemmessage|notifications?|alerts?|updates?|news|newsletter|billing|accounts?|service|customer-?service|feedback|enquir(y|ies)|inquir(y|ies)|webmaster|postmaster|mailer-daemon|seekerteam|hit-reply)$")]
    private static partial Regex RoleLocal();

    [GeneratedRegex("noreply|no-reply|donotreply|do-not-reply")]
    private static partial Regex NoReply();

    [GeneratedRegex(@"ref:[!_]\S*?:ref", RegexOptions.IgnoreCase)]
    private static partial Regex Ticket();
}
