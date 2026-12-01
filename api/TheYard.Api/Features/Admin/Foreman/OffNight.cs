// The Foreman where the model is off (ADR: The Foreman gets a model): a developer's machine and the test host. The
// operator's run still answers, and its night fails with one sentence instead of reaching the model or the price list.
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Api.Features.Admin.Foreman;

/// <summary>No model and no price list: a night run here fails and says why.</summary>
public sealed class OffNight : IReasoner, IForemanPriceList
{
    /// <inheritdoc />
    public Task<ReasonerAnswer> ReasonAsync(ReasonerAsk ask, ForemanToolbox tools, CancellationToken cancellation) =>
        throw new InvalidOperationException("Foreman:Mode is off in this process, so it calls no model.");

    /// <inheritdoc />
    public Task<ForemanPrices?> ReadAsync(CancellationToken cancellation) => Task.FromResult<ForemanPrices?>(null);
}
