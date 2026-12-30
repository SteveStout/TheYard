using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Jobs;

/// <summary>
/// The band a posting writes in its own text, for a posting whose board published none in its pay fields: every dollar
/// range in the text ("$180,000 - $215,000", "$185K to $240K", one range a pay zone), read as the lowest low and the
/// highest top, each a year from $50,000 to $999,999. A lone figure (a bonus, a company's size) is not a band, and a
/// range under $50,000 (an hourly rate) is not a year. The night's picker reads it for a Senior row the level gate would
/// otherwise fail as "senior, no band" (JobsGates.WithText).
/// </summary>
public static partial class PostingBand
{
    /// <summary>The text's band as its low and top, or null when it writes no dollar range a year.</summary>
    /// <param name="text">The posting's text.</param>
    public static (int Min, int Max)? FromText(string? text)
    {
        (int Min, int Max)? band = null;
        foreach (Match m in Range().Matches(text ?? string.Empty))
        {
            if (Dollars(m.Groups["a"].Value, m.Groups["ak"].Success || m.Groups["bk"].Success) is not { } low
                || Dollars(m.Groups["b"].Value, m.Groups["bk"].Success) is not { } top || top < low)
            {
                continue;
            }
            band = band is { } held ? (Math.Min(held.Min, low), Math.Max(held.Max, top)) : (low, top);
        }
        return band;
    }

    private static int? Dollars(string figure, bool thousands)
    {
        decimal value = decimal.Parse(figure.Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        int dollars = (int)(thousands && value < 1000 ? value * 1000 : value);
        return dollars is >= 50_000 and < 1_000_000 ? dollars : null;
    }

    [GeneratedRegex(@"\$\s?(?<a>\d{2,3}(?:,\d{3})+|\d{5,6}|\d{2,3}(?:\.\d+)?)(?<ak>\s?[kK]\b)?\s*(?:USD\s*)?(?:-|\u2013|\u2014|to)\s*(?:USD\s*)?\$\s?(?<b>\d{2,3}(?:,\d{3})+|\d{5,6}|\d{2,3}(?:\.\d+)?)(?<bk>\s?[kK]\b)?")]
    private static partial Regex Range();
}
