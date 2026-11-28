namespace JobHunt.Domain.Features.Watch;

/// <summary>
/// The readings only the box itself can answer: W17's dispatcher heartbeat and the box card's snapshot. A heal item for
/// either would go to dispatch/ready, which only the dispatcher starts, so a dead dispatcher would be "healed" into the
/// queue nobody runs. The heal ladder opens none for them: at the second failing tick the NOT WORKING line says nothing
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
    public const string Tried = "no heal item (the queue it would go to is the one that stopped); systemd's restart";

    /// <summary>True for W17's heartbeat and box-snapshot readings.</summary>
    /// <param name="r">The reading.</param>
    public static bool OnlyTheBox(WatchResult r) => r.Test == "W17" && r.Name is "the dispatcher's heartbeat" or "the box card's snapshot";

    /// <summary>What the NOT WORKING line needs, or null before the second failing tick.</summary>
    /// <param name="ticks">The failing ticks in a row.</param>
    /// <param name="failing">How long the reading has failed.</param>
    public static string? Needs(int ticks, TimeSpan failing) =>
        ticks < TicksBeforeSaid ? null : failing >= TimeSpan.FromMinutes(15) + RestartGrace ? TheBox : NothingYet;
}
