using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>
/// Every invite note the program sends leads with "Check my work" (CONVENTIONS, FIRST TOUCHES LEAD WITH "CHECK MY WORK";
/// ADR-119) and, when he has applied to a role at the person's company, names the role by its posting title without ever
/// saying he applied (RULE 87 item 2, "I saw your &lt;Role Title&gt; posting"), and gives a human reason for writing:
/// "and wanted to put a person behind the resume." (CONVENTIONS, A HUMAN REASON FOR WRITING, and its amendment: the
/// title is the posting's own, character for character). It says resume, never application. Since the messages mock's
/// DAY 0 card was approved the note carries one link, the tagged review link, and no posting link:
/// <code>
/// Charley,
///
/// I saw your Technical Lead Manager posting and wanted to put a person behind the resume.
///
/// Built with AI, gated so quality never slides. Check my work in two minutes: theyard.stevenstout.biz/?view=review&amp;r=gupojr
///
/// Is it a bad idea to connect?
///
/// Thanks,
/// Steve
/// </code>
/// A note with no posting (<see cref="Cold"/>) is the hook, the same line, the proof and the ask. The hook is the queued
/// note's first sentence and the proof is the rest of its paragraph; the tagged link is the queued one's code on the review
/// route (make_ref.py's Site link). The title is the board's, never shortened. To stay within LinkedIn's 300 (under it, as
/// TextCheck holds every note) and sixty words, <see cref="Build"/> takes the first rung that fits: the reason with the hook,
/// the proof and "Thanks,"; then without "Thanks,"; then without the proof; then the plain sentence with the hook (a personal
/// hook beats the reason); then the reason with "Thanks,"; the reason alone; the plain sentence alone (the reason beats
/// "Thanks,"). The title sentence and the Check my work line never go: a note that still does not fit is null, and the row
/// waits for the next channel ("title does not fit in 300"). The count is LinkedIn's: the text with trailing whitespace stripped
/// (failure-log 7336, the 11/12 invites).
/// </summary>
public static partial class JobLinkNote
{
    /// <summary>LinkedIn's limit on a note.</summary>
    public const int Limit = 300;

    /// <summary>The ask the approved shape ends on.</summary>
    public const string Ask = "Is it a bad idea to connect?";

    /// <summary>The short form of the Check my work line, which the tagged review link follows on the same line.</summary>
    public const string CheckLine = "Built with AI, gated so quality never slides. Check my work in two minutes:";

    /// <summary>The count LinkedIn's counter shows for the text: its characters with trailing whitespace stripped.</summary>
    public static int Expected(string text) => text.TrimEnd().Length;

    /// <summary>
    /// The posting link an Application row's notes carry, written bare (no scheme, no /application or /confirmation),
    /// for Greenhouse, Ashby and Lever, or null when the row names none of them. A Greenhouse embed link
    /// (embed/job_app?for=&lt;board&gt;&amp;token=&lt;job&gt;, or its /confirmation page) is written as the posting its query names, &lt;host&gt;/&lt;board&gt;/jobs/&lt;job&gt;;
    /// one that names no job is no posting.
    /// </summary>
    public static string? PostingUrl(string notes) =>
        Posting().Match(notes) is { Success: true } match
            ? match.Groups["board"].Success ? $"{match.Groups["host"].Value}/{match.Groups["board"].Value}/jobs/{match.Groups["job"].Value}" : $"{match.Groups["host"].Value}/{match.Groups["path"].Value}"
            : null;

    /// <summary>The reason a paired row waits when its note cannot fit.</summary>
    public const string NoFit = "title does not fit in 300";

    /// <summary>The human reason for writing the title sentence carries when it fits.</summary>
    public const string Reason = "and wanted to put a person behind the resume.";

    /// <summary>The bare review link (make_ref.py's Site link) for a code.</summary>
    /// <param name="code">The send's code.</param>
    public static string Review(string code) => $"theyard.stevenstout.biz/?view=review&r={code}";

    /// <summary>True when the queued note is in the shape <see cref="Build"/> reads: greeting, hook paragraph, tagged link.</summary>
    /// <param name="note">The queued note with its code filled in.</param>
    public static bool Readable(string note) => Parts(note) is not null;

    /// <summary>The note naming the role, with the one tagged link, or null when the queued note is not in the shape this reads or nothing fits.</summary>
    /// <param name="note">The queued note with its code filled in.</param>
    /// <param name="role">The posting's title as its board has it today.</param>
    public static string? Build(string note, string role)
    {
        if (Parts(note) is not var (greeting, hook, proof, code))
        {
            return null;
        }
        string both = $"{hook} {proof}".Trim();
        return First(greeting, role, code, [(true, both, true), (true, both, false), (true, hook, false), (false, hook, false), .. Bare]);
    }

    /// <summary>The rungs with no hook, the last three of <see cref="Build"/>'s and the whole of <see cref="DayZero"/>'s.</summary>
    private static readonly (bool Reason, string Body, bool Thanks)[] Bare = [(true, string.Empty, true), (true, string.Empty, false), (false, string.Empty, false)];

    private static string? First(string greeting, string role, string code, (bool Reason, string Body, bool Thanks)[] rungs) => rungs
        .Select(rung => Join(greeting, $"I saw your {role.Trim()} posting{(rung.Reason ? $" {Reason}" : ".")}\n\n{CheckLine} {Review(code)}", rung.Body, rung.Thanks))
        .FirstOrDefault(Fits);

    /// <summary>
    /// The messages mock's DAY 0 card, for a campaign person no application pairs: the greeting, "I saw your &lt;title&gt;
    /// posting and wanted to put a person behind the resume.", the Check my work line with the tagged link, the ask,
    /// "Thanks," and the name, and nothing of the queued note but its greeting and code. "Thanks," goes first, then the
    /// reason; null when the queued note is not in the shape this reads or the plain card does not fit.
    /// </summary>
    /// <param name="note">The queued note with its code filled in.</param>
    /// <param name="role">The posting's own title.</param>
    public static string? DayZero(string note, string role) =>
        Parts(note) is var (greeting, _, _, code) ? First(greeting, role, code, Bare) : null;

    /// <summary>
    /// The note for a row with no posting to name: the hook, the Check my work line with the review link, the proof and the
    /// ask, down the same ladder; null when the queued note is not in the shape this reads.
    /// </summary>
    /// <param name="note">The queued note with its code filled in.</param>
    public static string? Cold(string note)
    {
        if (Parts(note) is not var (greeting, hook, proof, code))
        {
            return null;
        }
        string check = $"{CheckLine} {Review(code)}";
        (string Hook, string Proof, bool Thanks)[] rungs = [(hook, proof, true), (hook, proof, false), (hook, string.Empty, false), (string.Empty, string.Empty, false)];
        foreach (var (first, rest, thanks) in rungs)
        {
            string text = Join(greeting, first.Length > 0 ? $"{first}\n\n{check}" : check, rest, thanks);
            if (Fits(text))
            {
                return text;
            }
        }
        return null;
    }

    private static string Join(string greeting, string lead, string body, bool thanks) =>
        string.Join("\n\n", new[] { greeting, lead, body, Ask }.Where(part => part.Length > 0)) + $"\n\n{(thanks ? "Thanks,\n" : string.Empty)}Steve\n";

    private static bool Fits(string text) =>
        Expected(text) < Limit && text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length <= TextCheck.MostWords;

    /// <summary>
    /// RULE 87's mechanical check: true when a LinkedIn note says he applied ("I applied", "applied for", "applied to",
    /// "my application", "submitted") anywhere outside the posting title's own words ("Applied AI Engineer" is no hit).
    /// </summary>
    /// <param name="note">The note.</param>
    /// <param name="title">The posting's title, or empty.</param>
    public static bool SaysApplied(string note, string title = "") =>
        SaidApplied().IsMatch(title.Trim().Length > 0 ? note.Replace(title.Trim(), " ", StringComparison.OrdinalIgnoreCase) : note);

    private static (string Greeting, string Hook, string Proof, string Code)? Parts(string note)
    {
        string[] blocks = [.. Blocks().Split(note.Trim()).Where(block => !block.Contains(CheckLine, StringComparison.Ordinal))];
        if (blocks.Length < 4 || !blocks[0].EndsWith(',') || blocks[0].Contains('\n', StringComparison.Ordinal))
        {
            return null;
        }
        string code = TextCheck.Code(note);
        if (code.Length == 0 || blocks[1].Contains("theyard.stevenstout.biz", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        string[] sentences = Sentence().Split(blocks[1].Replace('\n', ' ').Trim());
        string hook = sentences[0].Trim();
        return hook.EndsWith('.') ? (blocks[0], hook, string.Join(' ', sentences.Skip(1)).Trim(), code) : null;
    }

    [GeneratedRegex(@"\bI applied\b|\bapplied (?:for|to)\b|\bmy application\b|\bsubmitted\b", RegexOptions.IgnoreCase)]
    private static partial Regex SaidApplied();

    [GeneratedRegex(@"(?:https?://)?(?<host>job-boards\.greenhouse\.io|boards\.greenhouse\.io|jobs\.ashbyhq\.com|jobs\.lever\.co)/(?:embed/job_app(?:/confirmation)?\?(?=\S*?\bfor=(?<board>[\w-]+))(?=\S*?\btoken=(?<job>\d+))|(?!embed/)(?<path>[\w.-]+/(?:jobs/)?[\w-]+)(?:/(?:application|confirmation|apply))?)", RegexOptions.IgnoreCase)]
    private static partial Regex Posting();

    [GeneratedRegex(@"\n\s*\n")]
    private static partial Regex Blocks();

    [GeneratedRegex(TextCheck.SentenceBreak + "(?=[A-Z])")]
    private static partial Regex Sentence();
}
