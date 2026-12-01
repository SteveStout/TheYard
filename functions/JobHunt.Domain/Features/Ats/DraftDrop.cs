using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>One request a session wrote to the drop folder, every field as written, empty when absent.</summary>
/// <param name="To">The one recipient.</param>
/// <param name="Subject">The subject; empty takes the answered message's with one Re: in front.</param>
/// <param name="Thread">The Gmail thread id, or empty for a new thread.</param>
/// <param name="InReplyTo">The Gmail message id being answered, or empty.</param>
/// <param name="Html">The HTML body, or empty to build it from the text.</param>
/// <param name="Text">The plain body, or empty to read it from the HTML.</param>
/// <param name="Lane">The session that wrote it.</param>
/// <param name="Replaces">A draft id this request replaces, or empty.</param>
public sealed record DraftRequest(string To, string Subject, string Thread, string InReplyTo, string Html, string Text, string Lane, string Replaces)
{
    /// <summary>The plain part as placed: the text, or the HTML's words when the text is empty.</summary>
    public string Plain => Text.Trim().Length > 0 ? Text.Replace("\r", "", StringComparison.Ordinal).Trim() : DraftDrop.Words(Html);

    /// <summary>The HTML part as placed: the HTML, or the text as Gmail's divs with each address a link when it is empty.</summary>
    public string Markup => Html.Trim().Length > 0 ? Html.Trim() : DraftDrop.HtmlOf(Plain);

    /// <summary>True when neither body says anything: with <see cref="Replaces"/> set it only retires that draft.</summary>
    public bool Empty => Text.Trim().Length == 0 && DraftDrop.Words(Html).Length == 0;
}

/// <summary>
/// A session's email reaches Gmail with links that open. A draft written through the claude.ai Gmail connector stores every
/// link as a google.com/url redirect, which the reader must click through; a draft the Function places through Gmail's API
/// is stored as written. So a session writes one request file here, `&lt;UTC stamp&gt;-&lt;lane&gt;.draft.json` (written as .tmp
/// and renamed), and the reply pass, when live, places it once as a Gmail draft and writes its answer beside it:
/// `&lt;stem&gt;.placed` (the draft id, the message id, the time) or `&lt;stem&gt;.refused` (the reason). Nothing here sends.
/// </summary>
public static partial class DraftDrop
{
    /// <summary>The drop folder on the share, J:\outbox\drafts.</summary>
    public const string Folder = "outbox/drafts";

    /// <summary>One line a request placed, refused or failed.</summary>
    public const string Log = "outbox/drafts.log";

    /// <summary>A request's file name ends so; a .tmp beside it is still being written and is never read.</summary>
    public const string Suffix = ".draft.json";

    /// <summary>The words of every refusal, the reason a .refused file starts with.</summary>
    public const string Unreadable = "unreadable request", NoRecipient = "no recipient", Recipients = "more than one recipient",
        Machine = "machine recipient", NoSubject = "no subject", NoBody = "no body", Redirect = "google.com/url in body",
        Note = "note in body", SignOff = "sign-off", Answered = "Steve has answered the thread", OtherThread = "in_reply_to is not in the thread";

    /// <summary>The request's name without its suffix, which its answers carry.</summary>
    public static string Stem(string name) => name[..^Suffix.Length];

    /// <summary>The request's path.</summary>
    public static string RequestPath(string stem) => $"{Folder}/{stem}{Suffix}";

    /// <summary>Written once its draft is in Gmail.</summary>
    public static string PlacedPath(string stem) => $"{Folder}/{stem}.placed";

    /// <summary>Written for a request that is not placed, holding why.</summary>
    public static string RefusedPath(string stem) => $"{Folder}/{stem}.refused";

    /// <summary>The request as written, or null when it is not a JSON object.</summary>
    /// <param name="json">The file's text.</param>
    public static DraftRequest? Read(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }
            var root = doc.RootElement;
            return new DraftRequest(Field(root, "to"), Field(root, "subject"), Field(root, "thread"), Field(root, "in_reply_to"), Field(root, "html"), Field(root, "text"), Field(root, "lane"), Field(root, "replaces"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Why the request is not placed, from the request alone, or null: no recipient or more than one, a machine (an ATS's
    /// domain, or a sender ReplySender names), no subject on a new message, no body, a google.com/url address anywhere in it,
    /// a note to Steve or an OBJECTIVE line (ReplyDraftBody's patterns), or no `Thanks,` line followed by `Steve`.
    /// </summary>
    public static string? Refusal(DraftRequest request)
    {
        if (request.Empty)
        {
            return NoBody;
        }
        string to = request.To.Trim();
        int ats = to.Count(c => c == '@');
        if (ats == 0)
        {
            return NoRecipient;
        }
        if (ats > 1 || to.IndexOfAny([',', ';', '\r', '\n']) >= 0)
        {
            return Recipients;
        }
        string address = Mail.Address(to);
        if (Mail.IsAts(address))
        {
            return $"{Machine}: an ATS's address";
        }
        if (ReplySender.Of(address, request.Subject) is { } machine)
        {
            return $"{Machine}: {machine}";
        }
        if (request.Subject.Trim().Length == 0 && request.InReplyTo.Trim().Length == 0)
        {
            return NoSubject;
        }
        string all = request.Text + "\n" + request.Html;
        if (all.Contains("google.com/url", StringComparison.OrdinalIgnoreCase))
        {
            return Redirect;
        }
        if (ReplyDraftBody.HoldsNote(request.Plain) || ReplyDraftBody.HoldsNote(Words(request.Html)))
        {
            return Note;
        }
        string[] lines = [.. request.Plain.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0)];
        return Enumerable.Range(0, lines.Length - 1).Any(i => lines[i] == "Thanks," && lines[i + 1] == ReplyDraftBody.Name) ? null : SignOff;
    }

    /// <summary>The placed file: one name=value field a line, the draft id first.</summary>
    /// <param name="draftId">The Gmail draft's id.</param>
    /// <param name="messageId">Its message's id.</param>
    /// <param name="at">When it was placed.</param>
    /// <param name="request">The request it was placed for.</param>
    /// <param name="replaced">The draft it replaced and deleted, or empty.</param>
    /// <param name="readBack">What the read-back found: clean, wrapped or unread.</param>
    public static string Placed(string draftId, string messageId, DateTimeOffset at, DraftRequest request, string replaced, string readBack) =>
        $"draft={draftId}\nmessage={messageId}\nplaced={at:O}\nlane={Clean(request.Lane)}\nto={Clean(request.To)}\nthread={Clean(request.Thread)}\nreplaced={replaced}\nread_back={readBack}\nhtml_sha256={Hash(request.Markup)}\n";

    /// <summary>The draft id a placed file holds, or null.</summary>
    public static string? DraftOf(string placed) =>
        placed.Replace("\r", "", StringComparison.Ordinal).Split('\n').FirstOrDefault(l => l.StartsWith("draft=", StringComparison.Ordinal)) is { } line && line.Length > "draft=".Length
            ? line["draft=".Length..].Trim() : null;

    /// <summary>What a read-back of the placed HTML says: wrapped when Gmail stored a google.com/url link, unread when the draft is gone.</summary>
    public static string ReadBack(string? html) => html is null ? "unread" : html.Contains("google.com/url", StringComparison.OrdinalIgnoreCase) ? "wrapped" : "clean";

    /// <summary>The words of an HTML body: a break or a block's end is a line, every tag is dropped, entities read.</summary>
    public static string Words(string html) =>
        WebUtility.HtmlDecode(Tag().Replace(Break().Replace(html ?? string.Empty, "\n"), string.Empty)).Replace("\r", "", StringComparison.Ordinal).Trim();

    /// <summary>Plain text as Gmail's HTML: one div a line, an empty line a break, and each web address a link that prints it.</summary>
    public static string HtmlOf(string text) =>
        string.Concat(text.Replace("\r", "", StringComparison.Ordinal).Split('\n').Select(line => line.Trim().Length == 0 ? "<div><br></div>"
            : $"<div>{Link().Replace(WebUtility.HtmlEncode(line), m => $"<a href=\"{m.Value}\">{m.Value}</a>")}</div>"));

    /// <summary>The SHA-256 of the HTML placed, lower-case hex, so a sweep can tell an edited draft from the one placed.</summary>
    public static string Hash(string html) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(html)));

    private static string Field(JsonElement root, string name) =>
        !root.TryGetProperty(name, out var value) ? string.Empty
        : value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty
        : value.ValueKind == JsonValueKind.Array ? string.Join(",", value.EnumerateArray().Select(v => v.ToString()))
        : value.ValueKind is JsonValueKind.Null ? string.Empty : value.ToString();

    private static string Clean(string value) => value.Replace('\n', ' ').Replace('\r', ' ').Trim();

    [GeneratedRegex(@"<br\s*/?>|</(div|p|li|tr|h[1-6])>", RegexOptions.IgnoreCase)]
    private static partial Regex Break();

    [GeneratedRegex(@"<[^>]*>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"https?://[^\s<>""']*[^\s<>""'.,;:!?)]")]
    private static partial Regex Link();
}
