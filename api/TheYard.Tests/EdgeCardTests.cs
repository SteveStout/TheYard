using Microsoft.Extensions.Configuration;
using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The Netlify edge card (ADR: One frame for every resource) on its own: the retire row before its date, on it and
/// after it; the credits dial judged on its newest hourly reading, as an hourly card is; a certificate inside two
/// weeks and a failed deploy each a warning. Edge:Retires is optional from 1.0.4.167: with no date the row reads "the
/// edge stays" as information, because the transfer to Azure is off; CardFrameTests.Rows held the past-date row alone
/// before this class.
/// </summary>
public sealed class EdgeCardTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 5, 15, 0, 0, TimeSpan.Zero);

    private static Dictionary<string, string?> Facts() => new(StringComparer.Ordinal)
    {
        ["token"] = "set",
        ["domain"] = "theyard.stevenstout.biz",
        ["cert_names"] = "theyard.stevenstout.biz",
        ["cert_expires"] = "2027-01-20T00:00:00Z",
        ["deploys_failed"] = "0",
    };

    /// <summary>The card's inputs with the credits read each hour, oldest first, and the newest hour's facts.</summary>
    private static ResourceCardInputs Inputs(IReadOnlyList<double?> credits, IReadOnlyDictionary<string, string?>? facts = null)
    {
        var lastHour = credits.Select((value, i) => new ResourceMinute(Now.AddHours(i - credits.Count), new Dictionary<string, double?> { ["credits"] = value, ["deploys"] = 4, ["bandwidth_gb"] = 0.2 }, "test")).ToList();
        var values = new Dictionary<string, double?> { ["credits"] = credits.LastOrDefault() };
        var bucket = new ResourceBucket(Now.AddHours(-1), 1, values, values, values, "test");
        return new ResourceCardInputs("24h", TimeSpan.FromHours(24), Now, new PlanHistoryAvailability(true, "kept in the test"), lastHour, [bucket], [bucket],
            [new ResourceHour(Now.AddHours(-1), "netlify:theyard-edge", null, facts ?? Facts(), [])], null);
    }

    private static CloudRow Needed(DateOnly retires) =>
        EdgeCard.View(Inputs([49]), true, "theyard-edge", retires).Rows.Single(row => row.Key == "needed");

    [Fact]
    public void Before_its_date_the_edge_is_information_and_counts_the_days_left()
    {
        var row = Needed(new DateOnly(2026, 11, 20));

        Assert.Equal(("until Nov 20, 15 days", "info"), (row.Answer, row.Tone));
        Assert.Contains("this card retires with the edge", row.Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void On_its_date_and_after_it_the_edge_is_a_warning_that_names_the_date()
    {
        var on = Needed(new DateOnly(2026, 11, 5));
        var after = Needed(new DateOnly(2026, 10, 30));

        Assert.Equal(("past its date; retire it", "warning"), (on.Answer, on.Tone));
        Assert.Equal(("past its date; retire it", "warning"), (after.Answer, after.Tone));
        Assert.Contains("past its date, Oct 30, 2026", after.Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("info", Needed(new DateOnly(2026, 11, 6)).Tone);
    }

    [Fact]
    public void With_no_date_set_the_edge_stays_as_information_and_the_readout_says_so()
    {
        var card = EdgeCard.View(Inputs([49]), true, "theyard-edge", retires: null);
        var row = card.Rows.Single(r => r.Key == "needed");

        Assert.Equal(("the edge stays", "info"), (row.Answer, row.Tone));
        Assert.Contains("the registrar transfer to Azure is off", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("not set, the edge stays", card.Readout.Lines.Single(line => line.Label == "Retires").Value);
    }

    [Fact]
    public void Configuration_without_a_retirement_date_starts_the_host_and_reads_no_date()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Azure:Resources:Group"] = "RG-TEST",
            ["Azure:Resources:Site"] = "app-test",
            ["Azure:Resources:SqlDatabase"] = "sqldb-test",
            ["Azure:Resources:Cosmos"] = "cosmos-test",
            ["Azure:Resources:Registry"] = "crtest",
            ["Azure:Resources:Insights"] = "log-test",
            ["Azure:Resources:Mail"] = "acs-test",
            ["Azure:Resources:Edge"] = "edge-test",
            ["Azure:Resources:PublicSite"] = "https://yard.example/",
        }).Build();

        Assert.Null(AzureResources.From(configuration).EdgeRetires);
        configuration["Edge:Retires"] = "2026-11-20";
        Assert.Equal(new DateOnly(2026, 11, 20), AzureResources.From(configuration).EdgeRetires);
    }

    /// <summary>Netlify's own facts for the credit grade: the account's allowance and plan, and the bandwidth body's period.</summary>
    private static Dictionary<string, string?> Netlify(string allowance, string start, string end)
    {
        var facts = Facts();
        facts[EdgeCredits.AllowanceFact] = allowance;
        facts[EdgeCredits.PlanFact] = "Personal";
        facts[EdgeCredits.PeriodStartFact] = start;
        facts[EdgeCredits.PeriodEndFact] = end;
        facts[EdgeCredits.PackFact] = "500.00";
        facts[EdgeCredits.PackUnitFact] = "0.01";
        return facts;
    }

    /// <summary>Kept hourly credits ending at <paramref name="now"/>: 25 hours climbing evenly from a day before to the newest.</summary>
    private static ResourceCardInputs Day(DateTimeOffset now, double dayBefore, double newest, IReadOnlyDictionary<string, string?> facts)
    {
        var lastHour = Enumerable.Range(0, 25).Select(i => new ResourceMinute(now.AddHours(i - 24),
            Kept(dayBefore + (newest - dayBefore) * i / 24), "test")).ToList();
        var values = new Dictionary<string, double?> { ["credits"] = newest };
        var bucket = new ResourceBucket(now.AddHours(-1), 1, values, values, values, "test");
        return new ResourceCardInputs("24h", TimeSpan.FromHours(24), now, new PlanHistoryAvailability(true, "kept in the test"), lastHour, [bucket], [bucket],
            [new ResourceHour(now.AddHours(-1), "netlify:theyard-edge", null, facts, [])], null);
    }

    /// <summary>A kept hour whose credits are this version's count of its bandwidth, with no deploys.</summary>
    private static Dictionary<string, double?> Kept(double credits) =>
        new() { ["credits"] = credits, ["deploys"] = 0, ["bandwidth_gb"] = credits / (NetlifyEdge.CreditsPerGb * (1 + CloudThresholds.EdgeRequestCreditsPerBandwidthCredit)) };

    private static readonly DateTimeOffset Friday = new(2026, 12, 18, 13, 4, 0, TimeSpan.Zero);

    /// <summary>
    /// 18 December, 19:00 UTC, live on 1.0.5.371: the hour a day old was kept by the version before, whose credits had no
    /// web requests (261 for 13.05 GB), and the newest by this count (433 for 13.618 GB). Read from the "credits" fact the
    /// card took the 172 between the two formulas for a day's use and read red at 1,382 by Dec 24. Counted again from the
    /// kept bandwidth at both ends it is about 18 a day and green.
    /// </summary>
    [Fact]
    public void A_day_that_spans_a_change_in_how_credits_are_counted_reads_the_bandwidth_not_the_old_count()
    {
        var now = new DateTimeOffset(2026, 12, 18, 19, 0, 0, TimeSpan.Zero);
        var lastHour = Enumerable.Range(0, 25).Select(i => new ResourceMinute(now.AddHours(i - 24), i < 24
            ? new Dictionary<string, double?> { ["credits"] = 261 + 0.5 * i, ["deploys"] = 0, ["bandwidth_gb"] = 13.05 + 0.568 * i / 24 }
            : new Dictionary<string, double?> { ["credits"] = 433, ["deploys"] = 0, ["bandwidth_gb"] = 13.618 }, "test")).ToList();
        var values = new Dictionary<string, double?> { ["credits"] = 433 };
        var bucket = new ResourceBucket(now.AddHours(-1), 1, values, values, values, "test");
        var inputs = new ResourceCardInputs("24h", TimeSpan.FromHours(24), now, new PlanHistoryAvailability(true, "kept in the test"), lastHour, [bucket], [bucket],
            [new ResourceHour(now.AddHours(-1), "netlify:theyard-edge", null, ThisCycle(), [])], null);

        var grade = EdgeCredits.Of(inputs);

        Assert.Equal("good", grade.Tone);
        Assert.EndsWith("by Dec 24, 18 a day, deploys left out of the rate", grade.Pace, StringComparison.Ordinal);
    }

    private static Dictionary<string, string?> ThisCycle(string allowance = "1000") =>
        Netlify(allowance, "2026-11-24T00:00:00.000-08:00", "2026-12-24T00:00:00.000-08:00");

    /// <summary>
    /// The 12/18 fixture: about 425 credits counted of Netlify's 1,000 with web requests estimated, about 18 a day, about
    /// six days left, about 530 by the period's end. That is green; the typed 300 read it red at 89 per cent.
    /// </summary>
    [Fact]
    public void The_twelve_eighteen_reading_grades_green_against_netlifys_own_allowance()
    {
        var card = EdgeCard.View(Day(Friday, 407, 425, ThisCycle()), true, "theyard-edge", retires: null);
        var row = card.Rows.Single(r => r.Key == "credits");

        Assert.Equal(("good", "425 of 1,000"), (card.Dials[0].Tone, card.Dials[0].Absolute));
        Assert.Equal(("good", "425 of 1,000 this cycle"), (row.Tone, row.Answer));
        Assert.StartsWith("at the 7-day rate 52", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.EndsWith("by Dec 24, 18 a day, deploys left out of the rate", row.Detail[0].Text, StringComparison.Ordinal);
        Assert.Contains(row.Detail, d => d.Text.Contains("web requests estimated", StringComparison.Ordinal));
        Assert.Contains(row.Detail, d => d.Text.StartsWith("allowance 1,000 credits and period Nov 24 to Dec 24, read from Netlify", StringComparison.Ordinal));
        Assert.Equal("PERSONAL PLAN · 1000 CREDITS", card.Spec);
        Assert.DoesNotContain(card.Rows.Select(r => r.Tone).Concat(card.Dials.Select(d => d.Tone)), tone => tone is "warning" or "alarm");
    }

    /// <summary>The made-up bad day: 900 used on day 12 of 30 is heading far past the allowance, so it is red and names Steve's action.</summary>
    [Fact]
    public void Nine_hundred_used_on_day_twelve_of_thirty_is_red_and_names_the_action()
    {
        var now = new DateTimeOffset(2026, 12, 13, 0, 0, 0, TimeSpan.Zero);
        var card = EdgeCard.View(Day(now, 820, 900, Netlify("1000", "2026-12-01T00:00:00Z", "2026-12-31T00:00:00Z")), true, "theyard-edge", retires: null);
        var row = card.Rows.Single(r => r.Key == "credits");

        Assert.Equal(("alarm", "alarm"), (card.Dials[0].Tone, row.Tone));
        Assert.Contains(row.Detail, d => d.Text == "Needs Steve: a 500 credit pack ($5) or auto recharge, Netlify, Usage & billing");
    }

    [Theory]
    [InlineData(407, 425, "good")]
    [InlineData(770, 780, "warning")]
    [InlineData(700, 800, "alarm")]
    [InlineData(960, 960, "alarm")]
    public void The_credits_grade_reads_the_projection_to_the_period_end(double dayBefore, double newest, string tone)
    {
        // 780 gaining 10 a day with 5.5 days left heads to 835; 800 gaining 100 heads to 1,350; 960 with nothing more spent has under 5 % left with over 2 days to go.
        var grade = EdgeCredits.Of(Day(Friday, dayBefore, newest, ThisCycle()));

        Assert.Equal(tone, grade.Tone);
        Assert.Equal(tone is "good" ? null : tone, grade.Action is null ? null : tone);
    }

    [Fact]
    public void Not_read_means_not_judged_and_never_a_typed_allowance()
    {
        var noAllowance = ThisCycle();
        noAllowance.Remove(EdgeCredits.AllowanceFact);
        var noPeriod = ThisCycle();
        noPeriod.Remove(EdgeCredits.PeriodEndFact);

        var unread = EdgeCard.View(Day(Friday, 407, 425, noAllowance), true, "theyard-edge", retires: null);
        Assert.Equal(("info", "425", "allowance not read", (double?)null), (unread.Dials[0].Tone, unread.Dials[0].Big, unread.Dials[0].Absolute, unread.Dials[0].Percent));
        Assert.Equal("info", unread.Rows.Single(r => r.Key == "credits").Tone);
        Assert.Equal("PERSONAL PLAN · ALLOWANCE NOT READ", unread.Spec);
        Assert.Equal(("info", "period not read, so not judged"), (EdgeCredits.Of(Day(Friday, 407, 425, noPeriod)).Tone, EdgeCredits.Of(Day(Friday, 407, 425, noPeriod)).Pace));
        // Before the period's third day one busy night is most of the cycle, so it is not judged.
        var early = EdgeCredits.Of(Day(new DateTimeOffset(2026, 11, 25, 12, 0, 0, TimeSpan.Zero), 0, 300, ThisCycle()));
        Assert.Equal(("info", "too early in the period to project"), (early.Tone, early.Pace));
    }

    /// <summary>
    /// failure-log line 6744 (a false red shipped when a card's number and its detail read two sources): the dial, the row,
    /// the readout, the spec line, the spark and the chart read one count and one allowance. An allowance no constant
    /// could hold (1,234) shows on every part, so a part that read anything else fails here.
    /// </summary>
    [Fact]
    public void Every_part_reads_one_count_and_one_allowance()
    {
        var card = EdgeCard.View(Day(Friday, 407, 425, ThisCycle("1234")), true, "theyard-edge", retires: null);
        double share = Math.Round(100 * 425.0 / 1234, 2);

        Assert.Equal((share, "425 of 1,234"), (card.Dials[0].Percent, card.Dials[0].Absolute));
        Assert.Equal("425 of 1,234 this cycle", card.Rows.Single(r => r.Key == "credits").Answer);
        Assert.StartsWith("425 / 1234", card.Readout.Lines.Single(l => l.Label == "Credits").Value, StringComparison.Ordinal);
        Assert.EndsWith("1234 CREDITS", card.Spec, StringComparison.Ordinal);
        Assert.Equal(share, card.Sparks[0].Values[^1]);
        Assert.Equal(share, card.Chart.Series.Single(s => s.Name == "Credits").Points[^1].Value);
    }

    [Fact]
    public void A_certificate_inside_two_weeks_and_a_failed_deploy_are_each_a_warning()
    {
        var soon = Facts();
        soon["cert_expires"] = "2026-11-15T00:00:00Z";
        var failed = Facts();
        failed["deploys_failed"] = "1";

        Assert.Equal("warning", EdgeCard.View(Inputs([49], soon), true, "theyard-edge", new DateOnly(2026, 11, 20)).Rows.Single(r => r.Key == "through").Tone);
        Assert.Equal("good", EdgeCard.View(Inputs([49]), true, "theyard-edge", new DateOnly(2026, 11, 20)).Rows.Single(r => r.Key == "through").Tone);
        Assert.Equal("warning", EdgeCard.View(Inputs([49], failed), true, "theyard-edge", new DateOnly(2026, 11, 20)).Rows.Single(r => r.Key == "credits").Tone);
    }

    [Fact]
    public void Every_row_and_readout_line_names_its_source()
    {
        var card = EdgeCard.View(Inputs([49]), true, "theyard-edge", new DateOnly(2026, 11, 20));

        Assert.All(card.Rows, row => Assert.False(string.IsNullOrEmpty(row.Source), row.Key));
        Assert.All(card.Readout.Lines, line => Assert.False(string.IsNullOrEmpty(line.Source), line.Label));
    }
}
