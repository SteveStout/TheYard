// The loop that keeps every public read warm, started once the server listens and stopped with
// the host.
using Microsoft.AspNetCore.Hosting.Server;

namespace TheYard.Api.Shared.Hosted;

/// <summary>
/// Every public read, on every store, every four minutes for as long as the container runs (ADR:
/// Kept awake), and the reads whose first answer is slow to build once, as the server starts to listen. It dials the
/// address the server bound, through the whole pipeline. Registered only where it is on: on App Service by default,
/// off everywhere else, the test host included.
/// </summary>
public sealed class KeepWarmAtRoll(
    Backends backends,
    KeepWarmState state,
    IServer server,
    IHostApplicationLifetime lifetime,
    ILoggerFactory loggers) : IHostedService, IDisposable
{
    // #region keep-warm-wiring
    // One loopback client for the life of the process, cookies off, made the first time the
    // server's address is known.
    private Outbound? _client;

    /// <summary>Builds the loop and starts it once the server is listening.</summary>
    /// <param name="cancellationToken">The host's start cancellation.</param>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var log = loggers.CreateLogger<KeepWarm>();
        var loop = new KeepWarm(
            async cancellation => Client() is { } client
                ? await KeepWarmReads.RunAsync(client, backends.All.Select(backend => backend.Key).ToList(), TimeProvider.System, log, cancellation)
                : new KeepWarmPass(DateTimeOffset.UtcNow, 0, 0, 0, null),
            TimeProvider.System,
            KeepWarm.RandomStagger(),
            log);
        state.Loop = loop;
        lifetime.ApplicationStarted.Register(() => _ = loop.StartAsync(CancellationToken.None));
        // And once, with no stagger, the reads whose first answer is built while its caller waits, so the roll's page
        // sweep and the first visitor are not the ones who wait for it (KeepWarmReads.AtRoll).
        lifetime.ApplicationStarted.Register(() => _ = Task.Run(async () =>
        {
            if (Client() is { } client)
            {
                var pass = await KeepWarmReads.RollAsync(client, backends.Default.Key, TimeProvider.System, log, lifetime.ApplicationStopping);
                log.LogInformation("The reads at the roll: {Reads} sent, {Failed} not 200, slowest {Slowest} in {Ms} ms", pass.Reads, pass.Failed, pass.Slowest, pass.SlowestMs);
            }
        }));
        return Task.CompletedTask;
    }

    /// <summary>The loopback client, made once the server's address is known, by whichever read asks first.</summary>
    private Outbound? Client()
    {
        if (Volatile.Read(ref _client) is null && SelfAddress.Of(server) is { } dialable)
        {
            var made = OutboundHttp.Loopback(new Uri(dialable), TimeSpan.FromSeconds(30));
            if (Interlocked.CompareExchange(ref _client, made, null) is not null)
            {
                made.Dispose();
            }
        }
        return Volatile.Read(ref _client);
    }

    /// <summary>Stops the loop, awaited, with the host.</summary>
    /// <param name="cancellationToken">The host's stop cancellation.</param>
    public Task StopAsync(CancellationToken cancellationToken) =>
        state.Loop?.StopAsync(cancellationToken) ?? Task.CompletedTask;
    // #endregion keep-warm-wiring

    /// <summary>Releases the loopback client.</summary>
    public void Dispose() => _client?.Dispose();
}
