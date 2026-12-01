using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace TheYard.Tests;

/// <summary>
/// The site signs in to Azure SQL Database with its managed identity, and the connection string says so with one
/// keyword, Authentication=Active Directory Managed Identity. Parsing that keyword proves nothing about signing in:
/// SqlClient 7 moved the Entra providers out of the driver into Microsoft.Data.SqlClient.Extensions.Azure, and with that
/// package missing the string still parses, the build stays green, and the first open fails on the live site, which
/// then comes up on SQLite while the deploy prints a warning and stays green (ADR: Moving to .NET 11 in four ships, G1).
/// This asks the driver for the provider that keyword names, in this process, which loads the same packages as the
/// API: no network, no database, red the day the provider is not there.
/// </summary>
public sealed partial class SqlSignInTests
{
    // #region provider
    [Theory]
    [InlineData("infra/appservice.bicep")]
    [InlineData(".github/workflows/deploy.yml")]
    public void The_sign_in_the_deploy_writes_has_a_provider_in_this_process(string file)
    {
        string text = File.ReadAllText(Path.Combine(Repo.Root(), file));
        string keyword = Authentication().Match(text).Groups[1].Value;
        Assert.False(string.IsNullOrEmpty(keyword), $"{file} names no Authentication= in its connection string");

        // The builder turns the words into the driver's own enum, the way it does when the site opens a connection.
        var method = new SqlConnectionStringBuilder($"Server=tcp:sql-example.database.windows.net,1433;Authentication={keyword}").Authentication;

        Assert.Equal(SqlAuthenticationMethod.ActiveDirectoryManagedIdentity, method);
        Assert.NotNull(SqlAuthenticationProvider.GetProvider(method));
    }
    // #endregion provider

    /// <summary>The value of the first Authentication= in a file, up to the semicolon.</summary>
    [GeneratedRegex("Authentication=([^;\"']+);")]
    private static partial Regex Authentication();
}
