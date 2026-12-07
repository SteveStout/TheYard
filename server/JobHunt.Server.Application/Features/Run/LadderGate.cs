using System.Globalization;

namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// The browser retry ladder inside a live morning run (RULE 86 item 4). Before each lane the ladder is stepped until it
/// answers up or <see cref="BrowserWait.Limit"/> runs out, so a browser that drops between the canary's climb and a
/// lane's first click is retried, restarted and told to Steve instead of ending the lane browser_down; a pass the ladder
/// trusts (fifteen minutes) costs nothing. A lane the wait ran out on is held "waiting on the browser ladder" and the
/// day's LinkedIn mark is not written, so a later run does the day's work. The wait is spent once a run: every later lane
/// gets one step, which answers from the state file until the ladder's next check is due. After a freeze the same wait
/// stands in for the one probe, with the trusted pass dropped first. A dry run, a slot run and a run with no ladder never
/// step it; the probe after a freeze stays theirs. One instance serves one run.
/// </summary>
/// <param name="guards">The run's checks.</param>
/// <param name="run">The run.</param>
public sealed class LadderGate(RunGuards guards, LaneStart run) : IBrowserCheck
{
    private bool spent;

    /// <summary>The pause between two steps; tests move their clock instead of sleeping.</summary>
    public Func<TimeSpan, CancellationToken, Task> Pause { get; init; } = (gap, ct) => Task.Delay(gap, ct);

    /// <summary>The check a freeze is followed by: this gate on a live main run with a ladder, else the probe, else none.</summary>
    public IBrowserCheck? AfterFreeze => Steps ? this : guards.Browser;

    private bool Steps => guards.Ladder is not null && !run.Dry && run.Role is null;

    /// <summary>Null when the lane may start; the line it is held with when the ladder's wait ran out first.</summary>
    /// <param name="ct">Stops the wait.</param>
    public async Task<string?> BeforeAsync(CancellationToken ct)
    {
        if (!Steps)
        {
            return null;
        }
        string? held = await Wait().LadderAsync(spent ? TimeSpan.Zero : BrowserWait.Limit, false, ct);
        spent |= held is not null;
        return held;
    }

    /// <inheritdoc/>
    public async Task<(bool Ok, string Line)> CheckAsync(CancellationToken ct)
    {
        string? held = await Wait().LadderAsync(BrowserWait.Limit, true, ct);
        spent |= held is not null;
        string at = RunSlot.Local(guards.Time.GetUtcNow()).ToString("HH:mm", CultureInfo.InvariantCulture);
        return held is null ? (true, $"the browser ladder answered at {at}") : (false, held);
    }

    private BrowserWait Wait() => new(guards.Browser, guards.Time, guards.Ladder) { Pause = Pause };
}
