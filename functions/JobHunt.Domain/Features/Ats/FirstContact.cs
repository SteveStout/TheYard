using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>
/// The reply screen's check 3, what code can read of a first contact (CONVENTIONS.md, the red flag line's F flags, and
/// the gig-work patterns of 11/30), one point each: F1 a personal mail address on a message whose subject or signature
/// names a firm; F2 Gmail filed it in Spam; F5 an identity detail, a fee, a resume rewrite or a "benchmark" asked for
/// with no role or requisition named; G1 gig work (an AI trainer, data annotation or labeling, voice recording, an hourly
/// figure under 30 dollars, a referral-code link); G2 the same subject from the same company three or more times in 14
/// days. Two points screen the message; F2 counts one, so F2 with any other is two.
/// </summary>
public static partial class FirstContact
{
    /// <summary>The hourly figure gig work sits under.</summary>
    public const int HourlyFloor = 30;

    /// <summary>A blast: this many copies of one subject from one company in <see cref="BlastDays"/>, this one counted.</summary>
    public const int BlastCopies = 3;

    /// <summary>The window a blast is counted in.</summary>
    public const int BlastDays = 14;

    /// <summary>The lines from the end of a message read as its signature.</summary>
    public const int SignatureLines = 10;

    /// <summary>The flags a message raises, each code once, in check order.</summary>
    /// <param name="m">The message.</param>
    /// <param name="seen">The first contacts judged before it.</param>
    public static IReadOnlyList<string> Flags(ScreenMessage m, IReadOnlyList<SeenContact> seen)
    {
        var flags = new List<string>();
        string text = m.Text ?? string.Empty;
        string all = $"{m.Subject}\n{text}";
        if (PersonalDomains.All.Contains(CompanyKey.Of(m.Address)) && (Firm().IsMatch(m.Subject ?? string.Empty) || Firm().IsMatch(Signature(text))))
        {
            flags.Add("F1");
        }
        if (m.Labels.Contains("SPAM", StringComparer.Ordinal))
        {
            flags.Add("F2");
        }
        if (Ask().IsMatch(all) && !Role().IsMatch(all))
        {
            flags.Add("F5");
        }
        if (Gig().IsMatch(all) || Hourly(all) is < HourlyFloor)
        {
            flags.Add("G1");
        }
        var me = Seen(m);
        if (seen.Count(s => s.Key == me.Key && s.Subject == me.Subject && (m.At - s.At).TotalDays is >= 0 and <= BlastDays && s.At < m.At) + 1 >= BlastCopies)
        {
            flags.Add("G2");
        }
        return flags;
    }

    /// <summary>The points the flags count: one each.</summary>
    /// <param name="flags">The flags.</param>
    public static int Points(IReadOnlyList<string> flags) => flags.Count;

    /// <summary>The message as the blast count keeps it: by work domain, a relay's message by the person, any other by the address.</summary>
    /// <param name="m">The message.</param>
    public static SeenContact Seen(ScreenMessage m)
    {
        string address = m.Address.Trim().ToLowerInvariant();
        string key = ReplyScreen.WorkKey(address);
        key = key.Length > 0 ? key : ReplyScreen.Relay(address) ? $"{address} {m.Name.Trim().ToLowerInvariant()}" : address;
        return new SeenContact(m.At, key, Space().Replace(Prefix().Replace((m.Subject ?? string.Empty).Trim(), string.Empty), " ").Trim().ToLowerInvariant());
    }

    /// <summary>The seen file's lines as contacts: time (round-trip), key, subject; a line that does not read is no contact.</summary>
    /// <param name="text">The file's text.</param>
    public static IReadOnlyList<SeenContact> ReadSeen(string text) =>
        [.. (text ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r').Split('\t'))
            .Where(c => c.Length >= 3 && DateTimeOffset.TryParse(c[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            .Select(c => new SeenContact(DateTimeOffset.Parse(c[0], CultureInfo.InvariantCulture), c[1], c[2]))];

    /// <summary>One line of the seen file.</summary>
    /// <param name="s">The contact.</param>
    public static string SeenLine(SeenContact s) => $"{s.At:O}\t{s.Key}\t{s.Subject.Replace('\t', ' ')}\n";

    /// <summary>The highest hourly figure a message names, or null when it names none.</summary>
    /// <param name="text">The subject and text.</param>
    public static decimal? Hourly(string text)
    {
        var figures = PerHour().Matches(text ?? string.Empty).SelectMany(m => new[] { m.Groups["a"], m.Groups["b"] })
            .Where(g => g.Success && g.Value.Length > 0).Select(g => decimal.Parse(g.Value, CultureInfo.InvariantCulture)).ToList();
        return figures.Count == 0 ? null : figures.Max();
    }

    private static string Signature(string text) =>
        string.Join("\n", text.Replace("\r", "", StringComparison.Ordinal).Split('\n').Where(l => l.Trim().Length > 0).TakeLast(SignatureLines));

    [GeneratedRegex(@"\b(inc|llc|ltd|corp|corporation|staffing|solutions|technologies|consulting|consultants|group|partners|recruiting|recruitment|talent|agency|associates|systems|labs)\b\.?|\bwww\.[a-z0-9-]+\.[a-z]{2,}", RegexOptions.IgnoreCase)]
    private static partial Regex Firm();

    [GeneratedRegex(@"social security|\bSSN\b|last (4|four)( digits)? of (your |the )?(ssn|social)|date of birth|\bDOB\b|driver'?s licen[cs]e|\bpassport\b|\bID\.me\b|identity (check|verification)|verify your identity|(application|registration|processing|onboarding|training|placement) fee|pay (a|the) fee|resume (rewrite|rewriting)|rewrite your resume|\bbenchmark", RegexOptions.IgnoreCase)]
    private static partial Regex Ask();

    [GeneratedRegex(@"\b(engineer|developer|architect|programmer|manager|director|analyst|requisition|job (id|code|number)|req\s*#?\s*\d)", RegexOptions.IgnoreCase)]
    private static partial Regex Role();

    [GeneratedRegex(@"\bAI trainers?\b|data annotat|data label|voice recording|referral (code|link)|[?&](ref|referral|invite|referralCode)=", RegexOptions.IgnoreCase)]
    private static partial Regex Gig();

    [GeneratedRegex(@"\$\s?(?<a>\d{1,3}(\.\d{1,2})?)(\s*(-|to)\s*\$?\s?(?<b>\d{1,3}(\.\d{1,2})?))?\s*(/\s*|per\s+|an\s+|a\s+)(hr|hour)\b|(?<a>\d{1,3})(\s*(-|to)\s*(?<b>\d{1,3}))?\s+dollars\s+(an|per|a)\s+hour", RegexOptions.IgnoreCase)]
    private static partial Regex PerHour();

    [GeneratedRegex(@"^((re|fwd?)\s*:\s*)+", RegexOptions.IgnoreCase)]
    private static partial Regex Prefix();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
}
