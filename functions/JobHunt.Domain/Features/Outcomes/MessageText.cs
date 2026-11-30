using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// A message's words as the outcomes pass reads them: the new text only (the quoted history under the first "From:",
/// "On ... wrote:" or underscore rule cut off), quotes compared case-insensitively with whitespace and curly quotes made
/// plain, the Date header read as an instant, and a calendar part's start and method. The model's quote must be found in
/// the new text, so a word that only sits in an older message of the thread never counts.
/// </summary>
public static partial class MessageText
{
    /// <summary>The most of a message's new text a worklist line carries.</summary>
    public const int WorklistChars = 2000;

    /// <summary>The text before the first quoted-history marker.</summary>
    public static string New(string? text)
    {
        string value = text ?? string.Empty;
        var marker = History().Match(value);
        return (marker.Success ? value[..marker.Index] : value).Trim();
    }

    /// <summary>Text lower-cased with curly quotes and dashes made plain and every run of space one space.</summary>
    public static string Plain(string? text) =>
        Space().Replace((text ?? string.Empty).Replace('\u2019', '\'').Replace('\u2018', '\'').Replace('\u201C', '"').Replace('\u201D', '"')
            .Replace('\u2013', '-').Replace('\u2014', '-').Replace('\u00A0', ' ').ToLowerInvariant(), " ").Trim();

    /// <summary>True when the quote, made plain, sits in the text, made plain.</summary>
    public static bool Holds(string? text, string? quote) =>
        Plain(quote) is { Length: > 0 } q && Plain(text).Contains(q.Trim('"', '\'', '.', ' '), StringComparison.Ordinal);

    /// <summary>The number of words in a quote.</summary>
    public static int Words(string? quote) => Space().Split(Plain(quote)).Count(w => w.Length > 0);

    /// <summary>An RFC 5322 Date header as an instant, its trailing zone comment ignored; null when it does not read.</summary>
    public static DateTimeOffset? Date(string? header)
    {
        string value = Comment().Replace(header ?? string.Empty, string.Empty).Trim();
        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var at) ? at
            : DateTimeOffset.TryParseExact(value, ["ddd, d MMM yyyy HH:mm:ss zzz", "d MMM yyyy HH:mm:ss zzz", "ddd, d MMM yyyy HH:mm zzz"], CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var exact) ? exact
            : null;
    }

    /// <summary>
    /// A calendar part's METHOD and its first event's DTSTART as an instant: a UTC stamp, a stamp with its TZID read in
    /// that zone (Windows or IANA names), or a floating stamp left unread; folded lines are unfolded first.
    /// </summary>
    public static (DateTimeOffset? Start, string? Method) Calendar(string? ics)
    {
        string text = Fold().Replace(ics ?? string.Empty, string.Empty);
        string? method = MethodLine().Match(text) is { Success: true } m ? m.Groups[1].Value.Trim().ToUpperInvariant() : null;
        int vevent = text.IndexOf("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase);
        var start = StartLine().Match(vevent >= 0 ? text[vevent..] : text);
        if (!start.Success || !DateTime.TryParseExact(start.Groups["at"].Value, ["yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var wall))
        {
            return (null, method);
        }
        if (start.Groups["z"].Value == "Z")
        {
            return (new DateTimeOffset(wall, TimeSpan.Zero), method);
        }
        string zone = start.Groups["tz"].Value.Trim('"');
        if (zone.Length == 0)
        {
            return (null, method);
        }
        try
        {
            var info = TimeZoneInfo.FindSystemTimeZoneById(zone);
            return (new DateTimeOffset(wall, info.GetUtcOffset(wall)), method);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return (null, method);
        }
    }

    [GeneratedRegex(@"(?:^|\s)(?:From:\s|On\s[^\n]{4,200}?\swrote:|_{8,}|-{2,}\s*Original Message\s*-{2,})", RegexOptions.IgnoreCase)]
    private static partial Regex History();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    [GeneratedRegex(@"\([^)]*\)\s*$")]
    private static partial Regex Comment();

    [GeneratedRegex(@"\r?\n[ \t]")]
    private static partial Regex Fold();

    [GeneratedRegex(@"^METHOD:(.+)$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex MethodLine();

    [GeneratedRegex(@"^DTSTART(?:;[^:\r\n]*?TZID=(?<tz>""[^""]+""|[^;:\r\n]+))?[^:\r\n]*:(?<at>\d{8}T\d{4,6})(?<z>Z?)", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex StartLine();
}
