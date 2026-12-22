using System.Globalization;
using System.Net;
using JobHunt.Domain.Shared.Applications;

namespace JobHunt.Domain.Features.NetworkLog;

/// <summary>Which second question an email reconnect asks.</summary>
public enum ReconnectQuestion
{
    /// <summary>The conversation was about a role that is still live: "Do you have any status?".</summary>
    Status,

    /// <summary>No specific role, or it closed, moved, or was onsite or hybrid: the remote question.</summary>
    Remote,
}

/// <summary>
/// RECONNECT-v2, the email reconnect in Steve's own shape: the first name, the topic, the
/// question whether to stay in contact, one second question, the one link and his sign-off. No greeting word, no
/// blog-post sentence and no ask for a call. v1's seven portfolio links became the one link to the review page, whose
/// first screen holds the resume and every other page; no word changed. The
/// HTML is Gmail's own div a line, the link printing its address without the scheme; the plain part prints it bare. The
/// link carries the send's one code. It changes only with Steve's yes, and a new version is a new constant.
/// </summary>
public static class ReconnectTemplate
{
    /// <summary>The template's name and version.</summary>
    public const string Version = "RECONNECT-v2";

    /// <summary>The question for a live role.</summary>
    public const string StatusQuestion = "Do you have any status?";

    /// <summary>The question for everything else, and the one asked when unsure.</summary>
    public const string RemoteQuestion = "Has anything fully remote come across your desk?";

    /// <summary>The sentence the topic clause completes.</summary>
    public const string Opening = "It's been a few weeks since we talked about ";

    /// <summary>The question every reconnect asks first.</summary>
    public const string StayInContact = "Is it a bad idea to stay in contact?";

    /// <summary>The one link, carrying the code: the shared Portfolio builder's.</summary>
    /// <param name="code">The send's six-character code.</param>
    public static string Link(string code) => Portfolio.Link(code);

    /// <summary>The reconnect for a person, a topic, the thread's subject, the second question and the send's code.</summary>
    public static FollowUpDraft Render(string firstName, string topicLine, string subject, ReconnectQuestion question, string code)
    {
        string name = (firstName ?? string.Empty).Trim();
        string topic = (topicLine ?? string.Empty).Trim().TrimEnd('.', '!', '?', ';', ',').Trim();
        string second = question == ReconnectQuestion.Status ? StatusQuestion : RemoteQuestion;
        string[] head = [$"{name},", "", $"{Opening}{topic}.", "", StayInContact, "", second, ""];
        string[] tail = ["", "Thanks,", "Steve"];
        string text = string.Join("\n", [.. head, Portfolio.Line(null, code), .. tail]);
        string html = string.Concat(head.Select(Portfolio.Div)) + Portfolio.Html(null, code) + string.Concat(tail.Select(Portfolio.Div));
        return new FollowUpDraft(DraftTemplate.Subject(subject), text, html);
    }

    /// <summary>
    /// The second question from the tracker: the status question only while an application to the company is open,
    /// one in the last 60 days with no REJECTION row after it; the remote question for everything else and when the
    /// company is not known.
    /// </summary>
    /// <param name="company">The row's company or its domain.</param>
    /// <param name="master">The tracker's rows.</param>
    /// <param name="today">The Central day.</param>
    public static ReconnectQuestion QuestionFor(string? company, IReadOnlyList<string[]> master, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(company) || ApplicationCap.Applications(company, master, today) is not { Count: > 0 } open)
        {
            return ReconnectQuestion.Remote;
        }
        int newest = open.Max(a => Count(a.Count));
        bool rejected = master.Any(row => row.Length >= 7 && ApplicationCap.Same(row[2], company) && row[6].TrimStart().StartsWith("REJECTION", StringComparison.OrdinalIgnoreCase) && Count(row[0]) > newest);
        return rejected ? ReconnectQuestion.Remote : ReconnectQuestion.Status;
    }

    private static int Count(string cell) => int.TryParse(cell.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;

    /// <summary>Every check the reconnect fails, empty when it may go: FOLLOWUP-v1's dash, tell, blank and subject checks, a topic sentence that speaks of Steve in the third person, two questions, and the one link carrying the code.</summary>
    /// <param name="draft">The rendered reconnect.</param>
    /// <param name="code">The code its links must carry.</param>
    public static IReadOnlyList<string> Check(FollowUpDraft draft, string code)
    {
        var failed = DraftTemplate.Check(draft with { Text = Questionless(draft.Text) + "?" }).ToList();
        if (draft.Text.StartsWith(",", StringComparison.Ordinal) || draft.Text.Contains("about .", StringComparison.Ordinal))
        {
            failed.Add("blank");
        }
        if (draft.Text.Split('\n').Any(line => line.StartsWith(Opening, StringComparison.Ordinal) && TopicLineRule.ThirdPerson(line)))
        {
            failed.Add("voice");
        }
        if (!draft.Text.Contains(StayInContact, StringComparison.Ordinal) || !(draft.Text.Contains(StatusQuestion, StringComparison.Ordinal) ^ draft.Text.Contains(RemoteQuestion, StringComparison.Ordinal)))
        {
            failed.Add("questions");
        }
        if (code.Length != 6 || !draft.Text.Contains(Link(code), StringComparison.Ordinal) || !draft.Html.Contains(WebUtility.HtmlEncode(Link(code)), StringComparison.Ordinal)
            || draft.Html.Contains(">http", StringComparison.Ordinal))
        {
            failed.Add("links");
        }
        return [.. failed.Distinct(StringComparer.Ordinal)];
    }

    /// <summary>The text with the two questions and the link line taken out, so FOLLOWUP-v1's one-question check reads the rest.</summary>
    private static string Questionless(string text) =>
        string.Join("\n", text.Split('\n').Where(line => line != StayInContact && line != StatusQuestion && line != RemoteQuestion && !line.StartsWith(Portfolio.Site, StringComparison.Ordinal)));
}
