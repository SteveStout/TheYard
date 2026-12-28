using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TheYard.Api.Features.Docs;

// #region rules-table
/// <summary>
/// ADR-075's table, row for row, with each row's tests and how they did in the gate this build shipped from: every
/// test of the classes the row names, passed of run. The results file records the site's suites test by test; a row
/// held only by the Function's or the machine lanes' suite, which the gate runs and records by its exit code alone,
/// says so. Read once for a whole answer, the table, the results and the Function's classes together, so the
/// sidebar's marks ask it once for all the records rather than once a record (the after-roll's sweep timed out on
/// /api/docs/enforced while it read the results file a hundred and sixty times).
/// </summary>
public sealed partial class RuleBook
{
    private readonly Dictionary<string, (int Run, int Passed)> _results;
    private readonly HashSet<string> _elsewhere;

    private RuleBook(List<string[]> rows, Dictionary<string, (int Run, int Passed)> results, HashSet<string> elsewhere)
    {
        Rows = rows;
        _results = results;
        _elsewhere = elsewhere;
    }

    /// <summary>The table's rows, each one's three cells as the record keeps them.</summary>
    public IReadOnlyList<string[]> Rows { get; }

    /// <summary>The table, the gate's results and the Function's test classes under <paramref name="repoRoot"/>, read once.</summary>
    public static RuleBook Read(string repoRoot) => new(RuleRows(repoRoot), Results(repoRoot), FunctionClasses(repoRoot));

    /// <summary>The table as the Quality page draws it: the record's three cells and each row's result in the last gate.</summary>
    public string Table()
    {
        var table = new StringBuilder("| The rule | Where it was decided | What holds it | In the last gate |\n| --- | --- | --- | --- |\n");
        foreach (string[] cells in Rows)
        {
            table.Append(CultureInfo.InvariantCulture, $"| {cells[0]} | {cells[1]} | {cells[2]} | {Verdict(cells)} |\n");
        }
        return table.ToString().TrimEnd();
    }

    /// <summary>
    /// The rules that cite the record titled <paramref name="title"/>, numbered <paramref name="number"/>, each with
    /// the tests that hold it and how they did, for the record's "Enforced by" section (EnforcedBy.cs). A cell may cite
    /// several records, and a title may hold a comma, so a citation runs from its own marker to the next, as
    /// RuleTableTests reads it. A citation names a record three ways: "ADR: " and its title, "ADR-" and its number, or
    /// "This record", which is ADR-075 itself.
    /// </summary>
    public List<(string Rule, string Holds, string Verdict)> Citing(string title, int number) =>
        [.. Rows.Where(cells => Citation().Split(cells[1]).Any(part => Cites(part.Trim(), title, number)))
            .Select(cells => (cells[0], cells[2], Verdict(cells)))];

    /// <summary>
    /// The classes a row names whose tests the gate this build shipped from recorded. A rule about the job hunt
    /// Function names its own suite's classes, some of which share a name with the site's (SliceTests, CqrsTests);
    /// the results file holds only the site's suites, so for such a rule those names are not counted at all.
    /// </summary>
    public string[] Counted(string[] cells)
    {
        bool functions = FunctionRule().IsMatch(cells[0]);
        return [.. TestClass().Matches(cells[2]).Select(m => m.Value).Distinct()
            .Where(c => _results.ContainsKey(c) && !(functions && _elsewhere.Contains(c)))];
    }

    /// <summary>Runs and passes across <paramref name="classes"/>, each class once.</summary>
    public (int Run, int Passed) Ran(IEnumerable<string> classes) =>
        classes.Distinct().Aggregate((Run: 0, Passed: 0), (sum, c) => (sum.Run + _results[c].Run, sum.Passed + _results[c].Passed));

    /// <summary>One row's result in the last gate, in words.</summary>
    private string Verdict(string[] cells)
    {
        var (run, passed) = Ran(Counted(cells));
        return run == 0 ? "in its own suite, not this file" : $"{passed} of {run} passed";
    }

    /// <summary>ADR-075's table, one row's three cells at a time, as the record keeps them.</summary>
    private static List<string[]> RuleRows(string repoRoot)
    {
        string record = File.ReadAllText(Directory.GetFiles(Path.Combine(repoRoot, "docs", "decisions"), "ADR-075-*.md").Single());
        int start = record.IndexOf("| The rule | Where it was decided | What holds it |", StringComparison.Ordinal);
        return [.. record[start..].Split('\n').Skip(2).TakeWhile(l => l.StartsWith('|'))
            .Select(l => l.Trim().Trim('|').Split(" | ").Select(c => c.Trim()).ToArray())
            .Where(cells => cells.Length >= 3)];
    }

    /// <summary>The job hunt Function's test classes, by file name: a suite this results file does not record.</summary>
    private static HashSet<string> FunctionClasses(string repoRoot)
    {
        string folder = Path.Combine(repoRoot, "functions", "jobhunt.Tests");
        return Directory.Exists(folder)
            ? [.. Directory.GetFiles(folder, "*Tests.cs", SearchOption.AllDirectories).Select(Path.GetFileNameWithoutExtension).OfType<string>()]
            : [];
    }

    /// <summary>Whether one citation names the record titled <paramref name="title"/>, numbered <paramref name="number"/>.</summary>
    private static bool Cites(string part, string title, int number)
    {
        if (part.StartsWith("ADR: ", StringComparison.Ordinal))
        {
            return string.Equals(part["ADR: ".Length..].Trim().TrimEnd(',', '.', ' '), title, StringComparison.Ordinal);
        }
        Match numbered = NumberedCitation().Match(part);
        if (numbered.Success)
        {
            return int.Parse(numbered.Groups[1].Value, CultureInfo.InvariantCulture) == number;
        }
        return part.StartsWith("This record", StringComparison.Ordinal) && number == 75;
    }

    /// <summary>Each test class's results in the gate this build shipped from, across every suite, by class name.</summary>
    private static Dictionary<string, (int Run, int Passed)> Results(string repoRoot)
    {
        var counts = new Dictionary<string, (int Run, int Passed)>(StringComparer.Ordinal);
        foreach (JsonElement suite in DataFiles.Root(repoRoot, "test-results.json").GetProperty("suites").EnumerateArray())
        {
            foreach (JsonElement test in suite.GetProperty("tests").EnumerateArray())
            {
                string name = test[0].GetString() ?? "";
                var (run, passed) = counts.GetValueOrDefault(name);
                counts[name] = (run + 1, passed + (test[2].GetString() == "p" ? 1 : 0));
            }
        }
        return counts;
    }

    [GeneratedRegex(@"\b[A-Z][A-Za-z]*Tests\b")]
    private static partial Regex TestClass();

    [GeneratedRegex(@"\bjob hunt\b|\bthe Function\b|\bFunction's\b", RegexOptions.IgnoreCase)]
    private static partial Regex FunctionRule();

    [GeneratedRegex(@"(?=\bADR: |\bADR-\d+\b|\bThis record\b)")]
    private static partial Regex Citation();

    [GeneratedRegex(@"^ADR-(\d+)\b")]
    private static partial Regex NumberedCitation();
}
// #endregion rules-table
