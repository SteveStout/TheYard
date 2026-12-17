using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>
/// The class checks of POLITENO-v1, the drafter classifying and code checking, as DeclineRules does for A and B. P: the
/// quote is in the message and names no role. R: the tracker row the drafter names holds his own pass, is under 60 days
/// old and is the same person or company. H: the quote is in the message, states days on site, and holds the days and the
/// place the no repeats. And two gates every polite no reads: a live process at the company, and a named referral or friend.
/// </summary>
public static partial class PoliteNoRules
{
    /// <summary>A role he passed on comes back as R only within this many days; a live process counts within it too.</summary>
    public const int Days = 60;

    /// <summary>responders.md on the share: a person it names is a referral, a friend or a thread he keeps by hand.</summary>
    public const string Responders = "responders.md";

    /// <summary>Why a request is not class P, or null when it is.</summary>
    /// <param name="request">The drafter's request.</param>
    /// <param name="text">The message's text (for LinkedIn, the thread the item saved).</param>
    public static string? Pitch(DeclineRequest request, string text) =>
        !DeclineRules.Quoted(request.Quote, text) ? "class P: the quote is not in the message"
        : RoleWord().IsMatch(request.Quote) || RoleWord().IsMatch(request.Offer) ? "class P: the quote names a role"
        : null;

    /// <summary>Why a request is not class R, or null when it is.</summary>
    /// <param name="request">The drafter's request.</param>
    /// <param name="text">The message's text.</param>
    /// <param name="name">The sender's name.</param>
    /// <param name="companies">The sender's companies as the screen reads them.</param>
    /// <param name="tracker">The tracker's rows.</param>
    /// <param name="day">The Central day.</param>
    public static string? Repeat(DeclineRequest request, string text, string name, IReadOnlyList<string> companies, IReadOnlyList<string[]> tracker, DateOnly day)
    {
        if (!DeclineRules.Quoted(request.Quote, text))
        {
            return "class R: the quote is not in the message";
        }
        var row = tracker.FirstOrDefault(r => r.Length >= 7 && r[0].Trim() == request.Earlier.Trim());
        if (row is null)
        {
            return "class R: no tracker row has that Count";
        }
        if (!DateOnly.TryParse(row[4].Trim(), CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out var when) || day.DayNumber - when.DayNumber > Days || when > day)
        {
            return $"class R: his pass is not within {Days} days";
        }
        string person = Person(name);
        bool same = (person.Length > 0 && Person(row[1]) == person) || companies.Any(c => c.Trim().Length > 0 && Shared.Applications.ApplicationCap.Same(row[2], c));
        return !same ? "class R: the row is another person and another company"
            : !Passed().IsMatch(row[6]) ? "class R: the row holds no pass of his"
            : null;
    }

    /// <summary>Why a request is not class H, or null when it is.</summary>
    /// <param name="request">The drafter's request.</param>
    /// <param name="text">The message's text.</param>
    public static string? InPerson(DeclineRequest request, string text)
    {
        if (!DeclineRules.Quoted(request.Quote, text))
        {
            return "class H: the quote is not in the message";
        }
        if (!OnSite().IsMatch(request.Quote))
        {
            return "class H: the quote states no days on site";
        }
        if (request.Days > 0 && !Regex.IsMatch(request.Quote, $@"\b(?:{request.Days}|{Number[request.Days]})\b", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1)))
        {
            return "class H: the quote does not hold the days";
        }
        var words = PlaceWord().Matches(request.Place).Select(m => m.Value).Where(w => !Joining.Contains(w, StringComparer.OrdinalIgnoreCase)).ToList();
        return words.Count == 0 || words.Any(w => !text.Contains(w, StringComparison.OrdinalIgnoreCase)) ? "class H: the place is not in the message" : null;
    }

    /// <summary>
    /// Whether the tracker shows a live process at the company: a row of the same company, under 60 days old, whose
    /// Communication or Notes shows a real step (Engaged). A row of the thread the no answers never counts: a no is not
    /// held by the conversation it closes, only by another role or thread at the company (for an agency, the agency).
    /// </summary>
    /// <param name="companies">The sender's companies.</param>
    /// <param name="tracker">The tracker's rows.</param>
    /// <param name="day">The Central day.</param>
    /// <param name="thread">The thread the no answers, as the tracker's notes name it; empty counts every row.</param>
    public static bool LiveProcess(IReadOnlyList<string> companies, IReadOnlyList<string[]> tracker, DateOnly day, string thread = "") =>
        tracker.Where(r => r.Length >= 7 && companies.Any(c => c.Trim().Length > 0 && Shared.Applications.ApplicationCap.Same(r[2], c)))
            .Where(r => DateOnly.TryParse(r[4].Trim(), CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out var when) && day.DayNumber - when.DayNumber <= Days)
            .Where(r => thread.Trim().Length == 0 || !r[6].Contains(thread.Trim(), StringComparison.OrdinalIgnoreCase))
            .Any(r => Engaged(r[3]) || Engaged(r[6]));

    /// <summary>
    /// Whether a tracker cell says a call, an interview, a phone screen or a submittal happened or is booked: a match the
    /// same clause says there is none of ("hold any submittal", "no call", "asked for a call", "before any interview") does
    /// not count, nor does a question about their interview process, the records lane's "no row from a named person" list,
    /// "Steve's call" or "the hiring call", or a call only proposed ("Schedule a phone call", "a bad time for a call?", "a
    /// call may take a week") in a sentence that never says it was booked, accepted or held. Their interview process does
    /// count once he went through it ("after the interview process") or its sentence says it was booked or happened.
    /// </summary>
    /// <param name="cell">The Communication or Notes cell.</param>
    public static bool Engaged(string cell)
    {
        string text = (cell ?? string.Empty).Replace("(a reply, a screen, a call or an interview)", string.Empty, StringComparison.OrdinalIgnoreCase);
        foreach (Match m in EngagedWord().Matches(text))
        {
            string before = text[Math.Max(0, m.Index - 40)..m.Index];
            int cut = before.LastIndexOfAny(['.', ';', ',', '(', ')', '|']);
            if (!Negated().IsMatch(cut >= 0 ? before[(cut + 1)..] : before) && !OnlyWords(text, m, before))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Whether a match is no step: an interview's process asked about, a decision called a call, or a call proposed and never settled in its sentence.</summary>
    private static bool OnlyWords(string text, Match m, string before)
    {
        string after = text[(m.Index + m.Length)..Math.Min(text.Length, m.Index + m.Length + 60)];
        int from = text.LastIndexOfAny(Stops, m.Index) + 1;
        int to = text.IndexOfAny(Stops, m.Index + m.Length);
        bool settled = Settled().IsMatch(text[from..(to < 0 ? text.Length : to)]);
        if (!m.Value.StartsWith("call", StringComparison.OrdinalIgnoreCase))
        {
            return m.Value.StartsWith("interview", StringComparison.OrdinalIgnoreCase) && Process().IsMatch(after) && !settled && !WentThrough().IsMatch(before);
        }
        if (Decision().IsMatch(before))
        {
            return true;
        }
        return (ProposedBefore().IsMatch(before) || ProposedAfter().IsMatch(after)) && !settled;
    }

    private static readonly char[] Stops = ['.', ';', '|', '?'];

    /// <summary>Whether the person is a named referral or a friend: responders.md names them, or a tracker row of theirs says referral, referred, intro or friend.</summary>
    /// <param name="name">The sender's name.</param>
    /// <param name="responders">responders.md's text.</param>
    /// <param name="tracker">The tracker's rows.</param>
    public static bool Referral(string name, string responders, IReadOnlyList<string[]> tracker)
    {
        string person = Person(name);
        return person.Contains(' ', StringComparison.Ordinal)
            && ((responders ?? string.Empty).Contains(person, StringComparison.OrdinalIgnoreCase)
                || tracker.Any(r => r.Length >= 7 && Person(r[1]) == person && Friend().IsMatch(r[6])));
    }

    /// <summary>
    /// A person's name for matching, lower case: the display name with " via LinkedIn" dropped, "Last, First" turned round
    /// when one word stands before the comma, and anything else after a comma (a credential) dropped.
    /// </summary>
    /// <param name="name">The name.</param>
    public static string Person(string name)
    {
        string n = (name ?? string.Empty).Replace(" via LinkedIn", "", StringComparison.OrdinalIgnoreCase);
        int comma = n.IndexOf(',', StringComparison.Ordinal);
        string before = (comma >= 0 ? n[..comma] : n).Trim();
        string after = comma >= 0 ? n[(comma + 1)..].Trim() : "";
        return (before.Length > 0 && !before.Contains(' ', StringComparison.Ordinal) && FirstName().IsMatch(after) ? $"{after} {before}" : before).ToLowerInvariant();
    }

    [GeneratedRegex(@"^[A-Z][a-z][A-Za-z'\-]*$")]
    private static partial Regex FirstName();

    private static readonly string[] Number = ["", "one", "two", "three", "four", "five"];

    private static readonly string[] Joining = ["or", "and", "the"];

    [GeneratedRegex(@"\b(?:role|position|opening|job|hiring|engineer|developer|architect|contract)s?\b", RegexOptions.IgnoreCase)]
    private static partial Regex RoleWord();

    [GeneratedRegex(@"\b(?:pass(?:ed|ing)?|declin\w*|will not work|won't work|not a fit|no thanks)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Passed();

    [GeneratedRegex(@"\b(?:on[- ]?site|in[- ]office|in[- ]person|hybrid)\b", RegexOptions.IgnoreCase)]
    private static partial Regex OnSite();

    [GeneratedRegex(@"[A-Za-z]{2,}")]
    private static partial Regex PlaceWord();

    [GeneratedRegex(@"\b(?:call(?:s|ed)?|phone screen(?:s|ed|ing)?|interview(?:s|ed|ing)?|submittal|submitted)\b", RegexOptions.IgnoreCase)]
    private static partial Regex EngagedWord();

    [GeneratedRegex(@"\b(?:hold|holds|held off|no|not|never|without|until|before|ask(?:s|ed|ing)? for|wants?|instead of)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Negated();

    [GeneratedRegex(@"^\s+(?:process|steps?|rounds?|stages?)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Process();

    [GeneratedRegex(@"(?:\b(?:steve['\u2019]?s|his|her|their|hiring|judgment|on)\s+|\bon-)$", RegexOptions.IgnoreCase)]
    private static partial Regex Decision();

    [GeneratedRegex(@"\b(?:schedule|scheduling|book|set up|propos\w*|offer\w*|suggest\w*|optional|request\w*|invit\w*|open to|open for|time for|hop on|jump on|connect on|get on|intake|pass on|if they|may|might|would|could)\b[^.;|?]{0,40}$", RegexOptions.IgnoreCase)]
    private static partial Regex ProposedBefore();

    [GeneratedRegex(@"^['\u2019""]?\s*(?:ask|request|invite|link|offer\w*|propos\w*|suggest\w*|may|might|could|would|by appointment)\b", RegexOptions.IgnoreCase)]
    private static partial Regex ProposedAfter();

    [GeneratedRegex(@"(?<!\b(?:never|not|not yet|no|yet to be) )\b(?:booked|confirmed|scheduled|accepted|held|took place|completed|happened|had|spoke|talked|attended|joined|went|lasted|yesterday)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Settled();

    [GeneratedRegex(@"\b(?:after|following|during|through(?:out)?|across)\s+(?:(?:the|their|your|our|his|her|an?|this)\s+)?$", RegexOptions.IgnoreCase)]
    private static partial Regex WentThrough();

    [GeneratedRegex(@"\b(?:referral|referred|intro(?:duced|duction)?|friend)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Friend();
}
