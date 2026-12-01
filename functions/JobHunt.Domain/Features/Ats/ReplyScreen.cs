using System.Globalization;

namespace JobHunt.Domain.Features.Ats;

/// <summary>A person's message as the reply screen reads it.</summary>
/// <param name="Address">The writer's address, lower case.</param>
/// <param name="Name">The writer's display name, or empty.</param>
/// <param name="Subject">The message's subject.</param>
/// <param name="Text">The message's text.</param>
/// <param name="At">When Gmail received it.</param>
/// <param name="JobThread">True when the tracker knows the writer's address or work domain (ReplyDraft.IsJobThread).</param>
/// <param name="SteveWrote">True when Steve has written in the thread, so it is no first contact.</param>
/// <param name="Labels">Gmail's labels on the message.</param>
public sealed record ScreenMessage(string Address, string Name, string Subject, string Text, DateTimeOffset At, bool JobThread, bool SteveWrote, IReadOnlyList<string> Labels);

/// <summary>What the screen read besides the message: BLACKLIST.md, the tracker, and the first contacts it has seen.</summary>
/// <param name="Blacklist">BLACKLIST.md's rows.</param>
/// <param name="Tracker">The tracker's rows (Count, Person, Company, Communication, Date, Phone/Email, Notes).</param>
/// <param name="Seen">The first contacts of the last weeks, for a blast's copies.</param>
public sealed record ScreenFiles(Blacklist Blacklist, IReadOnlyList<string[]> Tracker, IReadOnlyList<SeenContact> Seen);

/// <summary>One first contact the screen judged: when, the sender's company key, and the subject as compared.</summary>
/// <param name="At">When Gmail received it.</param>
/// <param name="Key">The sender's work domain key, or the address itself on a personal domain.</param>
/// <param name="Subject">The subject, Re: and Fwd: set aside, lower case.</param>
public sealed record SeenContact(DateTimeOffset At, string Key, string Subject);

/// <summary>The screen's answer: which check held the message and why, or no check and the first-contact flags that ride along.</summary>
/// <param name="Check">The check that screened it (blacklist, carried, first contact), or null when it passes.</param>
/// <param name="Reason">The reason logged, or null when it passes.</param>
/// <param name="Flags">The first-contact flags found, each code once, in check order.</param>
/// <param name="Company">The sender's company as the tracker names it, else its work domain, else its address.</param>
public sealed record ScreenVerdict(string? Check, string? Reason, IReadOnlyList<string> Flags, string Company)
{
    /// <summary>True when the message gets no item, no draft and no card line.</summary>
    public bool Screened => Reason is not null;
}

/// <summary>
/// The reply screen: a person's message is screened before the reply pass writes a marker or an item
/// for it, by ordered checks and one logged reason, the first that holds. 1, BLACKLIST.md names the sender's address,
/// name or company. 2, a verdict already reached: a tracker row of the last 180 days that names the address, or whose
/// Company is the sender's, carries RED FLAG: RED, F3 DECLINED or CANDIDATE-PAID in its Notes, unless a SCREEN-ALLOW row
/// for the address is as new or newer. 3, first contact, only on a thread Steve has never written in: the flags of
/// FirstContact, one point each; two screen it, one rides in the marker for the drafter. Checks 2 and 3 read only a job
/// thread, the only kind the pass would draft to; the blacklist reads every person's message.
/// </summary>
public static class ReplyScreen
{
    /// <summary>The switch: "on" screens; anything else, unset included, is shadow, which writes what it would screen and changes nothing.</summary>
    public const string Setting = "REPLY_SCREEN";

    /// <summary>The switch's two modes.</summary>
    public const string On = "on", Shadow = "shadow";

    /// <summary>What a screened message is logged under, one tab-separated line a message, by Central day; the card reads it (TodayScreened.Path, held equal by ReplyScreenTests).</summary>
    public static string ScreenedPath(DateOnly day) => $"inbox-pass/screened/{day:yyyy-MM-dd}.tsv";

    /// <summary>What shadow would have screened, the same shape.</summary>
    public static string WouldScreenPath(DateOnly day) => $"inbox-pass/would-screen/{day:yyyy-MM-dd}.tsv";

    /// <summary>The first contacts judged, for a blast's copies (FirstContact's G2).</summary>
    public const string SeenPath = "inbox-pass/screen-seen.tsv";

    /// <summary>How far back a tracker verdict holds: the network log's red flag window, held equal by ReplyScreenTests.</summary>
    public const int VerdictDays = 180;

    /// <summary>The red flag scan's verdict in a row's Notes, the network log's RedVerdict, held equal by ReplyScreenTests.</summary>
    public const string RedVerdict = "RED FLAG: RED";

    /// <summary>The hosts many people's mail comes from besides the tracking systems and the job boards: relays and schedulers.</summary>
    public static readonly IReadOnlyList<string> RelayHosts =
        ["linkedin.com", "indeed.com", "indeedemail.com", "rippling.com", "breezy-mail.com", "breezy.hr", "bullhornmail.com", "calendly.com", "goodtime.io", "hirevue.com", "applytojob.com", "jazzhr.com"];

    /// <summary>A company gets one tracker row from the screen in this many days; later copies get the log line only.</summary>
    public const int RowDays = 30;

    /// <summary>The Notes words that carry a verdict: the red flag scan's, and fit_line.py's firm-history words.</summary>
    public static readonly IReadOnlyList<string> Verdicts = [RedVerdict, "F3 DECLINED", "CANDIDATE-PAID"];

    /// <summary>The Notes word of a row that lets an address back in.</summary>
    public const string Allow = "SCREEN-ALLOW";

    /// <summary>The mode a REPLY_SCREEN value names.</summary>
    /// <param name="value">The setting, or null when unset.</param>
    public static string Mode(string? value) => string.Equals(value?.Trim(), On, StringComparison.OrdinalIgnoreCase) ? On : Shadow;

    /// <summary>The checks in order; the first that holds is the verdict.</summary>
    /// <param name="m">The message.</param>
    /// <param name="files">What the screen read.</param>
    public static ScreenVerdict Judge(ScreenMessage m, ScreenFiles files)
    {
        string address = m.Address.Trim().ToLowerInvariant();
        var companies = Companies(address, m.Name, files.Tracker);
        string company = CompanyOf(address, m.Name, companies);
        if (Blacklisted(address, m.Name, companies, files.Blacklist) is { } row)
        {
            return new ScreenVerdict("blacklist", $"BLACKLISTED, no reply ({row.Reason})", [], company);
        }
        if (!m.JobThread)
        {
            return new ScreenVerdict(null, null, [], company);
        }
        var today = DateOnly.FromDateTime(CentralClock.Local(m.At));
        var allowed = AllowedSince(address, m.Name, files.Tracker);
        if (Carried(address, m.Name, companies, files.Tracker, today, allowed) is { } count)
        {
            return new ScreenVerdict("carried", $"red: carried from Count {count}", [], company);
        }
        if (m.SteveWrote || allowed is not null)
        {
            return new ScreenVerdict(null, null, [], company);
        }
        var flags = FirstContact.Flags(m, files.Seen);
        return FirstContact.Points(flags) >= 2
            ? new ScreenVerdict("first contact", $"red: first contact {string.Join(" ", flags)}", flags, company)
            : new ScreenVerdict(null, null, flags, company);
    }

    /// <summary>
    /// The company names the tracker gives the sender: the rows holding the address first, then the rows of its work
    /// domain; for a relay, the rows naming the person, since the relay's address and domain are everyone's.
    /// </summary>
    /// <param name="address">The sender's address.</param>
    /// <param name="name">The sender's display name.</param>
    /// <param name="tracker">The tracker's rows.</param>
    public static IReadOnlyList<string> Companies(string address, string name, IReadOnlyList<string[]> tracker)
    {
        string key = WorkKey(address);
        var rows = tracker.Where(r => r.Length >= 6 && r[2].Trim().Length > 0).ToList();
        return [.. rows.Where(r => Holds(r, address, name))
            .Concat(key.Length == 0 ? [] : rows.Where(r => r[5].Split(' ', ',', ';', '<', '>').Any(cell => cell.Contains('@', StringComparison.Ordinal) && CompanyKey.Of(cell) == key)))
            .Select(r => r[2].Trim()).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>The name a screened message is logged under: the tracker's company, else the work domain, else a relay's person, else the address.</summary>
    /// <param name="address">The sender's address.</param>
    /// <param name="name">The sender's display name.</param>
    /// <param name="companies">The tracker's companies for the sender (Companies).</param>
    public static string CompanyOf(string address, string name, IReadOnlyList<string> companies) =>
        companies.FirstOrDefault() ?? (WorkKey(address) is { Length: > 0 } key ? key : Relay(address) && name.Trim().Length > 0 ? name.Trim() : address);

    /// <summary>The address's work domain key, or empty for a personal domain or a relay's.</summary>
    /// <param name="address">An address.</param>
    public static string WorkKey(string address) =>
        !Relay(address) && CompanyKey.Of(address) is { Length: > 0 } key && !PersonalDomains.All.Contains(key) ? key : string.Empty;

    /// <summary>
    /// True for an address many people's mail comes from: LinkedIn's relays, a tracking system's or a job board's, a
    /// scheduling host's. Its address and domain say nothing of who wrote, so the screen reads the person's name instead.
    /// </summary>
    /// <param name="address">An address.</param>
    public static bool Relay(string address)
    {
        string domain = Mail.Domain(address);
        return ReplyDraft.IsLinkedIn(address) || ReplySender.Boards.Contains(CompanyKey.Of(domain))
            || Mail.AtsDomains.Concat(RelayHosts).Any(d => domain == d || domain.EndsWith("." + d, StringComparison.Ordinal));
    }

    /// <summary>True when a tracker row is the sender's: it holds the address, or for a relay its Person cell is the sender's name.</summary>
    private static bool Holds(string[] r, string address, string name) =>
        Relay(address) ? Person(name).Length > 0 && Person(r[1]) == Person(name) : r[5].Contains(address, StringComparison.OrdinalIgnoreCase);

    /// <summary>A name as the screen compares it: a relay's "via LinkedIn" and punctuation set aside, lower case.</summary>
    private static string Person(string name) =>
        ApplicationCap.Normal(System.Text.RegularExpressions.Regex.Replace(name ?? string.Empty, @"\(?\s*via\s+linkedin\s*\)?", " ", System.Text.RegularExpressions.RegexOptions.IgnoreCase));

    /// <summary>The first BLACKLIST.md row naming the address, the person or one of the companies (the work domain's first label among them).</summary>
    private static BlacklistRow? Blacklisted(string address, string name, IReadOnlyList<string> companies, Blacklist list)
    {
        string label = WorkKey(address).Split('.')[0];
        return list.HitAddress(address)
            ?? (name.Trim().Length > 0 ? list.Hit(string.Empty, name) : null)
            ?? companies.Append(label).Where(c => c.Length > 0).Select(c => list.Hit(c)).FirstOrDefault(row => row is not null);
    }

    /// <summary>The newest Count of a verdict row within the window, or null; a row no newer than the address's allow row does not count.</summary>
    private static string? Carried(string address, string name, IReadOnlyList<string> companies, IReadOnlyList<string[]> tracker, DateOnly today, DateOnly? allowed) =>
        tracker.Where(r => r.Length >= 7 && Verdicts.Any(v => r[6].Contains(v, StringComparison.OrdinalIgnoreCase))
                && ApplicationCap.Day(r[4]) is { } day && today.DayNumber - day.DayNumber is >= 0 and <= VerdictDays && (allowed is null || day > allowed)
                && (Holds(r, address, name) || companies.Any(c => r[2].Trim().Length > 0 && ApplicationCap.Same(r[2], c))))
            .Select(r => (Count: r[0].Trim(), Day: ApplicationCap.Day(r[4])!.Value)).OrderByDescending(r => r.Day).Select(r => r.Count).FirstOrDefault();

    /// <summary>The day of the newest SCREEN-ALLOW row for the sender, or null.</summary>
    private static DateOnly? AllowedSince(string address, string name, IReadOnlyList<string[]> tracker) =>
        tracker.Where(r => r.Length >= 7 && r[6].Contains(Allow, StringComparison.Ordinal) && Holds(r, address, name))
            .Select(r => ApplicationCap.Day(r[4])).Max();

    /// <summary>
    /// True when the tracker, or this pass, already holds a screen row for the company or the address in the last 30
    /// days: a blast's later copies get the log line and nothing else.
    /// </summary>
    /// <param name="company">The company.</param>
    /// <param name="address">The sender's address.</param>
    /// <param name="tracker">The tracker's rows.</param>
    /// <param name="today">The Central day.</param>
    public static bool RowedLately(string company, string address, IReadOnlyList<string[]> tracker, DateOnly today) =>
        tracker.Any(r => r.Length >= 7 && (r[6].StartsWith(RowHead, StringComparison.Ordinal) || r[6].StartsWith(BlacklistHead, StringComparison.Ordinal))
            && ApplicationCap.Day(r[4]) is { } day && today.DayNumber - day.DayNumber is >= 0 and < RowDays
            && ((!Relay(address) && r[5].Contains(address, StringComparison.OrdinalIgnoreCase)) || ApplicationCap.Same(r[2], company)));

    /// <summary>The Notes head of a screened message's row.</summary>
    public const string RowHead = "SCREENED";

    /// <summary>The Notes head of a blacklisted sender's row.</summary>
    public const string BlacklistHead = "BLACKLISTED";

    /// <summary>The six-column row the screen drops in the tracker's spool: Person, Company, Communication, Date, Phone/Email, Notes.</summary>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="m">The message.</param>
    /// <param name="v">Its verdict.</param>
    public static string[] Row(string id, ScreenMessage m, ScreenVerdict v)
    {
        string when = CentralClock.Local(m.At).ToString("M/d/yyyy h:mm tt", CultureInfo.InvariantCulture) + " Central";
        string head = v.Check == "blacklist" ? $"{v.Reason}" : $"{RowHead}, {v.Reason}, no reply";
        string notes = $"{head}, {when} (Gmail msg {id}, from {m.Address}, subject '{m.Subject.Trim()}'). Logged by the Function's reply screen.";
        return [m.Name.Trim().Length > 0 ? m.Name.Trim() : "NA", v.Company, "Email", DateOnly.FromDateTime(CentralClock.Local(m.At)).ToString("M/d/yyyy", CultureInfo.InvariantCulture), m.Address, notes];
    }

    /// <summary>One line of the screened or would-screen file: time, id, address, company, check, reason, what was done.</summary>
    public static string Line(string id, ScreenMessage m, ScreenVerdict v, string done) =>
        string.Join('\t', CentralClock.Local(m.At).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), id, m.Address, Flat(v.Company), v.Check ?? "", Flat(v.Reason ?? ""), done) + "\n";

    private static string Flat(string text) => text.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
}
