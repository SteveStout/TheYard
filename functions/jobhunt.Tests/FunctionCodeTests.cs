using System.Text.Json;
using JobHunt.Application.Features.Watch;
using JobHunt.Domain.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// W19, the Function's code against main's functions code, and its heal: GitHub is a dictionary of answers, the deploy a
/// list of the commits it was asked to start, the share a <see cref="MemoryShare"/>. Nothing is read or started for real (RULE 79).
/// </summary>
public sealed class FunctionCodeTests
{
    private const string Running = "3351e0c7547066702263d40c90264281d093c8d8";
    private const string Main = "0223389fd5a48e82dacf79c59de61c23b2f35e2e";
    private const string Run = "https://github.com/SteveStout/TheYard/actions/runs/46345254557";

    /// <summary>02:43 Central, Tue 12/1.</summary>
    private static readonly DateTimeOffset Tick = new(2026, 12, 1, 8, 43, 0, TimeSpan.Zero);

    private static FakeWeb GitHub(DateTimeOffset made, string compare = "behind", string? status = "completed") => new()
    {
        ["/commits?sha=main&path=functions&per_page=1"] = "[{\"sha\":\"" + Main + "\",\"commit\":{\"committer\":{\"date\":\"" + made.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture) + "\"}}}]",
        ["/compare/"] = $$"""{"status":"{{compare}}"}""",
        ["/actions/workflows/deploy-function.yml/runs"] = status is null ? """{"workflow_runs":[]}""" : $$"""{"workflow_runs":[{"status":"{{status}}","html_url":"{{Run}}"}]}""",
    };

    private static MemoryShare Share() => new MemoryShare().Put("dispatch/policy.json", """{"heal_mode":"on"}""");

    [Fact]
    public async Task The_same_commit_reads_equal_and_asks_GitHub_nothing_more()
    {
        var web = GitHub(Tick.AddHours(-5));
        var share = Share();
        var result = await new FunctionCodeWatch(share, web, new FakeDeploy(), Main).ReadAsync(Tick, default);

        Assert.Equal((FunctionCode.Test, true, "on 0223389, main's functions code 0223389: equal"), (result.Test, result.Pass, result.Number));
        Assert.Single(web.Asked);
        Assert.Equal($"pass\t{Main}\t{Main}\t2026-12-01 02:43\n", share.Text(FunctionCode.File));
    }

    [Fact]
    public async Task A_functions_commit_under_45_minutes_old_is_rolling_and_passes()
    {
        var web = GitHub(Tick.AddMinutes(-44), status: null);
        var result = await new FunctionCodeWatch(Share(), web, new FakeDeploy(), Running).ReadAsync(Tick, default);

        Assert.True(result.Pass);
        Assert.EndsWith("behind under 45 minutes (rolling)", result.Number, StringComparison.Ordinal);
        Assert.DoesNotContain(web.Asked, url => url.Contains("/runs", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_running_build_that_already_holds_the_commit_passes()
    {
        var result = await new FunctionCodeWatch(Share(), GitHub(Tick.AddHours(-3), compare: "ahead"), new FakeDeploy(), Running).ReadAsync(Tick, default);

        Assert.True(result.Pass);
        Assert.EndsWith("held by the running build", result.Number, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_deploy_in_progress_passes_and_starts_nothing()
    {
        var deploy = new FakeDeploy();
        var share = Share();
        var code = new FunctionCodeWatch(share, GitHub(Tick.AddHours(-3), status: "in_progress"), deploy, Running);
        var result = await code.ReadAsync(Tick, default);
        await new WatchHeal(share, null, code).RunAsync([result], string.Empty, Tick, default);

        Assert.True(result.Pass);
        Assert.EndsWith("behind, a deploy is running", result.Number, StringComparison.Ordinal);
        Assert.Empty(deploy.Started);
    }

    [Fact]
    public async Task Behind_past_45_minutes_with_no_run_fails_and_starts_one_deploy_and_no_heal_item()
    {
        var deploy = new FakeDeploy();
        var share = Share();
        var web = GitHub(Tick.AddHours(-11).AddMinutes(-35));
        var code = new FunctionCodeWatch(share, web, deploy, Running);
        var result = await code.ReadAsync(Tick, default);
        string log = $"02:13\tW19\t{FunctionCode.Name}\tFAIL\tx\n";
        var plan = await new WatchHeal(share, null, code).RunAsync([result], log, Tick, default);

        Assert.Equal((false, "on 3351e0c, main's functions code 0223389: behind since 11/30 15:08"), (result.Pass, result.Number));
        Assert.Equal([Main], deploy.Started);
        Assert.Empty(plan.Items);
        Assert.Empty(plan.NotWorking);
        Assert.StartsWith($"{Main}\t2026-12-01T08:43:00Z\tdispatch deploy-function 204", share.Text(FunctionCode.Log), StringComparison.Ordinal);
        Assert.Contains("| W19 the Function's code | on 3351e0c, main's functions code 0223389: behind since 11/30 15:08 (", share.Text("dispatch/HEALED.md"), StringComparison.Ordinal);
        Assert.Contains("| 4 deploy | deploy-function.yml for 0223389: dispatch deploy-function 204; sig=watch:w19-the-function-s-code", share.Text("dispatch/HEALED.md"), StringComparison.Ordinal);
        Assert.False(share.Files.ContainsKey("dispatch/NOT-WORKING.md"));

        // Fifteen minutes on, still failing: the start is not repeated.
        var later = new FunctionCodeWatch(share, web, deploy, Running);
        await new WatchHeal(share, null, later).RunAsync([await later.ReadAsync(Tick.AddMinutes(15), default)], log, Tick.AddMinutes(15), default);
        Assert.Single(deploy.Started);
    }

    [Fact]
    public async Task Still_failing_an_hour_after_the_start_writes_the_NOT_WORKING_line_once()
    {
        var deploy = new FakeDeploy();
        var share = Share().Put(FunctionCode.Log, FunctionCode.LogLine(Main, Tick.AddMinutes(-60), "dispatch deploy-function 204"));
        var code = new FunctionCodeWatch(share, GitHub(Tick.AddHours(-3)), deploy, Running);
        var plan = await new WatchHeal(share, null, code).RunAsync([await code.ReadAsync(Tick, default)], string.Empty, Tick, default);

        string line = $"NOT WORKING: the job-hunt Function is on 3351e0c and main's functions code is 0223389 since 11/30 23:43. Tried: two deploys. Needs you: nothing yet, the run's link is {Run}.";
        Assert.Equal([line], plan.NotWorking);
        Assert.Contains(plan.NotWorking[0], share.Text("dispatch/NOT-WORKING.md"), StringComparison.Ordinal);
        Assert.Empty(deploy.Started);

        var again = new FunctionCodeWatch(share, GitHub(Tick.AddHours(-3)), deploy, Running);
        var second = await new WatchHeal(share, null, again).RunAsync([await again.ReadAsync(Tick.AddMinutes(15), default)], string.Empty, Tick.AddMinutes(15), default);
        Assert.Empty(second.NotWorking);
    }

    [Fact]
    public async Task With_heal_mode_shadow_nothing_is_started_and_the_log_says_so()
    {
        var deploy = new FakeDeploy();
        var share = new MemoryShare();
        var code = new FunctionCodeWatch(share, GitHub(Tick.AddHours(-3)), deploy, Running);
        await new WatchHeal(share, null, code).RunAsync([await code.ReadAsync(Tick, default)], string.Empty, Tick, default);

        Assert.Empty(deploy.Started);
        Assert.Contains("not started: heal_mode is not on", share.Text(FunctionCode.Log), StringComparison.Ordinal);
    }

    [Fact]
    public void GitHub_unread_or_an_unstamped_build_is_not_read_never_a_pass()
    {
        Assert.Null(FunctionCode.Judge(Running, null, null, null, null, Tick).Pass);
        Assert.Null(FunctionCode.Judge(null, Main, Tick.AddHours(-3), null, false, Tick).Pass);
        Assert.Null(FunctionCode.Judge(Running, Main, Tick.AddHours(-3), false, null, Tick).Pass);
    }

    [Fact]
    public void The_line_clears_once_W19_has_passed_twice_and_the_ladder_opens_nothing_for_it()
    {
        string line = FunctionCode.NotWorking(Running, Main, Tick.AddHours(-3), Run);
        var pass = new WatchResult(FunctionCode.Test, FunctionCode.Name, true, "equal", FunctionCode.Source);
        var local = new DateTime(2026, 12, 1, 2, 43, 0);

        Assert.Equal([line], HealLadder.Cleared(line + "\n", [pass], $"02:13\tW19\t{FunctionCode.Name}\tpass\tequal\n", local));
        var fail = pass with { Pass = false };
        var plan = HealLadder.Plan([fail], $"01:00\tW19\t{FunctionCode.Name}\tFAIL\tx\n", string.Empty, string.Empty, new HashSet<string>(), true, Tick);
        Assert.Equal((0, 0, 0), (plan.Items.Count, plan.Healed.Count, plan.NotWorking.Count));
    }

    [Fact]
    public async Task The_health_route_answers_the_watch_line_and_nothing_when_there_is_none()
    {
        var share = new MemoryShare();
        Assert.Null(await MergerWatch.CodeAsync(share, default));

        share.Put(FunctionCode.File, $"pass\t{Main}\t{Main}\t2026-12-01 02:43\n");
        var code = await MergerWatch.CodeAsync(share, default);
        var answer = MergerWatch.Answer(new MergerHealth(1, 0, 0, 0, null), (false, "2026-12-01"), code);
        using var json = JsonDocument.Parse(answer.ToJsonString());
        var read = json.RootElement.GetProperty("function_code");
        Assert.Equal(("pass", Main, Main, "2026-12-01 02:43"), (read.GetProperty("word").GetString(), read.GetProperty("running").GetString(), read.GetProperty("main").GetString(), read.GetProperty("read").GetString()));
    }

    private sealed class FakeDeploy : IFunctionDeploy
    {
        public List<string> Started { get; } = [];

        public Task<string> StartAsync(string sha, CancellationToken ct)
        {
            Started.Add(sha);
            return Task.FromResult("dispatch deploy-function 204");
        }
    }

    private sealed class FakeWeb : Dictionary<string, string>, IWatchWeb
    {
        public List<string> Asked { get; } = [];

        public Task<JsonDocument?> GetAsync(string url, CancellationToken ct)
        {
            Asked.Add(url);
            string? body = this.Where(pair => url.Contains(pair.Key, StringComparison.Ordinal)).OrderByDescending(pair => pair.Key.Length).Select(pair => pair.Value).FirstOrDefault();
            return Task.FromResult(body is null ? null : JsonDocument.Parse(body));
        }
    }
}
