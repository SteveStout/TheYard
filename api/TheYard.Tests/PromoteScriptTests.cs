using System.Diagnostics;

namespace TheYard.Tests;

/// <summary>
/// <c>scripts/promote.sh</c> run for real, against a bare repository standing in for GitHub (ADR-098, the addendum of
/// 1.0.4.107): a green run moves main, and each push it must refuse leaves main where it was.
///
/// <para>The text of the script is held elsewhere (PromoteWorkflowTests). Text survives a check weakened to
/// <c>|| true</c>, so these cases run it: a run whose checks were red, a commit the run did not test, a commit that
/// does not sit on main, two commits ahead of main, a version that goes down, a stray file beside the results, and a
/// Cloud card that answers with a page instead of JSON. <c>gh</c>, <c>curl</c>, <c>node</c>, <c>python3</c>,
/// <c>dotnet</c> and <c>npx</c> are stand-ins on the path: the run's answer, a Cloud card that does not answer (or
/// answers a page), the two results writers, which this test does not judge, and the landing check's two runners. The
/// stand-in node hands the results check to the real node when a case names it (PromoteScriptTests.Results.cs).</para>
/// </summary>
public sealed partial class PromoteScriptTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "promote-" + Guid.NewGuid().ToString("N"));

    private string Work => Path.Combine(_root, "work");

    public void Dispose()
    {
        try
        {
            foreach (string file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // A temporary folder left behind is the system's to clear.
        }
    }

    // #region the-sandbox
    private static (int Code, string Output) Run(string dir, string file, string args, IReadOnlyDictionary<string, string>? env = null)
    {
        var start = new ProcessStartInfo(file, args) { WorkingDirectory = dir, RedirectStandardOutput = true, RedirectStandardError = true };
        start.Environment["GIT_AUTHOR_NAME"] = start.Environment["GIT_COMMITTER_NAME"] = "Gate Test";
        start.Environment["GIT_AUTHOR_EMAIL"] = start.Environment["GIT_COMMITTER_EMAIL"] = "gate@example.com";
        start.Environment.Remove("GITHUB_ACTIONS");
        start.Environment.Remove("GITHUB_OUTPUT");
        start.Environment.Remove("GITHUB_RUN_ID");
        foreach (var (name, value) in env ?? new Dictionary<string, string>())
        {
            start.Environment[name] = value;
        }
        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output + errors.GetAwaiter().GetResult());
    }

    private string Git(string args)
    {
        var (code, output) = Run(Work, "git", args);
        Assert.True(code == 0, $"git {args}: {output}");
        return output.Trim();
    }

    private void Write(string path, string text)
    {
        string full = Path.Combine(Work, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private static string Changelog(params string[] versions) =>
        "# Changelog\n\n" + string.Concat(versions.Select(v => $"- **{v}** (2026-10-27): a line.\n"));

    /// <summary>Main on 1.0.4.105 in a bare origin, a clone of it, and the six stand-ins on the path.</summary>
    private void Main()
    {
        Directory.CreateDirectory(_root);
        Assert.Equal(0, Run(_root, "git", "init -q --bare -b main origin.git").Code);
        Assert.Equal(0, Run(_root, "git", "clone -q origin.git work").Code);
        Git("checkout -q -b main");
        Write("docs/CHANGELOG.md", Changelog("1.0.4.105", "1.0.4.104"));
        foreach (string results in new[] { "data/test-results.json", "README.md", "docs/built-with-ai/BUILT-WITH-AI.md", "docs/images/og.svg", "public/og.png" })
        {
            Write(results, "results\n");
        }
        string resume = Path.Combine("api", "TheYard.Api", "wwwroot", "docs", "resume.pdf");
        Directory.CreateDirectory(Path.Combine(Work, Path.GetDirectoryName(resume)!));
        File.Copy(Path.Combine(Repo.Root(), resume), Path.Combine(Work, resume));
        Directory.CreateDirectory(Path.Combine(Work, "scripts"));
        foreach (string script in new[] { "promote.sh", "versions.sh", "gate_feed.sh", "pr_size.sh", "landing_check.sh", "emdash_scan.sh", "results_check.mjs", "gate_cards.py" })
        {
            File.Copy(Path.Combine(Repo.Root(), "scripts", script), Path.Combine(Work, "scripts", script));
        }
        Git("add -A");
        Git("commit -q -m main");
        Git("push -q origin main");

        string bin = Path.Combine(_root, "bin");
        Directory.CreateDirectory(bin);
        // Main's own runs for the line-stop, named for main's commit (MAIN in a case's answer): CI and the after-roll
        // green unless a case plants another answer. They come first, because their fields name headSha too.
        File.WriteAllText(Path.Combine(bin, "gh"), """
            #!/usr/bin/env bash
            main=$(git rev-parse origin/main 2> /dev/null)
            ci='[{"displayTitle":"CI MAIN","status":"completed","conclusion":"success","event":"workflow_dispatch","headSha":"0000"}]'
            after='[{"displayTitle":"After roll 1.0.4.105 at MAIN","status":"completed","conclusion":"success"}]'
            case "$*" in
              *"--workflow ci.yml"*) out=${FAKE_CI_RUNS-$ci}; printf '%s' "${out//MAIN/$main}";;
              *"--workflow after-roll.yml"*) out=${FAKE_AFTER_RUNS-$after}; printf '%s' "${out//MAIN/$main}";;
              *headSha*) echo "$FAKE_TESTED";;
              *'select(.name == "after-roll")'*) for p in ${FAKE_AFTER_JOBS:-}; do if [ "${p%%=*}" = "$3" ]; then echo "${p#*=}"; fi; done;;
              *coderabbit*) echo "${FAKE_REVIEW:-none}";;
              *jobs*) echo "$FAKE_GREEN";;
              *) exit 1;;
            esac

            """);
        File.WriteAllText(Path.Combine(bin, "curl"), "#!/usr/bin/env bash\n[ -n \"$FAKE_CARD\" ] || exit 22\nprintf '%s' \"$FAKE_CARD\"\n");
        // The results writer stands in; the results check runs on the real node when a case names it (REAL_NODE).
        File.WriteAllText(Path.Combine(bin, "node"), "#!/usr/bin/env bash\nif [ -n \"${REAL_NODE:-}\" ] && [ \"$1\" = scripts/results_check.mjs ]; then exec \"$REAL_NODE\" \"$@\"; fi\nexit 0\n");
        // The other writers stand in; the gate cards' writer runs on the real python when a case names it (REAL_PYTHON).
        File.WriteAllText(Path.Combine(bin, "python3"), "#!/usr/bin/env bash\nif [ -n \"${REAL_PYTHON:-}\" ] && [ \"$1\" = scripts/gate_cards.py ]; then exec \"$REAL_PYTHON\" \"$@\"; fi\nexit 0\n");
        // The landing check's two runners: green unless a case plants an answer (PromoteScriptTests.Landing.cs), so no
        // case starts a real test run inside a test.
        File.WriteAllText(Path.Combine(bin, "dotnet"), Standin("DOTNET"));
        File.WriteAllText(Path.Combine(bin, "npx"), Standin("NPX"));
        Assert.Equal(0, Run(bin, "chmod", "+x gh curl node python3 dotnet npx").Code);
        Directory.CreateDirectory(Path.Combine(_root, "raw"));
        File.WriteAllText(Path.Combine(_root, "raw", "dotnet.result"), "oncosmos=0\n");
    }

    /// <summary>One gate commit on HEAD naming <paramref name="version"/> at the top of the changelog, with a trailer when one is named.</summary>
    private void Version(string version, string below = "1.0.4.105", string? trailer = null)
    {
        Write("docs/CHANGELOG.md", Changelog(version, below, "1.0.4.104"));
        Git("commit -q -am " + version + (trailer is null ? "" : $" -m \"{trailer}\""));
    }

    /// <summary>Main moved on to a commit that carries after-roll.yml, so its proof needs an after-roll run as well as CI.</summary>
    private void MainCarriesTheAfterRoll()
    {
        Write(Path.Combine(".github", "workflows", "after-roll.yml"), "name: After roll\n");
        Git("add -A");
        Git("commit -q -m after-roll");
        Git("push -q origin main");
    }

    /// <summary>The job's outputs file for a case run as the gate runs it, and the environment that says so.</summary>
    private (string File, Dictionary<string, string> Env) InTheGate()
    {
        string outputs = Path.Combine(_root, "outputs.txt");
        File.WriteAllText(outputs, "");
        return (outputs, new Dictionary<string, string>(StringComparer.Ordinal) { ["GITHUB_ACTIONS"] = "true", ["GITHUB_OUTPUT"] = outputs });
    }

    private string MainOnOrigin() => Run(_root, "git", "--git-dir origin.git rev-parse main").Output.Trim();

    /// <summary>promote.sh as a person runs it, the run's answer given by the stand-in gh.</summary>
    private (int Code, string Output) Promote(string version, string? tested = null, int green = 7, string card = "", IReadOnlyDictionary<string, string>? env = null)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PATH"] = Path.Combine(_root, "bin") + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"),
            ["FAKE_TESTED"] = tested ?? Git("rev-parse HEAD"),
            ["FAKE_GREEN"] = green.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["FAKE_CARD"] = card,
            // The line-stop's twenty minutes, cut to seconds so a case that waits ends in a test's time.
            ["LINE_STOP_SECONDS"] = "2",
            ["LINE_STOP_POLL"] = "1",
        };
        foreach (var (name, value) in env ?? new Dictionary<string, string>())
        {
            values[name] = value;
        }

        return Run(Work, "bash", $"scripts/promote.sh {Path.Combine(_root, "raw")} 60 {version} 4242", values);
    }
    // #endregion the-sandbox

    // #region the-cases
    /// <summary>The control: one green, tested commit on main, a version up by one, moves main to it.</summary>
    [Fact]
    public void A_green_tested_commit_one_on_main_moves_main()
    {
        // The script runs on GitHub's Ubuntu runners and on Linux; a Windows checkout has no bash to give it.
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        Version("1.0.4.106");

        var (code, output) = Promote("1.0.4.106");

        Assert.True(code == 0, output);
        Assert.Equal(Git("rev-parse HEAD"), MainOnOrigin());
    }

    /// <summary>
    /// With no version named, the gate's branch names it, read up to the first hyphen: gate/version-lane-sha8 and the
    /// older gate/version both promote, and a branch naming another version than the changelog's top line is refused.
    /// </summary>
    [Theory]
    [InlineData("gate/1.0.4.106-coding1116-abcdef12", true)]
    [InlineData("gate/1.0.4.106", true)]
    [InlineData("gate/1.0.4.107-coding1116-abcdef12", false)]
    public void The_version_is_read_off_the_gate_branch_up_to_its_first_hyphen(string branch, bool promotes)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        Version("1.0.4.106");

        var (code, output) = Promote("\"\"", env: new Dictionary<string, string> { ["GITHUB_REF_NAME"] = branch });

        Assert.True(promotes == (code == 0), output);
        if (!promotes)
        {
            Assert.Contains("the branch names 1.0.4.107 and the changelog's top line is 1.0.4.106", output, StringComparison.Ordinal);
        }
    }

    public static TheoryData<string, string> Refusals => new()
    {
        { "red", "check jobs are not all green: 6 of the 7 it trusts" },
        { "untested", "tested deadbeef" },
        { "not-on-main", "not one commit on main" },
        { "two-ahead", "not one commit on main" },
        { "goes-down", "the version goes down" },
        { "extra-file", "the results touched more than their seven files" },
        { "review-unread", "coderabbit job is cancelled, not green" },
        { "owners-number-without-a-yes", "ships from a machine with his yes (OWNER_YES=1.0.5.0)" },
        { "owners-number-skipped", "and not to 1.0.5.0" },
        { "page-for-a-card", "answered with something that is not JSON" },
    };

    /// <summary>Each push it must refuse is refused with its reason, and main does not move.</summary>
    [Theory]
    [MemberData(nameof(Refusals))]
    public void A_push_promote_must_refuse_leaves_main_where_it_was(string shape, string reason)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        string before = MainOnOrigin();
        string? tested = null;
        int green = 7;
        string version = "1.0.4.106";
        string card = "";
        var env = new Dictionary<string, string>(StringComparer.Ordinal);
        switch (shape)
        {
            case "red":
                Version(version);
                green = 6;
                break;
            case "untested":
                Version(version);
                tested = "deadbeef00000000000000000000000000000000";
                break;
            case "not-on-main":
                Git("checkout -q -b old");
                Write("docs/old.txt", "a commit main does not hold\n");
                Git("add -A");
                Git("commit -q -m side");
                Git("checkout -q main");
                Write("docs/newer.txt", "main moved\n");
                Git("add -A");
                Git("commit -q -m newer");
                Git("push -q origin main");
                before = MainOnOrigin();
                Git("checkout -q old");
                Version(version);
                break;
            case "two-ahead":
                Write("api/Any.cs", "class Any {}\n");
                Git("add -A");
                Git("commit -q -m code");
                Version(version);
                break;
            case "goes-down":
                version = "1.0.4.104";
                Version(version);
                break;
            case "extra-file":
                Version(version);
                Write("stray.txt", "not a result\n");
                break;
            case "page-for-a-card":
                Version(version);
                card = "<!doctype html><title>Sign in</title>";
                break;
            case "owners-number-without-a-yes":
                Version("1.0.5.0");
                version = "1.0.5.0";
                break;
            case "owners-number-skipped":
                Version("1.0.6.0");
                version = "1.0.6.0";
                env["OWNER_YES"] = "1.0.6.0";
                break;
            case "review-unread":
                Version(version);
                env["FAKE_REVIEW"] = "cancelled";
                break;
        }

        var (code, output) = Promote(version, tested, green, card, env);

        Assert.NotEqual(0, code);
        Assert.Contains(reason, output, StringComparison.Ordinal);
        Assert.Equal(before, MainOnOrigin());
    }
    /// <summary>In the gate, a move in the first three numbers ends green and moves nothing, even with OWNER_YES set (ADR-130).</summary>
    [Fact]
    public void In_the_gate_the_owners_number_ends_green_and_moves_nothing()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        string before = MainOnOrigin();
        Version("1.0.5.0");
        string outputs = Path.Combine(_root, "outputs.txt");
        File.WriteAllText(outputs, "");

        var (code, output) = Promote("1.0.5.0", env: new Dictionary<string, string>(StringComparer.Ordinal) { ["GITHUB_ACTIONS"] = "true", ["GITHUB_OUTPUT"] = outputs, ["OWNER_YES"] = "1.0.5.0" });

        Assert.True(code == 0, output);
        Assert.Contains("moves the first three numbers: promote it by hand with OWNER_YES=1.0.5.0", output, StringComparison.Ordinal);
        Assert.Contains("promoted=false", File.ReadAllText(outputs), StringComparison.Ordinal);
        Assert.Equal(before, MainOnOrigin());
    }

    /// <summary>A move in the first three numbers ships by hand when the person promoting names it as the owner's yes (ADR-130).</summary>
    [Fact]
    public void The_owners_number_moves_by_hand_with_his_yes_named()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        Version("1.0.5.0");

        var (code, output) = Promote("1.0.5.0", env: new Dictionary<string, string>(StringComparer.Ordinal) { ["OWNER_YES"] = "1.0.5.0" });

        Assert.True(code == 0, output);
        Assert.Contains("the first three numbers, with the owner's yes", output, StringComparison.Ordinal);
        Assert.Equal(Git("rev-parse HEAD"), MainOnOrigin());
    }
    // #endregion the-cases

    // #region the-line-stop
    /// <summary>
    /// The line-stop (ADR-098, the addendum on the gate freeing at live): a red CI on main, or a red after-roll for
    /// main's commit, refuses the next promote, and the same promote passes when its commit message carries
    /// "Fixes-main: <main's commit>", because a red main must not refuse its own fix. Main moves only on the second.
    /// </summary>
    /// <param name="which">Which of main's two proofs is planted red.</param>
    /// <param name="fixes">Whether the version's commit carries the Fixes-main trailer for main's commit.</param>
    [Theory]
    [InlineData("ci", false)]
    [InlineData("ci", true)]
    [InlineData("after-roll", false)]
    [InlineData("after-roll", true)]
    public void A_red_main_is_refused_unless_the_version_says_it_fixes_it(string which, bool fixes)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        MainCarriesTheAfterRoll();
        string before = MainOnOrigin();
        Version("1.0.4.106", trailer: fixes ? $"Fixes-main: {before}" : null);
        var env = new Dictionary<string, string>(StringComparer.Ordinal);
        if (which == "ci")
        {
            env["FAKE_CI_RUNS"] = """[{"displayTitle":"CI MAIN","status":"completed","conclusion":"failure","event":"workflow_dispatch","headSha":"0000"}]""";
        }
        else
        {
            env["FAKE_AFTER_RUNS"] = """[{"displayTitle":"After roll gate/1.0.4.105-coding1116-abcdef12 at MAIN","status":"completed","conclusion":"failure"}]""";
        }

        var (code, output) = Promote("1.0.4.106", env: env);

        if (fixes)
        {
            Assert.True(code == 0, output);
            Assert.Contains("carries Fixes-main for it", output, StringComparison.Ordinal);
            Assert.Equal(Git("rev-parse HEAD"), MainOnOrigin());
        }
        else
        {
            Assert.NotEqual(0, code);
            Assert.Contains($"is red: {(which == "ci" ? "CI on main" : "the after-roll")}", output, StringComparison.Ordinal);
            Assert.Contains($"\"Fixes-main: {before}\"", output, StringComparison.Ordinal);
            Assert.Equal(before, MainOnOrigin());
        }
    }

    /// <summary>
    /// A main that is not yet proven, its run missing or still running, is waited on to the bound; in the gate the wait
    /// that runs out ends GREEN with promoted=false and a notice naming what it waited on, never a red gate, and main
    /// does not move. A run named for main's commit but another version (a Gate run that promoted nothing) is no proof.
    /// </summary>
    /// <param name="shape">What main's runs answer.</param>
    /// <param name="waited">What the notice says it waited on.</param>
    [Theory]
    [InlineData("ci-missing", "CI on main (none)")]
    [InlineData("ci-running", "CI on main (running)")]
    [InlineData("after-roll-missing", "the after-roll (none)")]
    [InlineData("after-roll-for-another-version", "the after-roll (none)")]
    [InlineData("after-roll-of-a-ready-branch-that-read-nothing", "the after-roll (none)")]
    public void A_main_not_yet_proven_is_waited_on_and_then_ends_green_without_a_promote(string shape, string waited)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        MainCarriesTheAfterRoll();
        string before = MainOnOrigin();
        Version("1.0.4.106");
        var (outputs, env) = InTheGate();
        switch (shape)
        {
            case "ci-missing":
                env["FAKE_CI_RUNS"] = "[]";
                break;
            case "ci-running":
                env["FAKE_CI_RUNS"] = """[{"displayTitle":"CI MAIN","status":"in_progress","conclusion":"","event":"workflow_dispatch","headSha":"0000"}]""";
                break;
            case "after-roll-missing":
                env["FAKE_AFTER_RUNS"] = "[]";
                break;
            case "after-roll-for-another-version":
                env["FAKE_AFTER_RUNS"] = """[{"displayTitle":"After roll gate/1.0.4.106-coding1116-abcdef12 at MAIN","status":"completed","conclusion":"success"}]""";
                break;
            case "after-roll-of-a-ready-branch-that-read-nothing":
                // A ready branch the cop skipped: its Gate run ended green and its after-roll read nothing at main's commit.
                env["FAKE_AFTER_RUNS"] = """[{"databaseId":2,"displayTitle":"After roll ready/beta-abcdef12 at MAIN","status":"completed","conclusion":"success"}]""";
                env["FAKE_AFTER_JOBS"] = "2=skipped";
                break;
        }

        var (code, output) = Promote("1.0.4.106", env: env);

        Assert.True(code == 0, output);
        Assert.Contains($"::notice::the line-stop waited 2 s for {waited}", output, StringComparison.Ordinal);
        Assert.DoesNotContain("::error::", output, StringComparison.Ordinal);
        Assert.Contains("promoted=false", File.ReadAllText(outputs), StringComparison.Ordinal);
        Assert.Equal(before, MainOnOrigin());
    }

    /// <summary>
    /// A ready branch names no version, so an after-roll started by a cop run is named for the branch (ADR: One traffic
    /// cop for main). It proves main's commit only when its after-roll job ran: the newest run at main's commit can be a
    /// skipped branch's, which read nothing, and the one behind it the landed branch's.
    /// </summary>
    [Fact]
    public void An_after_roll_named_for_a_ready_branch_proves_main_when_its_reads_ran()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        MainCarriesTheAfterRoll();
        string before = MainOnOrigin();
        Version("1.0.4.106");
        var (outputs, env) = InTheGate();
        env["FAKE_AFTER_RUNS"] = """[{"databaseId":3,"displayTitle":"After roll ready/beta-abcdef12 at MAIN","status":"completed","conclusion":"success"},{"databaseId":2,"displayTitle":"After roll ready/alpha-01234567 at MAIN","status":"completed","conclusion":"success"}]""";
        env["FAKE_AFTER_JOBS"] = "3=skipped 2=success";

        var (code, output) = Promote("1.0.4.106", env: env);

        Assert.True(code == 0, output);
        Assert.True(output.Contains("is proven: CI on main and the after-roll are green", StringComparison.Ordinal), output);
        Assert.Contains("promoted=true", File.ReadAllText(outputs), StringComparison.Ordinal);
        Assert.NotEqual(before, MainOnOrigin());
    }

    /// <summary>By hand the same wait ends in a refusal that names the command that starts what is missing.</summary>
    [Fact]
    public void By_hand_a_main_with_no_run_is_refused_with_the_command_to_run()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        MainCarriesTheAfterRoll();
        string before = MainOnOrigin();
        Version("1.0.4.106");

        var (code, output) = Promote("1.0.4.106", env: new Dictionary<string, string>(StringComparer.Ordinal) { ["FAKE_AFTER_RUNS"] = "[]" });

        Assert.NotEqual(0, code);
        Assert.Contains($"gh workflow run after-roll.yml --ref main -f sha={before} -f version=1.0.4.105", output, StringComparison.Ordinal);
        Assert.Equal(before, MainOnOrigin());
    }

    /// <summary>
    /// The transition: a main commit from before after-roll.yml existed on main has no after-roll run and never will,
    /// and its CI runs carry no name with the commit in it. For such a commit CI on main alone is the proof, found by
    /// the run's headSha; from the first commit that carries after-roll.yml, the same unnamed run is no proof.
    /// </summary>
    /// <param name="carries">Whether main's commit carries after-roll.yml.</param>
    /// <param name="ciNamed">Whether the green CI run is named for main's commit or found only by its headSha.</param>
    /// <param name="moves">Whether main is expected to move.</param>
    [Theory]
    [InlineData(false, true, true)]
    [InlineData(false, false, true)]
    [InlineData(true, false, false)]
    public void A_main_from_before_the_after_roll_is_proven_by_ci_alone(bool carries, bool ciNamed, bool moves)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        if (carries)
        {
            MainCarriesTheAfterRoll();
        }
        string before = MainOnOrigin();
        Version("1.0.4.106");
        var (outputs, env) = InTheGate();
        env["FAKE_AFTER_RUNS"] = carries ? """[{"displayTitle":"After roll 1.0.4.105 at MAIN","status":"completed","conclusion":"success"}]""" : "[]";
        env["FAKE_CI_RUNS"] = ciNamed
            ? """[{"displayTitle":"CI MAIN","status":"completed","conclusion":"success","event":"push","headSha":"MAIN"}]"""
            : """[{"displayTitle":"TheYard 1.0.4.105: a line","status":"completed","conclusion":"success","event":"push","headSha":"MAIN"}]""";

        var (code, output) = Promote("1.0.4.106", env: env);

        Assert.True(code == 0, output);
        Assert.Equal(moves ? Git("rev-parse HEAD") : before, MainOnOrigin());
        Assert.Contains(moves ? "promoted=true" : "promoted=false", File.ReadAllText(outputs), StringComparison.Ordinal);
        if (moves && !carries)
        {
            Assert.Contains("is proven by CI on main alone: it predates after-roll.yml", output, StringComparison.Ordinal);
        }
    }
    // #endregion the-line-stop

    // #region the-three-paths
    /// <summary>
    /// The three paths a promotion inside the gate can take (ADR-098, the addendum of 1.0.4.119), each run for
    /// real: a plain version, a version that changes a workflow with PROMOTE_TOKEN to carry it, and the same
    /// version with no such secret. The third is the one that was sending failure emails for green code: seven
    /// of the eleven red Gate runs of 26 to 29 October were this refusal, on a gate that had already passed.
    /// </summary>
    /// <param name="shape">Which of the three paths the case sets up.</param>
    /// <param name="workflow">Whether the version changes a file under .github/workflows.</param>
    /// <param name="secret">Whether the promote job was handed PROMOTE_TOKEN.</param>
    /// <param name="moves">Whether main is expected to move.</param>
    /// <param name="outputs">The lines the job's outputs file is expected to hold.</param>
    public static TheoryData<string, bool, bool, bool, string[]> Paths => new()
    {
        { "plain", false, false, true, ["promoted=true", "by_push=false"] },
        // With the secret every push is the personal token's, so a plain version rolls by its push, once.
        { "plain-with-the-token", false, true, true, ["promoted=true", "by_push=true"] },
        { "workflow-with-the-token", true, true, true, ["promoted=true", "by_push=true"] },
        { "workflow-with-no-token", true, false, false, ["promoted=false", "by_push=false"] },
    };

    [Theory]
    [MemberData(nameof(Paths))]
    public void Each_of_the_three_paths_a_promotion_can_take_ends_green_and_says_which_it_took(string shape, bool workflow, bool secret, bool moves, string[] outputs)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        string before = MainOnOrigin();
        if (workflow)
        {
            Write(Path.Combine(".github", "workflows", "gate.yml"), "name: Gate\n# changed by " + shape + "\n");
        }
        Git("add -A");
        Version("1.0.4.106");
        string outputFile = Path.Combine(_root, "outputs.txt");
        File.WriteAllText(outputFile, "");
        var env = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["GITHUB_ACTIONS"] = "true",
            ["GITHUB_OUTPUT"] = outputFile,
        };
        if (secret)
        {
            env["HAS_PROMOTE_TOKEN"] = "true";
        }

        var (code, output) = Promote("1.0.4.106", env: env);

        // Green on all three, which is the whole point: a gate that passed never sends a failure email.
        Assert.True(code == 0, output);
        Assert.Equal(moves ? Git("rev-parse HEAD") : before, MainOnOrigin());
        string wrote = File.ReadAllText(outputFile);
        foreach (string line in outputs)
        {
            Assert.Contains(line, wrote, StringComparison.Ordinal);
        }
        if (!moves)
        {
            Assert.Contains("::notice::this version changes a workflow: promote it by hand with scripts/promote.sh", output, StringComparison.Ordinal);
            Assert.DoesNotContain("::error::", output, StringComparison.Ordinal);
        }
    }
    // #endregion the-three-paths

    // #region the-filled-commit
    /// <summary>
    /// A run since the traffic cop tested the commit its cop job filled, which gate-raw names in filled.sha, not the
    /// ready branch's commit the run was pushed with (ADR: One traffic cop for main): HEAD on the filled commit
    /// promotes, HEAD on any other is refused.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_cop_run_is_held_to_the_filled_commit_its_gate_raw_names(bool onIt)
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }
        Main();
        string before = MainOnOrigin();
        Version("1.0.4.106");
        string filled = Git("rev-parse HEAD");
        File.WriteAllText(Path.Combine(_root, "raw", "filled.sha"), (onIt ? filled : before) + "\n");

        // The run's headSha is the pushed ready commit, which still carried the placeholders.
        var (code, output) = Promote("1.0.4.106", tested: "1234567890abcdef1234567890abcdef12345678");

        if (onIt)
        {
            // Main is the filled commit with the run's results folded in.
            Assert.True(code == 0, output);
            Assert.Equal(Git("rev-parse HEAD"), MainOnOrigin());
            Assert.Equal(before, Git("rev-parse HEAD~1"));
            return;
        }
        Assert.Equal(1, code);
        Assert.Contains($"gate run 4242 tested {before[..8]} and HEAD is {filled[..8]}", output, StringComparison.Ordinal);
        Assert.Equal(before, MainOnOrigin());
    }
    // #endregion the-filled-commit
}
