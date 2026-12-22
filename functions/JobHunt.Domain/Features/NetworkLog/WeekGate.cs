using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.NetworkLog;

/// <summary>One line of J:\dispatch\followup7\never.tsv: a company, person or address that never gets a follow-up, and why.</summary>
/// <param name="Kind">company, person or email.</param>
/// <param name="Value">The name or address.</param>
/// <param name="Source">Steve's words or the record it came from.</param>
public sealed record NeverRow(string Kind, string Value, string Source);

/// <summary>What the exclusion gate reads besides the row.</summary>
/// <param name="Thread">The row's threads' messages together, oldest first.</param>
/// <param name="Never">never.tsv's rows.</param>
/// <param name="Blacklist">BLACKLIST.md.</param>
/// <param name="Tracker">The tracker's rows.</param>
/// <param name="Now">The pass's clock.</param>
public sealed record WeekContext(ThreadSummary Thread, IReadOnlyList<NeverRow> Never, Blacklist Blacklist, IReadOnlyList<string[]> Tracker, DateTimeOffset Now)
{
    /// <summary>Each thread's subject.</summary>
    public IReadOnlyList<string> Subjects { get; init; } = [];

    /// <summary>True when a thread of the row would not read.</summary>
    public bool Unread { get; init; }

    /// <summary>networklog/holds.tsv's rows: a person held to a Central day.</summary>
    public IReadOnlyList<DatedHold> Holds { get; init; } = [];
}

/// <summary>
/// RULE 89 items 4 and 5: who never gets the week's follow-up, in order. never.tsv (the closed threads it names: Work
/// Truck Solutions and Magna, "make him chase me" at RethinkFirst, the companies he withdrew from); a dated hold in
/// holds.tsv before its Central day; the reconnect's
/// identity guards (BLACKLIST.md, a red flag, a former employer, an ATS relay or no-reply sender, a shared mailbox, a
/// personal address, a thread that would not read); a rejection, close or withdrawal on the tracker for the company
/// since the person last wrote; and a follow-up of the network log's still waiting or sent inside its quiet window.
/// </summary>
public static partial class WeekGate
{
    /// <summary>never.tsv on the share.</summary>
    public const string NeverPath = "dispatch/followup7/never.tsv";

    /// <summary>The reconnect guards that judge the person and the address, not the timing of a reconnect.</summary>
    public static readonly IReadOnlyList<string> IdentityGuards = ["blacklist", "red flag", "former employer", "relay or no-reply", "shared inbox", "personal address", "thread not read"];

    /// <summary>never.tsv's rows: kind, value and source a line, tab separated; a line starting # is a comment.</summary>
    public static IReadOnlyList<NeverRow> ReadNever(string text) =>
        [.. (text ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Select(l => l.Split('\t')).Where(c => c.Length >= 2 && c[1].Trim().Length > 0)
            .Select(c => new NeverRow(c[0].Trim().ToLowerInvariant(), c[1].Trim(), c.Length > 2 ? c[2].Trim() : string.Empty))];

    /// <summary>Every reason the row never gets a follow-up, in order; empty when it may.</summary>
    public static IReadOnlyList<string> All(Conversation row, WeekContext c)
    {
        var held = new List<string>();
        if (Never(row, c.Never) is { } never)
        {
            held.Add($"never.tsv: {never.Value}{(never.Source.Length > 0 ? " (" + never.Source + ")" : string.Empty)}");
        }
        if (DatedHolds.For(row, c.Holds, DateOnly.FromDateTime(CentralClock.Local(c.Now))) is { } hold)
        {
            held.Add($"holds.tsv: until {hold.Until:yyyy-MM-dd}{(hold.Why.Length > 0 ? " (" + hold.Why + ")" : string.Empty)}");
        }
        var guards = ReconnectGuards.All(row, new ReconnectContext(c.Thread, c.Blacklist, 0, 0, c.Now) { Subjects = c.Subjects, Unread = c.Unread, Tracker = c.Tracker });
        held.AddRange(guards.Where(IdentityGuards.Contains));
        var theirs = c.Thread.Messages.Where(m => !WeekRule.Ours(m) && HumanSenderRule.IsHuman(m.From)).Select(m => (DateTimeOffset?)m.At).Max() ?? row.LastInboundAt;
        if (Closed(row, c.Tracker, theirs) is { } count)
        {
            held.Add($"closed on the tracker (Count {count})");
        }
        if (row.State == ConversationState.Drafted)
        {
            held.Add("a network log follow-up is waiting or inside its quiet window");
        }
        return held;
    }

    /// <summary>The never.tsv row that names the row's company, person or address, or null.</summary>
    public static NeverRow? Never(Conversation row, IReadOnlyList<NeverRow> never)
    {
        string email = (row.Email ?? string.Empty).Trim();
        string domain = Mail.Domain(email);
        return never.FirstOrDefault(n => n.Kind switch
        {
            "company" => Company(n.Value, row.Company) || Company(n.Value, row.CompanyKey) || (domain.Length > 0 && Company(n.Value, domain.Split('.')[0])),
            "person" => string.Equals(n.Value, row.FullName.Trim(), StringComparison.OrdinalIgnoreCase),
            "email" => email.Length > 0 && string.Equals(n.Value, email, StringComparison.OrdinalIgnoreCase),
            _ => false,
        });
    }

    /// <summary>
    /// The Count of a tracker row for the row's company or address that closes the thread: a rejection, a close by
    /// Steve or a withdrawal, dated on or after the person's newest message. An older one belongs to an earlier process.
    /// </summary>
    public static string? Closed(Conversation row, IReadOnlyList<string[]> tracker, DateTimeOffset? since)
    {
        string company = row.Company ?? row.CompanyKey ?? string.Empty;
        string email = row.Email ?? string.Empty;
        var from = since is { } at ? DateOnly.FromDateTime(CentralClock.Local(at)) : DateOnly.MinValue;
        return tracker.LastOrDefault(r => r.Length >= 7
            && ((company.Trim().Length > 0 && r[2].Trim().Length > 0 && ApplicationCap.Same(r[2], company)) || (email.Length > 0 && r[5].Contains(email, StringComparison.OrdinalIgnoreCase)))
            && ApplicationCap.Day(r[4]) is { } day && day >= from
            && CloseWords().IsMatch(r[6].Length > 60 ? r[6][..60] : r[6]))?[0];
    }

    private static bool Company(string value, string? other) =>
        other is { Length: > 0 } && (ApplicationCap.Same(value, other) || string.Equals(Squash(value), Squash(other), StringComparison.Ordinal));

    private static string Squash(string s) => new([.. s.ToLowerInvariant().Where(char.IsLetterOrDigit)]);

    [GeneratedRegex(@"rejection|rejected|closed by steve|no reply, closed|withdr(ew|awn|awal)", RegexOptions.IgnoreCase)]
    private static partial Regex CloseWords();
}
