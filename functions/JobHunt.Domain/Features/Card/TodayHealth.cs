// The card's health lines: one line a nightly process, in one fixed shape, saying whether it ran, what it made or sent,
// and what it took off Steve. Each reads the source the process itself writes, read-only, through the reader that
// already parses it (DarkCounts for the sending lanes, ScanLine for the board scan, TodayUnblock for the unblock list).
using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Card;

/// <summary>One run folder of a nightly process: its Central day, its folder name and its DONE.md text (empty when it wrote none).</summary>
/// <param name="Day">The Central day folder it sits in.</param>
/// <param name="Folder">The folder's name, &lt;HHMM&gt;-&lt;lane&gt;-&lt;model&gt;.</param>
/// <param name="Done">Its DONE.md, or empty.</param>
public sealed record HealthRun(DateOnly Day, string Folder, string Done);

/// <summary>What the health lines are drawn from, every source read-only.</summary>
/// <param name="Runs">The newest run folder of each lane in the last 24 hours (TodayHealth.Wanted), with its DONE.md.</param>
/// <param name="PassLog">campaign/pass.log.</param>
/// <param name="Counts">dispatch/DARK-COUNTS.md, or null when it is not on the share.</param>
/// <param name="UnblockList">UNBLOCK-LIST.md.</param>
/// <param name="Policy">dispatch/policy.json.</param>
/// <param name="Shadow">How many .md files sit directly in dispatch/heal-shadow/.</param>
public sealed record HealthReads(IReadOnlyList<HealthRun> Runs, string PassLog, string? Counts, string UnblockList, string Policy, int Shadow);

/// <summary>The health lines, "&lt;name&gt; | ran HH:MM or DID NOT RUN | sent n of target, or made n, or supply 0 | took off you: &lt;phrase&gt;".</summary>
public static partial class TodayHealth
{
    /// <summary>The section's heading.</summary>
    public const string Heading = "## Health (one line a nightly process)";

    /// <summary>The window a run counts in: the newest run of the last day.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(24);

    /// <summary>The heal ladder's shadow folder, whose proposals the repairs line counts.</summary>
    public const string ShadowFolder = "dispatch/heal-shadow";

    /// <summary>Each process in the card's order: its key, the name the line prints, and what it takes off him.</summary>
    public static readonly IReadOnlyList<(string Key, string Name, string Phrase)> Processes =
    [
        ("triage", "triage", "sorting job mail"), ("jobs", "jobs", "finding roles"), ("reply", "reply", "writing replies"),
        ("feed", "feed", "finding managers"), ("invites", "invites", "manager invites"), ("messages", "messages", "follow-ups"),
        ("apply", "apply", "applications"), ("campaign", "campaign", "manager email"), ("network", "network", "chasing quiet threads"),
        ("scan", "board scan", "watching 310 boards"), ("records", "records", "checking the records"), ("unblock", "unblock", "one list of what waits on you"),
    ];

    /// <summary>The lane a run folder belongs to, or null: a dry run, a canary, a floor or a pounce run is not the nightly process.</summary>
    /// <param name="folder">The folder's name.</param>
    public static string? LaneOf(string folder) =>
        RunFolder().Match(folder) is { Success: true } m && !folder.EndsWith("-dry", StringComparison.Ordinal)
            ? (m.Groups["lane"].Value == "bookkeeping" ? "records" : m.Groups["lane"].Value)
            : null;

    /// <summary>The newest folder of each lane whose start falls in the last 24 hours and not after now.</summary>
    /// <param name="folders">Each day folder's run folders (today's and yesterday's).</param>
    /// <param name="at">The card's Central time.</param>
    public static IReadOnlyList<(DateOnly Day, string Folder)> Wanted(IEnumerable<(DateOnly Day, string Folder)> folders, DateTime at) =>
        [.. folders.Where(f => LaneOf(f.Folder) is not null && Started(f.Day, f.Folder) is var s && s <= at && at - s < Window)
            .GroupBy(f => LaneOf(f.Folder)!, StringComparer.Ordinal)
            .Select(g => g.OrderByDescending(f => Started(f.Day, f.Folder)).First())];

    /// <summary>The lines, one a process in <see cref="Processes"/>' order, then the repairs line when there is one.</summary>
    /// <param name="reads">The sources.</param>
    /// <param name="at">The card's Central time.</param>
    public static IReadOnlyList<string> Lines(HealthReads reads, DateTime at)
    {
        // A count file the SENT YESTERDAY line reads as UNKNOWN is unread here too, never an old count beside a new run.
        string? fresh = reads.Counts is { } text && DarkCounts.Written(text) is { } written && Utc(at) - written <= DarkCounts.Stale ? text : null;
        var supply = DarkCounts.Supply(fresh);
        var counts = DarkCounts.Counts(fresh);
        var lines = new List<string>();
        foreach (var (key, name, phrase) in Processes)
        {
            var (ran, made) = key switch
            {
                "campaign" => Campaign(reads.PassLog, at),
                "scan" => Scan(reads.PassLog, at),
                "unblock" => Unblock(reads.UnblockList, at),
                _ => Run(reads.Runs, key, counts),
            };
            if (supply.TryGetValue(key, out string? why))
            {
                made = $"supply 0 ({why})";
            }
            lines.Add($"{name} | {ran ?? "DID NOT RUN"} | {made} | took off you: {phrase}");
        }
        if (Repairs(reads.Policy, reads.Shadow) is { } repairs)
        {
            lines.Add(repairs);
        }
        return lines;
    }

    /// <summary>"REPAIRS PROPOSED, NOT RUN: n (J:\dispatch\heal-shadow\)" while policy.json's heal_mode is not "on" and n is above 0; else null.</summary>
    /// <param name="policy">dispatch/policy.json's text.</param>
    /// <param name="shadow">The .md files directly in the shadow folder.</param>
    public static string? Repairs(string policy, int shadow) =>
        shadow > 0 && HealMode(policy) != "on" ? $"REPAIRS PROPOSED, NOT RUN: {shadow} (J:\\dispatch\\heal-shadow\\)" : null;

    /// <summary>policy.json's heal_mode, or null when the file or the key does not read.</summary>
    /// <param name="policy">The file's text.</param>
    public static string? HealMode(string policy)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(policy is { Length: > 0 } ? policy : "{}");
            return doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object && doc.RootElement.TryGetProperty("heal_mode", out var mode)
                && mode.ValueKind == System.Text.Json.JsonValueKind.String ? mode.GetString() : null;
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private static DateTimeOffset Utc(DateTime central)
    {
        var wall = DateTime.SpecifyKind(central, DateTimeKind.Unspecified);
        return new(wall, TimeZoneInfo.FindSystemTimeZoneById(NightlySlots.ZoneId).GetUtcOffset(wall));
    }

    private static DateTime Started(DateOnly day, string folder) =>
        day.ToDateTime(new TimeOnly(int.Parse(folder[..2], CultureInfo.InvariantCulture) % 24, int.Parse(folder[2..4], CultureInfo.InvariantCulture) % 60));

    private static (string?, string) Run(IReadOnlyList<HealthRun> runs, string key, IReadOnlyDictionary<string, (long N, string Cap)> counts)
    {
        var run = runs.FirstOrDefault(r => LaneOf(r.Folder) == key);
        string? ran = run is null ? null : $"ran {run.Folder[..2]}:{run.Folder[2..4]}";
        if (key is "invites" or "messages" or "apply")
        {
            return (ran, counts.TryGetValue(key, out var c) ? (c.Cap == "?" ? $"sent {c.N}, no target stated" : $"sent {c.N} of {c.Cap}") : "sent count not read (dispatch/DARK-COUNTS.md)");
        }
        if (run is null)
        {
            return (null, "none in 24 hours");
        }
        if (run.Done.Length == 0)
        {
            return (ran, "no DONE.md yet");
        }
        string? made = key switch
        {
            "triage" => Number(Judged(), run.Done) is { } n ? $"made {n} (mails judged)" : null,
            "jobs" => Number(Passed(), run.Done) is { } n ? $"made {n} (roles passed the gates)" : null,
            "reply" => $"made {Drafted().Matches(run.Done).Count} (drafts)",
            "feed" => Number(Blocks(), run.Done) is { } n ? $"made {n} (managers queued)" : null,
            "network" => Number(Threads(), run.Done) is { } n ? $"made {n} (threads read)" : null,
            "records" => Blockers().Match(run.Done) is { Success: true } b ? $"made its check (blockers: {b.Groups[1].Value.Trim()})" : "made its check",
            _ => null,
        };
        return (ran, made ?? "count not read (DONE.md)");
    }

    private static (string?, string) Campaign(string passLog, DateTime at)
    {
        foreach (var (when, line) in Logged(passLog, at).Reverse())
        {
            var passes = Pass().Matches(line);
            if (when.Hour == 8 && passes.Count > 0)
            {
                // A pass in shadow writes proposals and sends nothing (CampaignSend), so its count is never read as sent.
                int Sum(string kind) => passes.Where(p => p.Groups["k"].Value == kind).Sum(p => int.Parse(p.Groups["s"].Value, CultureInfo.InvariantCulture));
                int written = Sum("written");
                return ($"ran {when:HH:mm}", $"sent {Sum("sent")} of {passes[0].Groups["of"].Value}{(written > 0 ? $", {written} written as proposals (shadow)" : string.Empty)}");
            }
        }
        return (null, "no 08:00 pass in 24 hours (campaign/pass.log)");
    }

    private static (string?, string) Scan(string passLog, DateTime at)
    {
        foreach (var (when, line) in Logged(passLog, at).Reverse())
        {
            if (ScanLine.Read(line) is { } night)
            {
                return ($"ran {when:HH:mm}", $"made {night.Answered} of {night.Boards} (boards answered)");
            }
        }
        return (null, "no 1 AM scan line in 24 hours (campaign/pass.log)");
    }

    private static (string?, string) Unblock(string list, DateTime at)
    {
        if (ListTime().Match(list ?? string.Empty) is not { Success: true } m)
        {
            return (null, "no list (J:\\UNBLOCK-LIST.md)");
        }
        int month = Int(m, "m"), year = month > at.Month ? at.Year - 1 : at.Year;
        // A time no calendar holds is unread, never a stop of the whole card.
        if (month is < 1 or > 12 || Int(m, "d") is < 1 or > 31 || Int(m, "d") > DateTime.DaysInMonth(year, month) || Int(m, "h") > 23 || Int(m, "mi") > 59)
        {
            return (null, "list time not read (J:\\UNBLOCK-LIST.md)");
        }
        var written = new DateTime(year, month, Int(m, "d"), Int(m, "h"), Int(m, "mi"), 0);
        if (written > at || at - written >= Window)
        {
            return (null, $"list last written {written:M/d HH:mm}");
        }
        return ($"ran {written:HH:mm}", $"made {TodayUnblock.Count(list) ?? 0} (applications that wait on you)");
    }

    private static IEnumerable<(DateTime When, string Line)> Logged(string passLog, DateTime at)
    {
        foreach (string line in (passLog ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')))
        {
            if (line.Length >= 19 && DateTime.TryParseExact(line[..19], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var when) && when <= at && at - when < Window)
            {
                yield return (when, line);
            }
        }
    }

    private static int Int(Match m, string name) => int.Parse(m.Groups[name].Value, CultureInfo.InvariantCulture);

    private static string? Number(Regex regex, string text) => regex.Match(text) is { Success: true } m ? m.Groups[1].Value : null;

    [GeneratedRegex(@"^\d{4}-(?<lane>[a-z]+)-[a-z0-9-]+$")]
    private static partial Regex RunFolder();

    [GeneratedRegex(@"\b(\d+) judged\b")]
    private static partial Regex Judged();

    [GeneratedRegex(@"candidates (\d+) passed")]
    private static partial Regex Passed();

    [GeneratedRegex(@"^- drafts/", RegexOptions.Multiline)]
    private static partial Regex Drafted();

    [GeneratedRegex(@"read back: \S+, (\d+) blocks?")]
    private static partial Regex Blocks();

    [GeneratedRegex(@"(\d+) two-way threads? read")]
    private static partial Regex Threads();

    [GeneratedRegex(@"Blockers: ([^.\r\n]*)")]
    private static partial Regex Blockers();

    [GeneratedRegex(@"\b\w+: \d+ open, \d+ eligible, (?<s>\d+) (?<k>sent|written) of (?<of>\d+) left today")]
    private static partial Regex Pass();

    [GeneratedRegex(@"\(unblock_list\.py, \w{3} (?<m>\d{1,2})/(?<d>\d{1,2}) (?<h>\d{2}):(?<mi>\d{2}) C[SD]T\)")]
    private static partial Regex ListTime();
}
