using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace JobHunt.Infrastructure.Features.Ats;

/// <summary>
/// The inbox through the Gmail REST API with the nightly lane's client (gmail.modify). Four calls:
/// users.messages.list, users.messages.get (full, for the text), users.threads.get (metadata, the
/// senders) and users.messages.modify removing INBOX, read back with a second get. No call here
/// can send, draft, trash or delete. Every call goes through <see cref="GmailHttp"/>: spaced on the process's one
/// clock, a rate answer waited out, a failure named by Gmail's reason word.
/// </summary>
/// <param name="http">The client factory.</param>
/// <param name="google">The lane's credentials.</param>
/// <param name="time">The clock a rate answer is waited out on; the system's when none is given.</param>
public sealed partial class GmailInbox(IHttpClientFactory http, GoogleCredentials google, TimeProvider? time = null) : IInbox
{
    private const string Api = GmailHttp.Api;

    private readonly GmailHttp _gmail = new(http, google, time ?? TimeProvider.System);

    public async Task<IReadOnlyList<string>> FindAsync(MailSearch search, int max, CancellationToken ct) =>
        [.. (await FindInThreadsAsync(search, max, ct)).Select(found => found.Id)];

    /// <summary>The messages a search finds with the thread of each, as the list call answers them, at no extra read.</summary>
    public async Task<IReadOnlyList<(string Id, string? ThreadId)>> FindInThreadsAsync(MailSearch search, int max, CancellationToken ct)
    {
        string query = GmailQuery.Compose(search);
        var ids = new List<(string Id, string? ThreadId)>();
        string? page = null;
        do
        {
            string url = $"{Api}/messages?q={Uri.EscapeDataString(query)}&maxResults={Math.Min(100, max - ids.Count)}" + (page is null ? "" : "&pageToken=" + Uri.EscapeDataString(page));
            using var json = await GetAsync(url, ct);
            if (json.RootElement.TryGetProperty("messages", out var messages))
            {
                ids.AddRange(messages.EnumerateArray().Select(m => (m.GetProperty("id").GetString()!, m.TryGetProperty("threadId", out var thread) ? thread.GetString() : null)));
            }
            page = json.RootElement.TryGetProperty("nextPageToken", out var next) ? next.GetString() : null;
        }
        while (page is not null && ids.Count < max);
        return ids;
    }

    public async Task<InboxMessage> ReadAsync(string id, CancellationToken ct)
    {
        using var json = await GetAsync($"{Api}/messages/{id}?format=full", ct);
        var message = Message(id, json.RootElement);
        if (message.Calendar.Length == 0 && CalendarAttachment(json.RootElement.GetProperty("payload")) is { } attachment)
        {
            using var part = await GetAsync($"{Api}/messages/{id}/attachments/{attachment}", ct);
            message = message with { Calendar = part.RootElement.TryGetProperty("data", out var data) && data.GetString() is { Length: > 0 } encoded ? Decode(encoded) : "" };
        }
        return message;
    }

    /// <summary>One message out of Gmail's full answer: its headers, its date and its text.</summary>
    public static InboxMessage Message(string id, JsonElement root)
    {
        var payload = root.GetProperty("payload");
        long ms = long.Parse(root.GetProperty("internalDate").GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        return new InboxMessage(id, root.GetProperty("threadId").GetString()!, Header(payload, "From"), Header(payload, "Subject"),
            DateTimeOffset.FromUnixTimeMilliseconds(ms), Text(payload))
        {
            Lines = Lines(payload), Html = Html(payload), MessageId = Header(payload, "Message-ID"), References = Header(payload, "References"),
            DateHeader = Header(payload, "Date"), Calendar = InlineCalendar(payload),
            Labels = root.TryGetProperty("labelIds", out var labels) ? [.. labels.EnumerateArray().Select(l => l.GetString() ?? "")] : [],
        };
    }

    public async Task<IReadOnlyList<string>> ThreadSendersAsync(string threadId, CancellationToken ct)
    {
        using var json = await GetAsync($"{Api}/threads/{threadId}?format=metadata&metadataHeaders=From", ct);
        return [.. json.RootElement.GetProperty("messages").EnumerateArray().Select(m => Header(m.GetProperty("payload"), "From"))];
    }

    public async Task<bool> ArchiveAsync(string id, CancellationToken ct)
    {
        (await _gmail.PostAsync($"{Api}/messages/{id}/modify", new { removeLabelIds = new[] { "INBOX" } }, true, ct)).Dispose();
        using var json = await GetAsync($"{Api}/messages/{id}?format=minimal", ct);
        return !(json.RootElement.TryGetProperty("labelIds", out var labels) && labels.EnumerateArray().Any(l => l.GetString() == "INBOX"));
    }

    /// <summary>True when any message in the thread carries the DRAFT label.</summary>
    public async Task<bool> ThreadHasDraftAsync(string threadId, CancellationToken ct)
    {
        using var json = await GetAsync($"{Api}/threads/{threadId}?format=minimal", ct);
        return json.RootElement.GetProperty("messages").EnumerateArray()
            .Any(m => m.TryGetProperty("labelIds", out var labels) && labels.EnumerateArray().Any(l => l.GetString() == "DRAFT"));
    }

    /// <summary>The From of the thread's newest message that is not a draft: Gmail lists a thread's messages oldest first.</summary>
    public async Task<string?> ThreadNewestSenderAsync(string threadId, CancellationToken ct)
    {
        using var json = await GetAsync($"{Api}/threads/{threadId}?format=metadata&metadataHeaders=From", ct);
        return json.RootElement.GetProperty("messages").EnumerateArray()
            .Where(m => !(m.TryGetProperty("labelIds", out var labels) && labels.EnumerateArray().Any(l => l.GetString() == "DRAFT")))
            .Select(m => Header(m.GetProperty("payload"), "From"))
            .LastOrDefault();
    }

    /// <summary>The message's text: its plain parts, else its HTML parts with the markup taken out.</summary>
    public static string Text(JsonElement payload)
    {
        var plain = new StringBuilder();
        var html = new StringBuilder();
        Walk(payload, plain, html);
        string text = plain.Length > 0 ? plain.ToString() : Tags().Replace(html.ToString(), " ");
        return Space().Replace(WebUtility.HtmlDecode(text), " ").Trim();
    }

    /// <summary>The HTML parts as sent, markup and links kept.</summary>
    public static string Html(JsonElement payload)
    {
        var html = new StringBuilder();
        Walk(payload, new StringBuilder(), html);
        return html.ToString();
    }

    /// <summary>The plain part with its line breaks kept: CRLF read as one break, spaces inside a line collapsed.</summary>
    public static string Lines(JsonElement payload)
    {
        var plain = new StringBuilder();
        Walk(payload, plain, new StringBuilder());
        return string.Join('\n', plain.ToString().Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(line => InLine().Replace(line, " ").Trim()));
    }

    /// <summary>The first calendar part whose text the message carries inline, or empty.</summary>
    public static string InlineCalendar(JsonElement part)
    {
        if (IsCalendar(part) && part.TryGetProperty("body", out var body) && body.TryGetProperty("data", out var data) && data.GetString() is { Length: > 0 } encoded)
        {
            return Decode(encoded);
        }
        return part.TryGetProperty("parts", out var parts) ? parts.EnumerateArray().Select(InlineCalendar).FirstOrDefault(c => c.Length > 0) ?? "" : "";
    }

    /// <summary>The attachment id of the first calendar part held as an attachment (an invite.ics), or null.</summary>
    public static string? CalendarAttachment(JsonElement part)
    {
        if (IsCalendar(part) && part.TryGetProperty("body", out var body) && body.TryGetProperty("attachmentId", out var id) && id.GetString() is { Length: > 0 } attachment)
        {
            return attachment;
        }
        return part.TryGetProperty("parts", out var parts) ? parts.EnumerateArray().Select(CalendarAttachment).FirstOrDefault(a => a is not null) : null;
    }

    private static bool IsCalendar(JsonElement part) =>
        (part.TryGetProperty("mimeType", out var m) && string.Equals(m.GetString(), "text/calendar", StringComparison.OrdinalIgnoreCase))
        || (part.TryGetProperty("filename", out var f) && (f.GetString() ?? "").EndsWith(".ics", StringComparison.OrdinalIgnoreCase));

    private static string Decode(string encoded) => Encoding.UTF8.GetString(Convert.FromBase64String(Pad(encoded.Replace('-', '+').Replace('_', '/'))));

    private static void Walk(JsonElement part, StringBuilder plain, StringBuilder html)
    {
        string mime = part.TryGetProperty("mimeType", out var m) ? m.GetString() ?? "" : "";
        if (part.TryGetProperty("body", out var body) && body.TryGetProperty("data", out var data) && data.GetString() is { Length: > 0 } encoded)
        {
            string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(Pad(encoded.Replace('-', '+').Replace('_', '/'))));
            (mime.Equals("text/plain", StringComparison.OrdinalIgnoreCase) ? plain : html).Append(decoded).Append('\n');
        }
        if (part.TryGetProperty("parts", out var parts))
        {
            foreach (var child in parts.EnumerateArray())
            {
                Walk(child, plain, html);
            }
        }
    }

    private static string Pad(string base64) => base64.PadRight(base64.Length + ((4 - (base64.Length % 4)) % 4), '=');

    private static string Header(JsonElement payload, string name) =>
        payload.TryGetProperty("headers", out var headers)
            ? headers.EnumerateArray().Where(h => string.Equals(h.GetProperty("name").GetString(), name, StringComparison.OrdinalIgnoreCase)).Select(h => h.GetProperty("value").GetString() ?? "").FirstOrDefault() ?? ""
            : "";

    private Task<JsonDocument> GetAsync(string url, CancellationToken ct) => _gmail.GetAsync(url, ct);

    [GeneratedRegex(@"<(style|script)[^>]*>.*?</\1>|<[^>]+>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex Tags();

    [GeneratedRegex(@"[ \t\f\v]+")]
    private static partial Regex InLine();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
}
