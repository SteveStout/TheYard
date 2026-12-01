using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The Function opens the campaign's database with its managed identity: CAMPAIGN_SQL, written by infra/jobhunt.bicep,
/// carries Authentication=Active Directory Managed Identity and no secret. From SqlClient 7 the provider behind that
/// keyword lives in Microsoft.Data.SqlClient.Extensions.Azure; without it the string still parses and the first open
/// fails in Azure, not here. This asks the driver for the provider in this process, which loads the Function's own
/// packages through JobHunt.Infrastructure: no network, red the day the provider is missing (ADR: Moving to .NET 11 in
/// four ships, G1).
/// </summary>
public sealed partial class SqlSignInTests
{
    [Fact]
    public void The_campaign_sign_in_the_template_writes_has_a_provider_in_this_process()
    {
        string bicep = File.ReadAllText(Path.Combine(CampaignSqlTests.Root(), "infra", "jobhunt.bicep"));
        string keyword = Authentication().Match(bicep).Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(keyword), "infra/jobhunt.bicep names no Authentication= in the campaign's connection string");

        var method = new SqlConnectionStringBuilder($"Server=tcp:sql-example.database.windows.net,1433;Authentication={keyword}").Authentication;

        Assert.Equal(SqlAuthenticationMethod.ActiveDirectoryManagedIdentity, method);
        Assert.NotNull(SqlAuthenticationProvider.GetProvider(method));
    }

    /// <summary>The value of the first Authentication= in the template, up to the semicolon.</summary>
    [GeneratedRegex("Authentication=([^;\"']+);")]
    private static partial Regex Authentication();
}
