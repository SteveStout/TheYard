using System.Collections;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The Function's secrets are Key Vault references (ADR-072, the addendum on the vault). A reference the platform could
/// not resolve reaches the worker as its own text, which is public in the repository, so the host clears every such
/// variable before any code reads it: a secret the vault did not hand over reads as unset, the way SERPAPI_KEY reads
/// until its secret exists.
/// </summary>
public sealed class VaultReferenceTests
{
    [Fact]
    public void An_unresolved_reference_is_cleared_and_a_resolved_value_is_kept()
    {
        var environment = new Hashtable
        {
            ["SERPAPI_KEY"] = "@Microsoft.KeyVault(VaultName=kv-theyard-ss;SecretName=serpapi-key)",
            ["HUNTER_KEY"] = "a-resolved-value",
            ["MERGER"] = "on",
        };
        var cleared = new List<string>();

        var dropped = VaultReferences.Drop(environment, cleared.Add);

        Assert.Equal(["SERPAPI_KEY"], dropped);
        Assert.Equal(["SERPAPI_KEY"], cleared);
    }

    [Fact]
    public void The_host_clears_them_before_it_builds()
    {
        string program = File.ReadAllText(Path.Combine(Root(), "functions", "jobhunt", "Program.cs"));
        int drop = program.IndexOf("VaultReferences.Drop(Environment.GetEnvironmentVariables()", StringComparison.Ordinal);
        Assert.True(drop > 0, "functions/jobhunt/Program.cs does not clear unresolved vault references");
        Assert.True(drop < program.IndexOf("new HostBuilder()", StringComparison.Ordinal), "the clear comes before the host is built");
    }

    [Fact]
    public void The_secrets_once_set_out_of_band_are_references_the_template_keeps()
    {
        // A redeploy of infra/jobhunt.bicep used to drop the Gmail client, its token and the dispatch token, set by hand;
        // as references they are in the template and a redeploy keeps them.
        string bicep = File.ReadAllText(Path.Combine(Root(), "infra", "jobhunt.bicep"));
        foreach (string setting in new[] { "GMAIL_CLIENT_ID", "GMAIL_CLIENT_SECRET", "GMAIL_REFRESH_TOKEN", "NIGHTLY_GITHUB_TOKEN", "HUNTER_KEY", "SERPAPI_KEY", "JOBHUNT_SHARE_CONNECTION" })
        {
            Assert.Matches($@"\{{ name: '{setting}', value: '@Microsoft\.KeyVault\(VaultName=\$\{{vaultName\}};SecretName=[a-z-]+\)' \}}", bicep);
        }
        Assert.DoesNotContain("listKeys", bicep[bicep.IndexOf("appSettings: [", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "infra", "jobhunt.bicep")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("infra/jobhunt.bicep not found above " + AppContext.BaseDirectory);
    }
}
