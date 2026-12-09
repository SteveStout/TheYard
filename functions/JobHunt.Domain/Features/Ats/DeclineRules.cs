using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Ats;

/// <summary>What the drafter wrote beside the marker for a decided no, or the screen for a RED one.</summary>
/// <param name="Class">The class.</param>
/// <param name="Role">The role title as the sender wrote it.</param>
/// <param name="FirstName">The person's first name.</param>
/// <param name="Quote">The sentence of the message that shows the class, quoted; for RED, the screen's reason.</param>
public sealed record DeclineRequest(DeclineClass Class, string Role, string FirstName, string Quote)
{
    /// <summary>The thread's subject, kept only for a RED decline, which has no marker.</summary>
    public string Subject { get; init; } = "";

    /// <summary>The message's Message-ID, kept only for a RED decline.</summary>
    public string InReplyTo { get; init; } = "";

    /// <summary>The thread, the address and the name, kept only for a RED decline.</summary>
    public string Thread { get; init; } = "";

    /// <summary>The address the decline goes to, kept only for a RED decline.</summary>
    public string To { get; init; } = "";

    /// <summary>The sender's display name, kept only for a RED decline.</summary>
    public string Name { get; init; } = "";

    /// <summary>The file beside the marker: the drafter's for A and B, the pass's own for C.</summary>
    /// <param name="id">The Gmail message id.</param>
    public static string Path(string id) => $"{ReplyDraft.Folder}/{id}.decline.json";

    /// <summary>Written when a decided no was held by a gate in `on`: the reason, and the draft item is written instead.</summary>
    /// <param name="id">The Gmail message id.</param>
    public static string HeldPath(string id) => $"{ReplyDraft.Folder}/{id}.decline.held";

    /// <summary>
    /// The file read, or null when it does not read: a JSON object with class "A", "B" or "C", role, first_name and quote,
    /// each a non-empty string, and for C the thread fields too. A drafter's file naming C is not read: only the pass
    /// hands a message over as RED.
    /// </summary>
    /// <param name="json">The file's text.</param>
    /// <param name="drafter">True for a file the drafter wrote.</param>
    public static DeclineRequest? Read(string json, bool drafter = true)
    {
        try
        {
            using var doc = JsonDocument.Parse(json ?? string.Empty);
            var root = doc.RootElement;
            string Field(string name) => root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()!.Trim() : string.Empty;
            DeclineClass? kind = Field("class").ToUpperInvariant() switch
            {
                "A" => DeclineClass.OffTarget,
                "B" => DeclineClass.Rate,
                "C" when !drafter => DeclineClass.Red,
                _ => null,
            };
            return kind is { } k && Field("role").Length > 0 && Field("first_name").Length > 0 && Field("quote").Length > 0
                ? new DeclineRequest(k, Field("role"), Field("first_name"), Field("quote"))
                {
                    Subject = Field("subject"), InReplyTo = Field("in_reply_to"), Thread = Field("thread"), To = Field("to"), Name = Field("name"),
                }
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The file's text, for the pass's own RED file.</summary>
    public string Json() => JsonSerializer.Serialize(new Dictionary<string, string>
    {
        ["class"] = DeclineTemplate.Letter(Class), ["role"] = Role, ["first_name"] = FirstName, ["quote"] = Quote,
        ["subject"] = Subject, ["in_reply_to"] = InReplyTo, ["thread"] = Thread, ["to"] = To, ["name"] = Name,
    });
}

/// <summary>
/// The class checks: the drafter classifies, code checks. A: the quoted sentence is in the message and the title holds none
/// of the target words. B: the pay is parsed from the quoted sentence by code, never the drafter's arithmetic, and its top
/// is under the floor (a salary under PayFloor.Flag, FIT-NUMBERS.md's FLOOR; an hourly rate under the W2 hourly figure
/// banked in standard-answers.md, and with none banked an hourly rate is not class B). C: the reply screen held the
/// message red by a carried verdict or first-contact flags, never the blacklist.
/// </summary>
public static partial class DeclineRules
{
    /// <summary>
    /// The words a target title can hold: his stack, architecture, engineering leadership and the AI titles. Only those
    /// targeting-criteria.md names when it is read count, so the file stays the list.
    /// </summary>
    public static readonly IReadOnlyList<string> Candidates =
        [".NET", "dotnet", "C#", "Azure", "SQL Server", "Architect", "Architecture", "Manager", "Director", "Head of", "VP", "Vice President", "AI"];

    /// <summary>The checks of the reply screen that hand a message here as RED.</summary>
    public static readonly IReadOnlyList<string> RedChecks = ["carried", "first contact"];

    /// <summary>The candidate words targeting-criteria.md names, in the list's order; none when the file is empty.</summary>
    /// <param name="targeting">targeting-criteria.md's text.</param>
    public static IReadOnlyList<string> TargetWords(string targeting) =>
        [.. Candidates.Where(word => (targeting ?? string.Empty).Contains(word, StringComparison.OrdinalIgnoreCase))];

    /// <summary>Whether a title holds a target word, as a whole word (".NET" and "C#" by their own edges).</summary>
    /// <param name="title">The role title.</param>
    /// <param name="targets">The target words.</param>
    public static bool OnTarget(string title, IReadOnlyList<string> targets) =>
        targets.Any(word => Regex.IsMatch(title ?? string.Empty, $@"(?<![A-Za-z0-9]){Regex.Escape(word)}(?![A-Za-z0-9#])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)));

    /// <summary>Whether the quote is a sentence of the message: at least twelve characters, found in it with case and spacing aside.</summary>
    /// <param name="quote">The quoted sentence.</param>
    /// <param name="text">The message's text.</param>
    public static bool Quoted(string quote, string text)
    {
        string q = Squash(quote);
        return q.Length >= 12 && Squash(text).Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Why a request is not class A, or null when it is.</summary>
    /// <param name="request">The drafter's request.</param>
    /// <param name="text">The message's text.</param>
    /// <param name="targets">The target words read from targeting-criteria.md now.</param>
    public static string? OffTarget(DeclineRequest request, string text, IReadOnlyList<string> targets) =>
        targets.Count == 0 ? "class A: no target words read"
        : !Quoted(request.Quote, text) ? "class A: the quote is not in the message"
        : OnTarget(request.Role, targets) ? "class A: the title holds a target word"
        : null;

    /// <summary>Why a request is not class B, or null when it is.</summary>
    /// <param name="request">The drafter's request.</param>
    /// <param name="text">The message's text.</param>
    /// <param name="hourly">The W2 hourly figure banked in standard-answers.md, or null when none is.</param>
    public static string? Rate(DeclineRequest request, string text, int? hourly)
    {
        if (!Quoted(request.Quote, text))
        {
            return "class B: the quote is not in the message";
        }
        var pay = Pay(request.Quote);
        if (pay.Count == 0 || pay.Select(p => p.Hourly).Distinct().Count() > 1)
        {
            return "class B: no one pay figure in the quote";
        }
        int top = pay.Max(p => p.Top);
        return pay[0].Hourly
            ? hourly is not { } floor ? "class B: no W2 hourly figure is banked"
                : top >= floor ? "class B: the hourly rate is not under the banked figure" : null
            : top >= PayFloor.Flag ? "class B: the salary is not under the floor" : null;
    }

    /// <summary>Why a screen verdict is not class C, or null when it is.</summary>
    /// <param name="check">The screen's check.</param>
    public static string? Red(string? check) => check is not null && RedChecks.Contains(check) ? null : "class C: the screen did not hold it red";

    /// <summary>The pay figures of a sentence, each with its top in whole dollars and whether it is hourly; a figure whose unit cannot be told is left out.</summary>
    /// <param name="sentence">The sentence.</param>
    public static IReadOnlyList<(int Top, bool Hourly)> Pay(string sentence)
    {
        var found = new List<(int, bool)>();
        string s = sentence ?? string.Empty;
        bool hourWords = HourWord().IsMatch(s);
        foreach (Match m in Figure().Matches(s))
        {
            decimal top = Math.Max(Amount(m.Groups["a"].Value, m.Groups["ak"].Success), m.Groups["b"].Success ? Amount(m.Groups["b"].Value, m.Groups["bk"].Success) : 0);
            string unit = m.Groups["unit"].Value;
            bool? hourly = HourWord().IsMatch(unit) ? true : unit.Trim().Length > 0 ? false : top >= 20_000 ? false : top is > 0 and <= 500 && hourWords ? true : null;
            if (hourly is { } h && top > 0)
            {
                found.Add(((int)Math.Round(top), h));
            }
        }
        return found;
    }

    /// <summary>The W2 hourly figure standard-answers.md banks ("the $100/hr W2 rate"), or null when it banks none.</summary>
    /// <param name="answers">standard-answers.md's text.</param>
    public static int? Hourly(string answers) =>
        W2Rate().Match(answers ?? string.Empty) is { Success: true } m && int.TryParse(m.Groups["n"].Success ? m.Groups["n"].Value : m.Groups["m"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : null;

    /// <summary>
    /// Whether the tracker shows a call, an interview or a submittal with the sender: a row holding the address, or for a
    /// relay a row under the person's name, whose Communication or Notes says so. Such a sender is never a decided no.
    /// </summary>
    /// <param name="address">The sender's address.</param>
    /// <param name="name">The sender's display name.</param>
    /// <param name="tracker">The tracker's rows.</param>
    public static bool History(string address, string name, IReadOnlyList<string[]> tracker)
    {
        string a = (address ?? string.Empty).Trim().ToLowerInvariant();
        string n = (name ?? string.Empty).Trim();
        bool relay = ReplyScreen.Relay(a);
        return tracker.Where(row => row.Length >= 7)
            .Where(row => relay ? n.Length > 0 && string.Equals(row[1].Trim(), n, StringComparison.OrdinalIgnoreCase) : row[5].Contains(a, StringComparison.OrdinalIgnoreCase))
            .Any(row => Engaged().IsMatch(row[3]) || Engaged().IsMatch(row[6]));
    }

    /// <summary>A RED decline's first name: the display name's first word when it is a plain capitalised name, else null.</summary>
    /// <param name="name">The sender's display name.</param>
    public static string? FirstNameOf(string name) =>
        (name ?? string.Empty).Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() is { } first && PlainName().IsMatch(first) ? first : null;

    /// <summary>
    /// A RED decline's role title: the subject, Re: and Fwd: set aside and a closing "role", "position", "opportunity" or
    /// "opening" dropped, when it is a short plain title naming a kind of role; else null, and the decline is held.
    /// </summary>
    /// <param name="subject">The message's subject.</param>
    public static string? RoleOf(string subject)
    {
        string s = Prefix().Replace(subject ?? string.Empty, string.Empty).Trim();
        s = Trailing().Replace(s, string.Empty).Trim();
        return s.Length is >= 4 and <= 60 && PlainTitle().IsMatch(s) && RoleNoun().IsMatch(s) ? s : null;
    }

    private static decimal Amount(string digits, bool thousands) =>
        decimal.TryParse(digits.Replace(",", "", StringComparison.Ordinal), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal d) ? (thousands ? d * 1000 : d) : 0;

    private static string Squash(string text) => Space().Replace((text ?? string.Empty).Replace('’', '\''), " ").Trim().TrimEnd('.', '!', '?');

    [GeneratedRegex(@"\$\s?(?<a>\d{1,3}(?:,\d{3})+|\d+(?:\.\d+)?)\s*(?<ak>[kK]\b)?(?:\s*(?:-|to|\u2013)\s*\$?\s?(?<b>\d{1,3}(?:,\d{3})+|\d+(?:\.\d+)?)\s*(?<bk>[kK]\b)?)?(?<unit>\s*(?:/\s*(?:hr|hour|h)\b|per\s+hour|an\s+hour|an\s+hr|hourly|/\s*(?:yr|year)\b|per\s+year|a\s+year|annually|annual))?", RegexOptions.IgnoreCase)]
    private static partial Regex Figure();

    [GeneratedRegex(@"\b(?:hr|hour|hourly)\b", RegexOptions.IgnoreCase)]
    private static partial Regex HourWord();

    [GeneratedRegex(@"\$(?<n>\d{2,3})\s*/\s*(?:hr|hour)\s+W2|W2[^\n.]{0,40}?\$(?<m>\d{2,3})\s*(?:/\s*(?:hr|hour)|an hour|per hour)", RegexOptions.IgnoreCase)]
    private static partial Regex W2Rate();

    [GeneratedRegex(@"\b(?:call(?:s|ed)?|phone screen|interview(?:s|ed|ing)?|submittal|submitted)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Engaged();

    [GeneratedRegex(@"^[A-Z][a-z][A-Za-z'\-]{0,28}$")]
    private static partial Regex PlainName();

    [GeneratedRegex(@"^(?:(?:re|fwd?|fw)\s*:\s*)+", RegexOptions.IgnoreCase)]
    private static partial Regex Prefix();

    [GeneratedRegex(@"\s+(?:role|position|opportunity|opening)$", RegexOptions.IgnoreCase)]
    private static partial Regex Trailing();

    [GeneratedRegex(@"^[A-Za-z0-9 .#+/&()]+$")]
    private static partial Regex PlainTitle();

    [GeneratedRegex(@"\b(?:engineer|developer|architect|manager|lead|director|consultant|analyst|programmer|specialist|administrator|scientist|designer|tester|devops|sre)s?\b", RegexOptions.IgnoreCase)]
    private static partial Regex RoleNoun();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
}
