using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>
/// LOWBALL-v1, the one text a below-range reply goes out in on both channels (class B): stated pay whose top is under his
/// ask gets a thank-you, their figure exactly as they wrote it, his targets, the portfolio line with the one link under the
/// send's code, and one question that keeps the door open (or, when they state days in person, one question about making
/// it fully remote). It never states a number of his and never says "pass". It changes only with Steve's yes, and a new
/// version is a new constant.
/// </summary>
public static partial class Lowball
{
    /// <summary>The text's name and version.</summary>
    public const string Version = "LOWBALL-v1";

    /// <summary>The thanks in a thread Steve has written in.</summary>
    public const string Quick = "Thank you for getting the details so quickly.";

    /// <summary>His targets.</summary>
    public const string Targets = "I am targeting remote Staff and Lead roles, and I am also open to engineering management.";

    /// <summary>The portfolio line, bold: Unicode sans-serif bold on LinkedIn, a b tag in email.</summary>
    public const string Heading = "My portfolio and resume are here.";

    /// <summary>The question that keeps the door open.</summary>
    public const string KeepInMind = "Is it a bad idea to keep me in mind when one of those crosses your desk?";

    /// <summary>The question in its place when the message states days in person.</summary>
    public const string Flexibility = "How much flexibility is there to make this one fully remote?";

    /// <summary>The thanks on a first touch.</summary>
    /// <param name="role">The role title as the sender wrote it.</param>
    public static string Thinking(string role) => $"Thank you for thinking of me for the {Plain(role)} role.";

    /// <summary>The figure line, their figure exactly as they wrote it.</summary>
    /// <param name="figure">The pay as the sender wrote it.</param>
    public static string FigureLine(string figure) => $"The {(figure ?? string.Empty).Trim()} sits below my range.";

    /// <summary>Text in Unicode's mathematical sans-serif bold, the bold LinkedIn's message box keeps.</summary>
    /// <param name="text">Plain text.</param>
    public static string Bold(string text)
    {
        var bold = new StringBuilder();
        foreach (char c in text ?? string.Empty)
        {
            bold.Append(c switch
            {
                >= 'A' and <= 'Z' => char.ConvertFromUtf32(0x1D5D4 + (c - 'A')),
                >= 'a' and <= 'z' => char.ConvertFromUtf32(0x1D5EE + (c - 'a')),
                >= '0' and <= '9' => char.ConvertFromUtf32(0x1D7EC + (c - '0')),
                _ => c.ToString(),
            });
        }
        return bold.ToString();
    }

    /// <summary>The lines from the first name through the targets, before the portfolio line.</summary>
    /// <param name="r">The request, class B.</param>
    /// <param name="steveWrote">True when a message of Steve's is in the thread.</param>
    public static IReadOnlyList<string> Head(DeclineRequest r, bool steveWrote)
    {
        var lines = new List<string> { $"{r.FirstName.Trim()},", "", steveWrote ? Quick : Thinking(r.Role), "", FigureLine(r.Figure) };
        if (InPerson(r))
        {
            lines.Add(Flexibility);
        }
        lines.AddRange(["", Targets, ""]);
        return lines;
    }

    /// <summary>The LinkedIn text: the head, the bold portfolio line, the link, the question unless they state days in person, and the sign-off.</summary>
    /// <param name="r">The request.</param>
    /// <param name="steveWrote">True when a message of Steve's is in the thread.</param>
    /// <param name="code">The send's code.</param>
    public static string LinkedIn(DeclineRequest r, bool steveWrote, string code) =>
        string.Join("\n", [.. Head(r, steveWrote), Bold(Heading), Portfolio.Link(code), .. Close(r)]);

    /// <summary>The email: the same lines, the portfolio line in a b tag in the HTML part, the link from the shared builder.</summary>
    /// <param name="r">The request.</param>
    /// <param name="steveWrote">True when a message of Steve's is in the thread.</param>
    /// <param name="subject">The message's subject.</param>
    /// <param name="code">The send's code.</param>
    public static DeclineMail Email(DeclineRequest r, bool steveWrote, string subject, string code)
    {
        var head = Head(r, steveWrote);
        var close = Close(r);
        string text = string.Join("\n", [.. head, Heading, Portfolio.Link(code), .. close]);
        string html = string.Concat(head.Select(Portfolio.Div)) + $"<div><b>{WebUtility.HtmlEncode(Heading)}</b></div>" + Portfolio.Html(null, code) + string.Concat(close.Select(Portfolio.Div));
        return new DeclineMail(ReplyDraft.ReplySubject(subject ?? string.Empty), text, html);
    }

    /// <summary>
    /// Every check a text fails, empty when it may go: no dash outside their figure, no tell, no blank (an unshaped first
    /// name, an odd role or figure, a brace), exactly one question, no number of his (no digit or dollar outside their
    /// figure, the role and the link), no "pass", the portfolio line and exactly the one link carrying the send's code, and
    /// the sign-off and the name with nothing after it.
    /// </summary>
    /// <param name="text">The plain text.</param>
    /// <param name="r">The request it was rendered from.</param>
    /// <param name="code">The send's code.</param>
    public static IReadOnlyList<string> Check(string text, DeclineRequest r, string code)
    {
        var failed = new List<string>();
        string figure = (r.Figure ?? string.Empty).Trim();
        string prose = Link().Replace(text ?? string.Empty, string.Empty);
        string bare = figure.Length > 0 ? prose.Replace(figure, string.Empty, StringComparison.Ordinal) : prose;
        string mine = r.Role.Trim().Length > 0 ? bare.Replace(Plain(r.Role), string.Empty, StringComparison.Ordinal) : bare;
        if ((text ?? string.Empty).Contains('\u2014', StringComparison.Ordinal) || bare.Contains('\u2013', StringComparison.Ordinal))
        {
            failed.Add("dash");
        }
        if (Tells.Find(text ?? string.Empty).Count > 0)
        {
            failed.Add("tell");
        }
        string[] lines = (text ?? string.Empty).Split('\n');
        if (!FirstName().IsMatch(lines[0]) || !FigureShape().IsMatch(figure) || (r.Role.Trim().Length > 0 && !RoleShape().IsMatch(Plain(r.Role)))
            || (text ?? string.Empty).IndexOfAny(['{', '}', '[', ']']) >= 0 || (text ?? string.Empty).Contains("  ", StringComparison.Ordinal)
            || (text ?? string.Empty).Contains("for the  role", StringComparison.Ordinal) || (text ?? string.Empty).Contains("for the role.", StringComparison.Ordinal))
        {
            failed.Add("blank");
        }
        if (bare.Count(c => c == '?') != 1)
        {
            failed.Add("question");
        }
        if (mine.Any(char.IsDigit) || mine.Contains('$', StringComparison.Ordinal))
        {
            failed.Add("number");
        }
        if (Pass().IsMatch(bare))
        {
            failed.Add("pass");
        }
        if (code.Length != 6 || !(text ?? string.Empty).Contains(Portfolio.Link(code), StringComparison.Ordinal) || Link().Matches(text ?? string.Empty).Count != 1
            || !((text ?? string.Empty).Contains(Heading, StringComparison.Ordinal) || (text ?? string.Empty).Contains(Bold(Heading), StringComparison.Ordinal)))
        {
            failed.Add("links");
        }
        if (lines.Length < 2 || lines[^1] != DeclineTemplate.Name || lines[^2] != DeclineTemplate.SignOff)
        {
            failed.Add("sign-off");
        }
        return failed;
    }

    /// <summary>True when the request carries the sentence stating days in person.</summary>
    /// <param name="r">The request.</param>
    public static bool InPerson(DeclineRequest r) => (r.Onsite ?? string.Empty).Trim().Length > 0;

    private static string[] Close(DeclineRequest r) =>
        InPerson(r) ? ["", DeclineTemplate.SignOff, DeclineTemplate.Name] : ["", KeepInMind, "", DeclineTemplate.SignOff, DeclineTemplate.Name];

    private static string Plain(string text) => (text ?? string.Empty).Trim().TrimEnd('.', ',', ';', '!', '?');

    [GeneratedRegex(@"^[A-Z][A-Za-z'\-]{0,29},$")]
    private static partial Regex FirstName();

    /// <summary>Their figure: a short line holding a digit, no question, no brace, no line break.</summary>
    [GeneratedRegex(@"^(?=.*\d)[^\n?{}\[\]]{2,40}$")]
    private static partial Regex FigureShape();

    /// <summary>A role title as a sender writes one: letters, digits and a few joining marks, up to eighty characters.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9 .#+/&(),'\-]{1,79}$")]
    private static partial Regex RoleShape();

    [GeneratedRegex(@"\bpass(?:ed|ing)?\b", RegexOptions.IgnoreCase)]
    private static partial Regex Pass();

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Link();
}
