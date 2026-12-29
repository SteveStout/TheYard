using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using JobHunt.Domain.Shared.Mail;
using JobHunt.Domain.Shared.Writing;

namespace JobHunt.Domain.Features.Campaign;

/// <summary>One proven blank for a person: the value and where it was read. A value with no source is no value.</summary>
/// <param name="Value">The words that go in the text.</param>
/// <param name="Source">Where they were read: a posting or profile address, or a dated news item.</param>
public sealed record ProvenBlank(string Value, string Source);

/// <summary>The blanks the share holds for one person: a thing in common and a need, each with its source, or null.</summary>
/// <param name="Common">A technology or practice on their posting or profile and on Steve's locked resume.</param>
/// <param name="Need">A need read from their posting, profile or dated company news.</param>
public sealed record ColdBlanks(ProvenBlank? Common, ProvenBlank? Need)
{
    /// <summary>No blank proven.</summary>
    public static ColdBlanks None { get; } = new(null, null);
}

/// <summary>
/// COLDFOLLOWUP: a cold first message, by email or on LinkedIn,
/// with no reply 7 to 13 days after it went, gets ONE follow-up, sent without his tap. The text is his, exact, in his
/// layout: the greeting, the role question (or the stay-in-contact question when the first message named no role), the
/// TheYard line with its tagged link (always there), the need line only when a need is proven, and his sign-off. A blank
/// is filled only from a value stored with its source (campaign/coldfu/blanks.tsv); none proven leaves the shorter line or
/// no line, never an invented one. It replaces the campaign's Day 7 one-liner (F v1) for these people.
/// </summary>
public static partial class ColdFollowUp
{
    /// <summary>The share switch's name in J:\dispatch\SWITCHES.md; a missing line reads off.</summary>
    public const string Switch = "COLDFOLLOWUP";

    /// <summary>The share switch that lets cold mail go on a NO-EMAIL-DAY; a missing line reads on (Steve 22:05: seven days a week).</summary>
    public const string EveryDaySwitch = "COLD_EVERY_DAY";

    /// <summary>The template's name for a first message that named a role.</summary>
    public const string RoleVersion = "COLDFU-v1-role";

    /// <summary>The template's name for a first message that named none.</summary>
    public const string NoRoleVersion = "COLDFU-v1-norole";

    /// <summary>The first day after the first message a follow-up may go.</summary>
    public const int FirstDay = 7;

    /// <summary>The last day after the first message a follow-up may go; after it the silence is left alone.</summary>
    public const int LastDay = 13;

    /// <summary>The blanks file on the share: PersonKey, Common, CommonSource, Need, NeedSource, tab-separated, a header first.</summary>
    public const string BlanksPath = "campaign/coldfu/blanks.tsv";

    /// <summary>The folder the day's ledger is written to.</summary>
    public const string Folder = "campaign/coldfu";

    /// <summary>The lane every link code this mints names.</summary>
    public const string Lane = "ColdFollowUp";

    /// <summary>The prefix of every hold that falls on a follow-up already due, so the ledger and the card can count them.</summary>
    public const string HeldPrefix = "cold follow-up held: ";

    /// <summary>The ledger's header.</summary>
    public const string LedgerHeader = "Day\tChannel\tStatus\tPerson\tCompany\tReason\tThread\tCode\tTemplate";

    /// <summary>The role question, his words.</summary>
    public static string RoleLine(string roleTitle) => $"Following up on the {roleTitle.Trim()} role. Have you already filled it?";

    /// <summary>The question when the first message named no role, his words.</summary>
    public const string NoRoleLine = "Following up on my note from last week. Is it a bad idea to stay in contact?";

    /// <summary>The day's ledger path.</summary>
    public static string LedgerPath(DateOnly day) => string.Create(CultureInfo.InvariantCulture, $"{Folder}/{day:yyyy-MM-dd}.tsv");

    /// <summary>The switch as read from the share: on, shadow, or off (a missing or unreadable line).</summary>
    /// <param name="switches">SWITCHES.md's text.</param>
    public static string Mode(string? switches) => ShareSwitch.Value(switches, Switch) ?? "off";

    /// <summary>Whether cold mail may go on a NO-EMAIL-DAY: on unless the share says off.</summary>
    /// <param name="switches">SWITCHES.md's text.</param>
    public static bool EveryDay(string? switches) => ShareSwitch.Value(switches, EveryDaySwitch) != "off";

    /// <summary>Whether the day is inside the follow-up's window after the first message.</summary>
    public static bool InWindow(DateOnly firstMessage, DateOnly today) => today.DayNumber - firstMessage.DayNumber is >= FirstDay and <= LastDay;

    /// <summary>
    /// The greeting's name when it can be trusted, else null: the lead's first name, letters (an inner hyphen or apostrophe
    /// allowed), two or more, and the first word of the full name when one is given. A doubtful name sends nothing.
    /// </summary>
    public static string? First(string? firstName, string? fullName)
    {
        string first = (firstName ?? string.Empty).Trim();
        if (!Name().IsMatch(first))
        {
            return null;
        }
        string head = (fullName ?? string.Empty).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        return head.Length == 0 || string.Equals(head, first, StringComparison.OrdinalIgnoreCase) ? first : null;
    }

    /// <summary>The text's lines, in his layout, with the link in its place.</summary>
    /// <param name="first">The greeting's name.</param>
    /// <param name="roleTitle">The role the first message named, or null for none.</param>
    /// <param name="blanks">The proven blanks.</param>
    /// <param name="code">The link's new code.</param>
    public static IReadOnlyList<string> Lines(string first, string? roleTitle, ColdBlanks blanks, string code)
    {
        var lines = new List<string> { $"{first.Trim()},", "", string.IsNullOrWhiteSpace(roleTitle) ? NoRoleLine : RoleLine(roleTitle), "" };
        lines.Add(blanks.Common is { } common
            ? $"We both work with {Clean(common.Value)}. TheYard shows how I build with it: {Portfolio.Link(code)}"
            : $"TheYard shows how I build: {Portfolio.Link(code)}");
        lines.Add("");
        if (blanks.Need is { } need)
        {
            lines.Add($"It appears you need help with {Clean(need.Value)}.");
            lines.Add("");
        }
        lines.Add("Thanks,");
        lines.Add("Steve");
        return lines;
    }

    /// <summary>The plain text: the lines joined by line breaks.</summary>
    public static string Text(string first, string? roleTitle, ColdBlanks blanks, string code) => string.Join("\n", Lines(first, roleTitle, blanks, code));

    /// <summary>The HTML part, Gmail's divs, the link drawn as the Portfolio anchor.</summary>
    public static string Html(string first, string? roleTitle, ColdBlanks blanks, string code)
    {
        string link = Portfolio.Link(code);
        return string.Concat(Lines(first, roleTitle, blanks, code).Select(line => line.Contains(link, StringComparison.Ordinal)
            ? $"<div>{WebUtility.HtmlEncode(line.Replace(link, string.Empty, StringComparison.Ordinal).TrimEnd())} {Portfolio.Anchor(code)}</div>"
            : Portfolio.Div(line)));
    }

    /// <summary>Every check a filled text fails, empty when it may go: no dash, no contraction, no tell, no brace, exactly one link and it tagged.</summary>
    /// <param name="text">The plain text.</param>
    /// <param name="code">The code its one link must carry.</param>
    public static IReadOnlyList<string> Problems(string text, string code)
    {
        var failed = new List<string>();
        string body = text ?? string.Empty;
        if (body.Contains('\u2014', StringComparison.Ordinal) || body.Contains('\u2013', StringComparison.Ordinal))
        {
            failed.Add("dash");
        }
        string words = body.Replace(Portfolio.Link(code), string.Empty, StringComparison.Ordinal);
        if (Contraction().IsMatch(words))
        {
            failed.Add("contraction");
        }
        if (Tells.Find(body).Count > 0)
        {
            failed.Add("tell");
        }
        if (body.Contains('{', StringComparison.Ordinal) || body.Contains('}', StringComparison.Ordinal))
        {
            failed.Add("blank");
        }
        if (code.Length != 6 || Links().Matches(body).Count != 1 || !body.Contains(Portfolio.Link(code), StringComparison.Ordinal))
        {
            failed.Add("links");
        }
        return failed;
    }

    /// <summary>
    /// The blanks file's people: a row's value counts only with its source beside it. The key is the sequence's person key
    /// (company key, a slash, the name lower-cased) or "linkedin/" and the name for a LinkedIn-only person.
    /// </summary>
    public static IReadOnlyDictionary<string, ColdBlanks> Blanks(string? text)
    {
        var people = new Dictionary<string, ColdBlanks>(StringComparer.Ordinal);
        foreach (string raw in (text ?? string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n').Skip(1))
        {
            string[] cells = raw.Split('\t');
            if (cells.Length < 3 || cells[0].Trim().Length == 0 || cells[0].TrimStart().StartsWith('#'))
            {
                continue;
            }
            string Cell(int at) => at < cells.Length ? cells[at].Trim() : string.Empty;
            ProvenBlank? Proven(string value, string source) => value.Length > 0 && source.Length > 0 && !value.Contains('{') ? new ProvenBlank(value, source) : null;
            people[cells[0].Trim().ToLowerInvariant()] = new ColdBlanks(Proven(Cell(1), Cell(2)), Proven(Cell(3), Cell(4)));
        }
        return people;
    }

    /// <summary>One ledger line; tabs and line breaks in a cell become spaces.</summary>
    public static string LedgerLine(DateOnly day, string channel, string status, string person, string company, string reason, string thread, string code, string template) =>
        string.Join('\t', new[] { day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), channel, status, person, company, reason, thread, code, template }
            .Select(c => (c ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ')));

    private static string Clean(string value) => value.Trim().TrimEnd('.', '!', '?', ';', ',').Trim();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z'\-]*[A-Za-z]$")]
    private static partial Regex Name();

    [GeneratedRegex(@"https?://|www\.", RegexOptions.IgnoreCase)]
    private static partial Regex Links();

    [GeneratedRegex(@"\b(\w+n['\u2019]t|(it|that|there|here|what|who|he|she|let|where)['\u2019]s|\w+['\u2019](re|ve|ll|d|m))\b", RegexOptions.IgnoreCase)]
    private static partial Regex Contraction();
}
