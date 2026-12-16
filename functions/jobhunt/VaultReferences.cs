using System.Collections;

namespace JobHunt.Functions;

/// <summary>
/// The Function's secrets are Key Vault references (ADR-072, the addendum on the vault). The platform hands a setting
/// whose reference it could not resolve to the worker as the reference's own text, "@Microsoft.KeyVault(...)", which is
/// public in the repository, so the host clears every such variable before any code reads it: a secret the vault did
/// not hand over, or one that does not exist yet (SERPAPI_KEY until its key is added), reads as unset.
/// </summary>
public static class VaultReferences
{
    /// <summary>The text the platform leaves in a setting whose Key Vault reference it could not resolve.</summary>
    public const string Unresolved = "@Microsoft.KeyVault(";

    /// <summary>Clears each variable that still holds a reference and returns their names, never a value.</summary>
    /// <param name="environment">The process's variables, as Environment.GetEnvironmentVariables gives them.</param>
    /// <param name="clear">Clears one variable by name.</param>
    public static IReadOnlyList<string> Drop(IDictionary environment, Action<string> clear)
    {
        var unresolved = environment.Keys.Cast<object>()
            .Select(key => key.ToString() ?? string.Empty)
            .Where(name => environment[name] is string value && value.StartsWith(Unresolved, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();
        foreach (string name in unresolved)
        {
            clear(name);
        }
        return unresolved;
    }
}
