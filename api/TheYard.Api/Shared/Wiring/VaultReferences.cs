namespace TheYard.Api.Shared.Wiring;

/// <summary>
/// The web app's secrets are Key Vault references (ADR-072, the addendum on the vault). App Service hands a setting
/// whose reference it could not resolve to the process as the reference's own text, "@Microsoft.KeyVault(...)", and
/// that text is public in this repository: read as a value it would be an operator key anybody holds and a signing
/// key anybody can sign with. So every such value is laid over with an empty one before anything reads
/// configuration, and a secret the vault did not hand over makes the site smaller and never opens it.
/// </summary>
public static class VaultReferences
{
    /// <summary>The text App Service leaves in a setting whose Key Vault reference it could not resolve.</summary>
    public const string Unresolved = "@Microsoft.KeyVault(";

    /// <summary>
    /// Lays every unresolved reference over with an empty value, in a source added last so it wins, and writes the
    /// name of each one (never a value) to the log.
    /// </summary>
    /// <param name="configuration">The host's configuration, before anything reads it.</param>
    /// <param name="log">Where the names of the dropped settings are written.</param>
    /// <returns>The keys that held an unresolved reference.</returns>
    public static IReadOnlyList<string> DropUnresolvedVaultReferences(this ConfigurationManager configuration, TextWriter log)
    {
        var unresolved = configuration.AsEnumerable()
            .Where(pair => pair.Value is not null && pair.Value.StartsWith(Unresolved, StringComparison.Ordinal))
            .Select(pair => pair.Key)
            .ToList();
        if (unresolved.Count == 0)
        {
            return unresolved;
        }

        configuration.AddInMemoryCollection(unresolved.ToDictionary(key => key, _ => (string?)string.Empty, StringComparer.OrdinalIgnoreCase));
        foreach (string key in unresolved)
        {
            log.WriteLine($"vault: {key} is a Key Vault reference the platform did not resolve, so it reads as unset");
        }
        return unresolved;
    }
}
