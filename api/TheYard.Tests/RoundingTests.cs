using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// .NET 11 rounds a double's stored binary fraction exactly where .NET 10 rounded the number it prints as, and its cast
/// to decimal changed the same way: 2.675 to cents is 2.68 on 10 and 2.67 on 11 (ADR: Moving to .NET 11 in four ships,
/// G6). Only short decimals ending in 5 move, and money, a price times a count and a percent of two counts are made of
/// them, so those call sites round through PrintedNumber, which gives the printed number's answer on every runtime.
/// Every value below is one that moved when it was measured; whole numbers, which nothing here changed, are held too,
/// because the auction's windows are rounded that way.
/// </summary>
public sealed class RoundingTests
{
    // #region printed
    [Theory]
    [InlineData(405.45, 1, MidpointRounding.AwayFromZero, 405.5)]
    [InlineData(2.675, 2, MidpointRounding.AwayFromZero, 2.68)]
    [InlineData(3.335, 2, MidpointRounding.AwayFromZero, 3.34)]
    [InlineData(0.145, 2, MidpointRounding.AwayFromZero, 0.15)]
    [InlineData(1.005, 2, MidpointRounding.AwayFromZero, 1.01)]
    [InlineData(24.645, 2, MidpointRounding.AwayFromZero, 24.65)]
    [InlineData(0.30155, 4, MidpointRounding.ToEven, 0.3016)]
    [InlineData(9.4515, 3, MidpointRounding.ToEven, 9.452)]
    [InlineData(4.555, 2, MidpointRounding.ToEven, 4.56)]
    [InlineData(0.15, 1, MidpointRounding.ToEven, 0.2)]
    [InlineData(0.35, 1, MidpointRounding.ToEven, 0.4)]
    [InlineData(0.05, 1, MidpointRounding.ToEven, 0.0)]
    [InlineData(-2.675, 2, MidpointRounding.AwayFromZero, -2.68)]
    public void A_short_decimal_rounds_as_it_prints(double value, int digits, MidpointRounding mode, double expected)
    {
        Assert.Equal(expected, PrintedNumber.Round(value, digits, mode));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1e30)]
    public void A_value_no_decimal_holds_is_rounded_as_a_double(double value)
    {
        Assert.Equal(Math.Round(value, 2), PrintedNumber.Round(value, 2));
    }
    // #endregion printed

    // #region sites
    [Fact]
    public void Money_rounds_cents_as_they_print()
    {
        Assert.Equal(2.68, CostView.Money(2.675));
        Assert.Equal(0.15, CostView.Money(0.145));
        Assert.Equal(1.01, CostView.Money(1.005));
    }

    [Fact]
    public void A_price_past_the_free_grant_rounds_as_it_prints()
    {
        // 26.75 units past the grant at ten cents: 2.675 dollars, which .NET 11 alone would show as 2.67.
        Assert.Equal(2.68, CostGrade.PastFree(126.75, 100, 0.1));
    }

    [Theory]
    [InlineData(2000, 3, 0.2)]
    [InlineData(2000, 7, 0.4)]
    [InlineData(40, 39, 97.5)]
    public void A_percent_of_two_counts_rounds_as_it_prints(int due, int onTime, double expected)
    {
        Assert.Equal(expected, new SlotTally(due, onTime, 0, due - onTime).OnTimePercent);
    }

    /// <summary>
    /// The sites whose input is a short decimal, each held to the helper by its own expression, so a later edit that
    /// goes back to Math.Round is caught here rather than on the Admin tab the day the runtime moves.
    /// </summary>
    [Theory]
    [InlineData("api/TheYard.Api/Shared/CostReadings/CostReport.cs", "PrintedNumber.Round(value, 2, MidpointRounding.AwayFromZero)")]
    [InlineData("api/TheYard.Api/Shared/CostReadings/Costs.cs", "PrintedNumber.Round(group.Sum(day => day.Cost), 4)")]
    [InlineData("api/TheYard.Api/Shared/CostReadings/Costs.cs", "PrintedNumber.Round(group.Sum(row => row.Cost), 4)")]
    [InlineData("api/TheYard.Api/Shared/CostReadings/PlanCost.cs", "PrintedNumber.Round(mine.Sum(day => day.Cost), 2)")]
    [InlineData("api/TheYard.Api/Features/Admin/Cloud/NetlifyEdge.cs", "PrintedNumber.Round(count * CreditsPerDeploy")]
    [InlineData("api/TheYard.Api/Features/Admin/Cloud/NetlifyEdge.cs", "PrintedNumber.Round(100.0 * hits / asked, 1)")]
    [InlineData("api/TheYard.Api/Features/Admin/Cloud/NetlifyEdge.cs", "PrintedNumber.Round(100.0 * hits / scored.Count, 1)")]
    [InlineData("api/TheYard.Api/Features/Admin/Cloud/MailCard.cs", "PrintedNumber.Round(100 * ((bounced ?? 0) + (failed ?? 0)) / outcomes, 2)")]
    [InlineData("api/TheYard.Api/Features/Admin/Cloud/PickerCard.cs", "PrintedNumber.Round(100 * (boards.Value - a) / boards.Value, 1)")]
    [InlineData("api/TheYard.Api/Features/Admin/Cloud/InsightsSource.cs", "PrintedNumber.Round(100 * k / seen.Value, 1)")]
    [InlineData("api/TheYard.Api/Shared/PlanReadings/PlanRows.cs", "PrintedNumber.Round(100.0 * up / hours.Count, 2)")]
    [InlineData("api/TheYard.Domain/Features/Admin/NightlySlots.cs", "Math.Round(1000.0 * OnTime / Due) / 10")]
    [InlineData("api/TheYard.Api/Features/Admin/Cloud/CostGrade.cs", "PrintedNumber.Round(Math.Max(0, use - free) * dollarsEach, 2)")]
    public void Every_site_that_rounds_a_short_decimal_rounds_it_as_printed(string file, string expression)
    {
        Assert.Contains(expression, File.ReadAllText(Path.Combine(Repo.Root(), file)), StringComparison.Ordinal);
    }
    // #endregion sites

    // #region whole
    [Theory]
    [InlineData(2.5, 2.0, 3.0)]
    [InlineData(3.5, 4.0, 4.0)]
    [InlineData(-2.5, -2.0, -3.0)]
    [InlineData(1_796_136_000_000.5, 1_796_136_000_000.0, 1_796_136_000_001.0)]
    public void Whole_numbers_round_the_same_on_every_runtime(double value, double toEven, double awayFromZero)
    {
        // Measured: 0 of 300,000 whole-number roundings moved between 10.0.15 and 11.0.0. AuctionSchedule rounds the
        // window's end and length this way, so the schedule every visitor sees cannot move with the runtime.
        Assert.Equal(toEven, Math.Round(value));
        Assert.Equal(awayFromZero, Math.Round(value, MidpointRounding.AwayFromZero));
    }
    // #endregion whole
}
