using System.Globalization;

namespace JobHunt.Domain.Features.Watch;

/// <summary>
/// The readings only the box itself can answer: W17's dispatcher heartbeat, the box card's snapshot and the public
/// media address. A heal item for any of them would go to dispatch/ready, which only the dispatcher starts, so a dead
/// dispatcher would be "healed" into the queue nobody runs. The heal ladder opens none for them: at the second failing tick the NOT WORKING line says nothing
/// is needed yet while systemd's own restart (Restart=always, 30 seconds; a dispatcher that fails 20 ticks in a row
/// exits so it is started fresh) has ten more minutes, and from the next tick past those minutes it asks for the box.
/// </summary>
public static class BoxReadings
{
    /// <summary>The failing ticks in a row before the reading is said on NOT-WORKING.md.</summary>
    public const int TicksBeforeSaid = 2;

    /// <summary>How long, after the line is first written at the second tick, systemd's restart is given.</summary>
    public static readonly TimeSpan RestartGrace = TimeSpan.FromMinutes(10);

    /// <summary>What the line says it needs while systemd's restart still has time.</summary>
    public const string NothingYet = "nothing yet, systemd's restart is given 10 more minutes";

    /// <summary>What it says once that time is spent: someone has to look at WickedAwsome.</summary>
    public const string TheBox = "the box";

    /// <summary>The HEALED.md step for such a reading.</summary>
    public const string Step = "no heal item: only the dispatcher starts one, and systemd restarts it on its own";

    /// <summary>The NOT WORKING line's "Tried:".</summary>
    public const string Tried = "no heal item (it would wait in the stopped queue); systemd's restart";

    /// <summary>W17's public media address reading, which only the box (its Caddy, its Jellyfin, the router in front) answers.</summary>
    public const string MediaAddress = "the public media address";

    /// <summary>
    /// True for W17's heartbeat, box-snapshot and public media address readings. The media address is the box's too: a
    /// heal item could not restart its Caddy, the box's own medialink does every five minutes, and the router's nightly
    /// restart takes it down with the other two.
    /// </summary>
    /// <param name="r">The reading.</param>
    public static bool OnlyTheBox(WatchResult r) => r.Test == "W17" && r.Name is "the dispatcher's heartbeat" or "the box card's snapshot" or MediaAddress;

    /// <summary>What the NOT WORKING line needs, or null before the second failing tick.</summary>
    /// <param name="ticks">The failing ticks in a row.</param>
    /// <param name="failing">How long the reading has failed.</param>
    public static string? Needs(int ticks, TimeSpan failing) =>
        ticks < TicksBeforeSaid ? null : failing >= TimeSpan.FromMinutes(15) + RestartGrace ? TheBox : NothingYet;

    /// <summary>How long past a router window's end a box reading that began failing inside it stays unsaid.</summary>
    public static readonly TimeSpan AfterWindow = TimeSpan.FromMinutes(20);

    /// <summary>
    /// The router window a box reading's failure is held for, or null when it is said as before: the reading began
    /// failing inside a window ("01:41-02:26" Central, the dispatcher's policy.json router_windows, a span that may
    /// cross midnight) and it is not yet 20 minutes past that window's end. A window that begins before that hold runs
    /// out joins it, so a drop at 02:13 is held through 02:38-03:26 too. A span that will not read holds nothing.
    /// </summary>
    /// <param name="since">The Central time the reading began failing.</param>
    /// <param name="local">The Central time now.</param>
    /// <param name="windows">The windows.</param>
    public static string? HeldFor(DateTime since, DateTime local, IReadOnlyList<string> windows)
    {
        var spans = new List<(DateTime Start, DateTime Until, string Span)>();
        foreach (string span in windows ?? [])
        {
            string[] parts = (span ?? string.Empty).Split('-');
            if (parts.Length == 2 && TimeOnly.TryParseExact(parts[0].Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var from)
                && TimeOnly.TryParseExact(parts[1].Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var to))
            {
                foreach (DateTime day in new[] { since.Date.AddDays(-1), since.Date })
                {
                    DateTime start = day.Add(from.ToTimeSpan()), end = day.Add(to.ToTimeSpan());
                    spans.Add((start, (end <= start ? end.AddDays(1) : end) + AfterWindow, string.Join("-", from.ToString("HH:mm", CultureInfo.InvariantCulture), to.ToString("HH:mm", CultureInfo.InvariantCulture))));
                }
            }
        }
        spans.Sort((a, b) => a.Start.CompareTo(b.Start));
        int at = spans.FindIndex(w => w.Start <= since && since < w.Until);
        if (at < 0)
        {
            return null;
        }
        DateTime until = spans[at].Until;
        foreach (var next in spans.Skip(at + 1).Where(w => w.Start <= until))
        {
            until = next.Until > until ? next.Until : until;
        }
        return local < until ? string.Create(CultureInfo.InvariantCulture, $"{spans[at].Span} (policy.json router_windows) until {until:HH:mm}") : null;
    }
}
