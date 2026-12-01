using System.Net;

namespace JobHunt.Domain.Shared.Mail;

/// <summary>
/// The Portfolio block every email of Steve's carries, one builder for the reconnect (RECONNECT-v1) and the reply drafts:
/// a bold Portfolio heading over a bulleted list of seven bold labels, each a link that never prints its address, every
/// link carrying the send's one code (the recommendations page through its counted pass-through). The plain part says the
/// same lines with each address after its label.
/// </summary>
public static class Portfolio
{
    /// <summary>The site every link opens.</summary>
    public const string Site = "https://theyard.stevenstout.biz";

    /// <summary>The block's heading.</summary>
    public const string Heading = "Portfolio";

    /// <summary>The seven links in their order, Blog after About, each carrying the code.</summary>
    /// <param name="code">The send's six-character code.</param>
    public static IReadOnlyList<(string Label, string Url)> Links(string code) =>
    [
        ("Resume", $"{Site}/?view=review&r={code}"),
        ("Site", $"{Site}/?r={code}"),
        ("GitHub", $"{Site}/api/go/github?r={code}"),
        ("LinkedIn ✓ identity verified", $"{Site}/api/go/linkedin?r={code}"),
        ("About", $"{Site}/?doc=author&r={code}"),
        ("Blog", $"{Site}/?view=blog&r={code}"),
        ("Recommendations", $"{Site}/api/go/linkedin-recs?r={code}"),
    ];

    /// <summary>The plain part's lines: the heading, then each label with its address after it.</summary>
    /// <param name="code">The send's code.</param>
    public static IReadOnlyList<string> Lines(string code) => [Heading, .. Links(code).Select(l => $"{l.Label} -> {l.Url}")];

    /// <summary>The HTML part: Gmail's div for the bold heading, then the links as a bulleted list.</summary>
    /// <param name="code">The send's code.</param>
    public static string Html(string code) => $"<div><b>{Heading}</b></div><ul>" + string.Concat(Links(code).Select(Item)) + "</ul>";

    /// <summary>One line of a message as Gmail writes it: a div, or a div holding a break for a blank line.</summary>
    /// <param name="line">The line, plain text.</param>
    public static string Div(string line) => line.Length == 0 ? "<div><br></div>" : $"<div>{WebUtility.HtmlEncode(line)}</div>";

    /// <summary>
    /// One link as a bulleted bold label: a label with a check mark ("LinkedIn ✓ identity verified") links its first word
    /// alone and the words after the mark read as plain text after the link.
    /// </summary>
    private static string Item((string Label, string Url) link)
    {
        int mark = link.Label.IndexOf(" ✓ ", StringComparison.Ordinal);
        string linked = mark < 0 ? link.Label : link.Label[..mark];
        string after = mark < 0 ? string.Empty : WebUtility.HtmlEncode(link.Label[mark..]);
        return $"<li><a href=\"{WebUtility.HtmlEncode(link.Url)}\"><b>{linked}</b></a>{after}</li>";
    }
}
