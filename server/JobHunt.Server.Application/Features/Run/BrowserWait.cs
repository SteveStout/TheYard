namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// One wait for the browser before LinkedIn work starts: the browser check (the probe that starts Chrome and has the
/// extension drive a tab of its own) is asked again every two minutes until it passes or the limit runs out. A run that
/// starts within half an hour of a boot waits up to twenty minutes before its first lane, because the timer's catch-up
/// run fires about a minute after the boot and the extension connects later than that, so the feed and the invites met
/// browser_down on a morning the box came back at five past eight. With the browser still down at the end, the run holds as it always did. A dry run,
/// a slot run and a run with no check or no uptime never wait.
/// </summary>
/// <param name="browser">The browser check.</param>
/// <param name="time">The clock.</param>
public sealed class BrowserWait(IBrowserCheck browser, TimeProvider time)
{
    /// <summary>How long a run after a boot waits for the browser.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(20);

    /// <summary>How long after a boot a run counts as the boot's.</summary>
    public static readonly TimeSpan AfterBoot = TimeSpan.FromMinutes(30);

    /// <summary>The gap between two checks.</summary>
    public static readonly TimeSpan Every = TimeSpan.FromMinutes(2);

    /// <summary>The pause between two checks; tests move their clock instead of sleeping.</summary>
    public Func<TimeSpan, CancellationToken, Task> Pause { get; init; } = (gap, ct) => Task.Delay(gap, ct);

    /// <summary>Null once the check passes; the line to hold the run with when the limit ran out first.</summary>
    /// <param name="limit">The longest wait.</param>
    /// <param name="ct">Stops the wait.</param>
    public async Task<string?> UntilReadyAsync(TimeSpan limit, CancellationToken ct)
    {
        DateTimeOffset end = time.GetUtcNow() + limit;
        int checks = 0;
        while (true)
        {
            (bool ok, string line) = await browser.CheckAsync(ct);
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
        run.Dry || run.Role is not null || guards.Browser is null || guards.Uptime?.Read() is not { } up || up >= AfterBoot
            ? null
            : await new BrowserWait(guards.Browser, guards.Time).UntilReadyAsync(Limit, ct);
}
