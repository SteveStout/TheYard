using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>What the job hunt already knows of the people it writes to, read from the tracker.</summary>
/// <param name="Addresses">Every address a tracker row holds, lower case.</param>
/// <param name="Domains">The work domains of those addresses, personal mail domains left out.</param>
public sealed record KnownContacts(IReadOnlySet<string> Addresses, IReadOnlySet<string> Domains);

/// <summary>Where a draft goes and what keeps it in the person's thread: Gmail files a draft there only with all five.</summary>
/// <param name="Thread">The Gmail thread id.</param>
/// <param name="To">The person's address.</param>
/// <param name="Subject">Re: and the message's subject.</param>
/// <param name="InReplyTo">The message's Message-ID, or empty.</param>
/// <param name="References">The message's References and its Message-ID, or empty.</param>
public sealed record ThreadReply(string Thread, string To, string Subject, string InReplyTo, string References);

/// <summary>A message a person wrote on a job thread, as the reply pass keeps it for its draft.</summary>
/// <param name="Id">The Gmail message id.</param>
/// <param name="ThreadId">The Gmail thread id.</param>
/// <param name="To">The person's address, the draft's only recipient.</param>
/// <param name="Name">The person's display name, or empty.</param>
/// <param name="Subject">The message's subject.</param>
/// <param name="At">When Gmail received it.</param>
/// <param name="Text">The body as plain text, which the item drafts the reply to.</param>
/// <param name="MessageId">Its Message-ID header, or empty.</param>
/// <param name="References">Its References header, or empty.</param>
public sealed record WaitingReply(string Id, string ThreadId, string To, string Name, string Subject, DateTimeOffset At, string Text, string MessageId = "", string References = "")
{
    /// <summary>A LinkedIn conversation's address when the box already read it (InboxRead), so its item opens no browser; empty for a message Gmail holds.</summary>
    public string Url { get; init; } = "";
}

/// <summary>
/// A reply reaches Steve with a draft: a message a person wrote on a job thread (one whose writer's address, or work
/// domain, a tracker row already holds) gets one dispatcher item, on Sonnet, that writes the reply
/// in his voice to a file on the share and one line on TODAY.md. The Function puts that text into the thread's Gmail
/// drafts with a writer that has no send, and only when POUNCE_RUN says live. The draft waits for Steve's own "send";
/// only a decided no, in its fixed text and behind its gates, sends itself (ReplyDeclines, REPLY_DECLINE).
/// </summary>
public static partial class ReplyDraft
{
    /// <summary>The markers, the drafts the items write, and what was placed in Gmail.</summary>
    public const string Folder = "inbox-pass/reply-drafts";

    /// <summary>One line a message queued or placed.</summary>
    public const string Log = "inbox-pass/reply-drafts.log";

    /// <summary>The dispatcher's ready folder on the share.</summary>
    public const string Ready = "dispatch/ready";

    /// <summary>How far back a message is read: a pass that missed some firings still finds it.</summary>
    public static readonly TimeSpan Window = TimeSpan.FromHours(2);

    /// <summary>The message's marker, written before its item, so a message gets one item.</summary>
    public static string Marker(string id) => $"{Folder}/{id}.md";

    /// <summary>
    /// The marker while it is written, renamed over the marker in one step, so a pass that stops part way leaves no marker
    /// with half its fields. It sits beside the markers, outside the ready folder the dispatcher reads.
    /// </summary>
    public static string MarkerTempPath(string id) => $"{Folder}/.{id}.md.tmp";

    /// <summary>The draft text the item writes.</summary>
    public static string DraftPath(string id) => $"{Folder}/{id}.draft.md";

    /// <summary>Written when a draft is no longer wanted because the thread changed before it was placed, holding why.</summary>
    public static string StalePath(string id) => $"{Folder}/{id}.stale";

    /// <summary>The item, written beside the ready folder first and renamed into it last, so a pass that stopped between can finish it.</summary>
    public static string TempPath(string id) => $"{Ready}/.replydraft-{id}.tmp";

    /// <summary>Written once the draft is in Gmail, holding its draft id, or for a LinkedIn relay once its text is ready.</summary>
    public static string PlacedPath(string id) => $"{Folder}/{id}.placed";

    /// <summary>A draft the placer refused, moved aside so the fix item can read it and write the draft again.</summary>
    public static string RefusedPath(string id) => $"{Folder}/{id}.refused";

    /// <summary>A LinkedIn relay's reply, ready to paste on LinkedIn: no Gmail draft is written for it.</summary>
    public static string LinkedInPath(string id) => $"{Folder}/{id}.linkedin.txt";

    /// <summary>The lane of the item written again, once, for a refused draft.</summary>
    public static string FixLane(string id) => $"{Lane(id)}-fix";

    /// <summary>The fix item's path in the ready folder.</summary>
    public static string FixReadyPath(string id) => $"{Ready}/12-{FixLane(id)}.md";

    /// <summary>The fix item while it is written, beside the ready folder.</summary>
    public static string FixTempPath(string id) => $"{Ready}/.{FixLane(id)}.tmp";

    /// <summary>The lane name a reply draft's link code is spooled under.</summary>
    public const string CodeLane = "ReplyDraft";

    /// <summary>What a LinkedIn relay's row and placed file read once its text is ready: no Gmail draft is written.</summary>
    public const string LinkedInReady = "linkedin: text ready";

    /// <summary>The item's lane.</summary>
    public static string Lane(string id) => $"replydraft-{id}";

    /// <summary>The item's path; 12 puts it after a first touch's wrapper and before a follow-up.</summary>
    public static string ReadyPath(string id) => $"{Ready}/12-{Lane(id)}.md";

    /// <summary>
    /// The addresses and work domains the job hunt already knows, from the tracker's Phone/Email cells: every address a
    /// row holds, and the registrable domain of each one that is not a personal mail domain, so a colleague of a known
    /// contact counts and a stranger on gmail.com never does.
    /// </summary>
    /// <param name="tracker">The tracker's rows, the header among them or not.</param>
    public static KnownContacts Known(IReadOnlyList<string[]> tracker)
    {
        var addresses = new HashSet<string>(StringComparer.Ordinal);
        var domains = new HashSet<string>(StringComparer.Ordinal);
        foreach (string[] row in tracker.Where(row => row.Length >= 6))
        {
            foreach (Match found in Address().Matches(row[5]))
            {
                string address = found.Value.ToLowerInvariant();
                addresses.Add(address);
                if (CompanyKey.Of(address) is { Length: > 0 } key && !PersonalDomains.All.Contains(key))
                {
                    domains.Add(key);
                }
            }
        }
        return new KnownContacts(addresses, domains);
    }

    /// <summary>
    /// A job thread: its writer's address is one a tracker row holds, or its work domain is the domain of one. Any other
    /// thread, a personal one Steve wrote in among them, is not, whatever its subject says.
    /// </summary>
    /// <param name="address">The address of the person who wrote the message.</param>
    /// <param name="known">What the tracker knows.</param>
    public static bool IsJobThread(string address, KnownContacts known)
    {
        string to = address.Trim().ToLowerInvariant();
        return known.Addresses.Contains(to) || (CompanyKey.Of(to) is { Length: > 0 } key && !PersonalDomains.All.Contains(key) && known.Domains.Contains(key));
    }

    /// <summary>
    /// Why a message from a person on a job thread still needs no reply, or null: an automatic reply (an out-of-office
    /// to Steve's own send), or a paid-interview or survey blast ("Earn $85 | ... Interview", "$85 one-time"), the ATS
    /// noise Terac sent through crossinghurdles.com on 11/24, which would otherwise have reached Steve as a reply to draft.
    /// </summary>
    /// <param name="subject">The message's subject.</param>
    /// <param name="text">The message's text.</param>
    public static string? Noise(string subject, string text) =>
        AutoReply().IsMatch(subject ?? string.Empty) ? "an automatic reply"
        : PaidBlast().IsMatch(subject ?? string.Empty) || PaidBlast().IsMatch(text ?? string.Empty) ? "a paid interview or survey blast"
        : null;

    /// <summary>
    /// Why a message is a job-alert blast, or null: a "this job might be right for you" or "a job for you" subject, or a body
    /// that is a job card (an apply button and a view-details link), when no sentence outside the links and the footer asks
    /// Steve anything. Phil @ ZipRecruiter's blasts of 11/20 and 11/21 each became a reply item whose own draft said not to
    /// send, and both reached his card; a recruiter who sends a card and asks a question is still a person.
    /// </summary>
    /// <param name="subject">The message's subject.</param>
    /// <param name="text">The message's text.</param>
    public static string? Alert(string subject, string text)
    {
        string prose = Link().Replace(text ?? string.Empty, " ");
        bool card = AlertSubject().IsMatch(subject ?? string.Empty) || (ApplyButton().IsMatch(prose) && DetailsLink().IsMatch(prose));
        return card && !Sentence().Split(prose).Any(s => Asks().IsMatch(s) && !Footer().IsMatch(s)) ? "a job-alert blast" : null;
    }

    /// <summary>Written for a message that was not on a job thread, so the log says so once and the pass never asks again.</summary>
    public static string SkippedPath(string id) => $"{Folder}/{id}.skipped";

    /// <summary>The reply's subject: the message's, with one Re: in front.</summary>
    public static string ReplySubject(string subject) =>
        subject.TrimStart().StartsWith("re:", StringComparison.OrdinalIgnoreCase) ? subject.Trim() : $"Re: {subject.Trim()}";

    /// <summary>The most of a message's text the marker keeps for the item.</summary>
    public const int TextCap = 4000;

    /// <summary>
    /// The marker's text: one name=value field a line, which the placing pass reads back, then a line of three dashes and the
    /// message's own text, which the item drafts to, so the item never opens a mailbox. The reply screen's one-point
    /// first-contact flags, when it found any, ride in a flags= field for the drafter.
    /// </summary>
    public static string MarkerText(WaitingReply reply, DateTimeOffset now, IReadOnlyList<string>? flags = null) =>
        $"id={reply.Id}\nthread={reply.ThreadId}\nto={reply.To}\nname={reply.Name.Replace('\n', ' ')}\nsubject={ReplySubject(reply.Subject)}\nin_reply_to={reply.MessageId}\nreferences={$"{reply.References} {reply.MessageId}".Trim()}\nreceived={reply.At:O}\nqueued={now:O}\n"
        + (reply.Url.Length > 0 ? $"thread_url={reply.Url}\n" : "")
        + (flags is { Count: > 0 } ? $"flags={string.Join(" ", flags)}\n" : "") + "---\n"
        + (reply.Text.Length > TextCap ? reply.Text[..TextCap] : reply.Text) + "\n";

    /// <summary>
    /// Written by an item whose fit line or red flag line held the message (exit 2, or RED): one line, `screened: verdict`,
    /// and no draft. The placing pass reads it and takes the reply screen's path for it.
    /// </summary>
    public static string ScreenedPath(string id) => $"{Folder}/{id}.screened";

    /// <summary>The most of a reason a row keeps; its column holds 400.</summary>
    public const int ReasonCap = 300;

    /// <summary>A reason cut to what a row keeps.</summary>
    public static string Clip(string reason) => reason.Length > ReasonCap ? reason[..ReasonCap] : reason;

    /// <summary>A marker's name=value fields, above its line of three dashes.</summary>
    public static IReadOnlyDictionary<string, string> MarkerFields(string text) =>
        text.Replace("\r", "", StringComparison.Ordinal).Split('\n').TakeWhile(line => line != "---")
            .Select(line => line.Split('=', 2)).Where(pair => pair.Length == 2)
            .GroupBy(pair => pair[0], StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.First()[1].Trim(), StringComparer.Ordinal);

    /// <summary>The message a marker was written for, its subject already the reply's, or null when it does not read.</summary>
    public static WaitingReply? ReadWaiting(string text)
    {
        var fields = MarkerFields(text);
        string body = text.Replace("\r", "", StringComparison.Ordinal);
        int dashes = body.IndexOf("\n---\n", StringComparison.Ordinal);
        return ReadMarker(text) is { } to && fields.TryGetValue("id", out var id) && DateTimeOffset.TryParse(fields.GetValueOrDefault("received", ""), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
            ? new WaitingReply(id, to.Thread, to.To, fields.GetValueOrDefault("name", ""), to.Subject, at, dashes < 0 ? string.Empty : body[(dashes + 5)..].TrimEnd(), to.InReplyTo) { Url = fields.GetValueOrDefault("thread_url", "") }
            : null;
    }

    /// <summary>The thread, recipient, subject and reply headers a marker holds, or null when it does not read.</summary>
    public static ThreadReply? ReadMarker(string text)
    {
        var fields = MarkerFields(text);
        return fields.TryGetValue("thread", out var thread) && fields.TryGetValue("to", out var to) && fields.TryGetValue("subject", out var subject)
            && thread.Length > 0 && to.Contains('@', StringComparison.Ordinal) ? new ThreadReply(thread, to, subject, fields.GetValueOrDefault("in_reply_to", ""), fields.GetValueOrDefault("references", "")) : null;
    }

    /// <summary>Where the network lane saves a LinkedIn thread's text, by thread id; a LinkedIn item saves its read there too.</summary>
    public const string ThreadTexts = "networklog/linkedin-inbox/text";

    /// <summary>The CONVENTIONS.md fragments every draft is written to: the seven links, remote first with the portfolio pitch, the next door, and the blog among the links.</summary>
    public static readonly IReadOnlyList<string> Fragments = ["20261119-133302Z", "20261124-134700Z", "20261124-142100Z", "20261128-225800Z-chat1128-blog-link"];

    /// <summary>A message LinkedIn relayed: its thread is on LinkedIn, so the item reads it there before it drafts.</summary>
    /// <param name="address">The address the message came from.</param>
    public static bool IsLinkedIn(string address) => address.Trim().EndsWith("@linkedin.com", StringComparison.OrdinalIgnoreCase);

    /// <summary>The address LinkedIn sends a connection's message notice from, "Name via LinkedIn", with no text in it.</summary>
    public const string NoticeAddress = "messaging-digest-noreply@linkedin.com";

    /// <summary>The person a LinkedIn message notice names ("Pat Lane via LinkedIn" is Pat Lane), or null for any other mail.</summary>
    /// <param name="address">The address the message came from.</param>
    /// <param name="name">Its display name.</param>
    public static string? NoticeName(string address, string name) =>
        string.Equals(address.Trim(), NoticeAddress, StringComparison.OrdinalIgnoreCase) && (name ?? string.Empty).Trim() is { } n
        && n.EndsWith(" via LinkedIn", StringComparison.OrdinalIgnoreCase) && n[..^" via LinkedIn".Length].Trim() is { Length: > 0 } person ? person : null;

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}")]
    private static partial Regex Address();

    [GeneratedRegex(@"^\s*(?:automatic reply|auto[- ]?reply|out of (?:the )?office|autoreply)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AutoReply();

    [GeneratedRegex(@"\bearn \$\d+|\$\d+ one-time\b", RegexOptions.IgnoreCase)]
    private static partial Regex PaidBlast();

    [GeneratedRegex(@"<?https?://[^\s>]+>?", RegexOptions.IgnoreCase)]
    private static partial Regex Link();

    [GeneratedRegex(@"\bmight be (?:right|a (?:good |great )?(?:fit|match)) for you\b|\b(?:a |new )?jobs? for you\b", RegexOptions.IgnoreCase)]
    private static partial Regex AlertSubject();

    [GeneratedRegex(@"\b(?:1-click|one-click|quick|easy) apply\b|\bapply now\b", RegexOptions.IgnoreCase)]
    private static partial Regex ApplyButton();

    [GeneratedRegex(@"\bview (?:details|job|more jobs)\b|\bsee (?:more |similar )?jobs\b", RegexOptions.IgnoreCase)]
    private static partial Regex DetailsLink();

    [GeneratedRegex(@"(?<=[.!?])\s+|\s\*\s|\n")]
    private static partial Regex Sentence();

    [GeneratedRegex(@"\?|\blet me know\b|\breply (?:to|with)\b|\b(?:send|share) (?:me |us )?(?:your|an updated)\b|\bcall me\b", RegexOptions.IgnoreCase)]
    private static partial Regex Asks();

    [GeneratedRegex(@"unsubscribe|subscription|preferences|notification|help cent(?:er|re)|support|privacy|contact us|not interested|^\s*questions\?", RegexOptions.IgnoreCase)]
    private static partial Regex Footer();
}
