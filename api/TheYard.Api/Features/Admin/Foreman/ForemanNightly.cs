// The night (ADR: The Foreman gets a model): wakes each minute on the injected clock and runs the newest night it finds
// missing, stale or failed. Live, it waits ten minutes after the process starts, so the cards have their first reading;
// recorded, it runs at once. The night's row is the lease, so two processes or a roll at 02:00 never run a night twice.
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Api.Features.Admin.Foreman;

// #region foreman-nightly
/// <summary>The Foreman's nightly run, one process's.</summary>
/// <param name="runNight">Runs the night in a scope of its own, for the night's handler and the readers it uses.</param>
/// <param name="clock">The clock the night and the wait are read on.</param>
/// <param name="firstRunAfter">How long after the start the first night may run.</param>
/// <param name="logger">Where a run that throws is written down.</param>
public sealed class ForemanNightly(Func<CancellationToken, Task<ForemanRunResult>> runNight, TimeProvider clock, TimeSpan firstRunAfter, ILogger<ForemanNightly> logger) : BackgroundService
{
    /// <summary>The wait after a live start, so the cards have their first reading.</summary>
    public static readonly TimeSpan LiveWait = TimeSpan.FromMinutes(10);

    /// <summary>One tick: runs the night when it is due, and says what it did.</summary>
    /// <param name="cancellation">The service's stop.</param>
    public async Task<ForemanRunResult?> TickAsync(CancellationToken cancellation)
    {
        var result = await runNight(cancellation);
        if (result.Status is "done" or "skipped" or "failed")
        {
            logger.LogInformation("Foreman night {Night}: {Status}. {Note}", result.Night, result.Status, result.Note);
        }
        return result;
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(firstRunAfter, clock, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await TickAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                // A store not attached yet, or a night that threw before its row was written: the next tick tries again.
                logger.LogWarning("Foreman tick did not run: {Error}", ex.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromMinutes(1), clock, stoppingToken).ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }
}
// #endregion foreman-nightly
