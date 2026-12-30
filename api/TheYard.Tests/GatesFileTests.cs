using System.Text.Json;
using System.Text.RegularExpressions;
using TheYard.Api.Features.Factory;

namespace TheYard.Tests;

/// <summary>
/// data/gates.json held to .github/workflows/gate.yml (ADR: The factory page leads with the gates): a gate is added by
/// its check in gate.yml, one row in the file and its decision record, so this fails, naming the item, while gate.yml
/// runs a job or judges a verdict key that no row owns and notGates does not name, or while a row names a job or a key
/// gate.yml does not run. The station line and the tab read their places from the rows, each record is one the site
/// serves, and each report card line reads a check or a suite the test record writes.
/// </summary>
public sealed partial class GatesFileTests
{
    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Repo.Root(), .. path])).ReplaceLineEndings("\n");

    private static readonly JsonElement Gates = JsonDocument.Parse(Text("data", "gates.json")).RootElement.Clone();

    private static IEnumerable<JsonElement> Rows => Gates.GetProperty("gates").EnumerateArray();

    private static IEnumerable<string> Named(string kind) =>
        Rows.SelectMany(row => row.GetProperty("from").GetProperty(kind).EnumerateArray().Select(item => item.GetString()!))
            .Concat(Gates.GetProperty("notGates").EnumerateArray().Where(row => row.TryGetProperty(kind[..^1], out _)).Select(row => row.GetProperty(kind[..^1]).GetString()!));

    /// <summary>gate.yml's jobs: every two-space key under jobs:.</summary>
    private static List<string> Jobs()
    {
        string gate = Text(".github", "workflows", "gate.yml");
        string jobs = gate[gate.IndexOf("\njobs:\n", StringComparison.Ordinal)..];
        return [.. JobLine().Matches(jobs).Select(match => match.Groups[1].Value)];
    }

    /// <summary>The verdict step's keys: every key it reads from a result file with val.</summary>
    private static List<string> Keys()
    {
        string gate = Text(".github", "workflows", "gate.yml");
        int start = gate.IndexOf("# #region verdict", StringComparison.Ordinal);
        string verdict = gate[start..gate.IndexOf("# #endregion verdict", start, StringComparison.Ordinal)];
        var keys = ForKeys().Matches(verdict).SelectMany(match => match.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Concat(ValKey().Matches(verdict).Select(match => match.Groups[1].Value))
            .Where(key => key != "$k");
        return [.. keys.Distinct(StringComparer.Ordinal)];
    }

    [GeneratedRegex(@"^  ([a-z][a-z0-9_-]*):\s*$", RegexOptions.Multiline)]
    private static partial Regex JobLine();

    [GeneratedRegex(@"for k in ([a-z_ ]+); do")]
    private static partial Regex ForKeys();

    [GeneratedRegex(@"val [a-z]+\.result ([a-z_$]+)\)")]
    private static partial Regex ValKey();

    [Fact]
    public void Every_job_gate_yml_runs_is_owned_by_a_gate_or_named_as_no_gate()
    {
        var jobs = Jobs();
        Assert.Contains("dotnet", jobs);
        var owned = Named("jobs").ToHashSet(StringComparer.Ordinal);
        var unowned = jobs.Where(job => !owned.Contains(job)).ToList();
        Assert.True(unowned.Count == 0, "gate.yml runs these jobs and data/gates.json has no row for them: " + string.Join(", ", unowned));
    }

    [Fact]
    public void Every_verdict_key_is_owned_by_a_gate_or_named_as_no_gate()
    {
        var keys = Keys();
        Assert.Contains("vitest", keys);
        Assert.Contains("quality", keys);
        var owned = Named("keys").ToHashSet(StringComparer.Ordinal);
        var unowned = keys.Where(key => !owned.Contains(key)).ToList();
        Assert.True(unowned.Count == 0, "gate.yml's verdict judges these keys and data/gates.json has no row for them: " + string.Join(", ", unowned));
    }

    [Fact]
    public void No_row_names_a_job_or_a_key_gate_yml_does_not_run()
    {
        var jobs = Jobs().ToHashSet(StringComparer.Ordinal);
        var keys = Keys().ToHashSet(StringComparer.Ordinal);
        var stale = Named("jobs").Where(job => !jobs.Contains(job)).Select(job => $"job {job}")
            .Concat(Named("keys").Where(key => !keys.Contains(key)).Select(key => $"key {key}"))
            .ToList();
        Assert.True(stale.Count == 0, "data/gates.json names what gate.yml does not run: " + string.Join(", ", stale));
    }

    [Fact]
    public void The_line_and_the_tab_take_their_places_from_the_rows()
    {
        var gates = GateLedgerFile.Parse(Gates, null, null, null, null).Gates;
        Assert.Equal(Rows.Count(), gates.Count);
        var line = gates.Where(gate => gate.Line is not null && gate.Retired is null).Select(gate => gate.Line!.Value).ToList();
        Assert.Equal(Enumerable.Range(1, line.Count), line.Order());
        Assert.Equal("ai", gates.Single(gate => gate.Line == 1).Id);
        var tab = gates.Where(gate => gate.Tab is not null).Select(gate => gate.Tab!.Value).ToList();
        Assert.Equal(Enumerable.Range(0, tab.Count), tab.Order());
        Assert.Equal(gates.Count, gates.Select(gate => gate.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.All(gates, gate => Assert.Contains(gate.Reading, (string[])["tests", "cop", "ratchet", "review", "pages", "author", "landed", "none"]));
        Assert.All(gates, gate => Assert.Contains(gate.FromKind, (string[])["verdict", "job", "after landing", "not logged", "none"]));
        Assert.All(gates.Where(gate => gate.Since is not null || gate.Retired is not null), gate =>
            Assert.True(TheYard.Domain.Features.Factory.FactoryRules.IsVersion(gate.Since ?? gate.Retired), $"{gate.Id}: since and retired are a version or empty"));
    }

    [Fact]
    public void Every_gate_names_a_record_the_site_serves()
    {
        var unserved = Rows.Select(row => (Id: row.GetProperty("id").GetString()!, Record: row.GetProperty("record").GetString()!))
            .Where(row => !DocumentationCatalog.Files.ContainsKey(row.Record))
            .Select(row => $"{row.Id}: {row.Record}")
            .ToList();
        Assert.True(unserved.Count == 0, "these gates name a record the catalogue does not serve: " + string.Join(", ", unserved));
    }

    [Fact]
    public void Every_report_line_reads_a_check_or_a_suite_the_record_writes()
    {
        string writer = Text("scripts", "test_results.mjs");
        var items = GateLedgerFile.Parse(Gates, null, null, null, null).Gates.SelectMany(gate => gate.Items.Select(item => (gate.Id, Item: item))).ToList();
        Assert.Equal(items.Count, items.Select(pair => pair.Item.At).Distinct().Count());
        // The writer names each suite and check as a quoted string: 'vitest', 'Prettier', "The job hunt Function's tests".
        var unread = items
            .Where(pair => pair.Item.Reads is null)
            .SelectMany(pair => (pair.Item.Suite is { } suite ? [suite] : pair.Item.Checks).Select(name => (pair.Id, Name: name)))
            .Where(pair => !writer.Contains($"'{pair.Name}'", StringComparison.Ordinal) && !writer.Contains($"\"{pair.Name}\"", StringComparison.Ordinal))
            .Select(pair => $"{pair.Id}: {pair.Name}")
            .ToList();
        Assert.True(unread.Count == 0, "these report lines read what scripts/test_results.mjs never writes: " + string.Join(", ", unread));
        Assert.True(items.All(pair => pair.Item.Reads is not null || pair.Item.Suite is not null || pair.Item.Checks.Count > 0), "every report line reads something");
    }
}
