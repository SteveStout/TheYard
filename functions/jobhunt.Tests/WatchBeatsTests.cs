using System.Text.Json;
using JobHunt.Application.Features.Watch;
using JobHunt.Domain.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>W9 and W12 over the shapes the site's card routes and GitHub answered on 11/19, through a fake web port (RULE 79).</summary>
public sealed class WatchBeatsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 15, 13, 0, TimeSpan.Zero);

    [Fact]
    public void W9_a_name_behind_main_fails_after_30_minutes_and_is_rolling_before()
    {
        var made = Now.AddMinutes(-40);
        Assert.True(WatchBeats.Site("b14a232", "b14a232", "b14a2325940b", made, "success", Now).Pass);
        Assert.False(WatchBeats.Site("637ddd1", "b14a232", "b14a2325940b", made, "success", Now).Pass);
        Assert.Null(WatchBeats.Site("637ddd1", "b14a232", "b14a2325940b", Now.AddMinutes(-5), null, Now).Pass);
        Assert.False(WatchBeats.Site("b14a232", "b14a232", "b14a2325940b", Now.AddMinutes(-5), "failure", Now).Pass);
        Assert.Null(WatchBeats.Site("b14a232", "b14a232", null, null, null, Now).Pass);
    }

    [Fact]
    public void W12_a_failed_or_blocked_newest_run_a_red_card_row_and_a_stopped_unit_fail()
    {
        Assert.False(WatchBeats.Process("CampaignSend", "failed", "08:00").Pass);
        Assert.False(WatchBeats.Process("FreshScan", "blocked", "09:00").Pass);
        Assert.True(WatchBeats.Process("AtsSweep", "success", "15:50").Pass);
        Assert.Null(WatchBeats.Process("Watch", null, null).Pass);
        Assert.False(WatchBeats.CardRow("merger", "bad", "not keeping up").Pass);
        Assert.True(WatchBeats.CardRow("firing", "good", "170 of 170 slots on time").Pass);
        Assert.False(WatchBeats.Unit("jobhunt-dispatch.service (user)", "inactive, dead").Pass);
        Assert.True(WatchBeats.Unit("jobhunt-canary.timer (user)", "active, waiting").Pass);
        Assert.True(WatchBeats.Unit("jobhunt-6am.service (user)", "inactive, dead").Pass);
        Assert.False(WatchBeats.Unit("jobhunt-6am.service (user)", "failed, failed").Pass);
    }

    [Fact]
    public void W6_a_slot_past_its_time_with_nothing_written_today_fails_and_one_not_due_passes()
    {
        var eight = new DateTime(2026, 11, 20, 8, 0, 0);
        var slots = WatchBeats.Slots(eight, eight.Date.AddHours(4).AddMinutes(30), null, eight.Date.AddHours(6), eight.Date.AddHours(-16));
        Assert.Equal([true, true, true, false], slots.Select(r => r.Pass));
        Assert.Equal("not due yet", slots[1].Number);
        Assert.Equal("nothing today", slots[3].Number);
        Assert.False(WatchBeats.Slots(eight.AddHours(3), eight.Date.AddHours(5), null, null, null)[0].Pass);
        Assert.False(WatchBeats.Slots(eight.AddHours(3), null, null, null, null)[1].Pass);
    }

    [Fact]
    public void W11_three_of_fifty_two_fails_and_a_route_that_does_not_answer_is_not_read()
    {
        Assert.False(WatchBeats.Review(52, 3).Pass);
        Assert.Equal("3 of 52 reached a second action", WatchBeats.Review(52, 3).Number);
        Assert.True(WatchBeats.Review(10, 4).Pass);
        Assert.Null(WatchBeats.Review(null, null).Pass);
    }

    [Fact]
    public async Task A_tick_reads_the_site_and_github_through_the_port_and_names_each_task()
    {
        using var s = new Scratch();
        var web = new FakeWeb
        {
            ["/api/admin/cloud/box"] = """{"read_age_seconds": 42, "rows": [{"key": "services", "tone": "good", "table": {"rows": [[{"text": "jobhunt-dispatch.service (user)"}, {"text": "inactive, dead"}], [{"text": "jobhunt-canary.timer (user)"}, {"text": "active, waiting"}]]}}]}""",
            ["theyard.stevenstout.biz/api/version"] = """{"version": "1.0.5.115", "commit": "b14a232"}""",
            ["theyard-cosmos.stevenstout.biz/api/version"] = """{"version": "1.0.5.114", "commit": "637ddd1"}""",
            ["/commits/main"] = """{"sha": "b14a2325940b556d", "commit": {"committer": {"date": "2026-11-20T14:00:00Z"}}}""",
            ["/actions/workflows/ci.yml/runs"] = """{"workflow_runs": [{"name": "CI", "status": "completed", "conclusion": "success"}]}""",
            ["/api/admin/cloud/nightly?"] = """{"rows": [{"key": "firing", "tone": "good", "answer": "170 of 170 slots on time"}, {"key": "runs", "tone": "info", "answer": "x"}]}""",
            ["/nightly/runs/CampaignSend"] = """{"rows": [{"at_ms": 2, "when": "08:00", "outcome": "failed"}, {"at_ms": 1, "when": "07:00", "outcome": "success"}]}""",
        };

        var result = await new WatchPass(s.Store, _ => null, new At(Now), web).RunAsync(WatchMode.Shadow, default);

        WatchResult Named(string name) => result.Results.Single(r => r.Name == name);
        Assert.False(Named("TheYard up").Pass);
        Assert.Contains("theyard-cosmos 637ddd1", Named("TheYard up").Number, StringComparison.Ordinal);
        Assert.True(Named("the Function: firing").Pass);
        Assert.False(Named("CampaignSend").Pass);
        Assert.Equal("failed at 08:00", Named("CampaignSend").Number);
        Assert.Null(Named("Merger").Pass);
        Assert.False(Named("jobhunt-dispatch.service").Pass);
        Assert.True(Named("jobhunt-canary.timer").Pass);
        Assert.Equal("0 min", Named("the box card's snapshot").Number);
        Assert.Equal(2, web.Asked.Count(url => url.StartsWith(WatchPass.Repo, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task W9_reads_CI_by_the_run_name_ci_yml_gives_it_and_not_a_run_named_for_another_commit()
    {
        // The fixture, heal-w9-theyard-up-20261126: both names and main on b9c4a0b and CI green, and W9 read "CI running"
        // because ci.yml names its run "CI <sha>" (its run-name, 1.0.5.97) where the watch looked for "CI" alone.
        const string Sha = "b9c4a0baedff71c50b069b5146021beb0f26de84";
        async Task<WatchResult> Site(string runs)
        {
            using var s = new Scratch();
            var web = new FakeWeb
            {
                ["theyard.stevenstout.biz/api/version"] = """{"version": "1.0.5.168", "commit": "b9c4a0b"}""",
                ["theyard-cosmos.stevenstout.biz/api/version"] = """{"version": "1.0.5.168", "commit": "b9c4a0b"}""",
                ["/commits/main"] = """{"sha": """ + $"\"{Sha}\"" + """, "commit": {"committer": {"date": "2026-11-20T14:00:00Z"}}}""",
                ["/actions/workflows/ci.yml/runs"] = runs,
            };
            var result = await new WatchPass(s.Store, _ => null, new At(Now), web).RunAsync(WatchMode.Shadow, default);
            return result.Results.Single(r => r.Name == "TheYard up");
        }

        var green = await Site($$"""{"workflow_runs": [{"name": "Deploy", "status": "completed", "conclusion": "success"}, {"name": "CI {{Sha}}", "status": "completed", "conclusion": "success"}]}""");
        Assert.True(green.Pass);
        Assert.Equal("theyard b9c4a0b, theyard-cosmos b9c4a0b, main b9c4a0b, CI success", green.Number);
        Assert.False((await Site($$"""{"workflow_runs": [{"name": "CI {{Sha}}", "status": "completed", "conclusion": "failure"}]}""")).Pass);
        var other = await Site("""{"workflow_runs": [{"name": "CI 959e02e1a2b3c4d5e6f708192a3b4c5d6e7f8091", "status": "completed", "conclusion": "success"}]}""");
        Assert.False(other.Pass);
        Assert.EndsWith("CI running", other.Number, StringComparison.Ordinal);
        Assert.True((await Site("""{"workflow_runs": [{"name": "CI", "status": "completed", "conclusion": "success"}]}""")).Pass);
    }

    [Fact]
    public async Task W9_finds_CI_among_its_own_workflow_runs_when_a_day_of_nightly_runs_fills_the_commit_s_first_page()
    {
        // The fixture, heal-w9-theyard-up-20261214: both names and main on 1a81055 from 12/13 02:51, CI green, and W9 read
        // "CI running" from 23:13 on, because nightly.yml's dispatches ran on main's commit thirty times in a day and the
        // first page of every run on that commit no longer held the CI run.
        const string Sha = "1a810559ca8eba16e4d768f42c8e0a517d1044c8";
        using var s = new Scratch();
        string nightly = string.Join(", ", Enumerable.Range(0, 30).Select(_ => """{"name": "triage", "status": "completed", "conclusion": "success"}"""));
        var web = new FakeWeb
        {
            ["theyard.stevenstout.biz/api/version"] = """{"version": "1.0.5.343", "commit": "1a81055"}""",
            ["theyard-cosmos.stevenstout.biz/api/version"] = """{"version": "1.0.5.343", "commit": "1a81055"}""",
            ["/commits/main"] = """{"sha": """ + $"\"{Sha}\"" + """, "commit": {"committer": {"date": "2026-12-13T02:51:00Z"}}}""",
            ["/actions/runs?head_sha="] = """{"workflow_runs": [""" + nightly + "]}",
            ["/actions/workflows/ci.yml/runs?head_sha=" + Sha] = $$"""{"workflow_runs": [{"name": "CI {{Sha}}", "status": "completed", "conclusion": "success"}]}""",
        };

        var result = await new WatchPass(s.Store, _ => null, new At(Now), web).RunAsync(WatchMode.Shadow, default);

        var site = result.Results.Single(r => r.Name == "TheYard up");
        Assert.Equal("theyard 1a81055, theyard-cosmos 1a81055, main 1a81055, CI success", site.Number);
        Assert.True(site.Pass);
    }

    /// <summary>
    /// The box agent watches every timer the box's publish script enables, so the watch's W12 reads each one on the box
    /// card: jobhunt-archive.timer was enabled there and missing from the agent, so a stopped archive was never seen.
    /// </summary>
    [Fact]
    public void W12_the_box_agent_watches_every_timer_the_publish_script_enables()
    {
        string repo = Repo();
        string agent = File.ReadAllText(Path.Combine(repo, "scripts", "box-agent", "theyard_box_agent.py"));
        string units = agent[agent.IndexOf("USER_UNITS = [", StringComparison.Ordinal)..];
        units = units[..units.IndexOf(']', StringComparison.Ordinal)];
        string publish = File.ReadAllText(Path.Combine(repo, "server", "publish-to-wickedawsome.sh"));
        string enable = publish.Split('\n').Single(l => l.StartsWith("systemctl --user enable --now ", StringComparison.Ordinal));
        var timers = enable.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(w => w.EndsWith(".timer", StringComparison.Ordinal)).ToList();
        Assert.Contains("jobhunt-archive.timer", timers);
        Assert.All(timers, timer => Assert.Contains($"\"{timer}\"", units, StringComparison.Ordinal));
        Assert.True(WatchBeats.Unit("jobhunt-archive.timer (user)", "active, waiting").Pass);
        Assert.False(WatchBeats.Unit("jobhunt-archive.timer (user)", "inactive, dead").Pass);
    }

    /// <summary>
    /// The box agent watches the four units the box gained after its list was last widened (the net watch, the blog scan
    /// watch, the outcomes pass and the messages lane's text page): none was on the list, so a failed one showed nowhere on
    /// the box card until a fire check read the agent's dry run.
    /// </summary>
    [Theory]
    [InlineData("jobhunt-netwatch.timer")]
    [InlineData("jobhunt-blogscan.timer")]
    [InlineData("jobhunt-outcomes.timer")]
    [InlineData("msgtext.service")]
    public void W12_the_box_agent_watches_the_units_the_box_gained_later(string unit)
    {
        Assert.Contains($"\"{unit}\"", AgentList("USER_UNITS"), StringComparison.Ordinal);
        Assert.True(WatchBeats.Unit($"{unit} (user)", unit.EndsWith(".timer", StringComparison.Ordinal) ? "active, waiting" : "active, running").Pass);
        Assert.False(WatchBeats.Unit($"{unit} (user)", "failed, failed").Pass);
    }

    /// <summary>
    /// Every timer the repo ships to the box is on the agent's list, so the next new timer is caught here rather than by a
    /// fire check.
    /// </summary>
    [Fact]
    public void W12_the_box_agent_watches_every_timer_under_server_systemd()
    {
        var timers = Directory.GetFiles(Path.Combine(Repo(), "server", "systemd"), "*.timer").Select(Path.GetFileName).ToList();
        Assert.NotEmpty(timers);
        string units = AgentList("USER_UNITS");
        Assert.All(timers, timer => Assert.Contains($"\"{timer}\"", units, StringComparison.Ordinal));
    }

    private static string AgentList(string name)
    {
        string agent = File.ReadAllText(Path.Combine(Repo(), "scripts", "box-agent", "theyard_box_agent.py"));
        string units = agent[agent.IndexOf(name + " = [", StringComparison.Ordinal)..];
        return units[..units.IndexOf(']', StringComparison.Ordinal)];
    }

    /// <summary>
    /// The box agent reads the Docker the box runs. Rootless Docker replaced the root daemon on 1 December (ADR-152) and
    /// the system docker.service was disabled, so the agent's system read said "inactive, dead" at every tick from 12/1
    /// 07:28 and the watch's W12 failed on a daemon nobody runs (heal-w12-docker-service-20261202).
    /// </summary>
    [Fact]
    public void W12_the_box_agent_reads_docker_as_the_rootless_user_unit()
    {
        string repo = Repo();
        string record = File.ReadAllText(Path.Combine(repo, "docs", "decisions", "ADR-152-coding-lanes-run-in-a-sandbox-on-wickedawsome.md"));
        Assert.Contains("Rootless Docker replaced it on 1 December: the root daemon is disabled", record, StringComparison.Ordinal);
        string agent = File.ReadAllText(Path.Combine(repo, "scripts", "box-agent", "theyard_box_agent.py"));
        static string List(string agent, string name)
        {
            string units = agent[agent.IndexOf(name + " = [", StringComparison.Ordinal)..];
            return units[..units.IndexOf(']', StringComparison.Ordinal)];
        }
        Assert.Contains("\"docker.service\"", List(agent, "USER_UNITS"), StringComparison.Ordinal);
        Assert.DoesNotContain("\"docker.service\"", List(agent, "SYSTEM_UNITS"), StringComparison.Ordinal);
        Assert.False(WatchBeats.Unit("docker.service (system)", "inactive, dead").Pass);
        var rootless = WatchBeats.Unit("docker.service (user)", "active, running");
        Assert.True(rootless.Pass);
        Assert.Equal("docker.service", rootless.Name);
    }

    private static string Repo()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "scripts", "box-agent")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("scripts/box-agent not found above " + AppContext.BaseDirectory);
    }

    private sealed class At(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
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
