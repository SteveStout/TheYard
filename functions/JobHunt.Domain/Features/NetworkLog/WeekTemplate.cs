using System.Net;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.NetworkLog;

/// <summary>
/// FOLLOWUP7-v1, RULE 89 item 6: the reconnect shape in his own words, with "a week" in place of "a few weeks" and no
/// contraction, the topic in his words, the stay-in-contact question, the status question, the one tagged link and his
/// sign-off. It changes only with his yes, and a new version is a new constant. Check is what a draft must pass before
/// it is written anywhere: the exact text, no dash of the model's kind, no contraction, no tell, no blank, the link
/// carrying its code.
/// </summary>
public static partial class WeekTemplate
{
    /// <summary>The template's name and version.</summary>
    public const string Version = "FOLLOWUP7-v1";

    /// <summary>The opening sentence before the topic.</summary>
    public const string Opening = "It has been a week since we talked about";

    /// <summary>The second question, a live process's.</summary>
    public const string Status = ReconnectTemplate.StatusQuestion;

    /// <summary>The follow-up for a person, a topic, the thread's subject and the draft's code.</summary>
    public static FollowUpDraft Render(string firstName, string topicLine, string subject, string code)
    {
        string name = (firstName ?? string.Empty).Trim();
        string topic = Topic(topicLine);
        string[] head = [$"{name},", "", $"{Opening} {topic}.", "", ReconnectTemplate.StayInContact, "", Status, ""];
        string[] tail = ["", "Thanks,", "Steve"];
        string text = string.Join("\n", [.. head, Portfolio.Line(null, code), .. tail]);
        string html = string.Concat(head.Select(Portfolio.Div)) + Portfolio.Html(null, code) + string.Concat(tail.Select(Portfolio.Div));
        return new FollowUpDraft(DraftTemplate.Subject(subject), text, html);
    }

    /// <summary>The topic as the sentence carries it: trimmed, its end punctuation taken off.</summary>
    public static string Topic(string topicLine) => (topicLine ?? string.Empty).Trim().TrimEnd('.', '!', '?', ';', ',').Trim();

    /// <summary>Every check the draft fails, empty when it may be written.</summary>
    /// <param name="draft">The rendered draft.</param>
    /// <param name="firstName">The greeting's name.</param>
    /// <param name="topicLine">The topic it was rendered with.</param>
    /// <param name="code">The code its link must carry.</param>
    public static IReadOnlyList<string> Check(FollowUpDraft draft, string firstName, string topicLine, string code)
    {
        var failed = new List<string>();
        string all = draft.Subject + "\n" + draft.Text;
        if (all.Contains('\u2014', StringComparison.Ordinal) || all.Contains('\u2013', StringComparison.Ordinal))
        {
            failed.Add("dash");
        }
        if (Contraction().IsMatch(draft.Text.Replace(Portfolio.Link(code), string.Empty, StringComparison.Ordinal)))
        {
            failed.Add("contraction");
        }
        if (Tells.Find(draft.Text).Count > 0)
        {
            failed.Add("tell");
        }
        if ((firstName ?? string.Empty).Trim().Length == 0 || Topic(topicLine).Length == 0 || draft.Text.Contains('{', StringComparison.Ordinal))
        {
            failed.Add("blank");
        }
        if (code.Length != 6 || !draft.Text.Contains(Portfolio.Link(code), StringComparison.Ordinal) || !draft.Html.Contains(WebUtility.HtmlEncode(Portfolio.Link(code)), StringComparison.Ordinal))
        {
            failed.Add("links");
        }
        if (failed.Count == 0 && draft != Render(firstName!, topicLine, draft.Subject, code))
        {
            failed.Add("template");
        }
        if (draft.Subject.IndexOfAny(['\r', '\n']) >= 0 || draft.Subject.Trim() == "Re:" || !draft.Subject.StartsWith("Re: ", StringComparison.Ordinal))
        {
            failed.Add("subject");
        }
        return failed;
    }

    [GeneratedRegex(@"\b(\w+n['\u2019]t|(it|that|there|here|what|who|he|she|let|where)['\u2019]s|\w+['\u2019](re|ve|ll|d|m))\b", RegexOptions.IgnoreCase)]
    private static partial Regex Contraction();
}
