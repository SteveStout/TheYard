using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Jobs;

/// <summary>
/// The band a posting writes in its own text, for a posting whose board published none in its pay fields: every dollar
/// range in the text ("$180,000 - $215,000", "$185K to $240K", one range a pay zone), read as the lowest low and the
/// highest top, each a year from $50,000 to $999,999. A lone figure (a bonus, a company's size) is not a band, a
/// range under $50,000 (an hourly rate) is not a year, a range written in another currency (CA$, CAD, EUR and the like)
/// is not dollars, and a range whose own sentence names equity, stock, a bonus or a commission before it is not the
/// salary. The night's picker reads it for a Senior row the level gate would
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
            string before = Sentence(text![..m.Index]);
            if (Foreign().IsMatch(before) || ForeignAfter().IsMatch(text[(m.Index + m.Length)..]) || NotSalary().IsMatch(before)
                || Dollars(m.Groups["a"].Value, m.Groups["ak"].Success || m.Groups["bk"].Success) is not { } low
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
        if (!decimal.TryParse(figure.Replace(",", string.Empty, StringComparison.Ordinal), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value))
        {
            return null;
        }
        decimal dollars = thousands && value < 1000 ? value * 1000 : value;
        return dollars is >= 50_000 and < 1_000_000 ? (int)dollars : null;
    }

    private static string Sentence(string before)
    {
        string near = before.Length > 120 ? before[^120..] : before;
        int stop = Math.Max(near.LastIndexOf(". ", StringComparison.Ordinal), near.LastIndexOf('\n'));
        return stop < 0 ? near : near[(stop + 1)..];
    }

    [GeneratedRegex(@"(?:\b(?!US$)[A-Z]{1,3}|[\u00a3\u20ac])$")]
    private static partial Regex Foreign();

    [GeneratedRegex(@"^\s*(?!USD\b)(?:CAD|AUD|NZD|EUR|GBP|CHF|SGD|HKD|MXN|INR|JPY|BRL|SEK|NOK|DKK|PLN|ILS)\b")]
    private static partial Regex ForeignAfter();

    [GeneratedRegex(@"\b(?:equity|stock|RSUs?|options?|bonus(?:es)?|commissions?|OTE|on[- ]target|sign[- ]on|relocation)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NotSalary();

    [GeneratedRegex(@"\$\s?(?<a>\d{2,3}(?:,\d{3})+(?:\.\d{2})?|\d{5,6}(?:\.\d{2})?|\d{2,3}(?:\.\d+)?)(?!,?\d|\.\d)(?<ak>\s?[kK]\b)?\s*(?:USD\s*)?(?:-|\u2013|\u2014|to)\s*(?:USD\s*|US(?=\$))?\$\s?(?<b>\d{2,3}(?:,\d{3})+(?:\.\d{2})?|\d{5,6}(?:\.\d{2})?|\d{2,3}(?:\.\d+)?)(?!,?\d|\.\d)(?<bk>\s?[kK]\b)?")]
    private static partial Regex Range();
}
