using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// Every app secret of the site and the job hunt's Function lives in one Azure Key Vault, and the app settings
/// hold references to it, never values (ADR-072, the addendum on the vault). These read the templates and the
/// workflows that write app settings: a setting built from an account key, a secure parameter or a repository
/// secret is red, and each secret on the list is a reference to its named secret in the vault the template
/// declares. An identity setting, an address and a plain switch pass.
/// </summary>
public partial class VaultSecretsTests
{
    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Repo.Root(), .. parts])).Replace("\r\n", "\n", StringComparison.Ordinal);

    /// <summary>The site's secret settings and the vault secret each one names.</summary>
    public static readonly (string Setting, string Secret)[] SiteSecrets =
    [
        ("Auth__SigningKey", "auth-signing-key"),
        ("Admin__Key", "admin-key"),
        ("Netlify__Token", "netlify-token"),
        ("LinkedIn__ClientId", "linkedin-client-id"),
        ("LinkedIn__ClientSecret", "linkedin-client-secret"),
    ];

    /// <summary>The Function's secret settings and the vault secret each one names.</summary>
    public static readonly (string Setting, string Secret)[] FunctionSecrets =
    [
        ("GMAIL_CLIENT_ID", "gmail-client-id"),
        ("GMAIL_CLIENT_SECRET", "gmail-client-secret"),
        ("GMAIL_REFRESH_TOKEN", "gmail-refresh-token"),
        ("NIGHTLY_GITHUB_TOKEN", "nightly-github-token"),
        ("HUNTER_KEY", "hunter-key"),
        ("JOBHUNT_SHARE_CONNECTION", "jobhunt-storage-connection"),
        ("SERPAPI_KEY", "serpapi-key"),
    ];

    // Application Insights' connection string is passed as a secure parameter and is an ingestion address, not a
    // credential (ADR-072), so it is the one secure value a template may set; it is not on the vault's list.
    [Fact]
    public void No_template_writes_an_account_key_or_a_secure_parameter_into_an_app_setting()
    {
        var offenders = new List<string>();
        foreach (string path in Directory.EnumerateFiles(Path.Combine(Repo.Root(), "infra"), "*.bicep", SearchOption.AllDirectories))
        {
            string bicep = File.ReadAllText(path);
            var tainted = SecureParam().Matches(bicep).Select(m => m.Groups[1].Value)
                .Concat(KeyedVar().Matches(bicep).Select(m => m.Groups[1].Value))
                .ToHashSet(StringComparer.Ordinal);
            foreach (string block in AppSettingsBlocks(bicep))
            {
                foreach (Match entry in SettingEntry().Matches(block).Where(m => m.Groups[1].Value != "APPLICATIONINSIGHTS_CONNECTION_STRING"))
                {
                    string value = entry.Groups[2].Value;
                    bool keyed = value.Contains("listKeys", StringComparison.Ordinal) || value.Contains("AccountKey=", StringComparison.Ordinal);
                    bool secure = tainted.Any(name => Regex.IsMatch(value, $@"(?<![\w.]){Regex.Escape(name)}(?!\w)"));
                    if (keyed || secure)
                    {
                        offenders.Add($"{Path.GetFileName(path)}: {entry.Groups[1].Value}");
                    }
                }
            }
        }

        Assert.True(offenders.Count == 0, "app settings carrying a secret value instead of a vault reference: " + string.Join(", ", offenders));
    }

    [Fact]
    public void No_workflow_step_that_writes_app_settings_is_handed_a_repository_secret()
    {
        var offenders = new List<string>();
        foreach (string path in Directory.EnumerateFiles(Path.Combine(Repo.Root(), ".github", "workflows"), "*.yml"))
        {
            string workflow = File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
            foreach (string step in Regex.Split(workflow, @"\n(?=\s+- name: )"))
            {
                if (Regex.IsMatch(step, @"appsettings set") && step.Contains("${{ secrets.", StringComparison.Ordinal))
                {
                    offenders.Add($"{Path.GetFileName(path)}: {step.Trim().Split('\n')[0]}");
                }
            }
        }

        Assert.True(offenders.Count == 0, "steps that write app settings from a repository secret: " + string.Join(", ", offenders));
    }

    [Fact]
    public void The_one_vault_is_rbac_with_soft_delete_and_no_purge_protection_and_each_identity_only_reads_secrets()
    {
        string vault = Read("infra", "keyvault.bicep");
        Assert.Contains("param vaultName string = 'kv-theyard-ss'", vault, StringComparison.Ordinal);
        Assert.Contains("param location string = 'centralus'", vault, StringComparison.Ordinal);
        Assert.Contains("enableRbacAuthorization: true", vault, StringComparison.Ordinal);
        Assert.Contains("enableSoftDelete: true", vault, StringComparison.Ordinal);
        Assert.Contains("softDeleteRetentionInDays: 90", vault, StringComparison.Ordinal);
        Assert.Contains("name: 'standard'", vault, StringComparison.Ordinal);
        Assert.Contains("publicNetworkAccess: 'Enabled'", vault, StringComparison.Ordinal);
        // Turning purge protection on cannot be undone, so the template never names it (ADR-072, the addendum on the vault).
        Assert.DoesNotContain("enablePurgeProtection", vault, StringComparison.Ordinal);
        Assert.DoesNotContain("accessPolicies", vault, StringComparison.Ordinal);

        const string secretsUser = "4633458b-17de-408a-b874-0445c86b69e6";
        Assert.Equal([secretsUser], RoleIds().Matches(vault).Select(m => m.Groups[1].Value).Distinct());
        string jobhuntAccess = Read("infra", "keyvault-jobhunt.bicep");
        Assert.Equal([secretsUser], RoleIds().Matches(jobhuntAccess).Select(m => m.Groups[1].Value).Distinct());
        Assert.Contains("module vault 'keyvault.bicep'", Read("infra", "main.bicep"), StringComparison.Ordinal);
        Assert.Contains("module vaultAccess 'keyvault-jobhunt.bicep'", Read("infra", "jobhunt.bicep"), StringComparison.Ordinal);
    }

    [Fact]
    public void Each_app_reads_the_vault_as_its_own_identity()
    {
        // Both apps run as a user-assigned identity, so a reference resolves only when the app is told which one.
        Assert.Contains("keyVaultReferenceIdentity: identity.id", Read("infra", "appservice.bicep"), StringComparison.Ordinal);
        Assert.Contains("keyVaultReferenceIdentity: identity.id", Read("infra", "jobhunt.bicep"), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_secret_of_the_function_is_a_reference_and_its_storage_is_reached_as_its_identity()
    {
        string bicep = Read("infra", "jobhunt.bicep");
        var settings = SettingEntry().Matches(bicep).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim(), StringComparer.Ordinal);
        foreach (var (setting, secret) in FunctionSecrets)
        {
            Assert.True(settings.TryGetValue(setting, out string? value), $"infra/jobhunt.bicep has no {setting}");
            Assert.Equal($"'@Microsoft.KeyVault(VaultName=${{vaultName}};SecretName={secret})'", value);
        }

        Assert.False(settings.ContainsKey("AzureWebJobsStorage"), "AzureWebJobsStorage is an account key; the host reaches its storage as the identity");
        Assert.False(settings.ContainsKey("DEPLOYMENT_STORAGE_CONNECTION_STRING"), "the deployment container is reached as the identity");
        Assert.Equal("storage.name", settings["AzureWebJobsStorage__accountName"]);
        Assert.Equal("'managedidentity'", settings["AzureWebJobsStorage__credential"]);
        Assert.Equal("identity.properties.clientId", settings["AzureWebJobsStorage__clientId"]);
        Assert.Contains("type: 'UserAssignedIdentity'", bicep, StringComparison.Ordinal);
        Assert.Contains("userAssignedIdentityResourceId: identity.id", bicep, StringComparison.Ordinal);
        Assert.DoesNotContain("StorageAccountConnectionString", bicep, StringComparison.Ordinal);
        // The host's two documented roles on its own account: Blob Data Owner, and Table Data Contributor for its diagnostic events.
        Assert.Contains("var blobDataOwner = 'b7e6dc6d-f1e8-4753-8033-0f276bb0955b'", bicep, StringComparison.Ordinal);
        Assert.Contains("var tableDataContributor = '0a9a7e1f-b9d0-4cc4-a60d-0319b160aaa3'", bicep, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_secret_of_the_site_is_a_reference_in_its_template_and_in_its_roll()
    {
        string template = Read("infra", "appservice.bicep");
        var settings = SettingEntry().Matches(template).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Trim(), StringComparer.Ordinal);
        foreach (var (setting, secret) in SiteSecrets)
        {
            Assert.True(settings.TryGetValue(setting, out string? value), $"infra/appservice.bicep has no {setting}");
            Assert.Equal($"'@Microsoft.KeyVault(VaultName=${{vaultName}};SecretName={secret})'", value);
        }

        Assert.DoesNotContain("@secure()\nparam authSigningKey", template, StringComparison.Ordinal);
        Assert.DoesNotContain("@secure()\nparam adminKey", template, StringComparison.Ordinal);

        string workflow = Read(".github", "workflows", "deploy.yml");
        int roll = workflow.IndexOf("- name: Roll the site", StringComparison.Ordinal);
        string step = workflow[roll..workflow.IndexOf("#endregion secrets", roll, StringComparison.Ordinal)];
        string vault = Regex.Match(Read("infra", "keyvault.bicep"), @"param vaultName string = '([^']+)'").Groups[1].Value;
        Assert.Contains($"      VAULT: {vault}\n", workflow, StringComparison.Ordinal);
        Assert.Contains("f\"@Microsoft.KeyVault(VaultName={vault};SecretName={secret})\"", step, StringComparison.Ordinal);
        foreach (var (setting, secret) in SiteSecrets)
        {
            Assert.Contains($"\"{setting}\": \"{secret}\",", step, StringComparison.Ordinal);
            Assert.DoesNotContain($"\"{setting}\": os.environ", step, StringComparison.Ordinal);
        }
    }

    /// <summary>Each appSettings: [ ... ] list in a template, by bracket depth.</summary>
    private static IEnumerable<string> AppSettingsBlocks(string bicep)
    {
        for (int at = bicep.IndexOf("appSettings: [", StringComparison.Ordinal); at >= 0; at = bicep.IndexOf("appSettings: [", at + 1, StringComparison.Ordinal))
        {
            int open = bicep.IndexOf('[', at), depth = 0, end = open;
            for (; end < bicep.Length; end++)
            {
                depth += bicep[end] == '[' ? 1 : bicep[end] == ']' ? -1 : 0;
                if (depth == 0)
                {
                    break;
                }
            }
            yield return bicep[open..end];
        }
    }

    [GeneratedRegex(@"\{\s*name:\s*'([A-Za-z0-9_]+)'\s*,\s*value:\s*(.+?)\s*\}\s*$", RegexOptions.Multiline)]
    private static partial Regex SettingEntry();

    [GeneratedRegex(@"@secure\(\)\s*\n\s*param (\w+)")]
    private static partial Regex SecureParam();

    [GeneratedRegex(@"^var (\w+) = .*(?:listKeys|AccountKey=)", RegexOptions.Multiline)]
    private static partial Regex KeyedVar();

    [GeneratedRegex(@"'([0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12})'")]
    private static partial Regex RoleIds();
}
