using System.Globalization;
using Microsoft.Extensions.Logging;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// Every process writes one run line a run (ADR-109, the addendum on the six processes): each outcome word
/// renders, a late run says how late, a thrown run comes to failed with its type, the line carries counts and
/// one-word details only (an address or a sentence is dropped), and a timer switched off writes its line once.
/// </summary>
public sealed class RunLineTests
{
    private static readonly DateTimeOffset Slot = new(2026, 10, 24, 15, 20, 0, TimeSpan.Zero);

    [Fact]
    public void Every_outcome_word_renders_with_its_name_its_time_and_its_counts()
    {
        foreach (string outcome in RunLine.Outcomes.Where(o => o != "late"))
        {
            string text = new RunLine("Merger", Slot).Count("merged", 3).Came(outcome).Text(Slot.AddMilliseconds(812));

            Assert.Equal($"process:Merger outcome={outcome} took_ms=812 started=2026-10-24T15:20:00Z merged=3", text);
        }
    }

    [Fact]
    public void A_run_that_starts_past_its_slot_by_more_than_a_minute_came_to_late_with_the_seconds()
    {
        string onTime = new RunLine("AtsSweep", Slot.AddSeconds(20), [20, 50]).Text(Slot.AddSeconds(30));
        string late = new RunLine("AtsSweep", Slot.AddMinutes(3), [20, 50]).Text(Slot.AddMinutes(4));

        Assert.Contains("outcome=success", onTime, StringComparison.Ordinal);
        Assert.Contains("outcome=late took_ms=60000 started=2026-10-24T15:23:00Z detail=180", late, StringComparison.Ordinal);
    }

    // Five on-time runs in a week started a moment before their minute and were written 899 seconds late.
    [Theory]
    [InlineData("2026-11-21T07:39:59.990Z", 0)]
    [InlineData("2026-11-21T07:41:30Z", 90)]
    [InlineData("2026-11-21T07:25:00Z", 0)]
    [InlineData("2026-11-21T07:39:54Z", 894)]
    [InlineData("2026-11-21T07:09:59.500Z", 0)]
    public void A_run_is_measured_from_its_own_slot_even_when_the_host_starts_it_a_moment_early(string started, long late) =>
        Assert.Equal(late, new RunLine("PounceFollowUp", DateTimeOffset.Parse(started, CultureInfo.InvariantCulture), [10, 25, 40, 55]).SecondsLate());

    [Fact]
    public void A_run_a_moment_before_the_hour_belongs_to_the_next_hour_s_first_slot()
    {
        var early = new DateTimeOffset(2026, 11, 25, 0, 29, 59, 990, TimeSpan.Zero);

        Assert.Equal(0, new RunLine("FreshScan", early, [0, 15, 30, 45]).SecondsLate());
        Assert.Equal(0, new RunLine("Watch", new DateTimeOffset(2026, 11, 25, 23, 57, 59, 990, TimeSpan.Zero), [13, 28, 43, 58]).SecondsLate());
        Assert.Equal(0, new RunLine("FreshScan", new DateTimeOffset(2026, 11, 25, 23, 59, 59, 990, TimeSpan.Zero), [0, 15, 30, 45]).SecondsLate());
        Assert.Contains("outcome=success took_ms=10 started=2026-11-25T00:29:59Z", new RunLine("FreshScan", early, [0, 15, 30, 45]).Text(early.AddMilliseconds(10)), StringComparison.Ordinal);
        Assert.Null(new RunLine("Merger", early).SecondsLate());
    }

    // Hand fires through the host's admin route read "late, 56 min 3 s" and "late, 11 min 18 s".
    [Fact]
    public void A_run_more_than_five_minutes_past_its_slot_was_fired_off_its_slots_and_is_never_late()
    {
        var fired = new DateTimeOffset(2026, 11, 28, 16, 1, 3, TimeSpan.Zero);

        string card = new RunLine("DailyCard", fired, [5]).Text(fired.AddSeconds(2));
        string sweep = new RunLine("AtsSweep", fired.AddMinutes(30).AddSeconds(15), [20, 50]).Text(fired.AddMinutes(31));
        string atFive = new RunLine("AtsSweep", Slot.AddMinutes(5), [20, 50]).Text(Slot.AddMinutes(6));
        string blocked = new RunLine("DailyCard", fired, [5]).Came("blocked", "google_token").Text(fired);

        Assert.Contains("outcome=success took_ms=2000 started=2026-11-28T16:01:03Z detail=off_slot", card, StringComparison.Ordinal);
        Assert.Contains("outcome=success", sweep, StringComparison.Ordinal);
        Assert.Contains("detail=off_slot", sweep, StringComparison.Ordinal);
        Assert.Contains("outcome=late took_ms=60000 started=2026-10-24T15:25:00Z detail=300", atFive, StringComparison.Ordinal);
        Assert.Contains("outcome=blocked", blocked, StringComparison.Ordinal);
        Assert.Contains("detail=google_token", blocked, StringComparison.Ordinal);
    }

    [Fact]
    public void A_thrown_run_came_to_failed_with_the_exception_s_type()
    {
        var run = new RunLine("DailyCard", Slot);

        run.Failed(new IOException("the share said no for someone@example.com"));

        Assert.Contains("outcome=failed", run.Text(Slot), StringComparison.Ordinal);
        Assert.Contains("detail=IOException", run.Text(Slot), StringComparison.Ordinal);
        Assert.DoesNotContain("@", run.Text(Slot), StringComparison.Ordinal);
    }

    [Fact]
    public void A_detail_or_a_count_that_could_carry_an_address_or_a_sentence_is_dropped()
    {
        var run = new RunLine("AtsSweep", Slot).Came("blocked", "dan@technologypartners.net").Count("From Dan", 1).Count("waiting", 2);

        string text = run.Text(Slot);

        Assert.DoesNotContain("@", text, StringComparison.Ordinal);
        Assert.DoesNotContain("detail=", text, StringComparison.Ordinal);
        Assert.EndsWith("waiting=2", text, StringComparison.Ordinal);
        Assert.Throws<ArgumentOutOfRangeException>(() => run.Came("great"));
    }

    [Fact]
    public void The_inbox_pass_folds_its_parts_into_counts_and_never_their_words()
    {
        var run = AtsSweepTimer.Fold(new RunLine("AtsSweep", Slot), "ON found 5: rows 2, archive 3 | 3 archived and read back, 0 failed",
            "ON alerts 4, requisitions 9, pass 2, blocks unread 0", "0 unjudged, nothing for the model", "1 waiting, shadow: would fire 4 AM reply (waiting: dan@technologypartners.net)", "off", "off", refused: false, acted: true);

        string text = run.Text(Slot);

        Assert.Contains("outcome=success", text, StringComparison.Ordinal);
        Assert.EndsWith("archived=3 leads=9 leads_passed=2 read=5 unjudged=0 waiting=1", text, StringComparison.Ordinal);
        Assert.DoesNotContain("@", text, StringComparison.Ordinal);
        Assert.Contains("outcome=blocked", AtsSweepTimer.Fold(new RunLine("AtsSweep", Slot), "skipped", "skipped", "off", "off", "off", "off", refused: true, acted: true).Text(Slot), StringComparison.Ordinal);
        Assert.Contains("outcome=planned", AtsSweepTimer.Fold(new RunLine("AtsSweep", Slot), "SHADOW found 0: ", "off", "off", "off", "off", "off", refused: false, acted: false).Text(Slot), StringComparison.Ordinal);
    }

    // The campaign part failed on 403 at every :20 pass from 10/27 and the run still came to success.
    [Fact]
    public void A_failed_campaign_or_finder_part_fails_the_run_and_the_finder_counts_reach_the_run_line()
    {
        string Fold(string campaign, string finder) =>
            AtsSweepTimer.Fold(new RunLine("AtsSweep", Slot), "ON found 0: ", "off", "off", "off", campaign, finder, refused: false, acted: true).Text(Slot);

        Assert.Contains("outcome=failed", Fold("FAILED: HttpRequestException: 403 (Forbidden)", "hunter: 0 asked, 0 found, 0 dropped, 4 of 50 this month"), StringComparison.Ordinal);
        Assert.Contains("detail=part_failed", Fold("FAILED: HttpRequestException: 403 (Forbidden)", "off"), StringComparison.Ordinal);
        Assert.Contains("outcome=failed", Fold("imported 0", "FAILED: SqlException: timeout"), StringComparison.Ordinal);
        string ok = Fold("imported 0", "hunter: 3 asked, 1 found, 1 dropped, 7 of 50 this month");
        Assert.Contains("outcome=success", ok, StringComparison.Ordinal);
        Assert.Contains("finder_asked=3 finder_dropped=1 finder_found=1 finder_refused=0", ok, StringComparison.Ordinal);
        Assert.Contains("finder_refused=1", Fold("imported 0", "hunter: 0 asked, 0 found, 0 dropped, 4 of 50 this month, 1 refused (HTTP 429 restricted_account)"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_health_route_reads_the_card_and_funnel_switches_as_on_when_unset()
    {
        Assert.Contains("TODAY_CARD", MergerWatch.SwitchNames);
        Assert.Contains("FUNNEL", MergerWatch.SwitchNames);
        if (Environment.GetEnvironmentVariable("TODAY_CARD") is null && Environment.GetEnvironmentVariable("FUNNEL") is null)
        {
            Assert.Equal("on", MergerWatch.Switches()["TODAY_CARD"]);
            Assert.Equal("on", MergerWatch.Switches()["FUNNEL"]);
        }
    }

    [Fact]
    public async Task A_timer_switched_off_writes_its_run_line_once_under_its_name()
    {
        using var scratch = new Scratch();
        var merger = new Lines<Merger>();
        await new Merger(new TrackerMerger(scratch.Store, TimeProvider.System), scratch.Store, new TrackerSeen(), TimeProvider.System, merger).RunAsync(null!, CancellationToken.None);
        var card = new Lines<DailyCardTimer>();
        await new DailyCardTimer(scratch.Store, new NoHttp(), TimeProvider.System, card).RunAsync(null!, CancellationToken.None);
        var mirror = new Lines<SheetMirrorTimer>();
        await new SheetMirrorTimer(scratch.Store, new NoHttp(), TimeProvider.System, mirror).RunAsync(null!, CancellationToken.None);

        foreach (var (lines, name) in new (IReadOnlyList<string>, string)[] { (merger.Written, "Merger"), (card.Written, "DailyCard"), (mirror.Written, "SheetMirror") })
        {
            string line = Assert.Single(lines, l => l.StartsWith(RunLines.Prefix, StringComparison.Ordinal));
            Assert.StartsWith($"process:{name} outcome=unchanged", line, StringComparison.Ordinal);
            Assert.Contains("detail=switch_off", line, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_health_route_names_the_switches_by_word_and_never_another_setting_s_value()
    {
        string? before = Environment.GetEnvironmentVariable("NIGHTLY_ANY_HOUR");
        try
        {
            Environment.SetEnvironmentVariable("NIGHTLY_ANY_HOUR", "https://example.com/?sig=secret");
            var switches = MergerWatch.Switches();

            Assert.Equal(MergerWatch.SwitchNames, switches.Keys.OrderBy(k => MergerWatch.SwitchNames.ToList().IndexOf(k)));
            Assert.Equal("set", switches["NIGHTLY_ANY_HOUR"]);
            // The Merger's SQL copy of the tracker has its switch on the card beside MERGER and APPENDS.
            Assert.Equal(MergerWatch.SwitchNames.ToList().IndexOf("APPENDS") + 1, MergerWatch.SwitchNames.ToList().IndexOf("TRACKER_SQL"));
            Assert.All(switches.Values, v => Assert.Matches("^[a-z]{1,12}$", v));
        }
        finally
        {
            Environment.SetEnvironmentVariable("NIGHTLY_ANY_HOUR", before);
        }
    }

    /// <summary>
    /// A health read the host cancelled is a blocked run, not a failed one (ADR-109, the addendum on a cancelled
    /// health read): the dead Function alert mails on any failed run, and at 21:49 CDT on 25 October a health read
    /// cancelled under the host (two TaskCanceledException from the share's client, one RpcException) counted as one.
    /// A share that failed, or an exception with no cancellation behind it, still fails.
    /// </summary>
    [Fact]
    public void A_health_read_the_host_cancelled_is_blocked_and_a_failed_share_still_fails()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();

        Assert.True(MergerWatch.Cancelled(new TaskCanceledException("cancelled"), cancelled.Token));
        Assert.True(MergerWatch.Cancelled(new OperationCanceledException(cancelled.Token), cancelled.Token));
        Assert.False(MergerWatch.Cancelled(new TaskCanceledException("the share timed out"), CancellationToken.None));
        Assert.False(MergerWatch.Cancelled(new IOException("the share refused"), cancelled.Token));
        string line = new RunLine("MergerHealth", Slot).Came("blocked", "cancelled").Text(Slot);
        Assert.Contains("outcome=blocked", line, StringComparison.Ordinal);
        Assert.Contains("detail=cancelled", line, StringComparison.Ordinal);

        string route = File.ReadAllText(Path.Combine(Root(), "functions", "jobhunt", "MergerWatch.cs"));
        int blocked = route.IndexOf("catch (Exception ex) when (Cancelled(ex, ct))", StringComparison.Ordinal);
        Assert.True(blocked > 0 && blocked < route.IndexOf("run.Failed(ex);", StringComparison.Ordinal), "the cancelled read is caught before the failure catch");
        Assert.Contains("run.Came(\"blocked\", \"cancelled\");", route, StringComparison.Ordinal);
        // The switches keep their own rule beside the new catch: the change touches the route's catch only.
        Assert.Contains("EMAIL_CAMPAIGN", MergerWatch.SwitchNames);
    }

    private static string Root()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "infra", "jobhunt.bicep")))
            {
                return dir.FullName;
            }
        }
        throw new DirectoryNotFoundException("the repository root");
    }

    /// <summary>A logger that keeps every line written to it.</summary>
    private sealed class Lines<T> : ILogger<T>
    {
        public List<string> Written { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Written.Add(formatter(state, exception));
    }

    private sealed class NoHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("no network in this test");
    }

    /// <summary>The health route's commit is the part of the informational version after its plus sign, and none without one.</summary>
    [Theory]
    [InlineData("1.0.0+3f2a9c1d", "3f2a9c1d")]
    [InlineData("1.0.0", null)]
    [InlineData("1.0.0+", null)]
    [InlineData(null, null)]
    public void The_health_route_names_the_commit_its_build_was_published_from(string? informational, string? commit) =>
        Assert.Equal(commit, MergerWatch.CommitOf(informational));
}
