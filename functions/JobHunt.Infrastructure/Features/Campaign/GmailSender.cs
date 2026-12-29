using System.Text;
using System.Text.Json;

namespace JobHunt.Infrastructure.Features.Campaign;

/// <summary>
/// The campaign's one sending call (ADR-118): users.messages.send with the nightly lane's token, which holds
/// gmail.modify and so may send (the review, F4), then users.messages.get for the Message-Id header a delivery
/// failure quotes back. The message is multipart/alternative, the plain body first and the HTML second, each
/// base64 so no line is rewrapped. Only CampaignSend's `on` path reaches this class; shadow never builds it.
/// Both calls go through <see cref="GmailHttp"/>: the send is made again only after a rate answer, which Gmail gives
/// before it sends anything, never after a server error, which may have come after the message went.
/// </summary>
/// <param name="http">The client factory.</param>
/// <param name="google">The lane's credentials.</param>
/// <param name="time">The clock a rate answer is waited out on.</param>
public sealed class GmailSender(IHttpClientFactory http, GoogleCredentials google, TimeProvider time) : IMailSender, ISentReader, ISentSearch, IThreadRead
{
    private const string Api = GmailHttp.Api;

    private readonly GmailHttp _gmail = new(http, google, time);

    /// <inheritdoc />
    public async Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
    {
        string raw = MimeText.Base64Url(Encoding.UTF8.GetBytes(Mime(mail, "yard-" + Guid.NewGuid().ToString("N"))));
        using var sent = mail.ThreadId is { Length: > 0 } threadId
            ? await _gmail.PostAsync($"{Api}/messages/send", new { raw, threadId }, false, ct)
            : await _gmail.PostAsync($"{Api}/messages/send", new { raw }, false, ct);
        string id = sent.RootElement.GetProperty("id").GetString()!;
        string thread = sent.RootElement.GetProperty("threadId").GetString()!;
        return new SentMail(id, thread, await MessageIdAsync(id, ct));
    }

    /// <inheritdoc />
    public async Task<bool> InSentAsync(string messageId, CancellationToken ct)
    {
        using var json = await _gmail.GetAsync($"{Api}/messages/{messageId}?format=minimal", ct);
        return json.RootElement.TryGetProperty("labelIds", out var labels) && labels.EnumerateArray().Any(l => l.GetString() == "SENT");
    }

    /// <summary>
    /// users.messages.list over Sent with "to:" and "after:" (seconds), at most ten, then each one's Subject and
    /// Message-Id headers and Gmail's own time. The subject is compared by the caller, not by Gmail's word search, which
    /// matches words rather than the whole line.
    /// </summary>
    public async Task<IReadOnlyList<SentCopy>> SentToAsync(string to, DateTimeOffset after, CancellationToken ct)
    {
        string q = Uri.EscapeDataString($"in:sent to:{to} after:{after.ToUnixTimeSeconds()}");
        using var list = await _gmail.GetAsync($"{Api}/messages?q={q}&maxResults=10", ct);
        var found = new List<SentCopy>();
        if (!list.RootElement.TryGetProperty("messages", out var messages))
        {
            return found;
        }
        foreach (var item in messages.EnumerateArray())
        {
            string id = item.GetProperty("id").GetString()!;
            using var json = await _gmail.GetAsync($"{Api}/messages/{id}?format=metadata&metadataHeaders=Subject&metadataHeaders=Message-Id", ct);
            var root = json.RootElement;
            string? Header(string name) => root.TryGetProperty("payload", out var payload) && payload.TryGetProperty("headers", out var headers)
                ? headers.EnumerateArray().Where(h => string.Equals(h.GetProperty("name").GetString(), name, StringComparison.OrdinalIgnoreCase)).Select(h => h.GetProperty("value").GetString()).FirstOrDefault()
                : null;
            var at = root.TryGetProperty("internalDate", out var ms) && long.TryParse(ms.GetString(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long millis)
                ? DateTimeOffset.FromUnixTimeMilliseconds(millis) : after;
            found.Add(new SentCopy(new SentMail(id, root.GetProperty("threadId").GetString()!, Header("Message-Id")), Header("Subject") ?? "", at));
        }
        return [.. found.OrderByDescending(f => f.At)];
    }

    /// <summary>users.threads.get with minimal format: each message's labels, counted as ours (SENT), drafts (DRAFT) and theirs.</summary>
    public async Task<MailThreadState> ReadAsync(string threadId, CancellationToken ct)
    {
        using var json = await _gmail.GetAsync($"{Api}/threads/{Uri.EscapeDataString(threadId)}?format=minimal", ct);
        int ours = 0, theirs = 0, drafts = 0;
        if (json.RootElement.TryGetProperty("messages", out var messages))
        {
            foreach (var message in messages.EnumerateArray())
            {
                var labels = message.TryGetProperty("labelIds", out var ids) ? ids.EnumerateArray().Select(l => l.GetString()).ToList() : [];
                if (labels.Contains("DRAFT"))
                {
                    drafts++;
                }
                else if (labels.Contains("SENT"))
                {
                    ours++;
                }
                else
                {
                    theirs++;
                }
            }
        }
        return new MailThreadState(ours, theirs, drafts);
    }

    /// <summary>The sent message's Message-Id header, or null when it cannot be read: the message went either way.</summary>
    private async Task<string?> MessageIdAsync(string id, CancellationToken ct)
    {
        try
        {
            using var json = await _gmail.GetAsync($"{Api}/messages/{id}?format=metadata&metadataHeaders=Message-Id", ct);
            return json.RootElement.GetProperty("payload").TryGetProperty("headers", out var headers)
                ? headers.EnumerateArray().Where(h => string.Equals(h.GetProperty("name").GetString(), "Message-Id", StringComparison.OrdinalIgnoreCase))
                    .Select(h => h.GetProperty("value").GetString()).FirstOrDefault()
                : null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    /// <summary>The message as RFC 5322 text: To, Subject (encoded when not ASCII), In-Reply-To and References for a reply, and the two bodies.</summary>
    public static string Mime(OutgoingMail mail, string boundary)
    {
        if (mail.To.IndexOfAny(['\r', '\n', ',', ';']) >= 0 || mail.Subject.IndexOfAny(['\r', '\n']) >= 0 || (mail.InReplyTo ?? "").IndexOfAny(['\r', '\n']) >= 0)
        {
            throw new ArgumentException("a header with a line break or a second address", nameof(mail));
        }
        string reply = mail.InReplyTo is { Length: > 0 } id ? $"In-Reply-To: {id}\r\nReferences: {id}\r\n" : "";
        return $"To: {mail.To}\r\nSubject: {MimeText.Subject(mail.Subject)}\r\n{reply}MIME-Version: 1.0\r\nContent-Type: multipart/alternative; boundary=\"{boundary}\"\r\n\r\n"
            + MimeText.Alternative(boundary, mail.Text, mail.Html);
    }
}
