using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>
/// The job link in an invite note: always, when it fits. When he has applied to a role at the
/// person's company, the note names the role by its posting title and carries the posting's link, and it never says he
/// applied (RULE 87 item 2, "I saw your &lt;Role Title&gt; posting"; CONVENTIONS section 2):
/// <code>
/// Charley,
///
/// Your team puts LLM agents into construction workflows. I saw your Technical Lead Manager posting:
///
/// jobs.ashbyhq.com/Homebound/fb4c15fb-11d3-4ab0-9497-720d08051c3f
/// theyard.stevenstout.biz/?r=gupojr
///
/// Is it a bad idea to connect?
///
/// Thanks,
/// Steve
/// </code>
/// The hook is the queued note's first sentence and the proof is the rest of its paragraph. The title is the board's,
/// never shortened. To stay within LinkedIn's 300 (under it, as TextCheck holds every note), "Thanks," goes first, then
/// the proof sentence, then both; then the hook goes and the proof stays; then the posting link goes. The title sentence
/// never goes: a note that still does not fit is null, and the row waits for the next channel ("title does not fit in 300").
/// The count is LinkedIn's: the text with trailing whitespace stripped (failure-log 7336, the 11/12 invites).
/// </summary>
public static partial class JobLinkNote
{
    /// <summary>LinkedIn's limit on a note.</summary>
    public const int Limit = 300;

    /// <summary>The ask the approved shape ends on.</summary>
    public const string Ask = "Is it a bad idea to connect?";

    /// <summary>The count LinkedIn's counter shows for the text: its characters with trailing whitespace stripped.</summary>
    public static int Expected(string text) => text.TrimEnd().Length;

    /// <summary>
    /// The posting link an Application row's notes carry, written bare (no scheme, no /application or /confirmation),
    /// for Greenhouse, Ashby and Lever, or null when the row names none of them.
    /// </summary>
    public static string? PostingUrl(string notes) =>
        Posting().Match(notes) is { Success: true } match ? $"{match.Groups["host"].Value}/{match.Groups["path"].Value}" : null;

    /// <summary>True when the text holds a posting link of the three boards; TextCheck lets one through in an invite.</summary>
    public static Regex PostingLink => Posting();

    /// <summary>The reason a paired row waits when its note cannot fit.</summary>
    public const string NoFit = "title does not fit in 300";

    /// <summary>True when the queued note is in the shape <see cref="Build"/> reads: greeting, hook paragraph, tagged link.</summary>
    /// <param name="note">The queued note with its code filled in.</param>
    public static bool Readable(string note) => Parts(note) is not null;

    /// <summary>The note with the role and its link, or null when the queued note is not in the shape this reads or nothing fits.</summary>
    /// <param name="note">The queued note with its code filled in.</param>
    /// <param name="role">The posting's title as its board has it today.</param>
    /// <param name="url">The bare posting link.</param>
    public static string? Build(string note, string role, string url)
    {
        if (Parts(note) is not var (greeting, hook, proof, link))
        {
            return null;
        }
        string title = role.Trim();
        var rungs = new List<(string Body, bool Url, bool Thanks)> { ($"{hook} {proof}".Trim(), true, true), ($"{hook} {proof}".Trim(), true, false) };
        if (proof.Length > 0)
        {
            rungs.Add((hook, true, true));
            rungs.Add((hook, true, false));
            rungs.Add((proof, true, false));
        }
        rungs.Add((rungs[^1].Body, false, false));
        foreach (var (body, withUrl, thanks) in rungs)
        {
            string sentence = withUrl ? $"I saw your {title} posting:\n\n{url}\n{link}" : $"I saw your {title} posting:\n\n{link}";
            string text = $"{greeting}\n\n{body} {sentence}\n\n{Ask}\n\n{(thanks ? "Thanks,\n" : string.Empty)}Steve\n";
            if (Expected(text) < Limit)
            {
                return text;
            }
        }
        return null;
    }

    /// <summary>
    /// RULE 87's mechanical check: true when a LinkedIn note says he applied ("I applied", "applied for", "applied to",
    /// "my application", "submitted") anywhere outside the posting title's own words ("Applied AI Engineer" is no hit).
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="title">The posting's title, or empty.</param>
    public static bool SaysApplied(string note, string title = "") =>
        SaidApplied().IsMatch(title.Trim().Length > 0 ? note.Replace(title.Trim(), " ", StringComparison.OrdinalIgnoreCase) : note);

    private static (string Greeting, string Hook, string Proof, string Link)? Parts(string note)
    {
        string[] blocks = Blocks().Split(note.Trim());
        if (blocks.Length < 4 || !blocks[0].EndsWith(',') || blocks[0].Contains('\n', StringComparison.Ordinal))
        {
            return null;
        }
        string? link = blocks.FirstOrDefault(b => b.Contains("theyard.stevenstout.biz/?r=", StringComparison.OrdinalIgnoreCase) && !b.Contains('\n', StringComparison.Ordinal));
        if (link is null || blocks[1].Contains("theyard.stevenstout.biz", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        string[] sentences = Sentence().Split(blocks[1].Replace('\n', ' ').Trim());
        string hook = sentences[0].Trim();
        return hook.EndsWith('.') ? (blocks[0], hook, string.Join(' ', sentences.Skip(1)).Trim(), link.Trim()) : null;
    }

    [GeneratedRegex(@"\bI applied\b|\bapplied (?:for|to)\b|\bmy application\b|\bsubmitted\b", RegexOptions.IgnoreCase)]
    private static partial Regex SaidApplied();

    [GeneratedRegex(@"(?:https?://)?(?<host>job-boards\.greenhouse\.io|boards\.greenhouse\.io|jobs\.ashbyhq\.com|jobs\.lever\.co)/(?<path>[\w.-]+/(?:jobs/)?[\w-]+)(?:/(?:application|confirmation|apply))?", RegexOptions.IgnoreCase)]
    private static partial Regex Posting();

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex Blocks();

    [GeneratedRegex(@"(?<=[.!?])\s+(?=[A-Z])")]
    private static partial Regex Sentence();
}
