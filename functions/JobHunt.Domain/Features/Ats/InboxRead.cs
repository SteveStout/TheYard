using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>
/// One unread LinkedIn conversation as the box read it in its own Chrome: the second source of LinkedIn's decided nos, for
/// a message LinkedIn sent no Gmail notice of. It is data, never a decision: the reply pass reads it, and it becomes a
/// decline-only item or is left unread for Steve.
/// </summary>
/// <param name="Id">The box's id for the message: "li" and fourteen hex digits, so it is never a Gmail id.</param>
/// <param name="Person">The person's name as the conversation shows it.</param>
/// <param name="Company">The firm their headline names, or empty.</param>
/// <param name="Url">The conversation's address.</param>
/// <param name="At">When their newest message came, to the minute when the list showed one.</param>
/// <param name="Subject">The conversation's subject line, or empty.</param>
/// <param name="Newest">Their newest words, with nothing of Steve's.</param>
/// <param name="Text">The conversation, oldest message first.</param>
public sealed partial record InboxRead(string Id, string Person, string Company, string Url, DateTimeOffset At, string Subject, string Newest, string Text)
{
    /// <summary>The switch: on queues a decline-only item; anything else, unset included, is shadow, which lists what it would queue.</summary>
    public const string Setting = "LINKEDIN_INBOX_READ";

    /// <summary>Where the box writes one file a conversation.</summary>
    public const string Folder = "inbox-pass/linkedin-inbox";

    /// <summary>Where a file goes once the pass has settled it.</summary>
    public const string DoneFolder = $"{Folder}/done";

    /// <summary>Where shadow puts a file it would have queued, so turning the switch on can read it again.</summary>
    public const string ShadowFolder = $"{Folder}/shadow";

    /// <summary>Where shadow lists what it would queue, one file a Central day.</summary>
    public const string WouldFolder = "inbox-pass/would-inbox";

    /// <summary>The most files one pass reads.</summary>
    public const int Most = 10;

    /// <summary>How old a message may be and still get its no from here.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromDays(2);

    /// <summary>The most of their newest words the item can be shown whole, with the sender's line above them inside the marker's cap.</summary>
    public const int NewestCap = ReplyDraft.TextCap - 500;

    /// <summary>The file the box writes.</summary>
    /// <param name="id">The box's id.</param>
    public static string Path(string id) => $"{Folder}/{id}.json";

    /// <summary>The file once settled.</summary>
    /// <param name="id">The box's id.</param>
    public static string DonePath(string id) => $"{DoneFolder}/{id}.json";

    /// <summary>The file once shadow has listed it.</summary>
    /// <param name="id">The box's id.</param>
    public static string ShadowPath(string id) => $"{ShadowFolder}/{id}.json";

    /// <summary>The day's would list.</summary>
    /// <param name="day">The Central day.</param>
    public static string WouldPath(DateOnly day) => $"{WouldFolder}/{day:yyyy-MM-dd}.tsv";

    /// <summary>Whether an id is the box's, so its message has no Gmail thread, draft or archive to ask for.</summary>
    /// <param name="id">A message id.</param>
    public static bool IsId(string id) => BoxId().IsMatch(id ?? string.Empty);

    /// <summary>LinkedIn's id of the conversation, from its address.</summary>
    public string Thread => Url.TrimEnd('/').Split('/')[^1];

    /// <summary>Their newest words state pay, or the subject does, and some of it is at or above his ask: Steve's to read.</summary>
    /// <param name="ask">His ask.</param>
    public bool AtAsk(PayAsk ask) => LowballRules.Figures($"{Subject}\n{Newest}").Count > 0 && !LowballRules.BelowAsk($"{Subject}\n{Newest}", ask);

    /// <summary>The message as the reply pass carries it: LinkedIn's notice address, the person's name, and the conversation's address, which says it was already read. A long one keeps its end, where the newest words are.</summary>
    public WaitingReply Reply() => new(Id, Thread, ReplyDraft.NoticeAddress, Person, Subject.Length > 0 ? Subject : "LinkedIn message", At, Text.Length > ReplyDraft.TextCap ? Text[^ReplyDraft.TextCap..] : Text) { Url = Url };

    /// <summary>One line of the would list: when, the id, the person, the firm, when they wrote, and the first of their words.</summary>
    /// <param name="now">The pass's clock.</param>
    public string WouldLine(DateTimeOffset now) => string.Join('\t', new[]
    {
        CentralClock.Local(now).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), Id, Person, Company,
        CentralClock.Local(At).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture), Newest.Length > 200 ? Newest[..200] : Newest,
    }.Select(c => Space().Replace(c, " ").Trim())) + "\n";

    /// <summary>The file read, or null when it is not the box's: its id, a conversation's own address, a person and words are all needed.</summary>
    /// <param name="json">The file's text.</param>
    public static InboxRead? Read(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json ?? string.Empty);
            var root = doc.RootElement;
            string Field(string name) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : string.Empty;
            return IsId(Field("id")) && Conversation().IsMatch(Field("thread_url")) && Field("person").Length > 0 && Field("newest").Length > 0
                && DateTimeOffset.TryParse(Field("at"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)
                ? new InboxRead(Field("id"), Space().Replace(Field("person"), " "), Space().Replace(Field("company"), " "), Field("thread_url"), at, Space().Replace(Field("subject"), " "), Field("newest"), Field("text") is { Length: > 0 } text ? text : Field("newest"))
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex("^li[0-9a-f]{14}$")]
    private static partial Regex BoxId();

    [GeneratedRegex("^https://www\\.linkedin\\.com/messaging/thread/(?!new/?$)[A-Za-z0-9_+=-]{4,200}/?$")]
    private static partial Regex Conversation();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
}
