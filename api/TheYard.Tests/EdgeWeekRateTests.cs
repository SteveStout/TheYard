using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The edge's credits projected at the 7-day rate (ADR-102, the addendum "a red is earned, on the edge's 7-day rate"): used
/// so far plus the average daily bandwidth and estimated web requests over the kept hours of the last seven days inside this
/// period (all of them when fewer), times the days left, with deploys left out of the rate and kept in "used". One deploy
/// and one heavy day in a light week read red at "1,495 by Jan 24, 56 a day" on 30 December; at the 7-day rate they are green.
/// </summary>
public sealed class EdgeWeekRateTests
{
    /// <summary>Netlify's own facts: a 1,000 credit allowance and the period.</summary>
    private static Dictionary<string, string?> Facts(DateTimeOffset start, DateTimeOffset end) => new(StringComparer.Ordinal)
    {
        ["token"] = "set",
        ["domain"] = "theyard.stevenstout.biz",
        ["deploys_failed"] = "0",
        [EdgeCredits.AllowanceFact] = "1000",
        [EdgeCredits.PlanFact] = "Personal",
        [EdgeCredits.PeriodStartFact] = start.ToString("O"),
        [EdgeCredits.PeriodEndFact] = end.ToString("O"),
    };

    /// <summary>
    /// A kept hour from the period's start to <paramref name="now"/>, each carrying the cycle's bandwidth so far (credits of
    /// bandwidth and web requests spent at <paramref name="perDay"/>) and the deploys made by then, in the month's buckets and
    /// the newest sixty in the last hour, as the reader hands an hourly card its keep.
    /// </summary>
    private static ResourceCardInputs Cycle(DateTimeOffset start, DateTimeOffset end, DateTimeOffset now, Func<DateTimeOffset, double> perDay, params DateTimeOffset[] deploys)
    {
        double gbCredits = NetlifyEdge.CreditsPerGb * (1 + CloudThresholds.EdgeRequestCreditsPerBandwidthCredit);
        var hours = new List<(DateTimeOffset At, Dictionary<string, double?> Values)>();
        double spent = 0;
        for (var at = now.AddHours(-Math.Floor((now - start).TotalHours)); at <= now; at = at.AddHours(1))
        {
            int deployed = deploys.Count(deploy => deploy <= at);
            hours.Add((at, new Dictionary<string, double?> { ["credits"] = deployed * NetlifyEdge.CreditsPerDeploy + spent, ["deploys"] = deployed, ["bandwidth_gb"] = spent / gbCredits }));
            spent += perDay(at) / 24;
        }
        var month = hours.Select(hour => new ResourceBucket(hour.At, 1, hour.Values, hour.Values, hour.Values, "test")).ToList();
        var lastHour = hours.TakeLast(60).Select(hour => new ResourceMinute(hour.At, hour.Values, "test")).ToList();
        return new ResourceCardInputs("24h", TimeSpan.FromHours(24), now, new PlanHistoryAvailability(true, "kept in the test"), lastHour, month, month,
            [new ResourceHour(now.AddHours(-1), "netlify:theyard-edge", null, Facts(start, end), [])], null);
    }

    private static readonly DateTimeOffset DecemberStart = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero), JanuaryEnd = new(2027, 1, 24, 8, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// 30 December, 14:00 UTC: about 11 credits a day for five days, then a heavy night of 41 and a 15 credit deploy in the
    /// last day, 114 used. The last day's 56 a day read red at 1,495 by Jan 24; the 7-day rate, 16 a day with the deploy left
    /// out, heads to about 500, which is green.
    /// </summary>
    [Fact]
    public void One_deploy_and_one_heavy_day_in_a_light_week_is_not_red()
    {
        var now = new DateTimeOffset(2026, 12, 30, 14, 0, 0, TimeSpan.Zero);
        var inputs = Cycle(DecemberStart, JanuaryEnd, now, at => at >= now.AddHours(-24) ? 41 : 11, now.AddHours(-17));

        var grade = EdgeCredits.Of(inputs);
        var card = EdgeCard.View(inputs, true, "theyard-edge", retires: null);

        Assert.Equal("good", grade.Tone);
        Assert.InRange(grade.Projected!.Value, 480, 520);
        Assert.Equal("at the 7-day rate 505 by Jan 24, 16 a day, deploys left out of the rate", grade.Pace);
        Assert.Equal(("good", "good"), (card.Dials[0].Tone, card.Rows.Single(row => row.Key == "credits").Tone));
        Assert.Equal("114 of 1,000", card.Dials[0].Absolute);
    }

    /// <summary>Seven days at 60 credits a day from day 13 of 30: 557 used and 690 more at that rate is past the allowance, so red.</summary>
    [Fact]
    public void A_sustained_heavy_week_is_red()
    {
        var (start, end, now) = (new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        var grade = EdgeCredits.Of(Cycle(start, end, now, at => at >= now.AddDays(-7) ? 60 : 11));

        Assert.Equal("alarm", grade.Tone);
        Assert.Contains(", 60 a day, deploys left out of the rate", grade.Pace, StringComparison.Ordinal);
    }

    /// <summary>
    /// Only the last seven days set the rate: a heavy first twelve and a half days and a light last week is 785 used and about
    /// 840 by the end, amber; the cycle's own average, 39 a day, would have read it red.
    /// </summary>
    [Fact]
    public void Only_the_last_seven_days_of_the_period_set_the_rate()
    {
        var (start, end, now) = (new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero));
        var grade = EdgeCredits.Of(Cycle(start, end, now, at => at >= now.AddDays(-7) ? 5 : 60));

        Assert.Equal("warning", grade.Tone);
        Assert.InRange(grade.Projected!.Value, 800, 900);
    }

    /// <summary>A deploy spends its credits once: three on one day of a light week add 45 to "used" and nothing to the rate.</summary>
    [Fact]
    public void Deploys_count_in_used_and_never_in_the_rate()
    {
        var now = new DateTimeOffset(2027, 1, 2, 14, 0, 0, TimeSpan.Zero);
        var quiet = EdgeCredits.Of(Cycle(DecemberStart, JanuaryEnd, now, _ => 11));
        var deployed = EdgeCredits.Of(Cycle(DecemberStart, JanuaryEnd, now, _ => 11, now.AddHours(-5), now.AddHours(-4), now.AddHours(-3)));

        Assert.Equal(quiet.Used!.Value + 3 * NetlifyEdge.CreditsPerDeploy, deployed.Used!.Value, 6);
        Assert.Equal(quiet.Projected!.Value + 3 * NetlifyEdge.CreditsPerDeploy, deployed.Projected!.Value, 6);
        Assert.EndsWith(", 11 a day, deploys left out of the rate", deployed.Pace, StringComparison.Ordinal);
    }

    /// <summary>The dial's sentence, the readout and the chips all name the 7-day rate.</summary>
    [Fact]
    public void The_dial_the_readout_and_the_chips_say_the_7_day_rate()
    {
        var now = new DateTimeOffset(2026, 12, 30, 14, 0, 0, TimeSpan.Zero);
        var card = EdgeCard.View(Cycle(DecemberStart, JanuaryEnd, now, at => at >= now.AddHours(-24) ? 41 : 11, now.AddHours(-17)), true, "theyard-edge", retires: null);

        Assert.StartsWith("Graded at the 7-day rate 505 by Jan 24, 16 a day, deploys left out of the rate (the line: ", card.Dials[0].Evidence, StringComparison.Ordinal);
        Assert.EndsWith("· 505 by Jan 24 at the 7-day rate", card.Readout.Lines.Single(line => line.Label == "Credits").Value, StringComparison.Ordinal);
        Assert.All(EdgeCredits.Chips, chip => Assert.Contains("at the 7-day rate", chip.Label, StringComparison.Ordinal));
    }
}
