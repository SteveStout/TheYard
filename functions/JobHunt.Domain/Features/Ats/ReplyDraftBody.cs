using System.Net;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>A written draft as the placer reads it: the prose from the greeting on, its sign-off word, and whether a NO-LINKS line stands above the greeting.</summary>
/// <param name="Prose">The greeting line to the last body paragraph, no sign-off.</param>
/// <param name="SignOff">The sign-off word's line ("Thanks,").</param>
/// <param name="NoLinks">A NO-LINKS: line above the greeting names the logistics carve-out, so no Portfolio block goes in.</param>
/// <param name="Refused">Why the draft is not placed as written, or null when it may be.</param>
public sealed record ReplyText(string Prose, string SignOff, bool NoLinks, string? Refused = null);

/// <summary>The mail a draft becomes: the plain part and Gmail's HTML part.</summary>
/// <param name="Text">The plain part.</param>
/// <param name="Html">The HTML part.</param>
public sealed record ReplyMail(string Text, string Html);

/// <summary>
/// What of a draft file reaches Gmail. The drafter writes header lines (OBJECTIVE:, NO-LINKS:, SEND ON:) above a bare
/// "Name," greeting, then prose and a sign-off; only the greeting onward is placed, and the header lines are read as
/// fields. A draft is refused, with the reason its row carries after "needs fix: ", when it has no greeting line, when a
/// note to Steve or an OBJECTIVE line sits in the body, when the body types its own portfolio address or a google.com/url
/// one, or when the line after the sign-off word is not "Steve". The one link is never the drafter's: it is built here,
/// from the shared Portfolio builder, after the drafter's lead-in line ("You can confirm who I am and see my work in two
/// minutes:", any line ending "two minutes:"), or on its own line between the last paragraph and the sign-off when the
/// draft has no lead-in, unless NO-LINKS stands.
/// </summary>
public static partial class ReplyDraftBody
{
    /// <summary>No bare "Name," line opens the body.</summary>
    public const string NoGreeting = "no greeting";

    /// <summary>A bracketed note to Steve, or an OBJECTIVE line, sits in the body.</summary>
    public const string NoteInBody = "note in body";

    /// <summary>The drafter typed a portfolio address, or a google.com/url one, into the body.</summary>
    public const string LinksInBody = "links in body";

    /// <summary>No sign-off word, or the line after it is not exactly the name.</summary>
    public const string SignOffWrong = "sign-off";

    /// <summary>A no or a below-range reply a drafter wrote in its own words: those go out only in their class's fixed text.</summary>
    public const string FreeNo = "a no in free text; write its decline file, the Function reads the gates and the words are fixed";

    /// <summary>The name every email signs.</summary>
    public const string Name = "Steve";

    /// <summary>The sign-off words check_draft.py reads as the body's end.</summary>
    public static readonly IReadOnlyList<string> SignOffs = ["Thanks,", "Thank you,", "Best,", "Regards,", "Have a wonderful week,"];

    /// <summary>The draft read for placing, or null while the file is empty.</summary>
    /// <param name="draft">The draft file's text.</param>
    public static ReplyText? Read(string draft)
    {
        string[] lines = draft.Replace("\r", "", StringComparison.Ordinal).Trim().Split('\n');
        if (lines is [""])
        {
            return null;
        }
        int greeting = Array.FindIndex(lines, l => Greeting().IsMatch(l.Trim()) && !SignOffs.Contains(l.Trim()));
        if (greeting < 0)
        {
            return new ReplyText(string.Empty, string.Empty, false, NoGreeting);
        }
        bool noLinks = lines[..greeting].Any(l => NoLinksLine().IsMatch(l.Trim()));
        string[] body = lines[greeting..];
        string all = string.Join("\n", body);
        int sign = Array.FindLastIndex(body, l => SignOffs.Contains(l.Trim()));
        string prose = string.Join("\n", sign < 0 ? body : body[..sign]).TrimEnd();
        string? refused = HoldsNote(all) ? NoteInBody
            : TypedLink().IsMatch(all) ? LinksInBody
            : sign < 0 || body[(sign + 1)..].Where(l => l.Trim().Length > 0).Select(l => l.Trim()).ToArray() is not [Name] ? SignOffWrong
            : null;
        return new ReplyText(prose, sign < 0 ? string.Empty : body[sign].Trim(), noLinks, refused);
    }

    /// <summary>True when a bracketed note to Steve or an OBJECTIVE line sits in the text; the drop folder (DraftDrop) refuses on the same two.</summary>
    /// <param name="text">The body as it would be placed.</param>
    public static bool HoldsNote(string text) => Note().IsMatch(text) || Objective().IsMatch(text);

    /// <summary>
    /// Whether a draft's own words are a no or a below-range reply: "I will pass", "going to pass", "pass on this one" (never
    /// "pass it along" or "pass my resume to"), or a figure called below his range.
    /// </summary>
    /// <param name="prose">The draft's prose.</param>
    /// <param name="lowball">True when the below-range reply goes out by itself; in shadow a drafter still says the figure is below his range.</param>
    public static bool FreeDecline(string prose, bool lowball) => Passing().IsMatch(prose ?? string.Empty) || (lowball && BelowRange().IsMatch(prose ?? string.Empty));

    /// <summary>
    /// The mail for a draft that may be placed: its prose with the one link carrying the code after the drafter's lead-in
    /// line, or, with no lead-in, the prose, a blank line and the link alone; then a blank line and the sign-off with the
    /// name. No link and no line for it when the code is null, for NO-LINKS. A **bold** span is bold in the HTML and plain
    /// in the text.
    /// </summary>
    /// <param name="reply">The draft as read.</param>
    /// <param name="code">The send's code, or null for no link.</param>
    public static ReplyMail Mail(ReplyText reply, string? code)
    {
        string[] prose = reply.Prose.Split('\n');
        string[] tail = ["", reply.SignOff, Name];
        int lead = code is null ? -1 : Array.FindLastIndex(prose, l => LeadIn().IsMatch(l));
        IReadOnlyList<string> alone = code is null || lead >= 0 ? [] : ["", Portfolio.Line(null, code)];
        string text = string.Join("\n", [.. prose.Select((l, i) => i == lead ? Portfolio.Line(Plain(l), code!) : Plain(l)), .. alone, .. tail]);
        string html = string.Concat(prose.Select((l, i) => i == lead ? Portfolio.Html(Inline(l), code!) : Div(l)))
            + (alone.Count == 0 ? string.Empty : "<div><br></div>" + Portfolio.Html(null, code!)) + string.Concat(tail.Select(Div));
        return new ReplyMail(text, html);
    }

    /// <summary>One prose line as Gmail's div, its **bold** spans as b.</summary>
    private static string Div(string line) => line.Trim().Length == 0 ? "<div><br></div>" : $"<div>{Inline(line)}</div>";

    /// <summary>One prose line as HTML, its **bold** spans as b.</summary>
    private static string Inline(string line) => Bold().Replace(WebUtility.HtmlEncode(line), "<b>$1</b>");

    /// <summary>One prose line as plain text, its **bold** marks taken out.</summary>
    private static string Plain(string line) => Bold().Replace(line, "$1");

    [GeneratedRegex(@"\btwo minutes:\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex LeadIn();

    [GeneratedRegex(@"^[A-Z][a-zA-Z.\- ]{1,30},\s*$")]
    private static partial Regex Greeting();

    [GeneratedRegex(@"^NO-LINKS:(?=.*\b10/29\b)(?=.*\blogistic)", RegexOptions.IgnoreCase)]
    private static partial Regex NoLinksLine();

    [GeneratedRegex(@"\[\s*(note to steve|steve\s*:)", RegexOptions.IgnoreCase)]
    private static partial Regex Note();

    [GeneratedRegex(@"^\s*OBJECTIVE\s*:", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex Objective();

    [GeneratedRegex(@"stevenstout\.biz|linkedin\.com/in/stevenwstout|google\.com/url", RegexOptions.IgnoreCase)]
    private static partial Regex TypedLink();

    [GeneratedRegex(@"(?:\b(?:will|going to|have to|need to|must|should)\s+pass\b(?!\s+(?:it|them|that|this|these|along|your|my|his|her|their|you)\b)|\bpass(?:ing)?(?=\s+on\s+(?:this|that|the|it)\b))(?!\s+on\s+(?:(?:this|that|the|these|your|my)\s+)?(?:details?|info\w*|messages?|word|names?|notes?|posting|links?|resumes?|leads?)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Passing();

    [GeneratedRegex(@"\b(?:is|sits|are|falls|comes in)\s+(?:below|under)\s+my\s+range\b", RegexOptions.IgnoreCase)]
    private static partial Regex BelowRange();

    [GeneratedRegex(@"\*\*([^*\n]+)\*\*")]
    private static partial Regex Bold();
}
