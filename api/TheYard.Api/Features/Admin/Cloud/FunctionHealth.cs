// The Function's health route as the site reads it (MergerWatch.cs): the switches the nightly card shows, and the two
// no-email-day fields the campaign card holds on. The fields are the mail gate's own reading of
// dispatch/NO-EMAIL-DAYS.txt, answered by the Function; the site keeps no copy of the dates and parses none. And the watch's
// W19, the commit the Function runs beside main's newest functions commit, which the nightly card prints as one sentence.
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>One answer of the Function's health route.</summary>
/// <param name="Switches">The processes' switches by name; null when the answer carried none.</param>
/// <param name="NoEmailToday">"true" when the gate's file lists today, "false" when it does not; null when the file did not read or the route did not say.</param>
/// <param name="NextEmailDay">The day of the next campaign send the gate lets through, yyyy-MM-dd; null when the route did not say.</param>
/// <param name="Code">The watch's W19 as one sentence with both commits; null when the route did not say.</param>
public sealed partial record FunctionHealth(IReadOnlyDictionary<string, string>? Switches, string? NoEmailToday, string? NextEmailDay, string? Code = null)
{
    /// <summary>The answer's fields, each kept only in its own shape: a JSON true or false, and a yyyy-MM-dd day.</summary>
    /// <param name="answer">The health route's JSON.</param>
    public static FunctionHealth From(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Object)
        {
            return new FunctionHealth(null, null, null);
        }
        string? today = answer.TryGetProperty("no_email_today", out var listed) && listed.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? (listed.ValueKind == JsonValueKind.True ? "true" : "false")
            : null;
        string? next = answer.TryGetProperty("next_email_day", out var day) && day.ValueKind == JsonValueKind.String
            && DateOnly.TryParseExact(day.GetString(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
            ? parsed.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;
        return new FunctionHealth(NightlyProcesses.Switches(answer), today, next, CodeOf(answer));
    }

    /// <summary>
    /// The answer's function_code as one sentence, each part kept only in its own shape (the word pass, FAIL or not read,
    /// each commit seven to forty hex characters, the read time yyyy-MM-dd HH:mm), so no other text reaches the card.
    /// </summary>
    /// <param name="answer">The health route's JSON.</param>
    public static string? CodeOf(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Object || !answer.TryGetProperty("function_code", out var code) || code.ValueKind != JsonValueKind.Object)
        {
            return null;
        }
        string? Field(string name) => code.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        string? word = Field("word"), running = Field("running"), main = Field("main"), read = Field("read");
        if (word is not ("pass" or "FAIL" or "not read") || running is null || !Sha().IsMatch(running) || main is null || !Sha().IsMatch(main)
            || !DateTime.TryParseExact(read, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
        {
            return null;
        }
        bool equal = running[..7].Equals(main[..7], StringComparison.OrdinalIgnoreCase);
        return $"the Function on {running[..7]}, main's functions code {main[..7]}{(equal ? ": equal" : string.Empty)} (W19 {word}, read {at.ToString("HH:mm", CultureInfo.InvariantCulture)} Central)";
    }

    [GeneratedRegex("^[0-9a-f]{7,40}$")]
    private static partial Regex Sha();
}
