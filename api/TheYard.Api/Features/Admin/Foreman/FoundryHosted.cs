// The Hosted tile (ADR: The Foreman gets a model): the Foundry resource as Azure describes it, read with the site's
// identity once an hour: the deployment's model, local sign-in off, and the roles the site's identity holds on it.
using System.Text.Json;
using TheYard.Application.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Api.Features.Admin.Foreman;

// #region foreman-hosted
/// <summary>The resource, its deployment and its role assignments, read from Resource Manager.</summary>
/// <param name="arm">Resource Manager reads as the site.</param>
/// <param name="accountPath">The account's resource path.</param>
/// <param name="deployment">The deployment's name.</param>
/// <param name="sitePrincipalId">The site identity's principal id, whose roles the tile counts.</param>
/// <param name="clock">The clock the hour is read on.</param>
public sealed class FoundryHosted(IAzureReads arm, string accountPath, string deployment, string sitePrincipalId, TimeProvider clock) : IForemanHosted
{
    private (ForemanHosted Reading, DateTimeOffset At)? _held;

    /// <inheritdoc />
    public async Task<ForemanHosted?> HostedAsync(CancellationToken cancellation)
    {
        if (_held is { } held && clock.GetUtcNow() - held.At < TimeSpan.FromHours(1))
        {
            return held.Reading;
        }
        using var account = await arm.GetJsonAsync($"{accountPath}?api-version=2025-06-01", cancellation);
        using var model = await arm.GetJsonAsync($"{accountPath}/deployments/{deployment}?api-version=2025-06-01", cancellation);
        using var roles = await arm.GetJsonAsync($"{accountPath}/providers/Microsoft.Authorization/roleAssignments?api-version=2022-04-01&$filter=atScope()", cancellation);
        var reading = Read(account.RootElement, model.RootElement, roles.RootElement, deployment, sitePrincipalId, accountPath);
        _held = (reading, clock.GetUtcNow());
        return reading;
    }

    /// <summary>
    /// The tile from the three answers: fine when local sign-in is off and the site holds exactly one role made on the
    /// account itself. The list answers the roles inherited from the group and the subscription too, which are not counted.
    /// </summary>
    /// <param name="account">The account.</param>
    /// <param name="model">The deployment.</param>
    /// <param name="roles">The role assignments at the account's scope.</param>
    /// <param name="deployment">The deployment's name.</param>
    /// <param name="sitePrincipalId">The site identity's principal id.</param>
    /// <param name="accountPath">The account's resource path, the one scope counted.</param>
    public static ForemanHosted Read(JsonElement account, JsonElement model, JsonElement roles, string deployment, string sitePrincipalId, string accountPath)
    {
        string name = account.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
        bool keyless = account.TryGetProperty("properties", out var properties) && properties.TryGetProperty("disableLocalAuth", out var local) && local.ValueKind == JsonValueKind.True;
        string modelName = model.TryGetProperty("properties", out var deployed) && deployed.TryGetProperty("model", out var m) && m.TryGetProperty("name", out var mn) ? mn.GetString() ?? "" : "";
        int siteRoles = roles.TryGetProperty("value", out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Count(role => role.TryGetProperty("properties", out var p) && p.TryGetProperty("principalId", out var id) && string.Equals(id.GetString(), sitePrincipalId, StringComparison.OrdinalIgnoreCase)
                && p.TryGetProperty("scope", out var scope) && string.Equals(scope.GetString(), accountPath, StringComparison.OrdinalIgnoreCase))
            : 0;
        string tone = keyless && siteRoles == 1 && modelName.Length > 0 ? "fine" : "amber";
        return new ForemanHosted(modelName, name, deployment, siteRoles, tone);
    }
}
// #endregion foreman-hosted
