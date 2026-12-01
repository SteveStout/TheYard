namespace TheYard.Tests;

/// <summary>
/// The landing check (ADR-098, the addendum of 1.0.5.233): promote.sh runs scripts/landing_check.sh on the commit it has
/// folded the results into, before the push, and a red one refuses with main where it was. The two red mains on record
/// replay here: 1.0.5.100, a gate-reds row under a branch name that GateRedsTests refuses, and 1.0.4.122, a results file
/// holding a failed suite that TestResultsTests refuses. The runners are stand-ins (<c>dotnet</c> and <c>npx</c>), each
/// green unless a case plants what it prints, how many of its runs print it, or a file it leaves in the tree.
/// </summary>
public sealed partial class PromoteScriptTests
{
    // #region the-landing-check
    /// <summary>A stand-in runner: counts its runs beside itself, leaves a file when told, and fails with the planted lines.</summary>
    private static string Standin(string name) =>
        "#!/usr/bin/env bash\n"
        + "count=$(( $(cat \"$0.count\" 2> /dev/null || echo 0) + 1 )); echo \"$count\" > \"$0.count\"\n"
        + $"if [ -n \"${{FAKE_{name}_LEAVES:-}}\" ]; then echo left > \"$FAKE_{name}_LEAVES\"; fi\n"
        + $"if [ -n \"${{FAKE_{name}_SAYS:-}}\" ] && [ \"$count\" -le \"${{FAKE_{name}_TIMES:-9}}\" ]; then printf '%s\\n' \"$FAKE_{name}_SAYS\"; exit 1; fi\n"
        + "echo \"Passed!\"\n";

    /// <summary>What xUnit prints for one failing test under dotnet test: its name, then the message's first line.</summary>
    private static string XunitSays(string test, string line) =>
        $"[xUnit.net 00:00:01.20]     TheYard.Tests.{test} [FAIL]\n  Failed TheYard.Tests.{test} [12 ms]\n  Error Message:\n   {line}\n  Stack Trace:\n     at TheYard.Tests.{test}()\n\nFailed!  - Failed:     1, Passed:    40, Skipped:     0, Total:    41";

    public static TheoryData<string, string> Incidents => new()
    {
        // 1.0.5.100: the fail proof's red run was kept under its branch name, ready/cop1118-failproof-4de7ed19. Each line is
        // the one the real check printed when the incident was replayed on a scratch tree.
        { "GateRedsTests.The_kept_list_is_newest_first_and_promote_writes_it", "Assert.All() Failure: 1 out of 98 items in the collection did not pass." },
        // 1.0.4.122: a re-run job's first attempt was folded, a suite with one failed test.
        { "TestResultsTests.A_shipped_results_file_is_one_only_a_green_gate_writes", "vitest: 954 passed, 1 failed and 0 skipped, and 954 rows" },
    };

    /// <summary>Each red main on record, replayed: the folded commit fails its reader, the promote refuses, main stays.</summary>
    [Theory]
    [MemberData(nameof(Incidents))]
    public void A_folded_commit_that_fails_its_reader_is_refused_with_main_where_it_was(string test, string line)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        string before = MainOnOrigin();
        Version("1.0.4.106");
        var (outputs, env) = InTheGate();
        env["FAKE_DOTNET_SAYS"] = XunitSays(test, line);

        var (code, output) = Promote("1.0.4.106", env: env);

        Assert.NotEqual(0, code);
        Assert.Contains($"the commit as it would land fails {test}: {line}", output, StringComparison.Ordinal);
        Assert.Contains("xunit: red on its first run", output, StringComparison.Ordinal);
        string landing = File.ReadAllLines(outputs).Single(row => row.StartsWith("landing=", StringComparison.Ordinal));
        Assert.StartsWith($"landing={test}: ", landing, StringComparison.Ordinal);
        Assert.True(landing.Length <= "landing=".Length + 90, landing);
        Assert.DoesNotContain("promoted=true", File.ReadAllText(outputs), StringComparison.Ordinal);
        Assert.Equal(before, MainOnOrigin());
    }

    /// <summary>A check that leaves a file in the tree is refused: the push would carry what nothing tested.</summary>
    [Fact]
    public void A_landing_check_that_changes_the_tree_is_refused_with_main_where_it_was()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        string before = MainOnOrigin();
        Version("1.0.4.106");
        var (outputs, env) = InTheGate();
        env["FAKE_NPX_LEAVES"] = "stray.txt";

        var (code, output) = Promote("1.0.4.106", env: env);

        Assert.NotEqual(0, code);
        Assert.Contains("the landing check: green in", output, StringComparison.Ordinal);
        Assert.Contains("the landing check changed the tree: stray.txt", output, StringComparison.Ordinal);
        Assert.DoesNotContain("promoted=true", File.ReadAllText(outputs), StringComparison.Ordinal);
        Assert.Equal(before, MainOnOrigin());
    }

    /// <summary>
    /// A reader red on its first run and green on its second lands, with a warning naming the test and both results;
    /// a folded file that breaks a reader breaks it every time, so the second run is only a flicker's.
    /// </summary>
    [Fact]
    public void A_reader_red_once_then_green_lands_with_a_warning()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        Version("1.0.4.106");
        var env = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["FAKE_DOTNET_SAYS"] = XunitSays("ShedMountTests.The_upload_limit_holds", "The Shed's application has not started"),
            ["FAKE_DOTNET_TIMES"] = "1",
        };

        var (code, output) = Promote("1.0.4.106", env: env);

        Assert.True(code == 0, output);
        Assert.Contains("::warning::the landing check: xunit was red, then green on its second run: ShedMountTests.The_upload_limit_holds: The Shed's application has not started", output, StringComparison.Ordinal);
        Assert.Contains("the landing check: green on the second run of xunit in", output, StringComparison.Ordinal);
        Assert.Equal(Git("rev-parse HEAD"), MainOnOrigin());
    }

    /// <summary>A reader red twice is red: the second run is one more chance, never a loop.</summary>
    [Fact]
    public void A_reader_red_twice_is_refused()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        string before = MainOnOrigin();
        Version("1.0.4.106");
        var env = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["FAKE_NPX_SAYS"] = " FAIL  src/lib/qualityTrend.test.ts > the trend > reads the history\nAssertionError: expected [] to have a length of 12 but got +0",
        };

        var (code, output) = Promote("1.0.4.106", env: env);

        Assert.NotEqual(0, code);
        Assert.Contains("the commit as it would land fails src/lib/qualityTrend.test.ts > the trend > reads the history: AssertionError: expected [] to have a length of 12", output, StringComparison.Ordinal);
        Assert.Equal(2, int.Parse(File.ReadAllText(Path.Combine(_root, "bin", "npx.count")).Trim(), System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(before, MainOnOrigin());
    }
    // #endregion the-landing-check
}
