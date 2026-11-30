using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// One line a model wrote into outcomes/inbox/ for one opportunity: the key parts it read, the Counts it links, the
/// stage, the outcome, the reasons with their quotes and evidence, the message or Count that states the booked call and
/// the one that ended it, and what the blind second pass said. It carries no time, no confidence and no inferred reason:
/// code sets those (OutcomeAdmission).
/// </summary>
public sealed record OutcomeLine
{
    /// <summary>The opportunity's key as the worklist gave it.</summary>
    [JsonPropertyName("key")] public string Key { get; init; } = "";

    /// <summary>The employer as the model read it.</summary>
    [JsonPropertyName("company")] public string? Company { get; init; }

    /// <summary>The agency, when there is one.</summary>
    [JsonPropertyName("agency")] public string? Agency { get; init; }

    /// <summary>The role.</summary>
    [JsonPropertyName("role")] public string? Role { get; init; }

    /// <summary>The requisition id.</summary>
    [JsonPropertyName("req")] public string? Req { get; init; }

    /// <summary>The tracker Counts that belong to this opportunity.</summary>
    [JsonPropertyName("counts")] public IReadOnlyList<int> Counts { get; init; } = [];

    /// <summary>The furthest stage reached, a Stage code.</summary>
    [JsonPropertyName("stage")] public string? Stage { get; init; }

    /// <summary>How it ended, an OutcomeType code.</summary>
    [JsonPropertyName("outcome")] public string? Outcome { get; init; }

    /// <summary>The stated reasons.</summary>
    [JsonPropertyName("reasons")] public IReadOnlyList<OutcomeLineReason> Reasons { get; init; } = [];

    /// <summary>For a pull: the Gmail id or Count that states the booked call.</summary>
    [JsonPropertyName("booked_evidence")] public string? BookedEvidence { get; init; }

    /// <summary>For a pull: the Gmail id or Count of the message that ended it.</summary>
    [JsonPropertyName("pull_evidence")] public string? PullEvidence { get; init; }

    /// <summary>The blind second pass: agree, disagree or unsure; null when it was not asked.</summary>
    [JsonPropertyName("second_pass")] public string? SecondPass { get; init; }

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, NumberHandling = JsonNumberHandling.AllowReadingFromString };

    /// <summary>The line read from JSON, or null with why when it does not read.</summary>
    public static (OutcomeLine? Line, string? Why) Parse(string json)
    {
        try
        {
            var line = JsonSerializer.Deserialize<OutcomeLine>(json, Options);
            return line is null || line.Key.Length == 0 ? (null, "no key") : (line, null);
        }
        catch (JsonException ex)
        {
            return (null, "not JSON: " + (ex.Message.Length > 120 ? ex.Message[..120] : ex.Message));
        }
    }

    /// <summary>The line as one JSON line, the way the inbox file holds it.</summary>
    public string Json() => JsonSerializer.Serialize(this, Options);
}

/// <summary>One stated reason in a model's line.</summary>
public sealed record OutcomeLineReason
{
    /// <summary>A ReasonType code.</summary>
    [JsonPropertyName("code")] public string Code { get; init; } = "";

    /// <summary>Them or Steve.</summary>
    [JsonPropertyName("stated_by")] public string StatedBy { get; init; } = "";

    /// <summary>The speaker's words, copied.</summary>
    [JsonPropertyName("quote")] public string Quote { get; init; } = "";

    /// <summary>The Gmail id or the tracker Count the quote is in.</summary>
    [JsonPropertyName("evidence")] public string Evidence { get; init; } = "";

    /// <summary>gmail for a Gmail id, tracker for a Count.</summary>
    public string Kind => Regex.IsMatch(Evidence, @"^\d{1,7}$") ? "tracker" : "gmail";
}

/// <summary>What code read itself of one Gmail message the line names, never the worklist's copy.</summary>
/// <param name="Id">The message id.</param>
/// <param name="ThreadId">Its thread.</param>
/// <param name="From">The sender's address, lower case.</param>
/// <param name="Sent">The Date header as an instant, or the time Gmail received it.</param>
/// <param name="NewText">The text above the quoted history.</param>
/// <param name="CalendarStart">The DTSTART of a calendar part, when it has one.</param>
/// <param name="CalendarMethod">That part's METHOD, when it has one.</param>
public sealed record MessageFacts(string Id, string ThreadId, string From, DateTimeOffset Sent, string NewText, DateTimeOffset? CalendarStart, string? CalendarMethod);

/// <summary>Times a lane wrote into a tracker row, read as Central and only from the row's own text.</summary>
public static partial class TrackerTime
{
    /// <summary>The first date with a clock time the text writes ("Tue 12/1 11:30 AM CST", "1:50 PM CST 11/30"), as an instant; null for none.</summary>
    public static DateTimeOffset? DateAndTime(string? text, DateOnly rowDay)
    {
        string value = text ?? string.Empty;
        if (DayThenTime().Match(value) is { Success: true } a)
        {
            return At(rowDay, a.Groups["mo"].Value, a.Groups["d"].Value, a.Groups["y"].Value, a.Groups["h"].Value, a.Groups["mi"].Value, a.Groups["ap"].Value);
        }
        if (TimeThenDay().Match(value) is { Success: true } b)
        {
            return At(rowDay, b.Groups["mo"].Value, b.Groups["d"].Value, b.Groups["y"].Value, b.Groups["h"].Value, b.Groups["mi"].Value, b.Groups["ap"].Value);
        }
        return null;
    }

    /// <summary>The first clock time with a Central zone word on the row's own day ("1:50 PM CST"), or a date and time; null for none.</summary>
    public static DateTimeOffset? OnDay(string? text, DateOnly rowDay) =>
        DateAndTime(text, rowDay)
        ?? (TimeOnlyCentral().Match(text ?? string.Empty) is { Success: true } t
            ? At(rowDay, rowDay.Month.ToString(CultureInfo.InvariantCulture), rowDay.Day.ToString(CultureInfo.InvariantCulture), rowDay.Year.ToString(CultureInfo.InvariantCulture), t.Groups["h"].Value, t.Groups["mi"].Value, t.Groups["ap"].Value)
            : null);

    private static DateTimeOffset? At(DateOnly rowDay, string month, string day, string year, string hour, string minute, string half)
    {
        int mo = int.Parse(month, CultureInfo.InvariantCulture), d = int.Parse(day, CultureInfo.InvariantCulture);
        int y = year.Length == 4 ? int.Parse(year, CultureInfo.InvariantCulture) : rowDay.Year + (mo < rowDay.Month - 6 ? 1 : 0);
        int h = int.Parse(hour, CultureInfo.InvariantCulture) % 12 + (half.Equals("PM", StringComparison.OrdinalIgnoreCase) ? 12 : 0);
        if (mo is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(y, mo))
        {
            return null;
        }
        return OutcomeClock.AtCentral(new DateTime(y, mo, d, h, int.Parse(minute, CultureInfo.InvariantCulture), 0));
    }

    [GeneratedRegex(@"\b(?<mo>\d{1,2})/(?<d>\d{1,2})(?:/(?<y>\d{4}))?,?\s+(?:at\s+)?(?<h>\d{1,2}):(?<mi>\d{2})\s*(?<ap>AM|PM)\b", RegexOptions.IgnoreCase)]
    private static partial Regex DayThenTime();

    [GeneratedRegex(@"\b(?<h>\d{1,2}):(?<mi>\d{2})\s*(?<ap>AM|PM)\s*(?:CST|CDT|Central)?,?\s+(?:on\s+)?(?:\w{3}\s+)?(?<mo>\d{1,2})/(?<d>\d{1,2})(?:/(?<y>\d{4}))?\b", RegexOptions.IgnoreCase)]
    private static partial Regex TimeThenDay();

    [GeneratedRegex(@"\b(?<h>\d{1,2}):(?<mi>\d{2})\s*(?<ap>AM|PM)\s*(?:CST|CDT|Central)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TimeOnlyCentral();
}
