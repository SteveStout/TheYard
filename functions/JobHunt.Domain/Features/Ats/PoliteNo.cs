using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>
/// POLITENO-v1, the texts of the polite nos Steve approved by hand and then said send themselves: P, a pitch, in the
/// shape of his first model; R, a role he already passed on, back through another channel, in the shape of his second;
/// H, a role whose sender states in-person days; and B, pay under his floor, on LinkedIn in P's shape. A LinkedIn no
/// carries no link; an email one keeps DECLINE-v2's one Portfolio link under the send's code. None asks a question and
/// none states a number of his. It changes only with Steve's yes, and a new version is a new constant.
/// </summary>
public static partial class PoliteNo
{
    /// <summary>The texts' name and version.</summary>
    public const string Version = "POLITENO-v1";

    /// <summary>The first line of a pitch's no and a LinkedIn rate no.</summary>
    public const string Connected = "Thanks for connecting and for reaching out.";

    /// <summary>The first line of a repeat's no.</summary>
    public const string AsWell = "Thank you for reaching out here as well.";

    /// <summary>The first line of an in-person no.</summary>
    public const string ReachedOut = "Thank you for reaching out.";

    /// <summary>The words after a repeat's or an in-person reason.</summary>
    public const string AsItStands = "so I will pass on it as it stands.";

    /// <summary>The door an in-person no leaves open.</summary>
    public const string Remote = "If it can be fully remote, I am glad to talk.";

    /// <summary>The classes these texts answer.</summary>
    public static readonly IReadOnlyList<DeclineClass> Classes = [DeclineClass.Pitch, DeclineClass.Repeat, DeclineClass.InPerson, DeclineClass.Rate];

    /// <summary>Whether a class is sent in these texts on a channel: P, R and H on both, B on LinkedIn only (email B stays DECLINE-v2).</summary>
    /// <param name="kind">The class.</param>
    /// <param name="linkedIn">True for LinkedIn.</param>
    public static bool Covers(DeclineClass kind, bool linkedIn) => kind is DeclineClass.Pitch or DeclineClass.Repeat or DeclineClass.InPerson || (linkedIn && kind == DeclineClass.Rate);

    /// <summary>The paragraphs between the first name and the sign-off.</summary>
    /// <param name="r">The request, its class one of <see cref="Classes"/>.</param>
    public static IReadOnlyList<string> Body(DeclineRequest r) => r.Class switch
    {
        DeclineClass.Pitch => [$"{Connected} I am not looking for {Plain(r.Offer)} right now, so I will pass."],
        DeclineClass.Rate => [$"{Connected} {DeclineTemplate.RateLine}"],
        DeclineClass.Repeat => [$"{AsWell} We have been talking about this role by {Plain(r.Channel)}.",
            $"{Plain(r.Reason)}, {AsItStands}" + (Plain(r.Condition) is { Length: > 0 } c ? $" If {c}, I am glad to pick it back up by {Plain(r.Channel)}." : "")],
        DeclineClass.InPerson => [$"{ReachedOut} {OnSite(r.Days, r.Place)} will not work for me, {AsItStands} {Remote}"],
        _ => [],
    };

    /// <summary>The in-person words: "Three days a week on site in Denver", or "An onsite role in Denver" when no days are named.</summary>
    /// <param name="days">The days a week the sender states, 0 when none.</param>
    /// <param name="place">The place as the sender writes it.</param>
    public static string OnSite(int days, string place) => days switch
    {
        1 => $"One day a week on site in {Plain(place)}",
        >= 2 and <= 5 => $"{Words[days]} days a week on site in {Plain(place)}",
        _ => $"An onsite role in {Plain(place)}",
    };

    /// <summary>The LinkedIn text: the first name, the class's paragraphs and his sign-off, no link.</summary>
    /// <param name="r">The request.</param>
    public static string LinkedIn(DeclineRequest r) =>
        string.Join("\n", [.. Head(r), .. Tail]);

    /// <summary>The email: the same words, then DECLINE-v2's Portfolio line and the one link under the send's code, then the sign-off.</summary>
    /// <param name="r">The request.</param>
    /// <param name="subject">The message's subject.</param>
    /// <param name="code">The send's code.</param>
    public static DeclineMail Email(DeclineRequest r, string subject, string code)
    {
        string[] head = [.. Head(r), DeclineTemplate.Heading];
        string[] tail = ["", .. Tail];
        string text = string.Join("\n", [.. head, Portfolio.Line(null, code), .. tail]);
        string html = string.Concat(head.Select(Portfolio.Div)) + Portfolio.Html(null, code) + string.Concat(tail.Select(Portfolio.Div));
        return new DeclineMail(ReplyDraft.ReplySubject(subject ?? string.Empty), text, html);
    }

    /// <summary>
    /// Every check a text fails, empty when it may go: no dash, no tell, no blank (an unshaped first name, an empty or odd
    /// field, a brace), no question, no number of his (no digit or dollar outside the link), the links (none on LinkedIn,
    /// exactly the one carrying the send's code on email), and the sign-off and the name with nothing after it.
    /// </summary>
    /// <param name="text">The plain text.</param>
    /// <param name="r">The request it was rendered from.</param>
    /// <param name="code">The send's code; empty for LinkedIn.</param>
    public static IReadOnlyList<string> Check(string text, DeclineRequest r, string code)
    {
        var failed = new List<string>();
        bool linkedIn = code.Length == 0;
        string prose = Link().Replace(text, string.Empty);
        if (text.Contains('\u2014', StringComparison.Ordinal) || text.Contains('\u2013', StringComparison.Ordinal))
        {
            failed.Add("dash");
        }
        if (Tells.Find(text).Count > 0)
        {
            failed.Add("tell");
        }
        string[] lines = text.Split('\n');
        bool fields = r.Class switch
        {
            DeclineClass.Pitch => Field().IsMatch(r.Offer),
            DeclineClass.Repeat => Field().IsMatch(r.Channel) && Reason().IsMatch(r.Reason) && (r.Condition.Length == 0 || Reason().IsMatch(r.Condition)),
            DeclineClass.InPerson => Field().IsMatch(r.Place),
            _ => true,
        };
        if (!fields || !FirstName().IsMatch(lines[0]) || text.IndexOfAny(['{', '}', '[', ']']) >= 0 || text.Contains("  ", StringComparison.Ordinal) || Body(r).Count == 0)
        {
            failed.Add("blank");
        }
        if (prose.Contains('?', StringComparison.Ordinal))
        {
            failed.Add("question");
        }
        if (prose.Any(char.IsDigit) || prose.Contains('$', StringComparison.Ordinal))
        {
            failed.Add("number");
        }
        if (linkedIn ? Link().IsMatch(text) || text.Contains("www.", StringComparison.OrdinalIgnoreCase)
            : code.Length != 6 || !text.Contains(Portfolio.Link(code), StringComparison.Ordinal) || Link().Matches(text).Count != 1)
        {
            failed.Add("links");
        }
        if (lines.Length < 2 || lines[^1] != DeclineTemplate.Name || lines[^2] != DeclineTemplate.SignOff)
        {
            failed.Add("sign-off");
        }
        return failed;
    }

    private static string[] Head(DeclineRequest r) =>
        [$"{r.FirstName.Trim()},", "", .. Body(r).SelectMany(p => new[] { p, "" })];

    private static readonly string[] Tail = [DeclineTemplate.SignOff, DeclineTemplate.Name];

    private static readonly string[] Words = ["", "One", "Two", "Three", "Four", "Five"];

    private static string Plain(string text) => (text ?? string.Empty).Trim().TrimEnd('.', ',', ';', '!');

    /// <summary>A short plain field: letters, spaces and a few joining marks, two to sixty characters, no digit.</summary>
    [GeneratedRegex(@"^[A-Za-z][A-Za-z '&/\-]{1,59}$")]
    private static partial Regex Field();

    /// <summary>A reason or a condition in his words: a plain clause, no digit, no dollar, no question, under 160 characters.</summary>
    [GeneratedRegex(@"^[A-Za-z][A-Za-z ,'&/\-]{5,158}[A-Za-z,.]$")]
    private static partial Regex Reason();

    [GeneratedRegex(@"^[A-Z][A-Za-z'\-]{0,29},$")]
    private static partial Regex FirstName();

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Link();
}
