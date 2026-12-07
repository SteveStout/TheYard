using System.Diagnostics;

namespace TheYard.Tests;

/// <summary>
/// The ratchet's margin warning (preflight, CLAUDE.md Shipping): the test-to-production ratio is held to two places, so a
/// lane's local 0.885 reads 0.89 and passes while the same tree reads 0.88 once main has moved a few lines under it.
/// <c>scripts/ratchet_margin.py</c> reads the unrounded lines the scanner already reports and warns, without going red,
/// when the ratio is within 0.002 of the rounding line under its floor, naming the test lines that restore the margin.
/// The scanner's numbers are a fixture file in a folder born and thrown away with the test, never the live tree (RULE 79).
/// </summary>
public sealed class RatchetMarginTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ratchet-margin-" + Guid.NewGuid().ToString("N"));

    public RatchetMarginTests() => Directory.CreateDirectory(_root);

    public void Dispose() => Directory.Delete(_root, true);

    [Theory]
    [InlineData(88_600, 100, "0.8860")]
    [InlineData(88_550, 150, "0.8855")]
    [InlineData(88_500, 200, "0.8850")]
    [InlineData(88_699, 1, "0.8870")]
    public void A_ratio_within_a_whisker_of_the_rounding_line_warns_and_names_the_lines_that_restore_the_margin(int tests, int lines, string shown)
    {
        if (NoPython())
        {
            return;
        }
        var (code, output) = Run(tests, 100_000, 0.89);
        Assert.Equal(0, code);
        Assert.Contains("WARN", output, StringComparison.Ordinal);
        Assert.Contains($"{shown}", output, StringComparison.Ordinal);
        Assert.Contains($"{lines} more test lines", output, StringComparison.Ordinal);
        Assert.DoesNotContain("::error", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(88_700)]
    [InlineData(89_000)]
    [InlineData(93_000)]
    public void A_ratio_with_the_margin_in_hand_is_ok_and_says_nothing_to_fix(int tests)
    {
        if (NoPython())
        {
            return;
        }
        var (code, output) = Run(tests, 100_000, 0.89);
        Assert.Equal(0, code);
        Assert.Contains("ok", output, StringComparison.Ordinal);
        Assert.DoesNotContain("WARN", output, StringComparison.Ordinal);
    }

    [Fact]
    public void A_ratio_already_under_the_line_is_left_to_the_ratchet_to_call_red_and_the_margin_never_fails_the_run()
    {
        if (NoPython())
        {
            return;
        }
        var (code, output) = Run(88_400, 100_000, 0.89);
        Assert.Equal(0, code);
        Assert.Contains("under the rounding line", output, StringComparison.Ordinal);
        Assert.Contains("the ratchet is red", output, StringComparison.Ordinal);
    }

    [Fact]
    public void The_line_follows_the_floor_in_the_file_so_a_floor_of_0_93_warns_under_0_927()
    {
        if (NoPython())
        {
            return;
        }
        Assert.Contains("WARN", Run(92_600, 100_000, 0.93).Output, StringComparison.Ordinal);
        Assert.Contains("100 more test lines", Run(92_600, 100_000, 0.93).Output, StringComparison.Ordinal);
        Assert.DoesNotContain("WARN", Run(92_700, 100_000, 0.93).Output, StringComparison.Ordinal);
    }

    [Fact]
    public void Preflight_runs_the_margin_beside_the_ratchet_and_the_shipping_steps_say_so()
    {
        string preflight = File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "preflight.sh"));
        Assert.Contains("python3 scripts/ratchet_margin.py", preflight, StringComparison.Ordinal);
        Assert.Contains("scripts/quality_ratchet.sh", File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "catch_list.sh")), StringComparison.Ordinal);

        string claude = File.ReadAllText(Path.Combine(Repo.Root(), "CLAUDE.md"));
        Assert.Contains("The preflight runs the quality ratchet", claude, StringComparison.Ordinal);
        Assert.Contains("ratchet_margin.py", claude, StringComparison.Ordinal);
    }

    private (int Code, string Output) Run(int testLines, int productionLines, double floor)
    {
        string quality = Path.Combine(_root, "quality.json");
        string limits = Path.Combine(_root, "limits.json");
        File.WriteAllText(quality, $$$"""{"tests": {"test_loc": {{{testLines}}}, "prod_loc": {{{productionLines}}}}}""");
        File.WriteAllText(limits, $$$"""{"test_to_prod_ratio_higher_is_better": {{{floor.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}}""");
        var start = new ProcessStartInfo("python3") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string arg in new[] { Path.Combine(Repo.Root(), "scripts", "ratchet_margin.py"), "--quality", quality, "--limits", limits })
        {
            start.ArgumentList.Add(arg);
        }
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + errors.GetAwaiter().GetResult());
    }

    private static bool NoPython()
    {
        try
        {
            using var probe = Process.Start(new ProcessStartInfo("python3", "-c \"pass\"") { RedirectStandardOutput = true, RedirectStandardError = true })!;
            probe.WaitForExit();
            return probe.ExitCode != 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return true;
        }
    }
}
