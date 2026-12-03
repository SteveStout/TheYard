namespace TheYard.Tests;

/// <summary>
/// The results check (ADR-068, the addendum on the promote refusing a retry): promote.sh runs
/// <c>scripts/results_check.mjs</c> on the results file before the commit, with the real node. A test that passed only
/// on its retry is refused by its suite, its name and its row, because TestResultsTests refuses the same file on main
/// and a retry that reached main at 1.0.5.200 turned every later gate red. A suite with a failed test is refused as
/// another attempt's reports, as before, and a file with neither moves main.
/// </summary>
public sealed partial class PromoteScriptTests
{
    // #region the-results-check
    private const string Retried = """["review.spec.ts","Review > at 390 px","r",900]""";

    /// <summary>The node on the path before the stand-ins, which the stand-in hands the results check to; empty when there is none.</summary>
    private static string RealNode()
    {
        var (code, output) = Run(Path.GetTempPath(), "bash", "-c \"command -v node\"");
        return code == 0 ? output.Trim() : "";
    }

    private static string Results(string second, int failed) =>
        $$"""{"version":"1.0.4.106","suites":[{"id":"browser-sqlite","passed":{{2 - failed}},"failed":{{failed}},"skipped":0,"tests":[["home.spec.ts","Home > loads","p",120],{{second}}]}]}""";

    public static TheoryData<string, string?> ResultsFiles => new()
    {
        { Results("""["review.spec.ts","Review > at 390 px","p",400]""", failed: 0), null },
        { Results(Retried, failed: 0), $"browser-sqlite: Review > at 390 px passed only on its retry: {Retried}" },
        { Results("""["review.spec.ts","Review > at 390 px","f",400]""", failed: 1), "records a suite this green gate did not have: browser-sqlite: 1 failed, 0 skipped" },
    };

    /// <summary>A clean results file moves main; a retry row or a failed suite is refused before the commit, named, with main where it was.</summary>
    [Theory]
    [MemberData(nameof(ResultsFiles))]
    public void A_results_file_with_a_retry_or_a_failure_is_refused_by_name(string results, string? reason)
    {
        string node = RealNode();
        if (OperatingSystem.IsWindows() || node.Length == 0)
        {
            return;
        }
        Main();
        string before = MainOnOrigin();
        Write("data/test-results.json", results);
        Version("1.0.4.106");

        var (code, output) = Promote("1.0.4.106", env: new Dictionary<string, string>(StringComparer.Ordinal) { ["REAL_NODE"] = node });

        if (reason is null)
        {
            Assert.True(code == 0, output);
            Assert.Equal(Git("rev-parse HEAD"), MainOnOrigin());
            return;
        }
        Assert.NotEqual(0, code);
        Assert.Contains(reason, output, StringComparison.Ordinal);
        Assert.DoesNotContain("the results folded into the commit", output, StringComparison.Ordinal);
        Assert.Equal(before, MainOnOrigin());
    }
    // #endregion the-results-check
}
