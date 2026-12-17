using System.Text;
using System.Text.Json;

namespace JobHunt.Infrastructure.Features.NetworkLog;

/// <summary>
/// The network log's Gmail writes with the nightly lane's token: users.labels (list, then create when absent),
/// users.drafts.create into the original thread, users.messages.modify and users.threads.modify for the labels, users.drafts.get for the read
/// back, and users.drafts.list to an address for the call watch. Nothing here sends: the class has no call to messages.send or drafts.send, and NetworkLogSliceTests holds
/// that. Only the `on` path builds it; shadow is handed a writer that refuses. Every call goes through
/// <see cref="GmailHttp"/>; a call that makes something is made again only after a rate answer.
/// </summary>
/// <param name="http">The client factory.</param>
/// <param name="google">The lane's credentials.</param>
/// <param name="time">The clock a rate answer is waited out on.</param>
public sealed class GmailDrafts(IHttpClientFactory http, GoogleCredentials google, TimeProvider time) : IDraftWriter
{
    private const string Api = GmailHttp.Api;

    private readonly Dictionary<string, string> _labels = new(StringComparer.Ordinal);

    private readonly GmailHttp _gmail = new(http, google, time);

    private bool _listed;

    /// <inheritdoc />
    public async Task<string> EnsureLabelAsync(string name, CancellationToken ct)
    {
        if (_labels.TryGetValue(name, out string? cached))
        {
            return cached;
        }
        if (!_listed)
        {
            // One list a pass: every label's id is cached by name, so the second label costs no second list.
            using var json = await _gmail.GetAsync($"{Api}/labels", ct);
            foreach (var label in json.RootElement.TryGetProperty("labels", out var labels) ? labels.EnumerateArray() : default)
            {
                _labels[label.GetProperty("name").GetString()!] = label.GetProperty("id").GetString()!;
            }
            _listed = true;
            if (_labels.TryGetValue(name, out string? listed))
            {
                return listed;
            }
        }
        using var answer = await _gmail.PostAsync($"{Api}/labels", new { name, labelListVisibility = "labelShow", messageListVisibility = "show" }, false, ct);
        return _labels[name] = answer.RootElement.GetProperty("id").GetString()!;
    }

    /// <inheritdoc />
    public async Task<(string DraftId, string MessageId)> CreateDraftAsync(DraftMail draft, CancellationToken ct)
    {
        string raw = MimeText.Base64Url(Encoding.UTF8.GetBytes(Mime(draft, "yard-" + Guid.NewGuid().ToString("N"))));
        // A draft with no thread starts one: Gmail is sent no threadId rather than an empty one.
        object message = draft.ThreadId.Length == 0 ? new { raw } : new { raw, threadId = draft.ThreadId };
        using var json = await _gmail.PostAsync($"{Api}/drafts", new { message }, false, ct);
        return (json.RootElement.GetProperty("id").GetString()!, json.RootElement.GetProperty("message").GetProperty("id").GetString()!);
    }

    /// <inheritdoc />
    public async Task LabelAsync(string messageId, string labelId, CancellationToken ct)
    {
        using var answer = await _gmail.PostAsync($"{Api}/messages/{messageId}/modify", new { addLabelIds = new[] { labelId } }, true, ct);
    }

    /// <summary>
    /// The marks on a message a polite no answered (the reply pass's, bridged in the host): the label on its thread, made
    /// once when absent, and UNREAD off the message, read back. Nothing is archived, trashed or deleted.
    /// </summary>
    /// <param name="messageId">The message.</param>
    /// <param name="threadId">Its thread.</param>
    /// <param name="label">The label's name.</param>
    /// <param name="ct">The cancellation token.</param>
    public async Task<bool> MarkAnsweredAsync(string messageId, string threadId, string label, CancellationToken ct)
    {
        string id = await EnsureLabelAsync(label, ct);
        (await _gmail.PostAsync($"{Api}/threads/{threadId}/modify", new { addLabelIds = new[] { id } }, true, ct)).Dispose();
        (await _gmail.PostAsync($"{Api}/messages/{messageId}/modify", new { removeLabelIds = new[] { "UNREAD" } }, true, ct)).Dispose();
        using var json = await _gmail.GetAsync($"{Api}/messages/{messageId}?format=minimal", ct);
        var on = json.RootElement.TryGetProperty("labelIds", out var found) ? found.EnumerateArray().Select(l => l.GetString()).ToHashSet(StringComparer.Ordinal) : [];
        return on.Contains(id) && !on.Contains("UNREAD");
    }

    /// <inheritdoc />
    public Task DeleteDraftAsync(string draftId, CancellationToken ct) => _gmail.DeleteOrMissingAsync($"{Api}/drafts/{draftId}", ct);

    /// <inheritdoc />
    public async Task<bool> DraftExistsAsync(string draftId, CancellationToken ct)
    {
        using var answer = await _gmail.GetOrMissingAsync($"{Api}/drafts/{draftId}?format=minimal", ct);
        return answer is not null;
    }

    /// <inheritdoc />
    public async Task<string?> ReadHtmlAsync(string draftId, CancellationToken ct)
    {
        using var answer = await _gmail.GetOrMissingAsync($"{Api}/drafts/{draftId}?format=full", ct);
        if (answer is null || !answer.RootElement.TryGetProperty("message", out var message) || !message.TryGetProperty("payload", out var payload))
        {
            return null;
        }
        var html = new StringBuilder();
        Html(payload, html);
        return html.ToString();
    }

    /// <summary>
    /// The drafts to an address, for the call watch: users.drafts.list with a to: search, then each one's thread, snippet
    /// and date (users.drafts.get, metadata). Reads only.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <param name="ct">The cancellation.</param>
    public async Task<IReadOnlyList<(string DraftId, string ThreadId, string Snippet, DateTimeOffset At)>> DraftsToAsync(string address, CancellationToken ct)
    {
        using var list = await _gmail.GetAsync($"{Api}/drafts?q={Uri.EscapeDataString("to:" + address)}&maxResults=20", ct);
        var found = new List<(string, string, string, DateTimeOffset)>();
        foreach (var draft in list.RootElement.TryGetProperty("drafts", out var drafts) ? drafts.EnumerateArray() : default)
        {
            string id = draft.GetProperty("id").GetString()!;
            using var json = await _gmail.GetOrMissingAsync($"{Api}/drafts/{id}?format=metadata", ct);
            if (json is null || !json.RootElement.TryGetProperty("message", out var message))
            {
                continue;
            }
            long ms = message.TryGetProperty("internalDate", out var date) ? long.Parse(date.GetString()!, System.Globalization.CultureInfo.InvariantCulture) : 0;
            string snippet = System.Net.WebUtility.HtmlDecode(message.TryGetProperty("snippet", out var s) ? s.GetString() ?? "" : "");
            found.Add((id, message.TryGetProperty("threadId", out var thread) ? thread.GetString() ?? "" : "", snippet.Length > 120 ? snippet[..120] : snippet, DateTimeOffset.FromUnixTimeMilliseconds(ms)));
        }
        return found;
    }

    /// <summary>The text/html parts of a message's payload, decoded, in order.</summary>
    private static void Html(JsonElement part, StringBuilder html)
    {
        if (part.TryGetProperty("mimeType", out var mime) && string.Equals(mime.GetString(), "text/html", StringComparison.OrdinalIgnoreCase)
            && part.TryGetProperty("body", out var body) && body.TryGetProperty("data", out var data) && data.GetString() is { Length: > 0 } encoded)
        {
            string b64 = encoded.Replace('-', '+').Replace('_', '/');
            html.Append(Encoding.UTF8.GetString(Convert.FromBase64String(b64.PadRight(b64.Length + ((4 - (b64.Length % 4)) % 4), '='))));
        }
        foreach (var child in part.TryGetProperty("parts", out var parts) ? parts.EnumerateArray() : default)
        {
            Html(child, html);
        }
    }

    /// <summary>
    /// The draft as RFC 5322 text: To, Subject, In-Reply-To and References so Gmail and the person's client keep it in
    /// the thread, then the two bodies. A header with a line break or a second address is refused.
    /// </summary>
    public static string Mime(DraftMail draft, string boundary)
    {
        string[] headers = [draft.To, draft.Subject, draft.InReplyTo ?? "", draft.References ?? ""];
        if (headers.Any(h => h.IndexOfAny(['\r', '\n']) >= 0) || draft.To.IndexOfAny([',', ';']) >= 0 || !draft.To.Contains('@', StringComparison.Ordinal))
        {
            throw new ArgumentException("a header with a line break, a second address or no address", nameof(draft));
        }
        var text = new StringBuilder();
        text.Append("To: ").Append(draft.To).Append("\r\n");
        text.Append("Subject: ").Append(MimeText.Subject(draft.Subject)).Append("\r\n");
        if (!string.IsNullOrEmpty(draft.InReplyTo))
        {
            text.Append("In-Reply-To: ").Append(draft.InReplyTo).Append("\r\n");
        }
        if (!string.IsNullOrEmpty(draft.References))
        {
            text.Append("References: ").Append(draft.References).Append("\r\n");
        }
        text.Append("MIME-Version: 1.0\r\nContent-Type: multipart/alternative; boundary=\"").Append(boundary).Append("\"\r\n\r\n");
        text.Append(MimeText.Alternative(boundary, draft.Text, draft.Html));
        return text.ToString();
    }
}
