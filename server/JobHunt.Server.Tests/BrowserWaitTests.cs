using JobHunt.Server.Infrastructure.Shared.Cli;

namespace JobHunt.Server.Tests;

/// <summary>
/// The wait for the browser after a boot (BrowserWait, ProcUptime): the check is asked again until it passes or the limit
/// runs out, and only a live main run that starts within half an hour of the boot waits at all.
/// </summary>
public sealed class BrowserWaitTests
{
    private static readonly DateTimeOffset Boot = new(2026, 12, 6, 14, 5, 54, TimeSpan.Zero);

    /// <summary>A check that fails a given number of times, then passes, counting the asks.</summary>
    private sealed class LateBrowser(int failures) : IBrowserCheck
    {
        public int Calls { get; private set; }

        public Task<(bool Ok, string Line)> CheckAsync(CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(Calls > failures ? (true, "the browser probe passed at 08:12") : (false, "probe exit 0: no Linux browser is connected"));
        }
    }

    private sealed class FixedUptime(TimeSpan? up) : IUptime
    {
        public TimeSpan? Read() => up;
    }

    private static BrowserWait Wait(IBrowserCheck browser, FixedTime time, List<TimeSpan> pauses) =>
        new(browser, time)
        {
            Pause = (gap, _) =>
            {
                pauses.Add(gap);
                time.Now += gap;
                return Task.CompletedTask;
            },
        };

    [Fact]
    public async Task The_wait_asks_again_every_two_minutes_until_the_browser_answers()
    {
        var time = new FixedTime(Boot);
        var browser = new LateBrowser(3);
        var pauses = new List<TimeSpan>();
        Assert.Null(await Wait(browser, time, pauses).UntilReadyAsync(BrowserWait.Limit, default));
        Assert.Equal(4, browser.Calls);
        Assert.Equal([BrowserWait.Every, BrowserWait.Every, BrowserWait.Every], pauses);
    }

    [Fact]
    public async Task A_browser_still_down_at_the_limit_holds_with_the_check_s_own_line()
    {
        var time = new FixedTime(Boot);
        var browser = new LateBrowser(int.MaxValue);
        var pauses = new List<TimeSpan>();
        string? held = await Wait(browser, time, pauses).UntilReadyAsync(BrowserWait.Limit, default);
        Assert.Equal("the browser did not answer in 20 minutes after the boot (11 checks): probe exit 0: no Linux browser is connected", held);
        Assert.Equal(Boot + BrowserWait.Limit, time.Now);
    }

    [Theory]
    [InlineData(3, false, false, 1)]
    [InlineData(29, false, false, 1)]
    [InlineData(30, false, false, 0)]
    [InlineData(3, true, false, 0)]
    [InlineData(3, false, true, 0)]
    public async Task Only_a_live_main_run_inside_half_an_hour_of_the_boot_waits(int minutes, bool dry, bool slot, int checks)
    {
        var browser = new LateBrowser(0);
        var guards = new RunGuards(new FakeMount(), new FakeLock(), new FakeDesktop(), new FixedTime(Boot), browser, new FixedUptime(TimeSpan.FromMinutes(minutes)));
        RoleHandoff? role = slot ? RoleHandoff.Parse("nightly/pounce/20261206-140554Z-1.json", """{"key":1,"company":"Zephyr Labs","title":"Staff Engineer","url":"https://job-boards.greenhouse.io/zephyr/jobs/1","band":"PASS","live_at":"2026-12-06T14:00:00+00:00","live_known":true,"budget":false,"passed_at":"2026-12-06T14:05:00+00:00"}""") : null;
        Assert.True(!slot || role is not null);
        var run = new LaneStart(Lane.Feed, new DateOnly(2026, 12, 6), dry, null, [], Role: role);
        Assert.Null(await BrowserWait.AfterBootAsync(guards, run, default));
        Assert.Equal(checks, browser.Calls);
    }

    [Fact]
    public async Task No_uptime_or_no_check_never_waits()
    {
        var browser = new LateBrowser(0);
        var run = new LaneStart(Lane.Feed, new DateOnly(2026, 12, 6), false, null, []);
        Assert.Null(await BrowserWait.AfterBootAsync(new RunGuards(new FakeMount(), new FakeLock(), new FakeDesktop(), new FixedTime(Boot), browser, new FixedUptime(null)), run, default));
        Assert.Null(await BrowserWait.AfterBootAsync(new RunGuards(new FakeMount(), new FakeLock(), new FakeDesktop(), new FixedTime(Boot), null, new FixedUptime(TimeSpan.FromMinutes(1))), run, default));
        Assert.Equal(0, browser.Calls);
    }

    [Fact]
    public async Task A_run_minutes_after_a_boot_checks_the_browser_before_its_first_lane()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        var probe = new FakeBrowserCheck(true, "the browser probe passed at 06:01");
        await morning.Lanes(browser: probe, uptime: new FixedUptime(TimeSpan.FromMinutes(2))).ExecuteAsync(new RunOptions(false, null), default);
        Assert.Equal(1, probe.Calls);
        Assert.NotEmpty(morning.Claude.Requests);

        var settled = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        var unasked = new FakeBrowserCheck(true, "the browser probe passed at 06:01");
        await settled.Lanes(browser: unasked, uptime: new FixedUptime(TimeSpan.FromHours(5))).ExecuteAsync(new RunOptions(false, null), default);
        Assert.Equal(0, unasked.Calls);
    }

    [Fact]
    public void The_uptime_is_the_first_number_of_proc_uptime()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "123.45 678.90\n");
            Assert.Equal(TimeSpan.FromSeconds(123.45), new ProcUptime(file).Read());
            File.WriteAllText(file, "garbled");
            Assert.Null(new ProcUptime(file).Read());
        }
        finally
        {
            File.Delete(file);
        }
        Assert.Null(new ProcUptime(file).Read());
    }
}
