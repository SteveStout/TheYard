using System.Globalization;

namespace JobHunt.Domain.Features.Ats;

/// <summary>One line of the declines ledger: a decided no sent, pending or would-sent.</summary>
/// <param name="At">When the line was written.</param>
/// <param name="Id">The Gmail message id it answers.</param>
/// <param name="Thread">The thread.</param>
/// <param name="Address">The address it went to, lower case.</param>
/// <param name="Name">The person's name as the card shows it.</param>
/// <param name="Company">The company as the screen names it.</param>
/// <param name="Class">The class's letter.</param>
/// <param name="Status">pending, retry, sent, missed, held or would.</param>
/// <param name="MessageId">The sent message's Gmail id, or empty.</param>
/// <param name="Code">The send's code.</param>
public sealed record DeclineEntry(DateTimeOffset At, string Id, string Thread, string Address, string Name, string Company, string Class, string Status, string MessageId, string Code)
{
    /// <summary>A below-range reply's figure as the sender wrote it, the eleventh cell; empty for every other class.</summary>
    public string Figure { get; init; } = "";
}

/// <summary>
/// REPLY_DECLINE and the files a decided no leaves. On sends; anything else, unset included, is shadow, which writes the
/// would-send under inbox-pass/would-declines/&lt;day&gt;/ and still drafts as today. Each send writes lines in
/// inbox-pass/declines-sent/&lt;day&gt;.tsv: pending before it goes, sent once Sent shows it; shadow writes the same
/// line, status would, in inbox-pass/would-declines/&lt;day&gt;.tsv, so its cap and its company rule read as on's would.
/// </summary>
public static class DeclineLedger
{
    /// <summary>The switch.</summary>
    public const string Setting = "REPLY_DECLINE";

    /// <summary>The switch's two modes.</summary>
    public const string On = "on", Shadow = "shadow";

    /// <summary>The most decided nos a Central day.</summary>
    public const int Most = 5;

    /// <summary>A company gets one decided no in this many days.</summary>
    public const int CompanyDays = 30;

    /// <summary>The lane a decline's code is spooled under, and the word its tracker note opens with.</summary>
    public const string Lane = "ReplyDecline";

    /// <summary>The ledger statuses; queued is a LinkedIn no the box's sending lane has still to send.</summary>
    public const string Pending = "pending", Retry = "retry", Sent = "sent", Missed = "missed", Held = "held", Would = "would", Queued = "queued";

    /// <summary>The LinkedIn half's switch: on queues a LinkedIn no for the box's sending lane; anything else is shadow.</summary>
    public const string LinkedInSetting = "LINKEDIN_DECLINE";

    /// <summary>The marks' switch: on marks an answered message read and labels its thread after a verified email send; anything else is shadow.</summary>
    public const string MarkSetting = "MARK_READ_ON_DECLINE";

    /// <summary>The Gmail label a thread gets once its polite no is read back in Sent.</summary>
    public const string SentLabel = "Polite no sent";

    /// <summary>Where a queued LinkedIn no's text waits for the box, one folder a Central day.</summary>
    public const string LinkedInFolder = "inbox-pass/linkedin-declines";

    /// <summary>A LinkedIn no's text: queued under linkedin-declines, would under would-declines.</summary>
    /// <param name="day">The Central day.</param>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="on">True for the queued text, false for the would-send.</param>
    public static string LinkedInText(DateOnly day, string id, bool on) => $"{(on ? LinkedInFolder : WouldFolder)}/{day:yyyy-MM-dd}/{id}.txt";

    /// <summary>The sent ledger's folder.</summary>
    public const string SentFolder = "inbox-pass/declines-sent";

    /// <summary>The would-declines folder.</summary>
    public const string WouldFolder = "inbox-pass/would-declines";

    /// <summary>The mode a REPLY_DECLINE value names.</summary>
    /// <param name="value">The setting, or null when unset.</param>
    public static string Mode(string? value) => string.Equals(value?.Trim(), On, StringComparison.OrdinalIgnoreCase) ? On : Shadow;

    /// <summary>The sent ledger of a Central day; the card reads it (TodayDeclines.Path, held equal by DeclineLedgerTests).</summary>
    /// <param name="day">The Central day.</param>
    public static string SentPath(DateOnly day) => $"{SentFolder}/{day:yyyy-MM-dd}.tsv";

    /// <summary>The would-send ledger of a Central day.</summary>
    /// <param name="day">The Central day.</param>
    public static string WouldPath(DateOnly day) => $"{WouldFolder}/{day:yyyy-MM-dd}.tsv";

    /// <summary>The would-send's HTML, one file a message.</summary>
    /// <param name="day">The Central day.</param>
    /// <param name="id">The Gmail message id.</param>
    public static string WouldHtml(DateOnly day, string id) => $"{WouldFolder}/{day:yyyy-MM-dd}/{id}.html";

    /// <summary>One ledger line, tab-separated, tabs and line breaks in a cell made spaces.</summary>
    /// <param name="e">The entry.</param>
    public static string Line(DeclineEntry e) =>
        string.Join('\t', new[] { e.At.ToString("O", CultureInfo.InvariantCulture), e.Id, e.Thread, e.Address, e.Name, e.Company, e.Class, e.Status, e.MessageId, e.Code }
            .Concat(e.Figure.Length > 0 ? [e.Figure] : [])
            .Select(c => (c ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '))) + "\n";

    /// <summary>The ledger's lines that read.</summary>
    /// <param name="text">One or more ledger files' text.</param>
    public static IReadOnlyList<DeclineEntry> Read(string text) =>
        [.. (text ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r').Split('\t')).Where(c => c.Length >= 10)
            .Select(c => DateTimeOffset.TryParse(c[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? new DeclineEntry(at, c[1], c[2], c[3], c[4], c[5], c[6], c[7], c[8], c[9]) { Figure = c.Length > 10 ? c[10] : "" } : null)
            .OfType<DeclineEntry>()];

    /// <summary>Each id's newest line.</summary>
    /// <param name="entries">The ledger's lines.</param>
    public static IReadOnlyDictionary<string, DeclineEntry> Latest(IReadOnlyList<DeclineEntry> entries) =>
        entries.GroupBy(e => e.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.OrderBy(e => e.At).Last(), StringComparer.Ordinal);

    /// <summary>The ids that count as gone (every status but held): no second decline goes to them, their address or their company.</summary>
    /// <param name="entries">The ledger's lines.</param>
    public static IReadOnlyList<DeclineEntry> Gone(IReadOnlyList<DeclineEntry> entries) =>
        [.. Latest(entries).Values.Where(e => e.Status != Held)];
}

/// <summary>What the gates read for one decided no.</summary>
/// <param name="Id">The Gmail message id.</param>
/// <param name="Address">The address it would go to.</param>
/// <param name="Subject">The message's subject.</param>
/// <param name="Company">The company as the screen names it.</param>
/// <param name="Blacklisted">True when BLACKLIST.md names the sender or the company.</param>
/// <param name="SteveWrote">True when a message of Steve's is in the thread, read now.</param>
/// <param name="History">True when the tracker shows a call, an interview or a submittal with the sender.</param>
/// <param name="ClassReason">Why the class check failed, or null.</param>
/// <param name="Checks">The render's failed checks.</param>
/// <param name="Ledger">The ledger's lines, every day.</param>
/// <param name="Day">The Central day.</param>
/// <param name="NoEmailDay">The no-email-day gate's reason, or null.</param>
public sealed record DeclineCase(string Id, string Address, string Subject, string Company, bool Blacklisted, bool SteveWrote, bool History, string? ClassReason,
    IReadOnlyList<string> Checks, IReadOnlyList<DeclineEntry> Ledger, DateOnly Day, string? NoEmailDay)
{
    /// <summary>True for a no the box sends on LinkedIn: its address is the person's ledger key, never a relay to refuse.</summary>
    public bool LinkedIn { get; init; }

    /// <summary>True when the tracker shows a live process at the company (PoliteNoRules.LiveProcess).</summary>
    public bool LiveProcess { get; init; }

    /// <summary>True when the person is a named referral or a friend (PoliteNoRules.Referral).</summary>
    public bool Referral { get; init; }

    /// <summary>True for a below-range reply (class B, LOWBALL-v1), whose gates differ: Steve's own message is fine, one a thread a figure.</summary>
    public bool Lowball { get; init; }

    /// <summary>A below-range reply's thread: the Gmail thread for email; for LinkedIn the person's key is the thread.</summary>
    public string Thread { get; init; } = "";

    /// <summary>A below-range reply's figure top, for the one-a-figure rule.</summary>
    public int Top { get; init; }

    /// <summary>A below-range reply's person as the ledger names them, so one figure is answered once across both channels.</summary>
    public string Person { get; init; } = "";
}

/// <summary>
/// The gates before a decided no goes, in order, each with its logged reason; the first that holds is the answer: a person
/// (ReplySender), not a LinkedIn relay, not on BLACKLIST.md, no message of Steve's in the thread, no call, interview or
/// submittal on the tracker, no live process at the company, not a named referral or friend, no decline to the address
/// ever and none to the company in 30 days, the class check, the render's Check, at most five a Central day across email
/// and LinkedIn, not a no-email day (email only). A LinkedIn no's address is its person's key, so the first two read for email only.
/// </summary>
public static class DeclineGates
{
    /// <summary>The first gate that holds, or null when the decline may go.</summary>
    /// <param name="c">What the gates read.</param>
    public static string? First(DeclineCase c)
    {
        string address = c.Address.Trim().ToLowerInvariant();
        var gone = DeclineLedger.Gone(c.Ledger).Where(e => e.Id != c.Id).ToList();
        string company = c.Company.Trim().ToLowerInvariant();
        if (c.Lowball)
        {
            return LowballFirst(c, address, gone);
        }
        gone = [.. gone.Where(e => e.Class != "B")];
        return (c.LinkedIn ? null : ReplySender.Of(address, c.Subject) ?? (Mail.IsMachine(address) ? "a machine address" : null)) is { } machine ? $"not a person: {machine}"
            : !c.LinkedIn && ReplyDraft.IsLinkedIn(address) ? "a LinkedIn relay"
            : c.Blacklisted ? "blacklisted"
            : c.SteveWrote ? "Steve has written in the thread"
            : c.History ? "a call, interview or submittal on the tracker"
            : c.LiveProcess ? $"a live process at the company in {PoliteNoRules.Days} days"
            : c.Referral ? "a named referral or a friend"
            : gone.Any(e => e.Address == address) ? "a decline went to this address before"
            : company.Length > 0 && gone.Any(e => e.Company.Trim().ToLowerInvariant() == company && (c.Day.DayNumber - DateOnly.FromDateTime(CentralClock.Local(e.At)).DayNumber) < DeclineLedger.CompanyDays)
                ? $"a decline went to this company in {DeclineLedger.CompanyDays} days"
            : c.ClassReason is { } why ? why
            : c.Checks.Count > 0 ? $"check: {string.Join(", ", c.Checks)}"
            : gone.Count(e => DateOnly.FromDateTime(CentralClock.Local(e.At)) == c.Day) >= DeclineLedger.Most ? $"the day's {DeclineLedger.Most} are gone"
            : c.LinkedIn ? null : c.NoEmailDay;
    }

    /// <summary>
    /// Whether a no a gate held may still reach Steve as its class's own text: the class check and the render's check passed,
    /// and a person not on BLACKLIST.md would get it. Every other held one is not a decided no, or is nobody to answer.
    /// </summary>
    /// <param name="c">What the gates read.</param>
    public static bool Answerable(DeclineCase c) =>
        c.ClassReason is null && c.Checks.Count == 0 && !c.Blacklisted
        && (c.LinkedIn || (ReplySender.Of(c.Address, c.Subject) is null && !Mail.IsMachine(c.Address) && !ReplyDraft.IsLinkedIn(c.Address)));

    /// <summary>The reason a below-range reply gets nothing at all: its figure, or a higher one, already went in this thread.</summary>
    public const string SameFigure = "a below-range reply for this figure already went in this thread";

    /// <summary>
    /// A below-range reply's gates (LOWBALL-v1): a person, not a relay, not blacklisted, no call, interview or submittal
    /// with the sender, no live process at the company, not a named referral or friend, then one a thread a figure (the
    /// same or a lower figure gets nothing, in that thread or to that person on the other channel; a new, higher one under
    /// the ask gets one more), the class check, the render's
    /// check, at most eight a Central day across both channels, and the no-email day. A thread Steve has written in is fine.
    /// </summary>
    private static string? LowballFirst(DeclineCase c, string address, List<DeclineEntry> gone)
    {
        var mine = gone.Where(e => e.Class == "B").ToList();
        string person = PoliteNoRules.Person(c.Person);
        bool same = mine.Any(e => ((c.LinkedIn ? e.Address == address : e.Thread == c.Thread) || (person.Length > 0 && PoliteNoRules.Person(e.Name) == person))
            && (LowballRules.Top(e.Figure)?.Top ?? int.MaxValue) >= c.Top);
        return (c.LinkedIn ? null : ReplySender.Of(address, c.Subject) ?? (Mail.IsMachine(address) ? "a machine address" : null)) is { } machine ? $"not a person: {machine}"
            : !c.LinkedIn && ReplyDraft.IsLinkedIn(address) ? "a LinkedIn relay"
            : c.Blacklisted ? "blacklisted"
            : c.History ? "a call, interview or submittal on the tracker"
            : c.LiveProcess ? $"a live process at the company in {PoliteNoRules.Days} days"
            : c.Referral ? "a named referral or a friend"
            : c.ClassReason is { } why ? why
            : same ? SameFigure
            : c.Checks.Count > 0 ? $"check: {string.Join(", ", c.Checks)}"
            : mine.Count(e => DateOnly.FromDateTime(CentralClock.Local(e.At)) == c.Day) >= LowballRules.Most ? $"the day's {LowballRules.Most} below-range replies are gone"
            : c.LinkedIn ? null : c.NoEmailDay;
    }
}
