using JobHunt.Server.Infrastructure.Shared.Cli;

namespace JobHunt.Server.Tests;

/// <summary>
/// The browser retry ladder in a live run (BrowserWait.LadderAsync, LadderGate, BrowserLadderStep): the wait steps the
/// ladder to the time its state file names, a lane the wait ran out on is held and the day is never closed for it, and the
/// adapter's arguments, environment and state read. Every ladder here is a scripted fake; nothing runs the real one.
/// </summary>
public sealed class BrowserLadderTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static LadderStep Down(DateTimeOffset? next) => new(false, "waiting: browser down since 05:58 CST: probe failed: no Linux browser; retry 1 of 3 at 06:00 CST", next);

    private static readonly LadderStep Up = new(true, "up: probe passed", null);

    private static Func<TimeSpan, CancellationToken, Task> Moves(FixedTime time, List<TimeSpan> pauses) => (gap, _) =>
    {
        pauses.Add(gap);
        time.Now += gap;
        return Task.CompletedTask;
    };

    private static BrowserWait Wait(IBrowserLadder ladder, FixedTime time, List<TimeSpan> pauses) => new(null, time, ladder) { Pause = Moves(time, pauses) };

    [Fact]
    public async Task The_wait_sleeps_to_each_check_the_ladder_names_and_drops_a_trusted_pass_only_first()
    {
        var time = new FixedTime(At);
        var ladder = new ScriptedLadder(Down(At.AddSeconds(30)), Down(At.AddSeconds(150)), Up);
        var pauses = new List<TimeSpan>();
        Assert.Null(await Wait(ladder, time, pauses).UntilReadyAsync(BrowserWait.Limit, default));
        Assert.Equal([TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2)], pauses);
        Assert.Equal([true, false, false], ladder.Fresh);
    }

    [Fact]
    public async Task A_next_check_past_the_limit_holds_at_once_with_the_ladder_s_own_line()
    {
        var time = new FixedTime(At);
        var pauses = new List<TimeSpan>();
        string? held = await Wait(new ScriptedLadder(Down(At.AddMinutes(25))), time, pauses).LadderAsync(BrowserWait.Limit, false, default);
        Assert.Equal($"waiting on the browser ladder (1 step in 20 minutes): {Down(null).Line}", held);
        Assert.Empty(pauses);
    }

    [Fact]
    public async Task A_state_file_with_no_next_time_is_stepped_every_thirty_seconds_to_the_limit()
    {
        var time = new FixedTime(At);
        var pauses = new List<TimeSpan>();
        var ladder = new ScriptedLadder(Down(null));
        string? held = await Wait(ladder, time, pauses).LadderAsync(BrowserWait.Limit, false, default);
        Assert.StartsWith("waiting on the browser ladder (41 steps in 20 minutes)", held, StringComparison.Ordinal);
        Assert.All(pauses, gap => Assert.Equal(BrowserWait.Settle, gap));
        Assert.Equal(At + BrowserWait.Limit, time.Now);
    }

    [Fact]
    public async Task A_zero_limit_is_one_step()
    {
        var ladder = new ScriptedLadder(Down(null));
        Assert.NotNull(await Wait(ladder, new FixedTime(At), []).LadderAsync(TimeSpan.Zero, false, default));
        Assert.Single(ladder.Fresh);
    }

    private static LaneStart Run(bool dry = false, RoleHandoff? role = null) => new(Lane.Feed, new DateOnly(2026, 12, 8), dry, null, [], Role: role);

    private static RunGuards Guards(FixedTime time, IBrowserLadder? ladder, IBrowserCheck? browser = null) =>
        new(new FakeMount(), new FakeLock(), new FakeDesktop(), time, browser, null, ladder);

    [Fact]
    public async Task The_gate_waits_once_a_run_and_gives_every_later_lane_one_step()
    {
        var time = new FixedTime(At);
        var ladder = new ScriptedLadder(Down(null));
        var pauses = new List<TimeSpan>();
        var gate = new LadderGate(Guards(time, ladder), Run()) { Pause = Moves(time, pauses) };

        Assert.StartsWith("waiting on the browser ladder (41 steps", await gate.BeforeAsync(default), StringComparison.Ordinal);
        Assert.StartsWith("waiting on the browser ladder (1 step in 0 minutes)", await gate.BeforeAsync(default), StringComparison.Ordinal);
        Assert.Equal(42, ladder.Fresh.Count);
        Assert.DoesNotContain(true, ladder.Fresh);
    }

    [Fact]
    public async Task A_dry_run_a_slot_run_and_a_run_with_no_ladder_never_step_it_and_keep_the_probe_after_a_freeze()
    {
        var time = new FixedTime(At);
        var ladder = new ScriptedLadder(Down(null));
        var probe = new FakeBrowserCheck(true, "the browser probe passed at 06:21");
        RoleHandoff role = RoleHandoff.Parse("nightly/pounce/20261206-140554Z-1.json", """{"key":1,"company":"Zephyr Labs","title":"Staff Engineer","url":"https://job-boards.greenhouse.io/zephyr/jobs/1","band":"PASS","live_at":"2026-12-06T14:00:00+00:00","live_known":true,"budget":false,"passed_at":"2026-12-06T14:05:00+00:00"}""")!;
        foreach (LadderGate gate in new[] { new LadderGate(Guards(time, ladder, probe), Run(dry: true)), new LadderGate(Guards(time, ladder, probe), Run(role: role)), new LadderGate(Guards(time, null, probe), Run()) })
        {
            Assert.Null(await gate.BeforeAsync(default));
            Assert.Same(probe, gate.AfterFreeze);
        }
        Assert.Empty(ladder.Fresh);
    }

    [Fact]
    public async Task After_a_freeze_the_gate_is_the_check_and_drops_the_trusted_pass_first()
    {
        var time = new FixedTime(At.AddMinutes(21));
        var ladder = new ScriptedLadder(Up);
        var gate = new LadderGate(Guards(time, ladder, new FakeBrowserCheck(false, "unused")), Run());
        Assert.Same(gate, gate.AfterFreeze);
        Assert.Equal((true, "the browser ladder answered at 06:21"), await gate.CheckAsync(default));
        Assert.Equal([true], ladder.Fresh);
    }

    [Fact]
    public async Task A_run_whose_ladder_waits_holds_every_lane_and_leaves_no_mark_for_the_day_and_a_later_run_works()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        var ladder = new ScriptedLadder(Down(Morning.At.AddDays(1)));
        (_, string output) = await morning.Lanes(ladder: ladder).ExecuteAsync(new RunOptions(false, null), default);

        Assert.Contains("apply: held, waiting on the browser ladder (1 step in 20 minutes)", output, StringComparison.Ordinal);
        Assert.Contains("invites: held, waiting on the browser ladder (1 step in 0 minutes)", output, StringComparison.Ordinal);
        Assert.Contains("messages: held, waiting on the browser ladder (1 step in 0 minutes)", output, StringComparison.Ordinal);
        Assert.Empty(morning.Claude.Requests);
        Assert.DoesNotContain("nightly/2026-11-03/0600-linkedin-closed.md", morning.Share.Files.Keys);

        morning.Time.Now += TimeSpan.FromMinutes(40);
        await morning.Lanes(ladder: new ScriptedLadder(Up)).ExecuteAsync(new RunOptions(false, null), default);
        Assert.Contains(morning.Claude.Requests, request => request.StreamFile.EndsWith("0600-invites-sonnet-5-5/stream.jsonl", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_dry_run_never_steps_the_ladder()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        var ladder = new ScriptedLadder(Down(Morning.At.AddDays(1)));
        await morning.Lanes(ladder: ladder).ExecuteAsync(new RunOptions(true, null), default);
        Assert.Empty(ladder.Fresh);
        Assert.NotEmpty(morning.Claude.Requests);
    }

    [Fact]
    public void The_step_runs_isolated_as_the_program_s_and_fresh_only_when_asked()
    {
        Assert.Equal(["-I", "/mnt/j/dispatch/browser_ladder.py", "--program"], BrowserLadderStep.Arguments("/mnt/j/dispatch/browser_ladder.py", false));
        Assert.Equal(["-I", "/mnt/j/dispatch/browser_ladder.py", "--program", "--fresh"], BrowserLadderStep.Arguments("/mnt/j/dispatch/browser_ladder.py", true));
    }

    [Fact]
    public void The_step_gets_the_canary_unit_s_display_and_keeps_what_the_service_already_set()
    {
        var bare = BrowserLadderStep.ProbeEnvironment(name => name == "HOME" ? "/nowhere-at-all" : null);
        Assert.Equal([("DISPLAY", ":0"), ("XAUTHORITY", "/nowhere-at-all/.Xauthority")], bare);
        var set = BrowserLadderStep.ProbeEnvironment(name => name switch { "HOME" => "/h", "DOTNET_ROOT" => "/h/.dotnet", "DISPLAY" => ":1", "XAUTHORITY" => "/h/x", _ => null });
        Assert.Empty(set);
    }

    [Theory]
    [InlineData("""{"since": "2026-12-08T11:58:00+00:00", "retries": 0, "next": "2026-12-08T11:58:30.5+00:00", "detail": "x"}""", "2026-12-08T11:58:30.5+00:00")]
    [InlineData("""{"ok_at": "2026-12-08T11:58:00+00:00"}""", null)]
    [InlineData("not json", null)]
    [InlineData("""{"next": 5}""", null)]
    public void The_state_file_s_next_check_is_read_or_null(string json, string? next)
    {
        Assert.Equal(next is null ? null : DateTimeOffset.Parse(next, System.Globalization.CultureInfo.InvariantCulture), BrowserLadderStep.Next(json));
    }
}
