using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace JobHunt.Infrastructure.Features.Card;

/// <summary>One call as the card prints it, with the addresses of the people on the event other than Steve.</summary>
/// <param name="Line">The card's line.</param>
/// <param name="Attendees">The organizer's and attendees' addresses, Steve's own left out, lower case.</param>
public sealed record CalendarCall(string Line, IReadOnlyList<string> Attendees)
{
    /// <summary>Its start, Central time.</summary>
    public DateTime At { get; init; }

    /// <summary>The event's title.</summary>
    public string Summary { get; init; } = "";

    /// <summary>When the event was last changed (else created), Central; DateTime.MinValue when Google gave neither.</summary>
    public DateTime Updated { get; init; }
}

/// <summary>
/// The next seven days of Steve's calendar as the card needs them (the automation plan's fifth
/// increment): each event that reads as an interview or a call, with how he joins it. A call with no
/// join link and no number is the one failure this card treats as major, so its line starts with STOP:
/// a booked call is the only item here that cannot be recovered later, because the hour passes whether
/// or not anybody found the way in.
/// Read-only: the calendar is read with the calendar.readonly scope and nothing is written to it.
/// </summary>
public static partial class CalendarWeek
{
    /// <summary>
    /// The calls in the days ahead of now as card lines, each naming Google Calendar, or one line saying why they were
    /// not read: no Google settings, no calendar scope on the token, or the error's type.
    /// </summary>
    /// <param name="http">The client factory.</param>
    /// <param name="now">From when.</param>
    /// <param name="days">How many days ahead.</param>
    /// <param name="none">The line when the calendar holds no call.</param>
    /// <param name="ct">Cancels the read.</param>
    public static async Task<IReadOnlyList<string>> ReadAsync(IHttpClientFactory http, DateTimeOffset now, int days, string none, CancellationToken ct) =>
        [.. (await ReadCallsAsync(http, now, days, none, ct)).Select(c => c.Line)];

    /// <summary>The same lines as <see cref="ReadAsync"/>, each with who else is on its event; a line that says why nothing was read has nobody.</summary>
    /// <param name="http">The client factory.</param>
    /// <param name="now">From when.</param>
    /// <param name="days">How many days ahead.</param>
    /// <param name="none">The line when the calendar holds no call.</param>
    /// <param name="ct">Cancels the read.</param>
    public static async Task<IReadOnlyList<CalendarCall>> ReadCallsAsync(IHttpClientFactory http, DateTimeOffset now, int days, string none, CancellationToken ct)
    {
        if (GoogleCredentials.FromEnvironment() is not { } google)
        {
            return [new("Interviews: not read, the Function holds no Google settings", [])];
        }
        try
        {
            using var client = await google.ClientAsync(http, ct);
            string from = Uri.EscapeDataString(now.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            string to = Uri.EscapeDataString(now.AddDays(days).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            using var answer = await client.GetAsync($"https://www.googleapis.com/calendar/v3/calendars/primary/events?singleEvents=true&orderBy=startTime&timeMin={from}&timeMax={to}&maxResults=100", ct);
            if (answer.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.Unauthorized)
            {
                return [new("Interviews: not read, the token holds no calendar scope yet (one consent click, on the AUTOMATE card)", [])];
            }
            answer.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(ct));
            var calls = Calls(json.RootElement);
            return calls.Count == 0 ? [new(none, [])] : [.. calls.Select(c => c with { Line = c.Line + " (Google Calendar)" })];
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return [new($"Interviews: not read ({ex.GetType().Name})", [])];
        }
    }

    /// <summary>
    /// The calls between two times for the call watch, or null when the calendar was not read (no settings, no scope, an
    /// error): the watch then matches on the calls it read before. With <paramref name="deleted"/> the cancelled events
    /// come too, for the replay, because Google takes an event off the calendar once its organizer cancels it.
    /// </summary>
    /// <param name="http">The client factory.</param>
    /// <param name="from">From when.</param>
    /// <param name="to">Until when.</param>
    /// <param name="deleted">Whether cancelled events are listed.</param>
    /// <param name="ct">Cancels the read.</param>
    public static async Task<IReadOnlyList<CalendarCall>?> ReadRangeAsync(IHttpClientFactory http, DateTimeOffset from, DateTimeOffset to, bool deleted, CancellationToken ct)
    {
        if (GoogleCredentials.FromEnvironment() is not { } google)
        {
            return null;
        }
        try
        {
            using var client = await google.ClientAsync(http, ct);
            string min = Uri.EscapeDataString(from.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            string max = Uri.EscapeDataString(to.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            using var answer = await client.GetAsync($"https://www.googleapis.com/calendar/v3/calendars/primary/events?singleEvents=true&orderBy=startTime&timeMin={min}&timeMax={max}&maxResults=250&showDeleted={(deleted ? "true" : "false")}", ct);
            if (!answer.IsSuccessStatusCode)
            {
                return null;
            }
            using var json = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(ct));
            return Calls(json.RootElement);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or JsonException or InvalidOperationException or TaskCanceledException)
        {
            return null;
        }
    }

    /// <summary>The card's lines for the events Google Calendar answered, soonest first.</summary>
    /// <param name="events">The events.list answer (singleEvents, ordered by start time).</param>
    public static IReadOnlyList<string> Lines(JsonElement events) => [.. Calls(events).Select(c => c.Line)];

    /// <summary>
    /// The calls Google Calendar answered, soonest first, each with who else is on it. An event is listed when its words
    /// name a call or someone from a company is on it; an all-day event never is. A missing way to join is a STOP only
    /// on a call: an interview, a screen, a phone or video call, or an event with someone from a company on it. Anything
    /// else (a reminder to check in with a contact) needs no link, and its line says so.
    /// </summary>
    /// <param name="events">The events.list answer (singleEvents, ordered by start time).</param>
    public static IReadOnlyList<CalendarCall> Calls(JsonElement events)
    {
        var calls = new List<CalendarCall>();
        if (!events.TryGetProperty("items", out var items))
        {
            return calls;
        }
        foreach (var item in items.EnumerateArray())
        {
            string summary = Text(item, "summary");
            string description = Text(item, "description");
            var people = Attendees(item);
            if (!(Call().IsMatch(summary + " " + description) || FromCompany(people)) || !item.TryGetProperty("start", out var start) || !start.TryGetProperty("dateTime", out var when))
            {
                continue;
            }
            var at = CentralClock.Local(DateTimeOffset.Parse(when.GetString()!, CultureInfo.InvariantCulture));
            string? how = How(item, description);
            string day = at.ToString("ddd M/d h:mm tt", CultureInfo.InvariantCulture) + " Central";
            bool call = Spoken().IsMatch(summary + " " + description) || FromCompany(people);
            calls.Add(new(how is not null ? $"{day}, {summary.Trim()}: {how}"
                : call ? $"STOP: {day}, {summary.Trim()}: no join link or number on the event"
                : $"{day}, {summary.Trim()}: not a call, so no join link is needed", people) { At = at, Summary = summary.Trim(), Updated = Changed(item) });
        }
        return calls;
    }

    // When the event last changed, else when it was made, Central.
    private static DateTime Changed(JsonElement item) =>
        new[] { "updated", "created" }.Select(k => Text(item, k)).Where(t => t.Length > 0)
            .Select(t => DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.None, out var when) ? CentralClock.Local(when) : DateTime.MinValue).FirstOrDefault();

    /// <summary>The organizer's and attendees' addresses, lower case and once each, Steve's own (the calendar's "self") left out.</summary>
    /// <param name="item">The event.</param>
    public static IReadOnlyList<string> Attendees(JsonElement item)
    {
        var people = new List<JsonElement>();
        if (item.TryGetProperty("organizer", out var organizer))
        {
            people.Add(organizer);
        }
        if (item.TryGetProperty("attendees", out var attendees) && attendees.ValueKind == JsonValueKind.Array)
        {
            people.AddRange(attendees.EnumerateArray());
        }
        return [.. people.Where(p => !(p.TryGetProperty("self", out var self) && self.ValueKind == JsonValueKind.True))
            .Select(p => Text(p, "email").Trim().ToLowerInvariant()).Where(e => e.Contains('@', StringComparison.Ordinal) && e != HumanMail.Steve).Distinct(StringComparer.Ordinal)];
    }

    /// <summary>
    /// Whether someone from a company is on the event: an address whose company is not a personal mail domain. A
    /// recruiter who books on his own calendar titles the event his own way, so this, not a hiring word, makes it a call.
    /// </summary>
    /// <param name="people">The addresses <see cref="Attendees"/> gives.</param>
    private static bool FromCompany(IReadOnlyList<string> people) =>
        people.Any(p => CompanyKey.Of(p) is { Length: > 0 } key && !PersonalDomains.All.Contains(key));

    /// <summary>How he joins: the Meet link, a conference entry point, or a link or number in the location or the description.</summary>
    public static string? How(JsonElement item, string description)
    {
        if (Text(item, "hangoutLink") is { Length: > 0 } meet)
        {
            return "Google Meet " + meet;
        }
        if (item.TryGetProperty("conferenceData", out var conference) && conference.TryGetProperty("entryPoints", out var points))
        {
            foreach (var point in points.EnumerateArray())
            {
                if (Text(point, "uri") is { Length: > 0 } uri)
                {
                    return uri;
                }
            }
        }
        string place = Text(item, "location") + " " + description;
        var link = JoinLink().Match(place);
        if (link.Success)
        {
            return link.Value;
        }
        var phone = Phone().Match(place);
        return phone.Success ? "phone " + phone.Value.Trim() : null;
    }

    private static string Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;

    [GeneratedRegex(@"\b(interview|screen(ing)?|recruiter|hiring|technical|panel|onsite|phone call|video call|intro call|call with|chat with)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Call();

    [GeneratedRegex(@"\b(interview|screen(ing)?|phone|video)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Spoken();

    [GeneratedRegex(@"https://[^\s""<>]*(zoom\.us|teams\.microsoft\.com|teams\.live\.com|meet\.google\.com|webex\.com|gotomeet|chime\.aws|whereby\.com|bluejeans\.com)[^\s""<>]*", RegexOptions.IgnoreCase)]
    private static partial Regex JoinLink();

    [GeneratedRegex(@"(\+?1[\s.-]?)?\(?\d{3}\)?[\s.-]\d{3}[\s.-]\d{4}")]
    private static partial Regex Phone();
}
