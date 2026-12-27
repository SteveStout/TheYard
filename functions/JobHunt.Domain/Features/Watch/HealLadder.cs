using System.Globalization;
using System.Text.RegularExpressions;
using JobHunt.Domain.Shared.Clock;

namespace JobHunt.Domain.Features.Watch;

/// <summary>One heal item and its fixture, as the ladder writes them to the share.</summary>
/// <param name="Folder">dispatch/ready when policy.json's heal_mode is on, else dispatch/heal-shadow.</param>
/// <param name="Name">30-heal-&lt;task&gt;-&lt;yyyyMMdd&gt;.md, behind a pounce (10) and a reply draft (12).</param>
/// <param name="Text">The item in its fixed text.</param>
/// <param name="FixtureText">The failing reading, written to dispatch/heal-fixtures/ beside it.</param>
public sealed record HealItem(string Folder, string Name, string Text, string FixtureText)
{
    /// <summary>The fixture's path on the share.</summary>
    public string Fixture => $"dispatch/heal-fixtures/{Name[..^3]}.txt";
}

/// <summary>What one tick's ladder writes: HEALED.md lines, NOT-WORKING.md lines and heal items.</summary>
/// <param name="Healed">One line a step, appended to HEALED.md.</param>
/// <param name="NotWorking">One line a failure the ladder could not fix; the writer skips one the file already holds.</param>
/// <param name="Items">The heal items opened this tick.</param>
public sealed record HealPlan(IReadOnlyList<string> Healed, IReadOnlyList<string> NotWorking, IReadOnlyList<HealItem> Items);

/// <summary>
/// The heal ladder for the watch's failures (the year-end plan's 7b), in the dispatcher's own terms so a watch heal and
/// a check_empty_runs.py heal are one kind of item (J:\dispatch\dispatch_heal.py). The first failing tick logs step 1,
/// the PLAYBOOK.md row whose pattern the reading names, or step 2, a retry at the next tick; the third failing tick in
/// a row (45 minutes, past Gmail's 30-minute backoff) opens step 4, the heal item. Step 3, the breaker, stays with the
/// runs it stops (check_empty_runs.py, canary.py, the 6 AM program's hold read): a hold on a Function process stops
/// nothing. A failure whose fix is outside self-heal is refused and named, never built; so is a heal lane's own. A
/// reading only the box can answer (<see cref="BoxReadings"/>) opens no heal item at all.
/// </summary>
public static partial class HealLadder
{
    /// <summary>The standing words every heal item carries; dispatch_heal.is_heal checks them character for character.</summary>
    public const string Approved = "Steve 12:50 CST 11/19 (standing, heals of scheduled tasks)";

    /// <summary>The code heals a Central day may open (answer 10).</summary>
    public const int CodeHealsADay = 2;

    /// <summary>The heals one failure may have before it goes to NOT-WORKING.md.</summary>
    public const int Attempts = 2;

    /// <summary>The failing ticks in a row before a heal opens.</summary>
    public const int TicksBeforeHeal = 3;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The ladder for one tick in mode on.</summary>
    /// <param name="results">The tick's readings; only a fail climbs the ladder, a "not read" never does.</param>
    /// <param name="changeLog">The day's change log with this tick's lines, which date when each test began failing.</param>
    /// <param name="healed">HEALED.md as it stands.</param>
    /// <param name="playbook">PLAYBOOK.md.</param>
    /// <param name="open">The heal item names already in ready/, heal-shadow/ or running/.</param>
    /// <param name="live">Whether policy.json's heal_mode is on.</param>
    /// <param name="now">The tick's time.</param>
    /// <param name="keptUntil">policy.json's sending_heal_until: before it the day's last code repair is kept for a sending lane (HealCount.Kept).</param>
    /// <param name="routerWindows">policy.json's router_windows ("01:41-02:26"): a box reading that begins failing inside one says nothing until 20 minutes after it ends (<see cref="BoxReadings.HeldFor"/>); null holds nothing.</param>
    public static HealPlan Plan(IReadOnlyList<WatchResult> results, string changeLog, string healed, string playbook, IReadOnlySet<string> open, bool live, DateTimeOffset now, TimeOnly? keptUntil = null, IReadOnlyList<string>? routerWindows = null)
    {
        DateTime local = CentralClock.Local(now);
        string day = $"- {local.ToString("yyyy-MM-dd", Inv)} ";
        var before = (healed ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var lines = new List<string>();
        var notWorking = new List<string>();
        var items = new List<HealItem>();
        int code = HealCount.CodeHealsToday(before, local.ToString("yyyy-MM-dd", Inv));
        // W19's heal is a deploy of main's functions commit, which WatchHeal starts; it never opens a heal item.
        foreach (WatchResult r in results.Where(r => r.Pass == false && r.Test != FunctionCode.Test))
        {
            string task = $"{r.Test} {r.Name}", sig = $"watch:{Key(task)}", reason = $"{r.Number} ({r.Source})";
            string since = Since(changeLog, r, local).ToString("M/d HH:mm", Inv);
            bool Today(string step) => before.Concat(lines).Any(l => l.StartsWith(day, StringComparison.Ordinal) && l.Contains($"| {step}", StringComparison.Ordinal) && l.EndsWith($"sig={sig}", StringComparison.Ordinal));
            if (HealWaits.Waiting(before, sig, local))
            {
                continue;
            }
            if (Outside(r) is { } letter)
            {
                if (!Today("4 refused"))
                {
                    lines.Add(Line(local, task, reason, "4 refused", $"outside self-heal ({letter}); sig={sig}"));
                    notWorking.Add(NotWorking(task, since, $"nothing: outside self-heal ({letter})", letter == "d" ? $"renew or sign in again: {r.Name}" : "nothing"));
                }
                continue;
            }
            if (BoxReadings.OnlyTheBox(r))
            {
                // A drop that begins inside a router window is the router's restart: no line and no mail until 20 minutes past it.
                string? held = routerWindows is null ? null : BoxReadings.HeldFor(Since(changeLog, r, local), local, routerWindows);
                if (!Today("2 retry"))
                {
                    lines.Add(Line(local, task, reason, "2 retry", $"{BoxReadings.Step}{(held is null ? string.Empty : $"; held inside router window {held}")}; sig={sig}"));
                }
                if (held is null && BoxReadings.Needs(Ticks(changeLog, r, local), local - Since(changeLog, r, local)) is { } needs)
                {
                    notWorking.Add(NotWorking(task, since, BoxReadings.Tried, needs));
                }
                continue;
            }
            if (!Today("1 playbook") && !Today("2 retry"))
            {
                lines.Add(Playbook(playbook, r) is { } row
                    ? Line(local, task, reason, "1 playbook", $"{row}; sig={sig}")
                    : Line(local, task, reason, "2 retry", $"the next tick, 15 minutes on; sig={sig}"));
            }
            string name = Name(task, local);
            if (Ticks(changeLog, r, local) < TicksBeforeHeal || open.Contains(name))
            {
                continue;
            }
            int tries = HealCount.Tries(before.Skip(HealWaits.LandedAt(before, sig) + 1).Concat(lines), sig);
            string kind = r.Test is "W5" or "W6" or "W11" or "W15" ? "data" : "code";
            string? refused = Key(r.Name).StartsWith("heal-", StringComparison.Ordinal) ? "a heal lane's own failure is never healed" : HealWaits.Product(r) ? HealWaits.ProductReading
                : kind == "code" && code >= CodeHealsADay && !HealWaits.RedMain(r) ? $"past the budget of {code} code heals today"
                : kind == "code" && !HealWaits.RedMain(r) && HealCount.Kept(keptUntil, local, code, CodeHealsADay, sig, before.Concat(lines)) is { } hour ? $"{HealCount.KeptWords}{hour} CST" : null;
            if (tries >= Attempts && refused is null)
            {
                notWorking.Add(NotWorking(task, since, $"{tries} repairs ran ({sig}) and it still fails", "nothing"));
                continue;
            }
            if (refused is not null)
            {
                if (!Today("4 refused"))
                {
                    lines.Add(Line(local, task, reason, "4 refused", $"{refused}; sig={sig}"));
                    if (refused != HealWaits.ProductReading)
                    {
                        notWorking.Add(NotWorking(task, since, HealCount.TriedWords(refused, CodeHealsADay), "nothing"));  // a product reading is not a failure, so nothing is broken to list: HEALED.md only
                    }
                }
                continue;
            }
            code += kind == "code" && !HealWaits.RedMain(r) ? 1 : 0;
            var item = new HealItem(live ? "dispatch/ready" : "dispatch/heal-shadow", name, string.Empty,
                string.Create(Inv, $"Watch reading {local:yyyy-MM-dd HH:mm} Central, failing {Ticks(changeLog, r, local)} ticks in a row since {since}:\n| {r.Test} | {r.Name} | {r.Word} | {r.Number} | {r.Source} |\n"));
            items.Add(item with { Text = HealItemText.Of(task, now, sig, kind, reason, $"J:\\{item.Fixture.Replace('/', '\\')}", r.Test is "W9" or "W11" ? "theyard" : "jobhunt") });
            lines.Add(Line(local, task, reason, $"4 heal item ({kind}{(HealWaits.RedMain(r) ? ", red main" : string.Empty)})", $"{(live ? "ready" : "heal-shadow (heal_mode shadow)")}\\{name}; sig={sig}"));
        }
        lines.InsertRange(0, HealWaits.Steps(results, before, local));
        return new HealPlan(lines, notWorking, items);
    }

    /// <summary>A task as a file name: "W12 Merger" is w12-merger, as dispatch_heal.key makes it.</summary>
    /// <param name="task">The task.</param>
    public static string Key(string task) => Slug().Replace((task ?? string.Empty).ToLowerInvariant(), "-").Trim('-') is { Length: > 0 } k ? k : "lane";

    /// <summary>The heal item's name for a task on a Central day.</summary>
    /// <param name="task">The task.</param>
    /// <param name="local">The Central time.</param>
    public static string Name(string task, DateTime local) => $"30-heal-{Key(task)}-{local.ToString("yyyyMMdd", Inv)}.md";

    /// <summary>
    /// Which letter of the outside list a failure's only fix falls under, or null when the ladder may heal it: the pounce's
    /// mode and a switch are send switches (e), a secret is his red line (d), a no-email day's breach is a send (a).
    /// </summary>
    /// <param name="r">The failing reading.</param>
    public static string? Outside(WatchResult r) => r.Test switch
    {
        "W2" => "e",
        "W13" => r.Number.StartsWith("missing", StringComparison.Ordinal) || r.Number.StartsWith("expires", StringComparison.Ordinal) ? "d" : "e",
        "W16" => "a",
        _ => null,
    };

    /// <summary>The failing ticks in a row: from the change log's newest line for the test, when it reads FAIL.</summary>
    /// <param name="log">The day's change log.</param>
    /// <param name="r">The reading.</param>
    /// <param name="local">The Central time now.</param>
    public static int Ticks(string log, WatchResult r, DateTime local) => (int)((local - Since(log, r, local)).TotalMinutes / 15) + 1;

    /// <summary>
    /// The NOT-WORKING.md lines a tick clears (the plan's 7c, a line leaves when its test passes twice): a watch line
    /// whose test passes this tick and has read pass since a tick before this one. A line no result names (W13 names a
    /// setting only while it fails, and one aggregate pass when all match) clears when every result of its test passes
    /// and its fail is 15 minutes old.
    /// </summary>
    /// <param name="notWorking">NOT-WORKING.md.</param>
    /// <param name="results">The tick's readings.</param>
    /// <param name="changeLog">The day's change log with this tick's lines.</param>
    /// <param name="local">The Central time now.</param>
    public static IReadOnlyList<string> Cleared(string notWorking, IReadOnlyList<WatchResult> results, string changeLog, DateTime local)
    {
        var cleared = new List<string>();
        foreach (string line in (notWorking ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith("NOT WORKING: W", StringComparison.Ordinal) || l.StartsWith(FunctionCode.NotWorkingStart, StringComparison.Ordinal)))
        {
            int since = line.IndexOf(" since ", StringComparison.Ordinal);
            string task = line.StartsWith(FunctionCode.NotWorkingStart, StringComparison.Ordinal) ? $"{FunctionCode.Test} {FunctionCode.Name}"
                : since > 0 ? line["NOT WORKING: ".Length..since] : string.Empty;
            if (results.FirstOrDefault(r => $"{r.Test} {r.Name}" == task) is { } exact
                ? exact.Pass == true && Last(changeLog, exact, local) is ("pass", { } at) && local - at >= TimeSpan.FromMinutes(15)
                : AllPass(task, results) && HeldSince(line, task, changeLog, local) is { } failed && local - failed >= TimeSpan.FromMinutes(15))
            {
                cleared.Add(line);
            }
        }
        return cleared;
    }

    /// <summary>Whether the task's test has a result this tick and every one of them passes.</summary>
    private static bool AllPass(string task, IReadOnlyList<WatchResult> results)
    {
        var test = results.Where(r => task.StartsWith(r.Test + " ", StringComparison.Ordinal)).ToList();
        return test.Count > 0 && test.All(r => r.Pass == true);
    }

    /// <summary>When a line's task began failing: the change log's last FAIL for it, else the since in the line's own text.</summary>
    private static DateTime? HeldSince(string line, string task, string changeLog, DateTime local)
    {
        string[] parts = task.Split(' ', 2);
        if (parts.Length == 2 && Last(changeLog, new WatchResult(parts[0], parts[1], false, string.Empty, string.Empty), local) is ("FAIL", { } at))
        {
            return at;
        }
        int since = line.IndexOf(" since ", StringComparison.Ordinal) + " since ".Length, end = line.IndexOf(". ", since, StringComparison.Ordinal);
        return end > since && DateTime.TryParseExact($"{local.Year}/{line[since..end]}", "yyyy/M/d HH:mm", Inv, DateTimeStyles.None, out var held)
            ? held > local ? held.AddYears(-1) : held : null;
    }

    /// <summary>TODAY.md with NOT WORKING lines it does not hold yet put under its title, the first lines he reads.</summary>
    /// <param name="today">TODAY.md.</param>
    /// <param name="lines">The new NOT WORKING lines.</param>
    public static string OnTheCard(string today, IReadOnlyList<string> lines)
    {
        var fresh = lines.Where(l => !(today ?? string.Empty).Contains(l, StringComparison.Ordinal)).ToList();
        int title = (today ?? string.Empty).IndexOf("\n# ", StringComparison.Ordinal);
        int end = title < 0 ? -1 : today!.IndexOf('\n', title + 1);
        return fresh.Count == 0 || end < 0 ? today ?? string.Empty : today![..end] + "\n\n" + string.Join("\n", fresh) + today[end..];
    }

    private static DateTime Since(string log, WatchResult r, DateTime local) => Last(log, r, local) is ("FAIL", { } at) ? at : local;

    /// <summary>The change log's newest word for a test and the time it was written today, or (null, null).</summary>
    private static (string? Word, DateTime? At) Last(string log, WatchResult r, DateTime local)
    {
        (string? Word, DateTime? At) last = (null, null);
        foreach (string line in (log ?? string.Empty).Split('\n'))
        {
            string[] cells = line.TrimEnd('\r').Split('\t');
            if (cells.Length >= 4 && cells[1] == r.Test && cells[2] == r.Name.Replace('\t', ' ').Replace('\n', ' '))
            {
                last = TimeOnly.TryParseExact(cells[0], "HH:mm", Inv, DateTimeStyles.None, out var t) && local.Date.Add(t.ToTimeSpan()) <= local
                    ? (cells[3], local.Date.Add(t.ToTimeSpan())) : (cells[3], null);
            }
        }
        return last;
    }

    private static string? Playbook(string playbook, WatchResult r)
    {
        string read = $"{r.Name} {r.Number}";
        foreach (string line in (playbook ?? string.Empty).Split('\n'))
        {
            string[] cells = line.Split('|', StringSplitOptions.TrimEntries);
            if (cells.Length >= 5 && cells[1].Length > 3 && cells[1] != "Reason pattern" && !cells[1].StartsWith("---", StringComparison.Ordinal)
                && read.Contains(cells[1], StringComparison.OrdinalIgnoreCase))
            {
                return $"PLAYBOOK.md row \"{cells[1]}\": {cells[2]} ({cells[3]})";
            }
        }
        return null;
    }

    private static string Line(DateTime local, string task, string reason, string step, string result) =>
        $"- {local.ToString("yyyy-MM-dd HH:mm", Inv)} CST | {task} | {reason.Replace('|', '/')} | {step} | {result}";

    private static string NotWorking(string what, string since, string tried, string needs) => $"NOT WORKING: {what} since {since}. Tried: {tried}. Needs you: {needs}.";

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex Slug();
}
