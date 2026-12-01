// Resource Manager reads with the site's identity (ADR: The Foreman gets a model): the same reader the cards use.
using System.Text.Json;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>A GET under management.azure.com, as the site.</summary>
/// <param name="azure">The reader that holds the site's token.</param>
public sealed class ArmReads(AzureMetrics azure) : IAzureReads
{
    /// <inheritdoc />
    public Task<JsonDocument> GetJsonAsync(string pathAndQuery, CancellationToken cancellation) => azure.GetJsonAsync(pathAndQuery, cancellation);
}
