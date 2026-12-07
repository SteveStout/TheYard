namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// One wait for the browser before LinkedIn work starts. With the browser retry ladder bound, the wait steps the ladder
/// (three retries, a Chrome restart, one push to Steve's phone) and sleeps to the time its state file names for the next
/// check, until a step answers up or the next check falls past the limit; without it, the browser check (the probe that
/// starts Chrome and has the extension drive a tab of its own) is asked again every two minutes. A run that starts within
/// half an hour of a boot waits up to twenty minutes before its first lane, because the timer's catch-up run fires about
/// a minute after the boot and the extension connects later than that, so the feed and the invites met browser_down on a
/// morning the box came back at five past eight. With the browser still down at the end, the run holds as it always did,
/// and a hold is never the day's LinkedIn mark. A dry run, a slot run and a run with no check or no uptime never wait
/// after a boot.
/// </summary>
/// <param name="browser">The browser check, or null where only the ladder is bound.</param>
/// <param name="time">The clock.</param>
/// <param name="ladder">The browser retry ladder, or null.</param>
public sealed class BrowserWait(IBrowserCheck? browser, TimeProvider time, IBrowserLadder? ladder = null)
{
    /// <summary>How long a run after a boot, before a lane or after a freeze waits for the browser.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(20);

    /// <summary>How long after a boot a run counts as the boot's.</summary>
    public static readonly TimeSpan AfterBoot = TimeSpan.FromMinutes(30);

    /// <summary>The gap between two checks.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(2);

    /// <summary>The gap between two ladder steps when the ladder's state file names no later time.</summary>
    public static readonly TimeSpan Settle = TimeSpan.FromSeconds(30);

    /// <summary>The words a lane is held with when the ladder's wait ran out; the day's LinkedIn mark is never written for it.</summary>
    public const string Waiting = "waiting on the browser ladder";

    /// <summary>The pause between two checks; tests move their clock instead of sleeping.</summary>
    public Func<TimeSpan, CancellationToken, Task> Pause { get; init; } = (gap, ct) => Task.Delay(gap, ct);

    /// <summary>Null once the browser answers; the line to hold the run with when the limit ran out first.</summary>
    /// <param name="limit">The longest wait.</param>
    /// <param name="ct">Stops the wait.</param>
    public async Task<string?> UntilReadyAsync(TimeSpan limit, CancellationToken ct) =>
        ladder is not null ? await LadderAsync(limit, true, ct) : await ProbeAsync(limit, ct);

    /// <summary>
    /// Steps the ladder until a step answers up; null then, else the hold line once the next check the ladder names
    /// falls past the limit. A zero limit is one step.
    /// </summary>
    /// <param name="limit">The longest wait.</param>
    /// <param name="fresh">True to drop a trusted pass on the first step, after a boot or a freeze.</param>
    /// <param name="ct">Stops the wait.</param>
    public async Task<string?> LadderAsync(TimeSpan limit, bool fresh, CancellationToken ct)
    {
        DateTimeOffset end = time.GetUtcNow() + limit;
        int steps = 0;
        while (true)
        {
            LadderStep step = await ladder!.StepAsync(fresh && steps == 0, ct);
            steps++;
            if (step.Up)
            {
                return null;
            }
            DateTimeOffset now = time.GetUtcNow();
            DateTimeOffset next = step.Next is { } due && due > now ? due : now + Settle;
            if (next > end)
            {
                return $"{Waiting} ({steps} {(steps == 1 ? "step" : "steps")} in {(int)limit.TotalMinutes} minutes): {step.Line}";
            }
            await Pause(next - now, ct);
        }
    }

    private async Task<string?> ProbeAsync(TimeSpan limit, CancellationToken ct)
    {
        DateTimeOffset end = time.GetUtcNow() + limit;
        int checks = 0;
        while (true)
        {
            (bool ok, string line) = await browser!.CheckAsync(ct);
            checks++;
            if (ok)
            {
                return null;
            }
            if (time.GetUtcNow() + Every > end)
            {
                return $"the browser did not answer in {(int)limit.TotalMinutes} minutes after the boot ({checks} checks): {line}";
            }
            await Pause(Every, ct);
        }
    }

    /// <summary>The wait at a run's start: only on a live main run within <see cref="AfterBoot"/> of the boot.</summary>
    /// <param name="guards">The run's checks.</param>
    /// <param name="run">The run.</param>
    /// <param name="ct">Stops the wait.</param>
    public static async Task<string?> AfterBootAsync(RunGuards guards, LaneStart run, CancellationToken ct) =>
        run.Dry || run.Role is not null || (guards.Browser is null && guards.Ladder is null) || guards.Uptime?.Read() is not { } up || up >= AfterBoot
            ? null
            : await new BrowserWait(guards.Browser, guards.Time, guards.Ladder).UntilReadyAsync(Limit, ct);
}
