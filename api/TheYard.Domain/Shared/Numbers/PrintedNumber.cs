using System.Globalization;

// Rounding the number a person reads, not the binary fraction under it (ADR: Moving to .NET 11 in four ships, G6). A
// double cannot hold 2.675 or 405.45; it holds the nearest binary fraction, a hair below. .NET 10's Math.Round(x, digits)
// scaled first and so rounded those as a person would (2.68, 405.5); .NET 11 rounds the stored fraction exactly (2.67,
// 405.4), and the cast to decimal changed with it, so going through (decimal)x keeps neither answer. Measured
// over 400,000 values: no random value moved, and 13,095 of 200,000 short decimals ending in 5 did. Money, a price
// times a count and a percent of two counts are exactly those short decimals. This rounds the shortest text that reads
// back as the same double, which is what the page prints, so the answer is the one a person expects and the same on
// every runtime: 800,000 results bit for bit identical on 10.0.15 and 11.0.0.
namespace TheYard.Domain.Shared.Numbers;

// #region printed-number
/// <summary>Rounds a double as the number it prints as, the same on every .NET runtime.</summary>
public static class PrintedNumber
{
    /// <summary>
    /// The value rounded to <paramref name="digits"/> places as its printed form would round: 2.675 to cents is 2.68,
    /// 405.45 to one place is 405.5 away from zero. A value no decimal can hold (past about 7.9e28, or not finite) is
    /// rounded as a double, where no short decimal exists to disagree with.
    /// </summary>
    /// <param name="value">The number to round.</param>
    /// <param name="digits">How many places after the point to keep.</param>
    /// <param name="mode">Which way a value exactly half way goes; Math.Round's own default when not given.</param>
    public static double Round(double value, int digits, MidpointRounding mode = MidpointRounding.ToEven)
    {
        if (!double.IsFinite(value))
        {
            return value;
        }
        return decimal.TryParse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal printed)
            ? (double)Math.Round(printed, digits, mode)
            : Math.Round(value, digits, mode);
    }
}
// #endregion printed-number
