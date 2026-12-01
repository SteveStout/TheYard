using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// The Foundry resource as declared (ADR: The Foreman gets a model): read as text from infra/foundry.bicep, never from
/// Azure. Exactly two role assignments, both the one role, Cognitive Services OpenAI User; local sign-in off, so no key
/// exists; the model pinned so an upgrade is a change to this file and not a surprise.
/// </summary>
public sealed class ForemanBicepTests
{
    private const string OpenAiUser = "5e0bd9bd-7b93-4f28-af87-19fc36ad61bd";

    private static string Template() => File.ReadAllText(Path.Combine(Repo.Root(), "infra", "foundry.bicep"));

    [Fact]
    public void The_resource_holds_exactly_two_role_assignments_both_the_one_role()
    {
        string bicep = Template();
        var assignments = Regex.Matches(bicep, @"^resource \w+ 'Microsoft\.Authorization/roleAssignments@[^']+' = \{(?<body>.*?)^\}", RegexOptions.Multiline | RegexOptions.Singleline);
        Assert.Equal(2, assignments.Count);
        Assert.All(assignments, assignment => Assert.Contains("roleDefinitions', openAiUser)", assignment.Groups["body"].Value, StringComparison.Ordinal));
        Assert.Contains($"var openAiUser = '{OpenAiUser}'", bicep, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(bicep, @"scope: account").Count);
    }

    [Fact]
    public void Local_sign_in_is_off_so_no_key_exists()
    {
        Assert.Matches(@"disableLocalAuth: true", Template());
        Assert.DoesNotMatch(@"listKeys|disableLocalAuth: false", Template());
    }

    [Fact]
    public void The_model_is_pinned_and_never_upgraded_by_itself()
    {
        string bicep = Template();
        Assert.Contains("versionUpgradeOption: 'NoAutoUpgrade'", bicep, StringComparison.Ordinal);
        Assert.Contains("name: 'gpt-5-mini'", bicep, StringComparison.Ordinal);
        Assert.Contains("version: '2025-08-07'", bicep, StringComparison.Ordinal);
        Assert.Contains("name: 'GlobalStandard'", bicep, StringComparison.Ordinal);
    }

    [Fact]
    public void The_budget_is_five_dollars_and_its_address_is_a_parameter_never_a_value()
    {
        string bicep = Template();
        Assert.Contains("param budgetAmount int = 5", bicep, StringComparison.Ordinal);
        Assert.Contains("param alertEmail string\n", bicep.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.DoesNotMatch(@"[\w.+-]+@[\w-]+\.[a-z]{2,}", bicep);
    }
}
