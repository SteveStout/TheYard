using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Campaign;

/// <summary>A home page's read: the clause, or why there is none.</summary>
/// <param name="Clause">The {WhatTheyDo} clause, held to WhatTheyDoRule, or null.</param>
/// <param name="Why">Why the page gave none, or null when it gave one.</param>
public sealed record PageClause(string? Clause, string? Why);

/// <summary>
/// A {WhatTheyDo} clause read from a company's own home page, with no model: the page's
/// own description (the meta description, then og:description) is taken only where one of its sentences opens with the
/// company's name and says what the company does in one of three plain shapes. "Accela provides ..." keeps the verb when
/// it is one WhatTheyDoRule allows; "Alvys is a cloud TMS for ..." and "VALIS Insights specializes in software for ..."
/// become "builds ..." only when the thing named is a product (software, a platform, a system and the like), never a
/// service or a program. The clause stops at a colon, a dash or a bracket. Marketing claims (leading, trusted, most,
/// award), the second person, the first person and a mark like (TM) are refused, and the result must pass WhatTheyDoRule.
/// Anything else gives no clause, and the lead stays held.
/// </summary>
public static partial class HomePageClause
{
    private static readonly string[] Products =
    [
        "software", "platform", "platforms", "app", "apps", "application", "applications", "system", "systems", "tool", "tools", "tms", "manager",
        "marketplace", "suite", "engine", "cloud", "database", "api", "apis", "sdk", "erp", "crm", "ehr", "emr", "network",
    ];

    private static readonly string[] Claims =
    [
        "leading", "leader", "best", "most", "award", "award-winning", "trusted", "premier", "only", "world", "world's", "#1", "top", "first",
        "revolutionary", "innovative", "unmatched", "ultimate",
    ];

    private static readonly string[] Persons = ["you", "your", "yours", "we", "our", "ours", "us"];

    /// <summary>The clause from a home page's HTML, or why there is none.</summary>
    /// <param name="html">The page, null when it did not answer.</param>
    /// <param name="companyNames">The company's names, the lead's own first.</param>
    public static PageClause From(string? html, IReadOnlyList<string> companyNames)
    {
        if (string.IsNullOrEmpty(html))
        {
            return new PageClause(null, "no page");
        }
        string? why = "no description";
        foreach (string description in Descriptions(html))
        {
            foreach (string sentence in Sentences(description))
            {
                var (clause, refused) = FromSentence(sentence, companyNames);
                if (clause is not null)
                {
                    return new PageClause(clause, null);
                }
                why = refused ?? why;
            }
        }
        return new PageClause(null, why);
    }

    private static (string? Clause, string? Why) FromSentence(string sentence, IReadOnlyList<string> names)
    {
        string? name = names.Where(n => n.Trim().Length > 1).OrderByDescending(n => n.Length)
            .FirstOrDefault(n => sentence.StartsWith(n.Trim() + " ", StringComparison.OrdinalIgnoreCase));
        if (name is null)
        {
            return (null, "the description does not open with the company's name");
        }
        string rest = Cut(sentence[(name.Trim().Length + 1)..]);
        string? clause = Shape(rest);
        if (clause is null)
        {
            return (null, "the description does not say what the company does plainly");
        }
        string[] words = Word().Matches(clause.ToLowerInvariant()).Select(m => m.Value).ToArray();
        if (words.Any(w => Claims.Contains(w, StringComparer.Ordinal)) || clause.Contains("#1", StringComparison.Ordinal))
        {
            return (null, "a marketing claim");
        }
        if (words.Any(w => Persons.Contains(w, StringComparer.Ordinal)) || clause.IndexOfAny(['\u2122', '\u00AE', '\u2120', '\u00A9', '!', '?', '&']) >= 0)
        {
            return (null, "not a plain third-person clause");
        }
        string? broken = WhatTheyDoRule.Check(clause, names);
        return broken is null ? (clause, null) : (null, broken);
    }

    /// <summary>The three shapes: a listed verb kept, "is a/an/the" product or "specializes in" product made "builds".</summary>
    private static string? Shape(string rest)
    {
        string first = rest.Split(' ')[0];
        if (WhatTheyDoRule.Verbs.Contains(first, StringComparer.Ordinal))
        {
            return rest;
        }
        var article = IsArticle().Match(rest);
        if (article.Success && Product(rest[article.Length..]))
        {
            return "builds " + rest[3..];
        }
        if (rest.StartsWith("specializes in ", StringComparison.Ordinal) && Product(rest["specializes in ".Length..]))
        {
            return "builds " + rest["specializes in ".Length..];
        }
        return null;
    }

    /// <summary>Whether the phrase's head, the words before for, that, which, to, with, used or a comma, ends in a product word.</summary>
    private static bool Product(string phrase)
    {
        string head = Head().Split(phrase)[0].Trim();
        string last = head.Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault()?.ToLowerInvariant() ?? string.Empty;
        return Products.Contains(last, StringComparer.Ordinal);
    }

    /// <summary>The clause up to a colon, a dash or a bracket, its end punctuation taken off.</summary>
    private static string Cut(string text)
    {
        int stop = text.Length;
        foreach (string mark in new[] { ":", " - ", " \u2013 ", "\u2014", " (", ";" })
        {
            int at = text.IndexOf(mark, StringComparison.Ordinal);
            stop = at >= 0 && at < stop ? at : stop;
        }
        return text[..stop].Trim().TrimEnd('.', ',', ';', ':', '!').Trim();
    }

    private static IEnumerable<string> Descriptions(string html)
    {
        foreach (string name in new[] { "description", "og:description" })
        {
            foreach (Match tag in MetaTag().Matches(html))
            {
                string text = tag.Value;
                if (string.Equals(Attribute(text, "name"), name, StringComparison.OrdinalIgnoreCase) || string.Equals(Attribute(text, "property"), name, StringComparison.OrdinalIgnoreCase))
                {
                    string? content = Attribute(text, "content");
                    if (!string.IsNullOrWhiteSpace(content))
                    {
                        yield return Space().Replace(Decode(content), " ").Trim();
                    }
                }
            }
        }
    }

    private static IEnumerable<string> Sentences(string text) =>
        SentenceEnd().Split(text).Select(s => s.Trim()).Where(s => s.Length > 0);

    private static string? Attribute(string tag, string name)
    {
        var match = Regex.Match(tag, $@"\s{Regex.Escape(name)}\s*=\s*(?:""(?<v>[^""]*)""|'(?<v>[^']*)')", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));
        return match.Success ? match.Groups["v"].Value : null;
    }

    /// <summary>The few entities a description carries; any other leaves an ampersand, which is refused.</summary>
    private static string Decode(string text) => text
        .Replace("&#39;", "'", StringComparison.Ordinal).Replace("&#x27;", "'", StringComparison.OrdinalIgnoreCase).Replace("&rsquo;", "\u2019", StringComparison.Ordinal)
        .Replace("&quot;", "\"", StringComparison.Ordinal).Replace("&nbsp;", " ", StringComparison.Ordinal).Replace("&amp;", "&", StringComparison.Ordinal);

    [GeneratedRegex(@"<meta\b[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MetaTag();

    [GeneratedRegex(@"^is (a|an|the) ")]
    private static partial Regex IsArticle();

    [GeneratedRegex(@"\s(for|that|which|to|with|used|built|designed|powered)\s|,")]
    private static partial Regex Head();

    // The server's TextCheck.SentenceBreak: a period after a common abbreviation or a single letter ("St. Louis", "U.S.")
    // does not end the sentence, so the clause is never cut there.
    [GeneratedRegex(@"(?<=[.!?])(?<!(?<!\p{L})(?:St|Mt|Ft|Dr|Mr|Mrs|Ms|Jr|Sr|Inc|Co|Corp|Ltd|\p{L})\.)\s+")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"[\p{L}\p{N}#'\u2019-]+")]
    private static partial Regex Word();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();
}
