using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>
/// The OUTREACH IS SHORT checks a drafted text must pass before a lane may paste it: no em dash, sixty words or fewer,
/// under 300 characters for an invite note, one tagged link and nothing else linked (an invite note too: since
/// the one-link note it no longer carries the posting link, JobLinkNote), one no-oriented question, and no
/// word of a live process, because anything specific to one is held for his yes. A role that went live in the last 21
/// days of a year (the pounce's budget flag) may ask the timeline question in place of the no-oriented one, because a
/// seat opened then is often money that must be spent before the year closes; no other row may. A text that fails is
/// dropped with its reasons; the program never edits one. The [code] and [First name] placeholders count
/// as they stand, which is at least as long as what fills them. The campaign's Day 7 follow-up is held to its own
/// checks (SequenceProblems): the Function's text, at most one link and that one tagged.
/// </summary>
public static partial class TextCheck
{
    /// <summary>The most words a text may hold.</summary>
    public const int MostWords = 60;

    /// <summary>
    /// Where a sentence ends: the spaces after a period, question mark or exclamation mark, but not after a common
    /// abbreviation (St., Mt., Ft., Dr., Mr., Mrs., Ms., Jr., Sr., Inc., Co., Corp., Ltd.) or a single letter (an initial,
    /// "U.S."), so "led from St. Charles." is one sentence (the 12/17 invite cut at "St.", Count 4647).
    /// </summary>
    public const string SentenceBreak = @"(?<=[.!?])(?<!(?<!\p{L})(?:St|Mt|Ft|Dr|Mr|Mrs|Ms|Jr|Sr|Inc|Co|Corp|Ltd|\p{L})\.)\s+";

    /// <summary>An invite note must be shorter than this.</summary>
    public const int InviteCap = 300;

    /// <summary>The one question a budget-flagged row may ask in place of the no-oriented one.</summary>
    public const string Timeline = "What does your timeline look like for getting someone started?";

    private const char EmDash = (char)0x2014;

    /// <summary>Every check the text fails, empty when it passes.</summary>
    /// <param name="text">The drafted text.</param>
    /// <param name="invite">True for an invite note.</param>
    /// <param name="budget">True for a row whose role carries the budget flag, which may ask <see cref="Timeline"/>.</param>
    public static IReadOnlyList<string> Problems(string text, bool invite, bool budget = false)
    {
        var problems = new List<string>();
        if (text.Contains(EmDash, StringComparison.Ordinal))
        {
            problems.Add("em dash");
        }
        int words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        if (words > MostWords)
        {
            problems.Add($"{words} words");
        }
        // LinkedIn's counter does not count a trailing newline (failure-log 7336).
        if (invite && text.TrimEnd().Length >= InviteCap)
        {
            problems.Add($"{text.TrimEnd().Length} characters");
        }
        int tagged = Tagged().Matches(text).Count;
        string rest = Tagged().Replace(text, string.Empty);
        int bare = Url().Matches(rest).Count;
        if (tagged != 1 || bare != 0)
        {
            problems.Add($"{tagged} tagged links, {bare} other links");
        }
        string prose = rest;
        int questions = prose.Count(c => c == '?');
        if (questions != 1 || !(NoOriented().IsMatch(prose) || (budget && prose.Contains(Timeline, StringComparison.Ordinal))))
        {
            problems.Add($"{questions} questions, no no-oriented ask");
        }
        if (LiveProcess().IsMatch(prose) || Meets().IsMatch(prose))
        {
            problems.Add("names a live process");
        }
        return problems;
    }

    /// <summary>The most words a first follow-up after an accept may hold: SAMPLE 73 with the seven-link block measured 104 and 108 in the reply lane's 11/30 drafts.</summary>
    public const int MostFollowUpWords = 130;

    /// <summary>
    /// Every check a first follow-up after an accept fails, empty when it passes. Its shape is the reply lane's draft of
    /// SAMPLE 73 (Version A or B), not a cold note: a links block where every link on the site carries the one code
    /// make_ref.py minted (Recommendations may be LinkedIn's own address, which is never tagged), the Site link among them,
    /// at most one question, no em dash, no word of a live process, and no file said to be attached, because a pasted
    /// message carries none. OUTREACH IS SHORT's sixty words and one link are a cold note's; held to them, every drafted
    /// follow-up failed.
    /// </summary>
    /// <param name="text">The drafted text.</param>
    public static IReadOnlyList<string> FollowUpProblems(string text)
    {
        var problems = new List<string>();
        if (text.Contains(EmDash, StringComparison.Ordinal))
        {
            problems.Add("em dash");
        }
        int words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        if (words > MostFollowUpWords)
        {
            problems.Add($"{words} words");
        }
        string[] links = [.. text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(token => LinkToken().IsMatch(token))];
        var codes = links.Select(link => SiteCode().Match(link)).Where(match => match.Success).Select(match => match.Groups["code"].Value).Distinct(StringComparer.Ordinal).ToList();
        int other = links.Count(link => !SiteCode().IsMatch(link) && !Recommendations().IsMatch(link));
        if (!Tagged().IsMatch(text) || codes.Count != 1 || other != 0)
        {
            problems.Add($"links: {codes.Count} codes, {other} links off the code{(Tagged().IsMatch(text) ? string.Empty : ", no Site link")}");
        }
        string prose = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(token => !LinkToken().IsMatch(token)));
        int questions = prose.Count(c => c == '?');
        if (questions > 1)
        {
            problems.Add($"{questions} questions");
        }
        if (LiveProcess().IsMatch(prose) || Meets().IsMatch(prose))
        {
            problems.Add("names a live process");
        }
        if (Attached().IsMatch(prose))
        {
            problems.Add("says a file is attached");
        }
        return problems;
    }

    /// <summary>
    /// Every check the campaign's Day 7 follow-up fails, empty when it passes (RULE 25 as amended for the campaign). Its text is
    /// the Function's (SequencePass, ColdLines): Steve's cold follow-up with its one tagged review link, or with COLDFOLLOWUP off
    /// his Day 7 one-liner with none. A second link or an untagged one fails it, and so do an em dash, more than sixty words,
    /// other than one question and a live process.
    /// </summary>
    /// <param name="text">The follow-up's text.</param>
    public static IReadOnlyList<string> SequenceProblems(string text)
    {
        var problems = new List<string>();
        if (text.Contains(EmDash, StringComparison.Ordinal))
        {
            problems.Add("em dash");
        }
        int words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        if (words > MostWords)
        {
            problems.Add($"{words} words");
        }
        // A role's own words may read like a domain ("ASP.NET"), so only an address with a scheme, www or a known host counts here.
        int links = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Count(token => Address().IsMatch(token));
        // COLDFOLLOWUP: the cold text carries exactly one link, the review route with its new code; the
        // Day 7 one-liner it replaces carries none. Any other link, or a second one, fails it.
        if (links > 1 || (links == 1 && Code(text).Length != 6))
        {
            problems.Add($"{links} links, the follow-up carries at most one, tagged");
        }
        // A link's own "?" (the review route's ?view=review&r=) is no question.
        int questions = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Where(token => !Address().IsMatch(token))).Count(c => c == '?');
        if (questions != 1)
        {
            problems.Add($"{questions} questions");
        }
        if (LiveProcess().IsMatch(text) || Meets().IsMatch(text))
        {
            problems.Add("names a live process");
        }
        return problems;
    }

    /// <summary>The code a text's tagged link carries, or an empty string for a [code] placeholder or no link.</summary>
    /// <param name="text">The text.</param>
    public static string Code(string text)
    {
        Match match = Tagged().Match(text);
        string code = match.Success ? match.Groups["code"].Value : string.Empty;
        return code == "[code]" ? string.Empty : code;
    }

    // The review route (make_ref.py's Site link, the one the Check my work line carries) carries the code like the bare one.
    [GeneratedRegex(@"(?:https?://)?theyard\.stevenstout\.biz/\?(?:view=review&)?r=(?<code>[a-z0-9]{6}|\[code\])", RegexOptions.IgnoreCase)]
    private static partial Regex Tagged();

    [GeneratedRegex(@"^(?:https?://)?theyard\.stevenstout\.biz/\S*[?&]r=(?<code>[a-z0-9]{6}|\[code\])\W*$", RegexOptions.IgnoreCase)]
    private static partial Regex SiteCode();

    [GeneratedRegex(@"^(?:https?://)?(?:www\.)?linkedin\.com/in/stevenwstout/details/recommendations/?$", RegexOptions.IgnoreCase)]
    private static partial Regex Recommendations();

    [GeneratedRegex(@"^\W*(?:https?://|www\.)|stevenstout\.biz|linkedin\.com|github\.com", RegexOptions.IgnoreCase)]
    private static partial Regex LinkToken();

    [GeneratedRegex(@"https?://|www\.|\b[\w-]+\.(?:com|biz|io|org|co)/|stevenstout\.biz|linkedin\.com|github\.com", RegexOptions.IgnoreCase)]
    private static partial Regex Address();

    [GeneratedRegex(@"\battached\b", RegexOptions.IgnoreCase)]
    private static partial Regex Attached();

    [GeneratedRegex(@"https?://|www\.|\b[\w-]+\.(com|biz|io|net|org)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Url();

    [GeneratedRegex(@"\b(in process|interview\w*|phone screen|recruiter screen|our (call|conversation|chat)|a call|schedul(?:e|ed|ing)|looking forward)\b", RegexOptions.IgnoreCase)]
    private static partial Regex LiveProcess();

    [GeneratedRegex(@"\b[Mm]eet(ing)? (with )?[A-Z]")]
    private static partial Regex Meets();

    [GeneratedRegex(@"bad (idea|time)|against|ridiculous|opposed", RegexOptions.IgnoreCase)]
    private static partial Regex NoOriented();
}
