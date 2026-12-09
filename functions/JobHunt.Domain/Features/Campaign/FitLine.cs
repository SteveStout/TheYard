using System.Net;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Campaign;

/// <summary>
/// The fit line a first touch that names a role carries after its first line (ADR-118, the addendum "A first touch proves fit
/// in the posting's own words"): "You're asking for {AskFor1} and {AskFor2}, and I did both {clause}." Code builds every
/// word of it; the lead run only names the two phrases (AskFor1, AskFor2) it read in the posting. A phrase is kept only when it
/// is one to three words, every word a term of the resume of record's skills or a joining word, no digit, the two differ,
/// and it appears in the posting's own text; anything else, or no stored text, renders the clause alone as a sentence. Every
/// clause is a line the resume of record carries, because a line that asserts a skill or a fact the resume does not hold
/// is the one mistake this file exists to make impossible.
/// </summary>
public static partial class FitLine
{
    /// <summary>The template's slot for the line.</summary>
    public const string Slot = "{FitLine}";

    /// <summary>The check line the four versions carry after it, JobLinkNote.CheckLine's words (server), copied.</summary>
    public const string CheckLine = "Built with AI, gated so quality never slides. Check my work in two minutes:";

    /// <summary>Each proof key's clause, after "and I did both".</summary>
    public static readonly IReadOnlyDictionary<string, string> Clauses = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [ProofKey.Platform] = "at Storee, cutting release cycle time 50%",
        [ProofKey.Reliability] = "at Conway, shipping 200+ releases",
        [ProofKey.Leadership] = "at Storee, leading a four-person team",
        [ProofKey.Ai] = "at Storee as Lead Software Engineer",
    };

    /// <summary>Each proof key's clause alone as a sentence: the line when the phrases do not hold.</summary>
    public static readonly IReadOnlyDictionary<string, string> Fallbacks = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [ProofKey.Platform] = "At Storee, I cut release cycle time 50%.",
        [ProofKey.Reliability] = "At Conway, I shipped 200+ releases.",
        [ProofKey.Leadership] = "At Storee, I led a four-person team.",
        [ProofKey.Ai] = "I was Lead Software Engineer at Storee.",
    };

    /// <summary>The opening of a full line; check_draft.py reads it and the four fallbacks' openings.</summary>
    public const string Opening = "You're asking for ";

    /// <summary>The resume of record's skills (the resume lock on the share), the only terms a phrase may name.</summary>
    public static readonly IReadOnlyList<string> ResumeTerms =
        ["C#", ".NET", "ASP.NET", "Azure", "SQL Server", "React", "TypeScript", "REST", "API", "cloud", "architecture", "CI/CD", "team lead", "technical lead", "leadership", "mentoring"];

    /// <summary>The joining words a phrase may hold beside the terms.</summary>
    public static readonly IReadOnlyList<string> JoiningWords = ["on", "in", "and", "with", "of", "the", "experience"];

    /// <summary>The terms that are leadership, which with React never take the Conway clause.</summary>
    private static readonly IReadOnlyList<string> LeadTerms = ["team lead", "technical lead", "leadership", "mentoring"];

    /// <summary>The most words a phrase may run to.</summary>
    public const int MostWords = 3;

    /// <summary>
    /// The line for a lead: the full line when both phrases hold, else the clause alone as a sentence, with why the full line
    /// was not given. The clause is the proof key's (AI for a missing or unknown key); a phrase naming React or a leadership
    /// term never takes the Conway clause, it takes the platform one.
    /// </summary>
    public static FitResult Build(string? askFor1, string? askFor2, string? proofKey, string? postingText)
    {
        string key = proofKey is not null && Clauses.ContainsKey(proofKey.Trim().ToLowerInvariant()) ? proofKey.Trim().ToLowerInvariant() : ProofKey.Ai;
        string? why = string.IsNullOrWhiteSpace(askFor1) || string.IsNullOrWhiteSpace(askFor2) ? "blank"
            : string.Equals(Words(askFor1), Words(askFor2), StringComparison.OrdinalIgnoreCase) ? "the same phrase twice"
            : Problem(askFor1, postingText) ?? Problem(askFor2, postingText);
        if (why is not null)
        {
            return new FitResult(Fallbacks[key], false, why);
        }
        if (key == ProofKey.Reliability && (Leads(askFor1!) || Leads(askFor2!)))
        {
            key = ProofKey.Platform;
        }
        return new FitResult($"{Opening}{Words(askFor1!)} and {Words(askFor2!)}, and I did both {Clauses[key]}.", true, null);
    }

    /// <summary>The fallback line for a proof key.</summary>
    public static string Fallback(string? proofKey) => Build(null, null, proofKey, null).Line;

    /// <summary>Null when a phrase may be named, else the first guard it fails.</summary>
    public static string? Problem(string? phrase, string? postingText)
    {
        string words = Words(phrase);
        if (words.Length == 0)
        {
            return "blank";
        }
        if (words.Any(char.IsDigit))
        {
            return "a digit";
        }
        if (words.Split(' ').Length > MostWords)
        {
            return "over three words";
        }
        if (!Terms(words))
        {
            return "not a resume term";
        }
        // Whole words only: "API" is not in "rapid", and the phrase's own spaces match any run of white space.
        return postingText is null || !Regex.IsMatch(Plain(postingText), @"(?<![\p{L}\p{N}])" + Regex.Escape(words).Replace(@"\ ", @"\s+", StringComparison.Ordinal) + @"(?![\p{L}\p{N}])",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)) ? "not in the posting" : null;
    }

    /// <summary>Whether every word of a phrase is covered by a resume term (a two-word term as a whole) or is a joining word.</summary>
    public static bool Terms(string phrase)
    {
        string[] words = Words(phrase).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int i = 0;
        while (i < words.Length)
        {
            string? term = ResumeTerms.Select(t => t.Split(' ')).Where(t => i + t.Length <= words.Length
                && t.Select((w, k) => string.Equals(w, words[i + k], StringComparison.OrdinalIgnoreCase)).All(same => same))
                .OrderByDescending(t => t.Length).Select(t => string.Join(' ', t)).FirstOrDefault();
            if (term is not null)
            {
                i += term.Split(' ').Length;
                continue;
            }
            if (!JoiningWords.Contains(words[i], StringComparer.OrdinalIgnoreCase))
            {
                return false;
            }
            i++;
        }
        return words.Length > 0 && words.Any(w => !JoiningWords.Contains(w, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>A posting's text as a reader sees it: tags out, entities read, one space between words.</summary>
    public static string Plain(string text) => Space().Replace(WebUtility.HtmlDecode(Tag().Replace(WebUtility.HtmlDecode(text), " ")), " ");

    private static bool Leads(string phrase) =>
        Words(phrase).Contains("React", StringComparison.OrdinalIgnoreCase) || LeadTerms.Any(t => Words(phrase).Contains(t, StringComparison.OrdinalIgnoreCase));

    private static string Words(string? phrase) => Space().Replace(phrase ?? string.Empty, " ").Trim();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
}

/// <summary>A built fit line.</summary>
/// <param name="Line">The sentence the email carries.</param>
/// <param name="Full">True for the "You're asking for" line, false for the clause alone.</param>
/// <param name="Why">The guard that turned the full line down, or null.</param>
public sealed record FitResult(string Line, bool Full, string? Why);
