using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>One Gmail draft the Function placed, as its placed file records it.</summary>
/// <param name="Draft">Gmail's draft id.</param>
/// <param name="Key">The reply pass's message id, or the drop folder's request stem.</param>
/// <param name="At">When it was placed.</param>
/// <param name="Dropped">True for a drop folder request's draft, false for a reply item's.</param>
public sealed record PlacedDraft(string Draft, string Key, DateTimeOffset At, bool Dropped);

/// <summary>
/// The rules of the draft sweep: which of the Gmail drafts the Function placed itself are dead, and how a draft is told
/// unedited. Only a draft with a placed file is ever looked at; one whose body no longer reads as what was placed was
/// edited by Steve or a chat and is kept. An unedited one is dead when its recipient is a machine (ReplySender), when it
/// is seven days old (unsent that long is his answer), when its body holds a note to Steve or an OBJECTIVE line
/// (ReplyDraftBody.HoldsNote), or when the thread's newest message is his own (the pass asks the inbox for that last).
/// DRAFT_SWEEP on deletes a dead one; anything else, unset included, is shadow and only writes what it would delete.
/// </summary>
public static partial class DraftSweep
{
    /// <summary>The setting that turns the sweep on.</summary>
    public const string Setting = "DRAFT_SWEEP";

    /// <summary>The value that deletes.</summary>
    public const string On = "on";

    /// <summary>Every other value: the would-retire file only.</summary>
    public const string Shadow = "shadow";

    /// <summary>The most drafts one run deletes, or in shadow writes as would-retire.</summary>
    public const int Most = 25;

    /// <summary>How long a placed draft waits before unsent is read as Steve's answer.</summary>
    public static readonly TimeSpan Age = TimeSpan.FromDays(7);

    /// <summary>Shadow's record, one tab-separated file a Central day.</summary>
    public const string WouldFolder = "inbox-pass/would-retire";

    /// <summary>The reasons a draft is retired or kept, as its file, row and log line say them.</summary>
    public const string Machine = "a machine recipient", Answered = "Steve answered the thread another way", Old = "seven days unsent",
        Note = "a note to Steve in the body", Gone = "already gone from Gmail", Edited = "edited", Unknown = "nothing to compare it with";

    /// <summary>The sweep's mode: on, else shadow.</summary>
    /// <param name="value">The setting's value.</param>
    public static string Mode(string? value) => string.Equals(value?.Trim(), On, StringComparison.OrdinalIgnoreCase) ? On : Shadow;

    /// <summary>
    /// True at the reply pass's first firing of the hour: a draft still alive is read again once an hour, not every five
    /// minutes.
    /// </summary>
    /// <param name="now">The firing's time.</param>
    public static bool Due(DateTimeOffset now) => now.Minute < 5;

    /// <summary>The would-retire file of a Central day.</summary>
    /// <param name="now">Now.</param>
    public static string WouldPath(DateTimeOffset now) => $"{WouldFolder}/{CentralClock.Local(now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.tsv";

    /// <summary>A reply item's retired file, holding the reason and time; the sweep never looks at the draft again.</summary>
    public static string RetiredPath(string id) => $"{ReplyDraft.Folder}/{id}.retired";

    /// <summary>A reply item's kept file, for a draft someone edited; the sweep never looks at it again.</summary>
    public static string KeptPath(string id) => $"{ReplyDraft.Folder}/{id}.kept";

    /// <summary>A reply item's placed draft from its placed file (the draft id, then the time), or null for a LinkedIn text or a file that does not read.</summary>
    /// <param name="id">The message id.</param>
    /// <param name="placed">The placed file's text.</param>
    public static PlacedDraft? Read(string id, string placed) =>
        placed.Trim().Split(' ', 2, StringSplitOptions.TrimEntries) is [var draft, var at] && DraftId().IsMatch(draft)
            && DateTimeOffset.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.None, out var when) ? new PlacedDraft(draft, id, when, false) : null;

    /// <summary>A drop folder request's placed draft, or null once a later request or the sweep deleted it, or someone kept it.</summary>
    /// <param name="stem">The request's stem.</param>
    /// <param name="fields">The placed file's fields.</param>
    public static PlacedDraft? Read(string stem, IReadOnlyDictionary<string, string> fields) =>
        !fields.ContainsKey("deleted") && !fields.ContainsKey("kept") && fields.GetValueOrDefault("draft") is { } draft && DraftId().IsMatch(draft)
            && DateTimeOffset.TryParse(fields.GetValueOrDefault("placed"), CultureInfo.InvariantCulture, DateTimeStyles.None, out var when) ? new PlacedDraft(draft, stem, when, true) : null;

    /// <summary>
    /// The HTML the reply pass placed before a draft's HTML was hashed: the draft file whole, trimmed, every character
    /// encoded and every line end a break.
    /// </summary>
    /// <param name="file">The draft file's text.</param>
    public static string Legacy(string file) => WebUtility.HtmlEncode(file.Replace("\r", "", StringComparison.Ordinal).Trim()).Replace("\n", "<br>", StringComparison.Ordinal);

    /// <summary>
    /// True when the draft in Gmail is still what was placed: its HTML hashes to the placed hash, or, with only the placed
    /// HTML to go on, it hashes the same or reads the same words. With neither, nobody can tell, and the answer is no.
    /// </summary>
    /// <param name="html">The draft's HTML as Gmail holds it now.</param>
    /// <param name="hash">The placed HTML's hash, or null.</param>
    /// <param name="placed">The placed HTML, or null.</param>
    public static bool Unedited(string html, string? hash, string? placed) =>
        hash is not null ? DraftDrop.Hash(Normal(html)) == hash
        : placed is not null && (Normal(html) == Normal(placed) || Space().Replace(DraftDrop.Words(html), " ") == Space().Replace(DraftDrop.Words(placed), " "));

    /// <summary>
    /// Why an unedited draft is dead without asking the inbox (a machine recipient, seven days unsent, a note in its body),
    /// or null; the pass then asks whether Steve answered the thread.
    /// </summary>
    /// <param name="to">The recipient.</param>
    /// <param name="subject">The subject, for ReplySender's system subjects.</param>
    /// <param name="at">When it was placed.</param>
    /// <param name="now">Now.</param>
    /// <param name="html">The draft's HTML.</param>
    public static string? Dead(string to, string subject, DateTimeOffset at, DateTimeOffset now, string html) =>
        ReplySender.Of(to, subject) is not null ? Machine
        : now - at >= Age ? Old
        : ReplyDraftBody.HoldsNote(DraftDrop.Words(html)) ? Note
        : null;

    /// <summary>One line of the would-retire file: what it would do, the draft, its message or stem, when placed, to whom, why.</summary>
    public static string Line(string verdict, PlacedDraft draft, string to, string reason) =>
        string.Join('\t', verdict, draft.Draft, draft.Key, draft.At.ToString("O", CultureInfo.InvariantCulture), Clean(to), Clean(reason)) + "\n";

    /// <summary>The draft ids a would-retire file already holds.</summary>
    /// <param name="text">The file's text.</param>
    public static IReadOnlySet<string> Written(string text) =>
        text.Split('\n').Select(l => l.Split('\t')).Where(f => f.Length >= 2).Select(f => f[1]).ToHashSet(StringComparer.Ordinal);

    /// <summary>The HTML as it is hashed: line ends made one kind and the ends trimmed, as the call watch hashes it.</summary>
    private static string Normal(string html) => html.Replace("\r\n", "\n", StringComparison.Ordinal).Trim();

    private static string Clean(string field) => field.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

    [GeneratedRegex(@"^r-?\d+$")]
    private static partial Regex DraftId();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
}
