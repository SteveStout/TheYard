using System.Text.Json;

namespace TheYard.Application.Features.Admin.Foreman;

// #region foreman-night-pages
/// <summary>
/// The page is the night's page (ADR: The Foreman gets a model): the newest kept night's page, read back as it was
/// served, with each kept sentence carrying the id a grade names and last night's trace read from the workspace.
/// </summary>
/// <param name="store">The kept nights.</param>
/// <param name="traces">The trace reader.</param>
/// <param name="hosted">The Hosted tile's reading.</param>
/// <param name="evaluated">The Evaluated tile's reading.</param>
/// <param name="clock">The clock the night is read on.</param>
public sealed class ForemanNightPages(IForemanStore store, IForemanTraces traces, IForemanHosted hosted, IForemanEvaluated evaluated, TimeProvider clock)
{
    /// <summary>The newest kept night's page, or null when no night is kept or the store does not answer.</summary>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<ForemanPage?> NewestAsync(CancellationToken cancellation)
    {
        IReadOnlyList<ForemanRun> recent;
        try
        {
            recent = await store.RecentAsync(30, cancellation);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // A store that does not answer leaves the page computed on the request, never this route's 500.
            return null;
        }
        var newest = recent.FirstOrDefault(run => run.PageJson is not null && run.Status is "done" or "skipped");
        if (newest?.PageJson is null || JsonSerializer.Deserialize<ForemanPage>(newest.PageJson, ForemanNights.Json) is not { } page)
        {
            return null;
        }
        if (page.Agent is { } agent)
        {
            var ids = (await store.FindingsAsync(newest.Night, cancellation)).Where(finding => finding.Kept).ToDictionary(finding => finding.Ordinal, finding => finding.Id);
            page = page with { Agent = agent with { Claims = [.. agent.Claims.Select(claim => claim with { Id = ids.GetValueOrDefault(claim.Id) })] } };
        }
        var monitored = ForemanProofs.Monitored(recent, ForemanNights.NightOf(clock.GetUtcNow()));
        return page with
        {
            Trace = newest.TraceId is { } id ? await traces.ReadAsync(id, cancellation) : null,
            Proof = ForemanProofs.All(await HostedAsync(cancellation), evaluated.Evaluated(), monitored),
        };
    }

    private async Task<ForemanHosted?> HostedAsync(CancellationToken cancellation)
    {
        try
        {
            return await hosted.HostedAsync(cancellation);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            // Azure that does not answer leaves the tiles undrawn, never the route a 500.
            return null;
        }
    }
}
// #endregion foreman-night-pages
