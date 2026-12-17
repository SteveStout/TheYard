using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>His ask as FIT-NUMBERS.md states it: the base salary and the hourly rate on a contract (null when none is read).</summary>
/// <param name="Salary">The base salary ask in whole dollars a year.</param>
/// <param name="Hourly">The contract ask in whole dollars an hour, or null.</param>
public sealed partial record PayAsk(int Salary, int? Hourly)
{
    /// <summary>FIT-NUMBERS.md on the share, the one place his numbers live.</summary>
    public const string File = "FIT-NUMBERS.md";

    /// <summary>
    /// The ask FIT-NUMBERS.md states: its table's `| ASK | 180000 |` row (else PayFloor.Pass, which test_fit_numbers.py
    /// holds equal to it) and its `| ASK_HOURLY | 100 |` row or `ASK_HOURLY: 100` line (else the W2 rate given, else none).
    /// </summary>
    /// <param name="numbers">FIT-NUMBERS.md's text.</param>
    /// <param name="w2">The W2 hourly figure standard-answers.md banks, the fallback for the hourly ask.</param>
    public static PayAsk Read(string numbers, int? w2 = null)
    {
        string text = numbers ?? string.Empty;
        int salary = Row().Match(text) is { Success: true } s && int.TryParse(s.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int a) ? a : Shared.Pay.PayFloor.Pass;
        int? hourly = HourlyRow().Match(text) is { Success: true } h && int.TryParse(h.Groups["n"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int b) ? b : w2;
        return new PayAsk(salary, hourly);
    }

    [GeneratedRegex(@"^\|\s*ASK\s*\|\s*(?<n>\d{5,7})\s*\|", RegexOptions.Multiline)]
    private static partial Regex Row();

    [GeneratedRegex(@"^(?:\|\s*ASK_HOURLY\s*\||\s*ASK_HOURLY\s*:)\s*(?<n>\d{2,3})\b", RegexOptions.Multiline)]
    private static partial Regex HourlyRow();
}

/// <summary>
/// The class B check of LOWBALL-v1, the drafter classifying and code checking: the quote is in the message, their figure is
/// in the quote as they wrote it, code parses it (never the drafter's arithmetic), its top is under his ask for its unit,
/// and no pay the quote states reaches the ask. A stated top at or above the ask is never a below-range reply.
/// </summary>
public static partial class LowballRules
{
    /// <summary>The most below-range replies a Central day, across email and LinkedIn.</summary>
    public const int Most = 8;

    /// <summary>The pay figures of a sentence, each with its top in whole dollars and whether it is hourly; one whose unit cannot be told is left out.</summary>
    /// <param name="sentence">The sentence.</param>
    public static IReadOnlyList<(int Top, bool Hourly)> Figures(string sentence)
    {
        var found = new List<(int, bool)>();
        string s = sentence ?? string.Empty;
        bool hourWords = HourWord().IsMatch(s);
        foreach (Match m in Figure().Matches(s))
        {
            bool k = m.Groups["ak"].Success || m.Groups["bk"].Success;
            decimal a = Amount(m.Groups["a"].Value, m.Groups["ak"].Success || (m.Groups["bk"].Success && !m.Groups["ak"].Success && Amount(m.Groups["a"].Value, false) < 1000));
            decimal b = m.Groups["b"].Success ? Amount(m.Groups["b"].Value, m.Groups["bk"].Success) : 0;
            decimal top = Math.Max(a, b);
            string unit = m.Groups["unit"].Value;
            bool dollar = m.Groups["d"].Success;
            if (top >= 1_000_000 && !dollar && !k && unit.Trim().Length == 0)
            {
                continue;  // a phone number or a requisition's, never pay
            }
            bool? hourly = HourWord().IsMatch(unit) ? true
                : unit.Trim().Length > 0 || k || top >= 20_000 ? false
                : dollar && top is > 0 and <= 500 && hourWords ? true
                : null;
            if (hourly is { } h && top > 0 && (dollar || k || unit.Trim().Length > 0 || top >= 20_000))
            {
                found.Add(((int)Math.Min(Math.Round(top), int.MaxValue), h));
            }
        }
        return found;
    }

    /// <summary>The top of their figure, or null when it holds no one pay figure.</summary>
    /// <param name="figure">The figure as the sender wrote it.</param>
    /// <param name="quote">The sentence it came from, which can carry the unit ("$60 to $62 ... hourly").</param>
    public static (int Top, bool Hourly)? Top(string figure, string quote = "")
    {
        var pay = Figures(figure);
        string q = quote ?? string.Empty;
        if (pay.Count == 0 && HourWord().IsMatch(q))
        {
            pay = [.. Figures($"{figure} an hour")];
        }
        return pay.Count == 0 || pay.Select(p => p.Hourly).Distinct().Count() > 1 ? null : (pay.Max(p => p.Top), pay[0].Hourly);
    }

    /// <summary>Whether a message states pay and every figure in it is under his ask: the pass's cue to read an unknown sender's mail for a below-range reply.</summary>
    /// <param name="text">The message's subject and text.</param>
    /// <param name="ask">His ask.</param>
    public static bool BelowAsk(string text, PayAsk ask)
    {
        var pay = Figures(text);
        return pay.Count > 0 && pay.All(p => Under(p, ask));
    }

    /// <summary>Why a request is not class B, or null when it is.</summary>
    /// <param name="request">The drafter's request.</param>
    /// <param name="text">The message's text (for LinkedIn, the thread the item saved).</param>
    /// <param name="ask">His ask.</param>
    public static string? Below(DeclineRequest request, string text, PayAsk ask)
    {
        string figure = (request.Figure ?? string.Empty).Trim();
        if (!DeclineRules.Quoted(request.Quote, text))
        {
            return "class B: the quote is not in the message";
        }
        if (figure.Length == 0 || !request.Quote.Contains(figure, StringComparison.OrdinalIgnoreCase))
        {
            return "class B: the figure is not in the quote as written";
        }
        if (Top(figure, request.Quote) is not { } top)
        {
            return "class B: no one pay figure in the figure";
        }
        if (top.Hourly && ask.Hourly is null)
        {
            return "class B: no hourly ask is read";
        }
        if (!Under(top, ask) || Figures(request.Quote).Any(p => !Under(p, ask)))
        {
            return "class B: the stated pay is not under the ask";
        }
        if (Lowball.InPerson(request) && (!DeclineRules.Quoted(request.Onsite, text) || !Onsite().IsMatch(request.Onsite)))
        {
            return "class B: the in-person sentence is not in the message";
        }
        return null;
    }

    /// <summary>
    /// The request as the text may say it: a client the message does not name, or one no plain company name, left out, so the
    /// text names the role; and a figure shouted in capitals ("$42 PER HOUR ON W2") with its small words in lower case.
    /// </summary>
    /// <param name="request">The drafter's request.</param>
    /// <param name="text">The message's text.</param>
    public static DeclineRequest Named(DeclineRequest request, string text) =>
        request.Client.Trim() is { Length: > 0 } client && ((text ?? string.Empty).Contains(client, StringComparison.OrdinalIgnoreCase) && ClientShape().IsMatch(client))
            ? Quiet(request) : Quiet(request) with { Client = "" };

    private static DeclineRequest Quiet(DeclineRequest request) => request with { Figure = Shouted().Replace(request.Figure ?? string.Empty, m => m.Value.ToLowerInvariant()) };

    private static bool Under((int Top, bool Hourly) pay, PayAsk ask) => pay.Hourly ? ask.Hourly is { } h && pay.Top < h : pay.Top < ask.Salary;

    private static decimal Amount(string digits, bool thousands) =>
        decimal.TryParse(digits.Replace(",", "", StringComparison.Ordinal), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal d) ? Math.Min(d, int.MaxValue) * (thousands ? 1000 : 1) : 0;

    [GeneratedRegex(@"(?<![\w$.,])(?<d>\$\s?)?(?<a>\d{1,3}(?:,\d{3})+|\d+(?:\.\d+)?)(?:\s*(?<ak>[kK])\b)?(?:\s*(?:-|to|\u2013)\s*\$?\s?(?<b>\d{1,3}(?:,\d{3})+|\d+(?:\.\d+)?)(?:\s*(?<bk>[kK])\b)?)?(?<unit>\s*(?:/\s*(?:hr|hour|h)\b|per\s+hour|an\s+hour|an\s+hr|hourly|/\s*(?:yr|year)\b|per\s+year|a\s+year|annually|annual))?(?!\s*%)", RegexOptions.IgnoreCase)]
    private static partial Regex Figure();

    /// <summary>The small words of a pay figure, in capitals.</summary>
    [GeneratedRegex(@"\b(?:PER|HOUR|HOURLY|HR|ON|OR|TO|AN|YEAR|ANNUALLY|AND)\b")]
    private static partial Regex Shouted();

    /// <summary>A company as a sender writes it: letters, digits and a few joining marks, up to sixty characters.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 .&/,'\-]{1,59}$")]
    private static partial Regex ClientShape();

    [GeneratedRegex(@"\b(?:hr|hour|hourly)\b", RegexOptions.IgnoreCase)]
    private static partial Regex HourWord();

    [GeneratedRegex(@"\b(?:on[- ]?site|in[- ]office|in the office|in[- ]person|hybrid|days? (?:a|per) (?:week|month))\b", RegexOptions.IgnoreCase)]
    private static partial Regex Onsite();
}
