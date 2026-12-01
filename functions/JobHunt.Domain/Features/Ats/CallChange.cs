using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>A call on Steve's calendar as the call watch knows it.</summary>
/// <param name="At">Its start, Central time.</param>
/// <param name="Summary">The event's title.</param>
/// <param name="Attendees">The organizer's and attendees' addresses other than Steve's, lower case.</param>
public sealed record BookedCall(DateTime At, string Summary, IReadOnlyList<string> Attendees);

/// <summary>What a message did to a booked call.</summary>
/// <param name="Class">"cancelled" or "moved".</param>
/// <param name="Call">The calendar call it is about, or null when only its subject said it was a calendar change.</param>
/// <param name="Matched">The words that matched, for the log.</param>
public sealed record CallChangeVerdict(string Class, BookedCall? Call, string Matched);

/// <summary>
/// The call watch's rule, for the email that cancels or moves a call the calendar still shows. A
/// message is a call change when its sender is on a call in the seven days after it (the organizer or an attendee), or
/// its subject opens with a calendar change ("Canceled:", "Cancelled:", "Updated invitation", "New Time Proposed",
/// "Declined:") on a job thread or naming a call's title, AND its subject or first 600 characters hold a change word.
/// The text of a link (a booking invite's "Cancel" and "Reschedule") and a link's address are not words: the
/// booking invite carries both in its first lines. A cancel word, a role filled or "no longer" is cancelled;
/// any other change word is moved.
/// </summary>
public static partial class CallChange
{
    /// <summary>The switch: "on" mails, deletes and rows; anything else, unset included, is shadow.</summary>
    public const string Setting = "CALL_WATCH";

    /// <summary>The switch's value that acts.</summary>
    public const string On = "on";

    /// <summary>The switch's value that only writes down what it would do.</summary>
    public const string Shadow = "shadow";

    /// <summary>The class a cancelled call takes.</summary>
    public const string Cancelled = "cancelled";

    /// <summary>The class a moved call takes.</summary>
    public const string Moved = "moved";

    /// <summary>How much of the text is read for a change word.</summary>
    public const int Head = 600;

    /// <summary>How far after the message a call on the calendar is matched.</summary>
    public const int Days = 7;

    /// <summary>The switch's value as the pass reads it.</summary>
    /// <param name="value">The setting, or null.</param>
    public static string Mode(string? value) => string.Equals(value?.Trim(), On, StringComparison.OrdinalIgnoreCase) ? On : Shadow;

    /// <summary>The verdict for one message, or null when it changes no call.</summary>
    /// <param name="address">The sender's address.</param>
    /// <param name="subject">The subject.</param>
    /// <param name="text">The body as plain text.</param>
    /// <param name="at">When it was received.</param>
    /// <param name="calls">The calls the calendar holds, or held.</param>
    /// <param name="jobThread">Whether a tracker row knows the sender.</param>
    public static CallChangeVerdict? Classify(string address, string subject, string text, DateTimeOffset at, IReadOnlyList<BookedCall> calls, bool jobThread)
    {
        string from = (address ?? string.Empty).Trim().ToLowerInvariant();
        subject ??= string.Empty;
        DateTime local = CentralClock.Local(at);
        var ahead = calls.Where(c => c.At >= local.AddHours(-1) && c.At <= local.AddDays(Days)).OrderBy(c => c.At).ToList();
        BookedCall? call = ahead.FirstOrDefault(c => c.Attendees.Contains(from, StringComparer.OrdinalIgnoreCase));
        bool prefix = Prefix().IsMatch(subject);
        if (call is null && prefix)
        {
            call = ahead.FirstOrDefault(c => c.Summary.Trim().Length >= 6 && subject.Contains(c.Summary.Trim(), StringComparison.OrdinalIgnoreCase));
        }
        if (call is null && !(prefix && jobThread))
        {
            return null;
        }
        string head = Clean(Clean(subject) + " " + Clean((text ?? string.Empty).Length > Head ? text![..Head] : text ?? string.Empty));
        var word = Word().Match(head);
        if (!word.Success)
        {
            return null;
        }
        bool cancelled = Word().Matches(head).Any(m => m.Groups["cancel"].Success);
        return new CallChangeVerdict(cancelled ? Cancelled : Moved, call, word.Value.ToLowerInvariant());
    }

    /// <summary>The text with link text, addresses and a booking invite's change links taken out.</summary>
    /// <param name="text">The text.</param>
    public static string Clean(string text)
    {
        string s = LinkText().Replace(text ?? string.Empty, " ");
        s = Url().Replace(s, " ");
        s = Boilerplate().Replace(s, " ");
        return Spaces().Replace(s, " ").Trim();
    }

    /// <summary>The call's day and time as the calendar had it, or what stands in when no call matched.</summary>
    /// <param name="call">The call, or null.</param>
    public static string When(BookedCall? call) =>
        call is null ? "no call on the calendar matched" : call.At.ToString("ddd M/d h:mm tt", CultureInfo.InvariantCulture);

    /// <summary>What one call is known by for the once-a-day mail: its time and title, or the sender when no call matched.</summary>
    /// <param name="verdict">The verdict.</param>
    /// <param name="address">The sender.</param>
    public static string Key(CallChangeVerdict verdict, string address) =>
        verdict.Call is { } c ? c.At.ToString("yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture) + " " + c.Summary.Trim() : "from " + address.Trim().ToLowerInvariant();

    /// <summary>The first sentences of a message, its signature and quoted history left out.</summary>
    /// <param name="text">The body.</param>
    /// <param name="count">How many.</param>
    public static string Sentences(string text, int count = 2)
    {
        string body = Clean(Quoted().Split(text ?? string.Empty)[0]);
        var found = Sentence().Matches(body).Select(m => m.Value.Trim()).Where(s => s.Length > 0).Take(count);
        string joined = string.Join(" ", found);
        return joined.Length > 400 ? joined[..400] : joined;
    }

    [GeneratedRegex(@"^\s*(?:(?:re|fwd?)\s*:\s*)*(?:cancell?ed(?:\s+event)?\s*:|updated invitation|new time proposed|declined\s*:)", RegexOptions.IgnoreCase)]
    private static partial Regex Prefix();

    [GeneratedRegex(@"(?<cancel>cancel|no longer|filled\b.{0,40}?\b(?:role|position|internally)|\b(?:role|position)\b.{0,40}?\bfilled\b)|reschedul|postpone|push our|move our|a new time|on hold", RegexOptions.IgnoreCase)]
    private static partial Regex Word();

    [GeneratedRegex(@"[^\s<>]+\s*<(?:https?|mailto|tel):[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex LinkText();

    [GeneratedRegex(@"(?:https?://|www\.)\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Url();

    [GeneratedRegex(@"need to make changes to this event\??|(?:cancel|reschedule)\s+or\s+(?:cancel|reschedule)\s+(?:this|your)\s+(?:event|meeting|booking)|invitation from google calendar.*$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex Boilerplate();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"_{8,}|\bFrom: .{1,80}\bSent: |\bOn [A-Z][a-z]{2},? .{5,60} wrote:", RegexOptions.Singleline)]
    private static partial Regex Quoted();

    [GeneratedRegex(@"[^.!?]+[.!?]+|[^.!?]+$")]
    private static partial Regex Sentence();
}
