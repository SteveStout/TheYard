using System.Text.Json;

namespace TheYard.Application.Features.Admin.Cloud;

/// <summary>
/// Port: one Resource Manager read with the site's identity, which holds Reader on its resource group
/// (ADR: The Foreman gets a model, the Hosted tile). Read only.
/// </summary>
public interface IAzureReads
{
    /// <summary>The answer to a GET under management.azure.com.</summary>
    /// <param name="pathAndQuery">The resource path and its api-version.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<JsonDocument> GetJsonAsync(string pathAndQuery, CancellationToken cancellation);
}
