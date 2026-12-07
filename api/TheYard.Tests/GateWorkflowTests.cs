using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// The ship's gate on a GitHub runner, <c>.github/workflows/gate.yml</c>, held to the gate it
/// replaced (ADR: The gate runs where the memory is).
///
/// <para>The gate moved off the laptop because the laptop ran out of memory, not because any check
/// stopped mattering. The danger in a move like that is a check that quietly does not make the
/// trip: a workflow that is green because it no longer runs the browser suite looks exactly like
/// one that is green because the browser suite passed. So every check the laptop's gate ran is
/// named here with the command that runs it, every report the results writer reads is one the
/// workflow writes, and every check feeds the verdict that turns the run red.</para>
/// </summary>
public class GateWorkflowTests
{
    private static string Workflow() =>
        File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "gate.yml")).ReplaceLineEndings("\n");

    /// <summary>One job of gate.yml, from its key to the next job's key.</summary>
    private static string Job(string key)
    {
        string workflow = Workflow();
        int start = workflow.IndexOf($"\n  {key}:\n", StringComparison.Ordinal);
        Assert.True(start > 0, $"gate.yml should hold the {key} job");
        var next = Regex.Match(workflow[(start + 1)..], @"\n  [a-z-]+:\n");
        return next.Success ? workflow[start..(start + 1 + next.Index)] : workflow[start..];
    }

    /// <summary>The gate job: the fold and the verdict, from its key to The Shed's job, which runs on Windows beside it.</summary>
    private static string GateJob()
    {
        string workflow = Workflow();
        int start = workflow.IndexOf("\n  gate:\n", StringComparison.Ordinal);
        int end = workflow.IndexOf("\n  shed:\n", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "gate.yml should hold the gate job and then The Shed's");
        return workflow[start..end];
    }

    /// <summary>The check jobs, which run side by side: from the first job's key to the gate job's.</summary>
    private static string CheckJobs()
    {
        string workflow = Workflow();
        int start = workflow.IndexOf("\njobs:\n", StringComparison.Ordinal);
        int end = workflow.IndexOf("\n  gate:\n", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "gate.yml should hold the check jobs and then the gate job");
        return workflow[start..end];
    }

    /// <summary>The check jobs the gate job folds, as each one names its artifact, and as the fold and promote.sh name them.</summary>
    public static TheoryData<string, string> CheckJobNames => new()
    {
        { "dotnet", "raw-dotnet-${{ github.run_attempt }}" },
        { "cosmos", "raw-cosmos-${{ github.run_attempt }}" },
        { "node", "raw-node-${{ github.run_attempt }}" },
        { "browser", "raw-browser-${{ matrix.shard }}-${{ github.run_attempt }}" },
    };

    /// <summary>The Shed's job, to CodeRabbit's job after it.</summary>
    private static string ShedJob()
    {
        string workflow = Workflow();
        int start = workflow.IndexOf("\n  shed:\n", StringComparison.Ordinal);
        int end = workflow.IndexOf("\n  # #region coderabbit-job\n", StringComparison.Ordinal);
        Assert.True(start > 0 && end > start, "gate.yml should hold The Shed's job and then CodeRabbit's");
        return workflow[start..end];
    }

    // #region every-check
    /// <summary>
    /// Each check the laptop's gate ran, by the command that runs it. Every one of these is a check
    /// a version has failed on at least once; none is decoration.
    /// </summary>
    public static TheoryData<string, string> Checks => new()
    {
        { "the build, every project", "dotnet build api/TheYard.slnx -c Debug" },
        { "the bundle", "npx vite build" },
        { "the rendering service's bundle", "npx vite build --config render/vite.config.ts" },
        { "dotnet format", "dotnet format api/TheYard.slnx --verify-no-changes" },
        { "the SQL project", "dotnet build api/TheYard.Database/TheYard.Database.sqlproj" },
        { "xUnit on SQLite", "--filter \"Store!=cosmos\" --logger \"trx;LogFileName=xunit-sqlite.trx\"" },
        { "the live Cosmos DB tests", "--filter \"Store=cosmos\" --logger \"trx;LogFileName=xunit-live.trx\"" },
        { "xUnit booted on Cosmos DB", "--logger \"trx;LogFileName=xunit-cosmos.trx\"" },
        { "Prettier", "npm run format:check" },
        { "oxlint", "npm run lint" },
        { "the type check", "npx tsc -b" },
        { "Vitest", "npx vitest run --coverage" },
        { "the browser suite on SQLite", "npx playwright test --shard=\"$SHARD/2\" --workers=2 --retries=1" },
        { "the store specs on Cosmos DB", "tests/e2e/store-toggle.spec.ts tests/e2e/account.spec.ts tests/e2e/admin.spec.ts" },
        { "the em dash scan", "bash scripts/emdash_scan.sh" },
        { "the quality ratchet", "bash scripts/quality_ratchet.sh" },
    };

    [Theory]
    [MemberData(nameof(Checks))]
    public void The_workflow_runs_every_check_the_laptop_gate_ran(string check, string command)
    {
        Assert.True(Workflow().Contains(command, StringComparison.Ordinal), $"gate.yml should run {check}: {command}");
    }
    // #endregion every-check

    // #region the-coverage-floor
    /// <summary>
    /// The node job's Vitest holds the coverage floor CI on main holds: npm test is <c>vitest run --coverage</c>, and
    /// vite.config.ts' thresholds are read only with it. On 20 November 1.0.5.128 passed every gate check and turned
    /// CI on main red on that floor (functions 97.14, branches 90.57), because the gate ran Vitest without it. A floor
    /// missed is its own result, coverage, which this job's verdict and the gate's both read, so the run says
    /// "vitest coverage" and not a bare "vitest" with no failing test to find.
    /// </summary>
    [Fact]
    public void The_node_job_s_Vitest_holds_the_coverage_floor_CI_on_main_holds()
    {
        string node = Job("node");
        Assert.Contains("npx vitest run --coverage --reporter=default --reporter=json", node, StringComparison.Ordinal);
        Assert.Contains("\"test\": \"vitest run --coverage\"", File.ReadAllText(Path.Combine(Repo.Root(), "package.json")), StringComparison.Ordinal);
        Assert.Contains("thresholds: {", File.ReadAllText(Path.Combine(Repo.Root(), "vite.config.ts")), StringComparison.Ordinal);

        // Vitest's own words for a missed floor (vitest/dist, reportThresholdViolations), kept in coverage.txt.
        Assert.Contains("grep -E 'ERROR: (Coverage for|Uncovered) ' \"$RAW/vitest.txt\" > \"$RAW/coverage.txt\"", node, StringComparison.Ordinal);
        Assert.Contains("echo \"coverage=", node, StringComparison.Ordinal);
        Assert.Contains("gate_job.sh \"$RAW\" prettier lint tsc vitest coverage ", node, StringComparison.Ordinal);
        Assert.Contains("for k in prettier lint tsc vitest coverage browser;", GateJob(), StringComparison.Ordinal);
    }
    // #endregion the-coverage-floor

    // #region every-report
    /// <summary>
    /// Every file <c>scripts/test_results.mjs</c> reads from the gate's raw folder, read out of the
    /// script itself, is one the workflow writes. A report the writer looks for and the workflow
    /// never wrote turns into a suite with no tests in the results file, which nobody would notice.
    /// </summary>
    [Fact]
    public void Every_report_the_results_writer_reads_is_one_the_workflow_writes()
    {
        string writer = File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "test_results.mjs"));
        var reads = Regex.Matches(writer, @"(?:results|readJson|trx)\('([^']+)'\)")
            .Select(match => match.Groups[1].Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        Assert.True(reads.Count >= 8, $"the writer should read at least eight reports; read {reads.Count}");

        string workflow = Workflow();
        foreach (string report in reads)
        {
            string name = report.Split('/').Last();
            Assert.True(workflow.Contains(name, StringComparison.Ordinal), $"gate.yml should write {report}, which test_results.mjs reads");
        }
    }
    // #endregion every-report

    // #region the-catch-list
    /// <summary>
    /// The catch list runs the gate's own em dash scan and ratchet before a claim (ADR-098, the addendum on the catch
    /// list): the gate's two steps call the same two scripts preflight's catch list calls, and keep their result lines
    /// in rest.result, where the verdict reads them, so a version the scripts pass is one the gate's steps pass.
    /// </summary>
    [Fact]
    public void The_catch_list_s_em_dash_scan_is_the_gate_s_own()
    {
        string script = File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "emdash_scan.sh"));
        string grep = Regex.Match(script, @"grep -rlP '\\x\{2014\}'[^)]*\.").Value;
        Assert.False(string.IsNullOrEmpty(grep), "emdash_scan.sh should grep for the em dash");

        string node = Job("node");
        Assert.Contains("bash scripts/emdash_scan.sh > \"$RAW/emdash.txt\" 2>&1 || code=$?\n          echo \"emdash=$code\" >> \"$r\"", node, StringComparison.Ordinal);
        Assert.DoesNotContain("grep -rlP", node, StringComparison.Ordinal);

        string ratchet = File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "quality_ratchet.sh"));
        Assert.Contains("python3 .github/quality.py . --ratchet .github/quality-ratchet.json", ratchet, StringComparison.Ordinal);
        Assert.Contains("bash scripts/quality_ratchet.sh > \"$RAW/quality.txt\" 2>&1 || code=$?\n          echo \"quality=$code\" >> \"$r\"", node, StringComparison.Ordinal);
        Assert.DoesNotContain("python3 .github/quality.py", node, StringComparison.Ordinal);
        Assert.Contains("r=\"$RAW/rest.result\"", node, StringComparison.Ordinal);

        string list = File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "catch_list.sh"));
        foreach (string part in new[] { "scripts/emdash_scan.sh", "scripts/quality_ratchet.sh", "scripts/pr_size.sh", "cap=120" })
        {
            Assert.Contains(part, list, StringComparison.Ordinal);
        }
        Assert.Contains("check catch bash scripts/catch_list.sh", File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "preflight.sh")), StringComparison.Ordinal);
        Assert.Contains("bash scripts/gate_feed.sh \"$run\" \"$raw/feed.json\"", File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "promote.sh")), StringComparison.Ordinal);
    }
    // #endregion the-catch-list

    // #region the-verdict
    /// <summary>Every result key the workflow writes is one its verdict reads, so no check can run and not count.</summary>
    [Fact]
    public void Every_check_the_workflow_records_turns_the_run_red_when_it_fails()
    {
        string gate = GateJob();
        int verdict = gate.IndexOf("- name: The verdict", StringComparison.Ordinal);
        Assert.True(verdict > 0, "the gate job should end with the verdict");
        string judged = gate[verdict..];

        // The code's own numbers (the code-numbers region) are measurements for the tests card,
        // not checks: the build's warnings are the one of them that turns a run red, and the verdict
        // reads that. Only that region is set aside; a check written anywhere else still counts.
        // Since 1.0.5.4 the checks record their results in the check jobs, which the gate job folds.
        string before = CheckJobs() + gate[..verdict];
        int numbersStart = before.IndexOf("# #region code-numbers", StringComparison.Ordinal);
        int numbersEnd = before.IndexOf("# #endregion code-numbers", StringComparison.Ordinal);
        Assert.True(numbersStart > 0 && numbersEnd > numbersStart, "gate.yml should fence the code's own numbers in the code-numbers region");
        string recorded = before[..numbersStart] + before[numbersEnd..];
        var keys = Regex.Matches(recorded, @"echo ""([a-z_]+)=")
            .Select(match => match.Groups[1].Value)
            .Where(key => !key.EndsWith("_s", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        Assert.Contains("browser", keys);
        Assert.Contains("oncosmos", keys);
        // The fold's own key, written by scripts/gate_fold.py: a job that left no reports is red by name.
        Assert.Contains("[ \"$(val rest.result fold)\" = 0 ] || red=\"$red fold\"", judged, StringComparison.Ordinal);
        foreach (string key in keys)
        {
            string spelled = key.Replace('_', '-');
            Assert.True(
                Regex.IsMatch(judged, $@"\b{key}\b") || judged.Contains(spelled, StringComparison.Ordinal),
                $"the verdict should read {key}");
        }
        Assert.Contains("warnings", judged, StringComparison.Ordinal);
        Assert.Contains("exit 1", judged, StringComparison.Ordinal);
    }
    // #endregion the-verdict

    // #region the-shed
    /// <summary>
    /// The Shed's two suites run on Windows, as they did on the laptop, and either one failing fails
    /// the run: its path rules are written for the system they run on.
    /// </summary>
    [Fact]
    public void The_shed_runs_both_suites_on_windows_and_fails_the_run_when_either_is_red()
    {
        string shed = ShedJob();
        Assert.Contains("runs-on: windows-latest", shed, StringComparison.Ordinal);
        Assert.Contains("dotnet test TestProject.sln", shed, StringComparison.Ordinal);
        Assert.Contains("node --test tests/js/*.test.js", shed, StringComparison.Ordinal);
        Assert.Contains("exit 1", shed, StringComparison.Ordinal);
    }
    // #endregion the-shed

    // #region the-boundary
    /// <summary>
    /// The workflow runs on a ready branch, or a gate branch while main has no cop, and nowhere else, and its checks
    /// cannot push: the gate job and The Shed's read the code and nothing more, so a red run leaves main as it was.
    /// Only the promote job, after both are green, may write (PromoteWorkflowTests; ADR-098, the addendum of
    /// 1.0.4.101; ADR: One traffic cop for main).
    /// </summary>
    [Fact]
    public void The_gate_runs_on_ready_and_gate_branches_only_and_its_checks_cannot_push()
    {
        string workflow = Workflow();
        Assert.Contains("on:\n  push:\n    branches: [\"gate/**\", \"ready/**\"]\n", workflow, StringComparison.Ordinal);
        Assert.Contains("permissions:\n  contents: read\n", workflow, StringComparison.Ordinal);
        foreach (string job in new[] { CheckJobs(), GateJob(), ShedJob() })
        {
            Assert.DoesNotContain("contents: write", job, StringComparison.Ordinal);
            Assert.DoesNotContain("git push", job, StringComparison.Ordinal);
        }
    }
    // #endregion the-boundary

    // #region side-by-side
    /// <summary>
    /// The checks run side by side (ADR-098, the addendum of 1.0.5.4): four kinds of check job start together, each
    /// uploads its reports under its own name and attempt, and the gate job waits for all of them, whatever they did,
    /// folds every one and judges the fold. A job the fold does not name would run and never count.
    /// </summary>
    [Theory]
    [MemberData(nameof(CheckJobNames))]
    public void Every_check_job_leaves_its_reports_for_the_gate_job_to_fold(string job, string artifact)
    {
        Assert.Contains($"name: {artifact}", Job(job), StringComparison.Ordinal);
        string gate = GateJob();
        Assert.Contains("needs: [cop, dotnet, cosmos, node, browser]", gate, StringComparison.Ordinal);
        Assert.Contains("if: always() && needs.cop.outputs.landed == 'go'", gate, StringComparison.Ordinal);
        Assert.Contains("if: always()", gate[..gate.IndexOf("steps:", StringComparison.Ordinal)], StringComparison.Ordinal);
        Assert.Contains("python3 scripts/gate_fold.py \"$RUNNER_TEMP/jobs\" \"$RUNNER_TEMP/raw\" \"$GITHUB_RUN_ATTEMPT\" dotnet cosmos node browser-1 browser-2", gate, StringComparison.Ordinal);
        Assert.Contains("pattern: raw-*", gate, StringComparison.Ordinal);
    }

    /// <summary>The browser suite on SQLite runs in two shards, and promote.sh trusts both by the names the matrix gives them.</summary>
    [Fact]
    public void The_browser_suite_runs_in_two_shards_and_promote_trusts_every_check_job_by_name()
    {
        string browser = Job("browser");
        Assert.Contains("name: browser ${{ matrix.shard }} of 2", browser, StringComparison.Ordinal);
        Assert.Contains("shard: [1, 2]", browser, StringComparison.Ordinal);
        Assert.Contains("fail-fast: false", browser, StringComparison.Ordinal);
        string promote = File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "promote.sh"));
        Assert.Contains("checks='[\"gate\",\"shed\",\"dotnet\",\"cosmos\",\"node\",\"browser 1 of 2\",\"browser 2 of 2\"]'", promote, StringComparison.Ordinal);
        Assert.Contains("[ \"$green\" = 7 ]", promote, StringComparison.Ordinal);
    }

    /// <summary>
    /// Every Cosmos DB pass stays in one job, one pass after another, because the passes share the tests- containers;
    /// and those containers are on the emulator beside that job, never on the account the sites read. The one sign-in
    /// left is for the keyset test's read of the live catalogue's request units; a test writes nothing that outlives
    /// the runner, and no pass can throttle the live sites (ADR-098, the addendum of 1.0.5.94).
    /// </summary>
    [Fact]
    public void Every_pass_on_cosmos_db_runs_in_the_one_job_and_on_the_emulator_beside_it()
    {
        string cosmos = Job("cosmos");
        foreach (string pass in new[] { "trx;LogFileName=xunit-live.trx", "trx;LogFileName=xunit-cosmos.trx", "tests/e2e/store-toggle.spec.ts tests/e2e/account.spec.ts tests/e2e/admin.spec.ts", "Cosmos__ContainerPrefix=\"tests-\"" })
        {
            Assert.Contains(pass, cosmos, StringComparison.Ordinal);
        }
        Assert.Contains("image: mcr.microsoft.com/cosmosdb/linux/azure-cosmos-emulator:vnext-latest@sha256:", cosmos, StringComparison.Ordinal);
        Assert.Contains("COSMOS_ENDPOINT: http://localhost:8081/", cosmos, StringComparison.Ordinal);
        Assert.Contains("Cosmos__Credential=emulator", cosmos, StringComparison.Ordinal);
        Assert.Contains("node scripts/cosmos_emulator.mjs \"$COSMOS_ENDPOINT\" tests- activity,bids,logs,machines,photos,resets,users,vehicles", cosmos, StringComparison.Ordinal);
        // The account is named once, for the keyset test's read, and only the store tests' pass is given it.
        Assert.Contains("COSMOS_ACCOUNT: https://cosmos-theyard-ss.documents.azure.com:443/", cosmos, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(Workflow(), "documents\\.azure\\.com"));
        Assert.Single(Regex.Matches(cosmos, "\\$COSMOS_ACCOUNT"));
        Assert.Contains("Cosmos__CatalogueAccountEndpoint=\"$COSMOS_ACCOUNT\" bash -c 'dotnet test api --no-build --filter \"Store=cosmos\"", cosmos, StringComparison.Ordinal);
        Assert.Contains("environment: gate", cosmos, StringComparison.Ordinal);
        Assert.Contains("uses: azure/login@", cosmos, StringComparison.Ordinal);
        string others = CheckJobs().Replace(cosmos, "", StringComparison.Ordinal) + GateJob() + ShedJob();
        foreach (string pass in new[] { "azure/login@", "environment: gate", "Cosmos__AccountEndpoint", "xunit-cosmos.trx", "xunit-live.trx" })
        {
            Assert.DoesNotContain(pass, others, StringComparison.Ordinal);
        }
    }
    /// <summary>
    /// Each check job ends with its own verdict over exactly the keys it records, so it fails by name when one is red or
    /// was never written, and "re-run failed jobs" runs it again (the gate job's fold then takes the new attempt).
    /// </summary>
    [Theory]
    [InlineData("dotnet")]
    [InlineData("cosmos")]
    [InlineData("node")]
    [InlineData("browser")]
    public void Every_check_job_judges_exactly_the_keys_it_records(string job)
    {
        string text = Job(job);
        int numbersStart = text.IndexOf("# #region code-numbers", StringComparison.Ordinal);
        int numbersEnd = text.IndexOf("# #endregion code-numbers", StringComparison.Ordinal);
        string recorded = numbersStart > 0 ? text[..numbersStart] + text[numbersEnd..] : text;
        var keys = Regex.Matches(recorded, @"echo ""([a-z_]+)=")
            .Select(match => match.Groups[1].Value)
            .Where(key => !key.EndsWith("_s", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);
        var judged = Regex.Match(text, @"run: bash scripts/gate_job\.sh ""\$RAW"" ([a-z_ ]+)\n");
        Assert.True(judged.Success, $"the {job} job should end with scripts/gate_job.sh over its keys");
        Assert.Equal(keys.Order(StringComparer.Ordinal), judged.Groups[1].Value.Split(' ').Order(StringComparer.Ordinal));
        Assert.Contains("GATE_NEEDS: ${{ toJSON(needs) }}", GateJob(), StringComparison.Ordinal);
    }
    // #endregion side-by-side

    // #region the-cop
    /// <summary>
    /// One gate at a time, every pending run kept in line: the concurrency group keeps queue: max, which keeps up to a
    /// hundred pending runs instead of cancelling the one a third push replaces, and carries no cancel-in-progress line,
    /// because GitHub refuses queue: max beside cancel-in-progress: true (ADR-031, the addendum on the fill at the claim).
    /// </summary>
    [Fact]
    public void The_gate_queues_every_pending_run_and_names_no_cancel_in_progress()
    {
        string workflow = Workflow();
        Assert.Contains("\nconcurrency:\n  group: gate\n  queue: max\n", workflow, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex(@"(?m)^\s*cancel-in-progress:"), workflow);
    }

    /// <summary>
    /// The number is assigned before anything slow, inside the gate's group (ADR: One traffic cop for main): the cop
    /// job runs scripts/cop.sh on the branch, every job that costs minutes waits on it and runs only when it says go,
    /// and every job that tests checks out the commit the cop filled, never the pushed one. CodeRabbit reads the
    /// pushed commit, the one it reviewed.
    /// </summary>
    [Fact]
    public void Every_job_that_costs_minutes_waits_for_the_cop_and_tests_the_filled_commit()
    {
        string cop = Job("cop");
        Assert.Contains("bash scripts/cop.sh \"$GITHUB_REF_NAME\" \"$RUNNER_TEMP/filled\"", cop, StringComparison.Ordinal);
        Assert.DoesNotContain("needs:", cop, StringComparison.Ordinal);
        Assert.Contains("timeout-minutes: 10", cop, StringComparison.Ordinal);
        Assert.Contains("name: filled", cop, StringComparison.Ordinal);
        foreach (string job in new[] { "dotnet", "cosmos", "node", "browser", "shed", "coderabbit" })
        {
            Assert.Contains("\n    needs: cop\n    if: needs.cop.outputs.landed == 'go'\n", Job(job), StringComparison.Ordinal);
        }
        foreach (string job in new[] { "dotnet", "cosmos", "node", "browser", "shed", "promote" })
        {
            Assert.Contains("uses: ./.github/actions/filled\n        with:\n          sha: ${{ needs.cop.outputs.sha }}", Job(job), StringComparison.Ordinal);
        }
        Assert.DoesNotContain("actions/filled", Job("coderabbit"), StringComparison.Ordinal);
        Assert.Contains("echo \"$FILLED\" | tee \"$RAW/filled.sha\"", GateJob(), StringComparison.Ordinal);
    }

    /// <summary>
    /// The heal-outside list judges the heal's own commit, the one the lane pushed, never the cop's fill of it (ADR-139,
    /// the addendum on the ready commit): the cop publishes that commit as its ready output, and the node job's step,
    /// which tests the filled commit everywhere else, passes it as --head and fetches it when its checkout lacks it.
    /// </summary>
    [Fact]
    public void The_heal_outside_list_reads_the_ready_commit_the_cop_published_not_the_filled_one()
    {
        Assert.Contains("ready: ${{ steps.cop.outputs.ready }}", Job("cop"), StringComparison.Ordinal);
        Assert.Contains("said ready \"$ready\"", File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "cop.sh")), StringComparison.Ordinal);
        string node = Job("node");
        int step = node.IndexOf("- name: The heal-outside list", StringComparison.Ordinal);
        int end = node.IndexOf("# #endregion heal-outside", StringComparison.Ordinal);
        Assert.True(step > 0 && end > step, "the node job should hold the heal-outside step");
        string heal = node[step..end];
        Assert.Contains("READY: ${{ needs.cop.outputs.ready }}", heal, StringComparison.Ordinal);
        Assert.Contains("git cat-file -e \"$READY^{commit}\" 2> /dev/null || git fetch -q origin \"$READY\"", heal, StringComparison.Ordinal);
        Assert.Contains("--head \"${READY:-HEAD}\"", heal, StringComparison.Ordinal);
        Assert.Contains("uses: ./.github/actions/filled", node[..step], StringComparison.Ordinal);
    }

    /// <summary>
    /// A lane reads what became of its ready branch on its own commit, the status named cop (ADR: One traffic cop for
    /// main): a skip from the cop job, then landed, a hand promote owed, or the red checks with the first failing line
    /// from the said job; the after-roll deletes a ready branch only once landed is there to read.
    /// </summary>
    [Fact]
    public void A_ready_branch_hears_what_became_of_it_on_its_own_commit()
    {
        Assert.Contains("bash scripts/cop_status.sh \"$GITHUB_SHA\" failure \"skipped: $REASON\"", Job("cop"), StringComparison.Ordinal);
        string said = Job("said");
        Assert.Contains("needs: [cop, gate, promote]", said, StringComparison.Ordinal);
        Assert.Contains("if: always() && startsWith(github.ref_name, 'ready/') && needs.cop.outputs.landed == 'go'", said, StringComparison.Ordinal);
        Assert.Contains("success \"landed as $VERSION, main ${SHA:0:8}\"", said, StringComparison.Ordinal);
        Assert.Contains("pending \"green as $VERSION, needs a hand promote", said, StringComparison.Ordinal);
        // The version the cop gave a red branch rides in its status, where the list of what the gate caught reads it.
        Assert.Contains("failure \"red gate as $VERSION: ${RED:-a check}${FIRST:+; $FIRST}\"", said, StringComparison.Ordinal);
        // A red landing check is a red gate named landing, under the same words, so the feed keeps it (ADR-137, rule 5).
        int gate = said.IndexOf("elif [ \"$GATE\" = failure ]", StringComparison.Ordinal);
        int landing = said.IndexOf("elif [ \"$PROMOTE\" = failure ] && [ -n \"$LANDING\" ]; then", StringComparison.Ordinal);
        int otherwise = said.IndexOf("\"not landed: the gate was $GATE and the promote $PROMOTE\"", StringComparison.Ordinal);
        Assert.True(gate > 0 && landing > gate && otherwise > landing, "the landing branch should sit after the red gate and before not landed");
        Assert.Contains("failure \"red gate as $VERSION: landing; $LANDING\"", said, StringComparison.Ordinal);
        Assert.Contains("LANDING: ${{ needs.promote.outputs.landing }}", said, StringComparison.Ordinal);
        Assert.Contains("statuses: write", said, StringComparison.Ordinal);
        string afterRoll = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "after-roll.yml"));
        int landed = afterRoll.IndexOf("select(.context == \"cop\" and .state == \"success\")", StringComparison.Ordinal);
        int delete = afterRoll.IndexOf("gh api -X DELETE", StringComparison.Ordinal);
        Assert.True(landed > 0 && delete > landed, "the after-roll should read the landed status before it deletes a ready branch");
    }

    /// <summary>
    /// No lane takes the gate lock (ADR: One traffic cop for main): the number is the cop's, so the ready path in
    /// CLAUDE.md and in the preflight claims nothing, and the lock is named only in the hand promote, where it stops two
    /// promotes at once.
    /// </summary>
    [Fact]
    public void No_lane_takes_the_gate_lock_on_the_ready_path()
    {
        string claude = File.ReadAllText(Path.Combine(Repo.Root(), "CLAUDE.md"));
        int ready = claude.IndexOf("**A ship is a push of `ready/<lane>-<sha8>`", StringComparison.Ordinal);
        int hand = claude.IndexOf("**A version that changes a workflow lands through the cop like any other.**", StringComparison.Ordinal);
        Assert.True(ready > 0 && hand > ready, "CLAUDE.md should say the ready ship before the hand promote");
        Assert.DoesNotContain("gate_lock.sh", claude[ready..hand], StringComparison.Ordinal);
        Assert.Contains("bash scripts/gate_lock.sh claim <you>", claude[hand..], StringComparison.Ordinal);
        string preflight = File.ReadAllText(Path.Combine(Repo.Root(), "scripts", "preflight.sh"));
        int path = preflight.IndexOf("if [ \"$ship\" = ready ]; then\n  # The branch", StringComparison.Ordinal);
        int old = preflight.IndexOf("\nelse\n", path, StringComparison.Ordinal);
        Assert.True(path > 0 && old > path, "the preflight should print the ready push first");
        Assert.DoesNotContain("gate_lock", preflight[path..old], StringComparison.Ordinal);
    }
    // #endregion the-cop

    /// <summary>
    /// Ladder 8b (ADR-134's report half): the Lighthouse job reads the built site five times inside the job and keeps
    /// the median as an artifact, and it never holds a ship. It moved with the reads after the roll into after-roll.yml
    /// (ADR-098, the addendum on the gate freeing at live), so it never holds the gate's concurrency group; it reads the
    /// promoted commit; nothing needs it; a failure turns no run red; and its 25-minute cap bounds the run it is in.
    /// </summary>
    [Fact]
    public void The_lighthouse_job_reports_and_never_holds_a_ship()
    {
        Assert.DoesNotContain("\n  lighthouse:\n", Workflow(), StringComparison.Ordinal);
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "after-roll.yml")).ReplaceLineEndings("\n");
        int at = workflow.IndexOf("\n  lighthouse:\n", StringComparison.Ordinal);
        Assert.True(at > workflow.IndexOf("\n  after-roll:\n", StringComparison.Ordinal), "the lighthouse job should come after the after-roll job in after-roll.yml");
        string job = workflow[at..];
        Assert.Contains("needs: promoted", job, StringComparison.Ordinal);
        Assert.Contains("ref: ${{ needs.promoted.outputs.sha }}", job, StringComparison.Ordinal);
        Assert.Contains("timeout-minutes: 25", job, StringComparison.Ordinal);
        Assert.Contains("continue-on-error: true", job, StringComparison.Ordinal);
        Assert.Contains("npx --yes lighthouse@12.8.2", job, StringComparison.Ordinal);
        Assert.Contains("name: lighthouse-raw", job, StringComparison.Ordinal);
        Assert.DoesNotContain("theyard.stevenstout.biz", job, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex(@"needs:[^\n]*lighthouse"), workflow);
    }
}
