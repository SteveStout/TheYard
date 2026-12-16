using Microsoft.Extensions.Configuration;

namespace TheYard.Tests;

/// <summary>
/// App Service hands a setting whose Key Vault reference it could not resolve to the process as the reference's own
/// text, and that text is public in this repository. VaultReferences lays every such value over with an empty one
/// before anything reads it, so the operator key and the signing key read as unset, never as a string anybody holds
/// (ADR-072, the addendum on the vault).
/// </summary>
public class VaultReferencesTests
{
    private const string Unresolved = "@Microsoft.KeyVault(VaultName=kv-theyard-ss;SecretName=admin-key)";

    [Fact]
    public void An_unresolved_reference_reads_as_unset_and_the_keys_it_guards_admit_nobody()
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Admin:Key"] = Unresolved,
            ["Auth:SigningKey"] = "@Microsoft.KeyVault(VaultName=kv-theyard-ss;SecretName=auth-signing-key)",
            ["Netlify:Token"] = "a-resolved-value-the-vault-handed-over",
        });
        var log = new StringWriter();

        var dropped = configuration.DropUnresolvedVaultReferences(log);

        Assert.Equal(["Admin:Key", "Auth:SigningKey"], dropped.Order(StringComparer.Ordinal));
        var admin = new AdminKey(configuration["Admin:Key"]);
        Assert.False(admin.Configured);
        Assert.False(admin.Admits(Unresolved));
        Assert.Null(TokenIssuer.ConfiguredKey(configuration["Auth:SigningKey"]));
        Assert.Equal("a-resolved-value-the-vault-handed-over", configuration["Netlify:Token"]);
        Assert.Contains("Admin:Key", log.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("a-resolved-value", log.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Resolved_settings_pass_through_and_nothing_is_written()
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["Admin:Key"] = "operator-key-of-the-fixture" });
        var log = new StringWriter();

        Assert.Empty(configuration.DropUnresolvedVaultReferences(log));
        Assert.True(new AdminKey(configuration["Admin:Key"]).Configured);
        Assert.Equal(string.Empty, log.ToString());
    }

    [Fact]
    public void The_host_drops_them_before_anything_reads_configuration()
    {
        string program = File.ReadAllText(Path.Combine(Repo.Root(), "api", "TheYard.Api", "Program.cs"));
        int drop = program.IndexOf("builder.Configuration.DropUnresolvedVaultReferences(", StringComparison.Ordinal);
        Assert.True(drop > 0, "Program.cs does not drop unresolved vault references");
        Assert.True(drop < program.IndexOf("HostPaths.Find(", StringComparison.Ordinal), "the drop comes before the first read of configuration");
    }
}
