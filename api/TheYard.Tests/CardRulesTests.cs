using System.Reflection;
using System.Text.RegularExpressions;
using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The rules table holds every red and amber line (ADR: One frame for every resource, the addendum "a red is earned", on
/// the rules table): a line typed in CloudThresholds or PlanThresholds with no entry is red, so is an entry with an empty
/// field, a typed entry that names no record, a rule read from a service that also has a typed figure, and an entry whose
/// fixture is no test in this project.
/// </summary>
public sealed partial class CardRulesTests
{
    private static readonly string[] Levels = ["amber", "red", "amber and red", "limit", CardRules.NoLine];
    private static readonly string[] Sources = ["api", "derived", "config"];

    private static IEnumerable<string> TypedLines() =>
        new[] { typeof(CloudThresholds), typeof(PlanThresholds) }.SelectMany(type =>
            type.GetFields(BindingFlags.Public | BindingFlags.Static).Select(field => $"{type.Name}.{field.Name}"));

    [Fact]
    public void Every_typed_line_has_an_entry_and_every_typed_entry_a_line()
    {
        var typed = TypedLines().ToHashSet(StringComparer.Ordinal);
        var entries = CardRules.All.Where(rule => rule.Source != "api" && !rule.Line.StartsWith("derived:", StringComparison.Ordinal)).Select(rule => rule.Line).ToHashSet(StringComparer.Ordinal);

        Assert.Empty(typed.Except(entries));
        Assert.Empty(entries.Except(typed));
    }

    [Fact]
    public void No_entry_has_an_empty_field_and_each_level_and_source_is_one_of_the_words()
    {
        Assert.All(CardRules.All, rule =>
        {
            Assert.All(new[] { rule.Line, rule.Card, rule.Part, rule.Level, rule.Source, rule.LimitFrom, rule.Why, rule.Action, rule.Owner, rule.Fixture },
                field => Assert.False(string.IsNullOrWhiteSpace(field), $"{rule.Line} has an empty field"));
            Assert.Contains(rule.Level, Levels);
            Assert.Contains(rule.Source, Sources);
            Assert.Matches("^Needs (Steve|nobody): ", rule.Action);
            Assert.Matches("^(Steve|automatic), ", rule.Owner);
        });
    }

    [Fact]
    public void A_typed_entry_names_a_record_that_exists()
    {
        string decisions = Path.Combine(Repo.Root(), "docs", "decisions");
        Assert.All(CardRules.All.Where(rule => rule.Source == "config"), rule =>
        {
            var record = RecordNumber().Match(rule.LimitFrom);
            Assert.True(record.Success, $"{rule.Line} names no record line");
            Assert.NotEmpty(Directory.GetFiles(decisions, $"{record.Value}-*.md"));
        });
    }

    [Fact]
    public void A_rule_read_from_a_service_has_no_typed_figure_and_names_its_not_read_test()
    {
        var typed = TypedLines().Select(line => line[(line.IndexOf('.') + 1)..]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.All(CardRules.All.Where(rule => rule.Source == "api"), rule =>
        {
            Assert.StartsWith("api:", rule.Line, StringComparison.Ordinal);
            Assert.DoesNotContain(rule.Line[4..].Replace("_", "", StringComparison.Ordinal), typed);
            Assert.Equal(2, rule.Fixture.Split("; ").Length);
        });
    }

    [Fact]
    public void Every_fixture_is_a_test_in_this_project()
    {
        var tests = typeof(CardRulesTests).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods().Where(method => method.GetCustomAttributes<FactAttribute>(inherit: true).Any()).Select(method => $"{type.Name}.{method.Name}"))
            .ToHashSet(StringComparer.Ordinal);

        Assert.All(CardRules.All.SelectMany(rule => rule.Fixture.Split("; ")), fixture => Assert.Contains(fixture, tests));
    }

    [GeneratedRegex(@"ADR-\d{3}")]
    private static partial Regex RecordNumber();
}
