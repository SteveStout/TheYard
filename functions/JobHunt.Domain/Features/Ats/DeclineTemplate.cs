using System.Net;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>Which decided no a message is: its ReasonLine, and whether the decline asks for an introduction.</summary>
public enum DeclineClass
{
    /// <summary>A, OFF-TARGET: the role's stack or work is outside his.</summary>
    OffTarget,

    /// <summary>B, RATE: the message states pay and its top is under his floor.</summary>
    Rate,

    /// <summary>C, RED: the reply screen holds the sender red; the decline asks nothing.</summary>
    Red,

    /// <summary>P, PITCH: a message selling something, not a role (PoliteNo).</summary>
    Pitch,

    /// <summary>R, REPEAT: a role he already passed on in writing, back through another channel or person (PoliteNo).</summary>
    Repeat,

    /// <summary>H, IN-PERSON: the sender states in writing that the role needs days on site (PoliteNo).</summary>
    InPerson,
}

/// <summary>A decline as it goes out: the subject, the plain part and Gmail's HTML part.</summary>
/// <param name="Subject">Re: and the message's subject.</param>
/// <param name="Text">The plain part.</param>
/// <param name="Html">The HTML part, Gmail's div a line.</param>
public sealed record DeclineMail(string Subject, string Text, string Html);

/// <summary>
/// DECLINE-v2, the one text a decided no is sent in: the first name, the thanks naming the role, one plain reason, the
/// ask for the recruiter who handles his seats (left out of a RED decline, so it asks nothing), the portfolio pitch, the
/// Portfolio line with the one link the shared builder makes under the send's code, and his sign-off. No number of his
/// is ever stated. It changes only with Steve's yes, and a new version is a new constant.
/// </summary>
public static partial class DeclineTemplate
{
    /// <summary>The template's name and version.</summary>
    public const string Version = "DECLINE-v2";

    /// <summary>The ReasonLine of class A.</summary>
    public const string OffTargetLine = "My background is .NET and Azure, so this one is not a fit.";

    /// <summary>The ReasonLine of class B.</summary>
    public const string RateLine = "The rate is below my range, so I will pass on this one.";

    /// <summary>The ReasonLine of class C.</summary>
    public const string RedLine = "I will pass on this one.";

    /// <summary>The paragraph that asks for an introduction, the decline's one question; a RED decline leaves it out.</summary>
    public const string IntroAsk = "I am targeting fully remote Staff, Lead, Principal and engineering management seats on .NET and Azure. Could you put me in touch with the recruiter on your team who handles those roles?";

    /// <summary>The portfolio paragraph.</summary>
    public const string Pitch = "I highly encourage you to check out my portfolio. It shows I can hit the ground running, and it gives you something concrete to put in front of a hiring manager to move me to the top of the pile.";

    /// <summary>The line above the link.</summary>
    public const string Heading = "Portfolio";

    /// <summary>The sign-off word's line.</summary>
    public const string SignOff = "Have a wonderful week,";

    /// <summary>The name every decline signs.</summary>
    public const string Name = "Steve";

    /// <summary>The class's letter, as the decline file, the ledger and the record name it.</summary>
    /// <param name="kind">The class.</param>
    public static string Letter(DeclineClass kind) => kind switch
    {
        DeclineClass.OffTarget => "A", DeclineClass.Rate => "B", DeclineClass.Pitch => "P", DeclineClass.Repeat => "R", DeclineClass.InPerson => "H", _ => "C",
    };

    /// <summary>The class's name for the ledger and the tracker note.</summary>
    /// <param name="kind">The class.</param>
    public static string Label(DeclineClass kind) => LabelOf(Letter(kind));

    /// <summary>A ledger letter's name, for the tracker note.</summary>
    /// <param name="letter">The class's letter.</param>
    public static string LabelOf(string letter) => letter switch
    {
        "A" => "OFF-TARGET", "B" => "RATE", "P" => "PITCH", "R" => "REPEAT", "H" => "IN-PERSON", _ => "RED",
    };

    /// <summary>The class's ReasonLine.</summary>
    /// <param name="kind">The class.</param>
    public static string Reason(DeclineClass kind) => kind switch { DeclineClass.OffTarget => OffTargetLine, DeclineClass.Rate => RateLine, _ => RedLine };

    /// <summary>The decline for a class, a first name, the role title as the sender wrote it, the thread's subject and the send's code.</summary>
    /// <param name="kind">The class.</param>
    /// <param name="firstName">The person's first name.</param>
    /// <param name="roleTitle">The role title as the sender wrote it.</param>
    /// <param name="subject">The message's subject.</param>
    /// <param name="code">The send's six-character code.</param>
    public static DeclineMail Render(DeclineClass kind, string firstName, string roleTitle, string subject, string code)
    {
        string name = (firstName ?? string.Empty).Trim();
        string role = (roleTitle ?? string.Empty).Trim().TrimEnd('.', '!', '?', ';', ',').Trim();
        string[] head = [$"{name},", "", $"Thank you for thinking of me for the {role} role.", "", Reason(kind), ""];
        string[] ask = kind == DeclineClass.Red ? [] : [IntroAsk, ""];
        string[] pitch = [Pitch, "", Heading];
        string[] tail = ["", SignOff, Name];
        string text = string.Join("\n", [.. head, .. ask, .. pitch, Portfolio.Line(null, code), .. tail]);
        string[] lines = [.. head, .. ask, .. pitch];
        string html = string.Concat(lines.Select(Portfolio.Div)) + Portfolio.Html(null, code) + string.Concat(tail.Select(Portfolio.Div));
        return new DeclineMail(ReplyDraft.ReplySubject(subject ?? string.Empty), text, html);
    }

    /// <summary>
    /// Every check the decline fails, empty when it may go: no dash, no tell, no blank (an empty or unshaped first name or
    /// role, a brace), exactly one question for A and B and none for C, the one link carrying the send's code with no
    /// address printed in the HTML, the sign-off and the name with nothing after it, and a one-line Re: subject.
    /// </summary>
    /// <param name="mail">The rendered decline.</param>
    /// <param name="kind">Its class.</param>
    /// <param name="code">The code its link must carry.</param>
    public static IReadOnlyList<string> Check(DeclineMail mail, DeclineClass kind, string code)
    {
        var failed = new List<string>();
        string all = mail.Subject + "\n" + mail.Text;
        if (all.Contains('\u2014', StringComparison.Ordinal) || all.Contains('\u2013', StringComparison.Ordinal))
        {
            failed.Add("dash");
        }
        if (Tells.Find(mail.Text).Count > 0)
        {
            failed.Add("tell");
        }
        string[] lines = mail.Text.Split('\n');
        if (!FirstName().IsMatch(lines[0]) || mail.Text.Contains("the  role", StringComparison.Ordinal) || mail.Text.Contains("for the role.", StringComparison.Ordinal)
            || mail.Text.IndexOfAny(['{', '}', '[', ']']) >= 0)
        {
            failed.Add("blank");
        }
        if (Link().Replace(mail.Text, string.Empty).Count(c => c == '?') != (kind == DeclineClass.Red ? 0 : 1))
        {
            failed.Add("question");
        }
        if (code.Length != 6 || !mail.Text.Contains(Portfolio.Link(code), StringComparison.Ordinal) || Link().Matches(mail.Text).Count != 1
            || !mail.Html.Contains(WebUtility.HtmlEncode(Portfolio.Link(code)), StringComparison.Ordinal) || mail.Html.Contains(">http", StringComparison.Ordinal))
        {
            failed.Add("links");
        }
        if (lines.Length < 2 || lines[^1] != Name || lines[^2] != SignOff)
        {
            failed.Add("sign-off");
        }
        if (mail.Subject.IndexOfAny(['\r', '\n']) >= 0 || mail.Subject.Trim() == "Re:" || !mail.Subject.StartsWith("Re: ", StringComparison.Ordinal))
        {
            failed.Add("subject");
        }
        return failed;
    }

    [GeneratedRegex(@"^[A-Z][A-Za-z'\-]{0,29},$")]
    private static partial Regex FirstName();

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex Link();
}
