using System.Globalization;
using System.Text.Json;
using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The Claude usage card (ADR: Every Claude lane reports its usage), built the way the catalogue
/// builds it, over the ten usage documents the nightly lane wrote on 20 and 21 October: the four
/// rows, the run table with its dry runs, the long run's warning, the slot join's two "not"
/// sentences, the dry runs left out of the averages, and the day's dial at twice the average.
/// </summary>
public sealed class ClaudeCardTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 22, 12, 0, 0, TimeSpan.Zero);

    private static DateTimeOffset Central(int day, int hour, int minute) => new(2026, 10, day, hour, minute, 0, TimeSpan.FromHours(-5));

    private static UsageRecord Doc(int day, int hour, int minute, string mode, string model, long wallS, long tokensIn, long cacheWrite, long cacheRead, long tokensOut, decimal cost, string? run = null) =>
        new(ClaudeCard.NightlyLane, UsageKind.Plan, model, tokensIn, cacheWrite, cacheRead, tokensOut, wallS * 1000, cost,
            run ?? $"backfill-2026-10-{day}-{hour:00}{minute:00}", $"{hour:00}:{minute:00}", mode, Central(day, hour, minute));

    /// <summary>The ten usage.json files of 20 and 21 October, as the follow-on prompt measured them.</summary>
    private static readonly UsageRecord[] Ten =
    [
        Doc(20, 16, 4, "bookkeeping-dry", "claude-opus-5-5", 527, 92, 165_165, 4_086_312, 37_876, 2.90m),
        Doc(20, 16, 13, "bookkeeping-dry", "claude-sonnet-5-5", 151, 32, 65_992, 663_544, 9_474, 0.43m),
        Doc(20, 16, 19, "bookkeeping", "claude-opus-5-5", 429, 78, 135_641, 3_546_649, 26_518, 2.33m),
        Doc(20, 16, 33, "bookkeeping", "claude-opus-5-5", 1_405, 148, 252_896, 11_624_283, 51_232, 5.37m),
        Doc(20, 20, 0, "bookkeeping", "claude-opus-5-5", 848, 90, 170_137, 4_845_371, 30_441, 2.94m),
        Doc(21, 0, 0, "bookkeeping", "claude-opus-5-5", 860, 86, 127_660, 3_555_237, 21_947, 2.17m),
        Doc(21, 4, 0, "reply", "claude-opus-5-5", 616, 136, 163_711, 7_966_901, 40_200, 4.08m, run: "18745020001"),
        Doc(21, 8, 0, "bookkeeping", "claude-opus-5-5", 536, 98, 152_435, 5_264_192, 31_920, 2.91m),
        Doc(21, 12, 0, "bookkeeping", "claude-opus-5-5", 537, 98, 133_896, 4_488_283, 28_715, 2.54m),
        Doc(21, 16, 0, "bookkeeping", "claude-opus-5-5", 322, 72, 117_309, 2_935_391, 20_626, 1.94m),
    ];

    /// <summary>The card as ResourceCatalog.Cards builds it, over a usage log holding <paramref name="records"/>.</summary>
    private static async Task<(ResourceCard Card, ClaudeSource Source, IReadOnlyList<ResourceMinute> Minutes)> Catalogued(IEnumerable<UsageRecord> records)
    {
        var log = new MemoryUsageLog("kept in the test");
        foreach (var record in records)
        {
            await log.UpsertAsync(record, CancellationToken.None);
        }
        var source = new ClaudeSource(log, new FixedClock(Now));
        var azure = new AzureMetrics("client-1", configured: false);
        var site = new AzureResources("RG-TEST", "app-test", "sqldb-test", "cosmos-test", "log-test", "acs-test", "edge-test", new Uri("https://yard.example"), new DateOnly(2026, 10, 30));
        var cards = ResourceCatalog.Cards(azure, new ResourceDirectory(azure, "/subscriptions/sub-1/resourceGroups/RG-TEST", TimeProvider.System), new NetlifyEdge(null, "edge-test", new Uri("https://yard.example")), (3, "m1"), site, claude: source);
        var card = cards.Single(c => c.Key == "claude");
        Assert.Equal(("plan", "claude-"), (card.Container, card.KindPrefix));
        return (card, source, await card.Minutes(Now.AddMinutes(-10), Now, "1.0.4.28", CancellationToken.None));
    }

    private static ResourceCardInputs Inputs(IReadOnlyList<ResourceMinute> minutes, string window = "30d") =>
        new(window, window == "30d" ? TimeSpan.FromDays(30) : TimeSpan.FromDays(1), Now, new PlanHistoryAvailability(true, "kept in Cosmos DB, 31 days"), minutes, [], [], [], null, "the test site");

    private static NightlyRun Run(string id, long number, int day, int hour) =>
        new(id, number, Central(day, hour, 0), $"{hour:00}:00", GitHubRuns.ByFunction, false, hour == 4 ? "reply" : "bookkeeping", 300, "success");

    // #region claude-card-tests
    [Fact]
    public async Task The_catalogue_draws_four_questions_and_lists_every_run_with_its_dry_runs_said()
    {
        var (card, source, minutes) = await Catalogued(Ten);
        var view = card.View(Inputs(minutes));
        Assert.Equal(["lanes", "runs", "plan", "function"], view.Rows.Select(row => row.Key));
        var table = view.Rows.Single(row => row.Key == "runs").Table;
        Assert.Equal(ClaudeRows.Columns, table.Columns);
        Assert.Equal(10, table.Rows.Count);
        Assert.Equal(2, table.Rows.Count(row => row[2].Text == "bookkeeping (dry run)"));
        Assert.Equal("Claude usage", view.Title);
        Assert.Equal(ClaudeCard.PlanUnread, view.Rows.Single(row => row.Key == "plan").Answer);
        // The second dial is today's run count until the plan endpoint is read; the plan row still says it is not read.
        Assert.Equal(2, view.Dials.Count);
        Assert.Matches(@"^\d+\.\dx$", view.Dials[0].Big);
        Assert.EndsWith("x the week", Assert.Single(view.RailFigures), StringComparison.Ordinal);
        Assert.Equal("Runs today", view.Dials[1].Name);
        Assert.Null(view.Dials[1].Percent);
        Assert.Equal(ClaudeCard.RunsToday(source.Records, Inputs(minutes).Now).ToString("N0", CultureInfo.InvariantCulture), view.Dials[1].Big);
        Assert.Equal("runs today", view.Dials[1].Absolute);
        Assert.Equal((null, null), (view.Dials[1].Amber, view.Dials[1].Red));
        Assert.Contains(ClaudeCard.PlanUnread, view.Dials[1].Evidence, StringComparison.Ordinal);
        Assert.All(view.Sparks, spark => Assert.True(spark.Count, spark.Name));
        Assert.Contains("API-equivalent", view.Readout.Footnote, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_long_run_on_an_earlier_day_is_information_and_a_dry_one_is_not_counted()
    {
        // The 1,405 s backlog run of 20 October is past the fixed line but not today's (the card reads at 07:00 Central
        // on the 22nd), so it is listed as information rather than amber; without it every run is under the line.
        var (card, _, minutes) = await Catalogued(Ten);
        Assert.Equal("info", card.View(Inputs(minutes)).Rows.Single(row => row.Key == "runs").Tone);
        var withoutTheBacklog = Ten.Where(record => record.WallMs != 1_405_000).Append(Ten[0] with { WallMs = 2_000_000, Run = "dry-long" });
        var (calm, _, calmMinutes) = await Catalogued(withoutTheBacklog);
        Assert.Equal("good", calm.View(Inputs(calmMinutes)).Rows.Single(row => row.Key == "runs").Tone);
    }

    /// <summary>A week of 540 s bookkeeping runs, today's 1,300 s run past twice that median and the fixed line, a steady run and a reply.</summary>
    private static (UsageRecord[] All, UsageRecord Today, UsageRecord Steady, UsageRecord Reply, DateTimeOffset Now) LongDay()
    {
        var week = Enumerable.Range(14, 7).Select(day => Doc(day, 8, 0, "bookkeeping", "claude-opus-5-5", 540, 1, 1, 1, 1, 1m)).ToList();
        var today = Doc(21, 12, 0, "bookkeeping", "claude-opus-5-5", 1_300, 1, 1, 1, 1, 1m, run: "today-long");
        var steady = Doc(21, 8, 0, "bookkeeping", "claude-opus-5-5", 900, 1, 1, 1, 1, 1m, run: "today-steady");
        var reply = Doc(21, 4, 0, "reply", "claude-opus-5-5", 2_100, 1, 1, 1, 1, 1m, run: "18745020001");
        return ([.. week, today, steady, reply], today, steady, reply, Central(21, 13, 0));
    }

    [Fact]
    public void A_long_run_is_worth_a_look_only_when_github_timed_it_out_or_its_nightly_run_failed_and_is_otherwise_listed()
    {
        // Today's 1,300 s run is past twice its mode's median and the fixed line, but a usage document carries no outcome:
        // with no nightly run of its id the card cannot read that it failed, so it is listed as information, never amber.
        var (all, today, steady, reply, now) = LongDay();

        Assert.Equal(540, ClaudeRows.ModeMedianSeconds(all, "bookkeeping", Central(21, 0, 0)));
        Assert.Empty(ClaudeRows.WorthALook([today, steady], all, [], now));
        Assert.Equal([("today-long", ClaudeRows.LongUnreported)], ClaudeRows.LongRuns([today, steady], all, [], now).Select(run => (run.Record.Run, run.Words)));
        // A reply run with no week of replies but its own is judged against itself, and a timeout reads amber whatever its wall.
        Assert.Empty(ClaudeRows.WorthALook([reply], all, [], now));
        // A short mode's minute-long run is twice its median but nowhere near the fixed line, so it is not amber.
        UsageRecord[] triage = [.. Enumerable.Range(14, 7).Select(day => Doc(day, 7, 50, "triage", "claude-sonnet-5-5", 20, 1, 1, 1, 1, 1m))];
        Assert.Empty(ClaudeRows.WorthALook([Doc(21, 11, 20, "triage", "claude-sonnet-5-5", 59, 1, 1, 1, 1, 1m, run: "triage-59")], [.. triage], [], now));
        Assert.Equal(["18745020001"], ClaudeRows.WorthALook([reply], all, [Run("18745020001", 41, 21, 4) with { CameTo = "timed_out" }], now).Select(record => record.Run));

        var row = ClaudeRows.Rows([today, steady], [], null, all, now).Single(r => r.Key == "runs");
        Assert.Equal("info", row.Tone);
        Assert.StartsWith("long, ended, its outcome is not reported to this card: Oct 21 12:00 Central", row.Detail[1].Text, StringComparison.Ordinal);
        // The same run whose nightly run GitHub ended as a success finished, and says so.
        var finished = ClaudeRows.Rows([today, steady], [Run("today-long", 44, 21, 12)], null, all, now).Single(r => r.Key == "runs");
        Assert.Equal("info", finished.Tone);
        Assert.StartsWith("long, finished: Oct 21 12:00 Central", finished.Detail[1].Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("failure")]
    [InlineData("timed_out")]
    [InlineData("startup_failure")]
    public void A_long_run_of_today_whose_nightly_run_failed_is_worth_a_look(string cameTo)
    {
        var (all, today, steady, _, now) = LongDay();
        NightlyRun[] runs = [Run("today-long", 44, 21, 12) with { CameTo = cameTo }];
        Assert.Equal(["today-long"], ClaudeRows.WorthALook([today, steady], all, runs, now).Select(record => record.Run));
        Assert.Empty(ClaudeRows.LongRuns([today, steady], all, runs, now));
        var row = ClaudeRows.Rows([today, steady], runs, null, all, now).Single(r => r.Key == "runs");
        Assert.Equal("warning", row.Tone);
        Assert.StartsWith("worth a look: Oct 21 12:00 Central", row.Detail[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_card_whose_only_long_run_finished_is_fine_and_amber_when_that_run_failed()
    {
        // 06:00 Central on the 22nd, an hour before the card reads: 1,500 s, past the fixed line and twice the week's median with it (692.5 s).
        var (card, source, minutes) = await Catalogued([.. Ten, Doc(22, 6, 0, "bookkeeping", "claude-opus-5-5", 1_500, 1, 1, 1, 1, 0.01m, run: "18745020009")]);
        Assert.Equal("claude", card.Key);
        CloudReport Framed(string cameTo) =>
            CardFrame.Complete(ClaudeCard.View(Inputs(minutes), source, [Run("18745020009", 49, 22, 6) with { CameTo = cameTo }], null), ClaudeCard.Documents);
        Assert.Equal("fine", Framed("success").Tone);
        Assert.Equal("amber", Framed("failure").Tone);
    }

    [Fact]
    public void The_slot_join_names_a_run_with_no_usage_and_usage_whose_run_was_never_listed()
    {
        UsageRecord[] reported = [Ten[6], Ten[7] with { Run = "18745020002" }];
        NightlyRun[] listed = [Run("18745020001", 41, 21, 4), Run("18745020003", 43, 21, 12)];
        var (lines, matched, missing, unseen) = ClaudeRows.SlotJoin(reported, listed);
        Assert.Equal((1, 1, 1), (matched, missing, unseen));
        Assert.Contains($"run #43 (12:00, bookkeeping): {ClaudeRows.NoUsage}", lines);
        Assert.Contains($"run 18745020002 (08:00): {ClaudeRows.NotSeen}", lines);
        Assert.Contains(lines, line => line.StartsWith("04:00: 1 run, 40,200 tokens out, $4.08 API-equivalent", StringComparison.Ordinal));
    }

    [Fact]
    public void Dry_runs_are_left_out_of_the_day_and_the_average_and_twice_the_average_is_a_warning()
    {
        // The seven days before 22 October hold 20 and 21 October's eight counted runs.
        double average = ClaudeCard.WeekAverage(Ten, Now)!.Value;
        Assert.Equal(Ten.Where(record => !record.Dry).Sum(record => record.TokensOut) / 7d, average, 3);
        var later = Now.AddHours(14);
        var today = Ten.Append(Ten[3] with { At = later.AddHours(-1), Run = "today-1", TokensOut = (long)(average * 2) })
            .Append(Ten[0] with { At = later.AddHours(-1), Run = "today-dry", TokensOut = 9_999_999 }).ToList();
        Assert.Equal((long)(average * 2), ClaudeCard.Today(today, later));
        Assert.Equal("warning", ClaudeCard.Tone(ClaudeCard.TodayShare(today, later), CloudThresholds.ClaudeDay));
        Assert.Equal("good", ClaudeCard.Tone(150, CloudThresholds.ClaudeDay));
        Assert.Equal("info", ClaudeCard.Tone(null, CloudThresholds.ClaudeDay));
    }

    [Fact]
    public async Task The_chart_has_a_line_a_lane_in_the_order_the_lanes_first_appear_and_the_lanes_come_from_the_data()
    {
        var personal = new UsageRecord("Personal", UsageKind.Plan, "claude-opus-5-5", 1, 2, 3, 500, 1000, null, "personal-2026-10-21-claude-opus-5-5", null, null, Central(21, 23, 0));
        var (card, source, minutes) = await Catalogued(Ten.Append(personal));
        var view = card.View(Inputs(minutes));
        Assert.Equal([ClaudeCard.NightlyLane, "Personal"], view.Chart.Series.Select(series => series.Name));
        Assert.All(view.Chart.Series.SelectMany(series => series.Points), point => Assert.InRange(point.Value ?? 0, 0, 100));
        Assert.Equal(11, source.Records.Count);
        Assert.StartsWith("2 lanes", view.Rows.Single(row => row.Key == "lanes").Answer, StringComparison.Ordinal);
        string wire = JsonSerializer.Serialize(view);
        Assert.DoesNotContain("nightly/2026", wire, StringComparison.Ordinal);
        Assert.DoesNotContain("DONE", wire, StringComparison.Ordinal);
    }

    /// <summary>
    /// The first dial's ring runs to 4x (ADR-102, the addendum on a dial's own words): 1x a quarter round, 2x on the amber
    /// line at half, 4x at the ring's end; the tone is the share's own rule.
    /// </summary>
    [Theory]
    [InlineData(1.0, 25.0, "1.0x", "good")]
    [InlineData(2.0, 50.0, "2.0x", "warning")]
    [InlineData(4.0, 100.0, "4.0x", "alarm")]
    public async Task Today_against_the_week_runs_its_ring_to_four_times_with_both_lines_in_their_own_words(double times, double percent, string big, string tone)
    {
        var week = Enumerable.Range(15, 7).Select(day => Doc(day, 8, 0, "bookkeeping", "claude-opus-5-5", 540, 1, 1, 1, 1_000, 1m)).ToList();
        var today = Doc(22, 6, 0, "bookkeeping", "claude-opus-5-5", 540, 1, 1, 1, (long)(1_000 * times), 1m, run: "today");
        var (card, _, minutes) = await Catalogued([.. week, today]);
        var dial = card.View(Inputs(minutes)).Dials[0];

        Assert.Equal((percent, big, tone), (dial.Percent, dial.Big, dial.Tone));
        Assert.Equal((50.0, 100.0, "amber 2x", "red 4x"), (dial.Amber, dial.Red, dial.AmberText, dial.RedText));
        Assert.Equal("the 7-day average", dial.Absolute);
        Assert.StartsWith($"{(long)(1_000 * times):N0} tokens out today against a 1,000 average a day.", dial.Evidence, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(118.0, "1.2x the week")]
    [InlineData(45.0, "0.5x the week")]
    [InlineData(null, "not read")]
    public void Today_against_the_week_is_a_ratio_never_a_percentage(double? share, string words) =>
        Assert.Equal(words, ClaudeCard.Ratio(share));

    [Fact]
    public async Task An_empty_log_says_no_document_has_been_posted_and_reads_nothing_as_zero()
    {
        var (card, _, minutes) = await Catalogued([]);
        var view = card.View(Inputs(minutes, "24h"));
        Assert.StartsWith("No usage document has been posted yet", view.Note, StringComparison.Ordinal);
        Assert.Equal("no run reported in the window", view.Rows[0].Answer);
        Assert.Null(view.Dials[0].Percent);
        Assert.Equal(0d, minutes.Single().Values[ClaudeSource.TokensOutToday]);
    }
    // #endregion claude-card-tests

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
