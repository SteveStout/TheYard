using System.Net;

namespace JobHunt.Domain.Shared.Mail;

/// <summary>
/// The one link every email of Steve's carries, one builder for the reconnect and the reply drafts: the review page with
/// the send's code, whose first screen holds the resume and every other page, so no other link is needed. The words before it are the template's or the
/// drafter's, never this builder's: a line given a lead-in sentence carries it, then the link. The plain part prints the
/// address bare; the HTML part prints it without its scheme and keeps the whole address in the href, so no address
/// starting "http" shows in the HTML.
/// </summary>
public static class Portfolio
{
    /// <summary>The site every link opens.</summary>
    public const string Site = "https://theyard.stevenstout.biz";

    /// <summary>The one link: the review page, carrying the send's code.</summary>
    /// <param name="code">The send's six-character code.</param>
    public static string Link(string code) => $"{Site}/?view=review&r={code}";

    /// <summary>The plain line: the lead-in a template or drafter gives and the bare address after it, or the address alone.</summary>
    /// <param name="lead">The sentence before the link, plain text, or null for the address alone.</param>
    /// <param name="code">The send's code.</param>
    public static string Line(string? lead, string code) => string.IsNullOrWhiteSpace(lead) ? Link(code) : $"{lead.TrimEnd()} {Link(code)}";

    /// <summary>The link as the HTML part draws it: the address without its scheme as the words, the whole address in the href.</summary>
    /// <param name="code">The send's code.</param>
    public static string Anchor(string code) =>
        $"<a href=\"{WebUtility.HtmlEncode(Link(code))}\">{WebUtility.HtmlEncode(Link(code)["https://".Length..])}</a>";

    /// <summary>The HTML part's line: Gmail's div holding the lead-in, already HTML, then the link; or the link alone.</summary>
    /// <param name="leadHtml">The sentence before the link as HTML, or null for the link alone.</param>
    /// <param name="code">The send's code.</param>
    public static string Html(string? leadHtml, string code) =>
        string.IsNullOrWhiteSpace(leadHtml) ? $"<div>{Anchor(code)}</div>" : $"<div>{leadHtml.TrimEnd()} {Anchor(code)}</div>";

    /// <summary>One line of a message as Gmail writes it: a div, or a div holding a break for a blank line.</summary>
    /// <param name="line">The line, plain text.</param>
    public static string Div(string line) => line.Length == 0 ? "<div><br></div>" : $"<div>{WebUtility.HtmlEncode(line)}</div>";
}
