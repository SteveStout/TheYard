// The blog's starter lists (ADR: Every LinkedIn post is also a blog post, the addendum on the read model; ADR: Tags and
// synonyms are data). The topics, keywords and synonyms here are not the authority: blog.Tag and blog.SearchSynonym
// are. On start, an entry here with no row is added to the data, and a row that exists is never changed, so a label,
// an order or an alias changed in the data outlives every release, and deleting these lists leaves the site the same.
// What stays here as code is the cut of a typed query and the version of the rules' code.
namespace TheYard.Domain.Features.Blog;

/// <summary>A topic a post is filed under: the key the address carries and the label the chip shows, never with a "#".</summary>
/// <param name="Key">The key.</param>
/// <param name="Label">The label.</param>
public sealed record BlogTopic(string Key, string Label);

/// <summary>A keyword: its key, its label, the whole words that count as a mention of it, and the mentions it needs.</summary>
/// <param name="Key">The key the address carries.</param>
/// <param name="Label">The label the chip shows.</param>
/// <param name="Aliases">The words that are a mention, lower case; a plural with an s counts too.</param>
/// <param name="Minimum">The mentions the text needs when the title does not name it.</param>
/// <param name="CaseMatters">True when only the capitals count (SOLID, and not "a solid plan").</param>
public sealed record BlogKeyword(string Key, string Label, IReadOnlyList<string> Aliases, int Minimum, bool CaseMatters = false);

/// <summary>The starter lists, the starter vocabulary built from them, and the cut of a typed query.</summary>
public static class KeywordRules
{
    /// <summary>The topics, in the order the chips show them.</summary>
    public static readonly IReadOnlyList<BlogTopic> Topics =
    [
        new("ai", "AI"), new("architecture", "Architecture"), new("dotnet", ".NET"), new("azure", "Azure"),
        new("cost", "Cloud cost"), new("testing", "Testing"), new("linux", "Linux"), new("security", "Security"),
        new("career", "Career"), new("job-search", "Job search"),
    ];

    // #region keyword-list
    /// <summary>The keywords, in the order a post lists them. The minimums reproduce the mockup's assignment over the words a reader reads.</summary>
    public static readonly IReadOnlyList<BlogKeyword> Keywords =
    [
        new("microsoft", "Microsoft", ["microsoft", "msft"], 3),
        new("copilot", "Microsoft Copilot", ["copilot"], 3),
        new("claude", "Claude", ["claude"], 3),
        new("fable", "Claude Fable", ["fable"], 3),
        new("coderabbit", "CodeRabbit", ["coderabbit"], 3),
        new("openai", "OpenAI", ["openai"], 3),
        new("github", "GitHub", ["github"], 3),
        new("sql", "SQL Server", ["sql"], 4),
        new("cosmos", "Cosmos DB", ["cosmos"], 3),
        new("blob", "Blob Storage", ["blob"], 3),
        new("postgres", "Postgres", ["postgres", "postgresql"], 3),
        new("tailscale", "Tailscale", ["tailscale"], 1),
        new("cqrs", "CQRS", ["cqrs"], 2),
        new("onion", "Onion architecture", ["onion"], 3),
        new("solid", "SOLID", ["solid"], 3, CaseMatters: true),
    ];
    // #endregion keyword-list

    // #region synonyms
    /// <summary>What a typed word is widened to, the mockup's list: the word itself is always one of its terms, unless it is an alias only.</summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> Synonyms = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        ["microsoft"] = ["microsoft", "msft"],
        ["ms"] = ["microsoft"],
        ["msft"] = ["microsoft"],
        ["copilot"] = ["copilot", "microsoft copilot", "github copilot"],
        ["ai"] = ["ai", "llm", "agent", "agents", "artificial intelligence", "claude", "copilot", "openai", "genai"],
        ["llm"] = ["llm", "ai", "claude", "copilot", "openai"],
        ["claude"] = ["claude", "anthropic", "fable", "opus"],
        ["anthropic"] = ["anthropic", "claude"],
        ["security"] = ["security", "scam", "scams", "scammer", "scammers", "phishing", "fraud", "red flag", "fake"],
        ["scam"] = ["scam", "scams", "scammer", "scammers", "fraud", "phishing", "fake"],
        ["dotnet"] = [".net", "dotnet", "c#", "csharp"],
        ["net"] = [".net", "dotnet"],
        ["csharp"] = ["c#", "csharp"],
        ["sql"] = ["sql", "sql server", "azure sql", "database", "query"],
        ["database"] = ["database", "sql", "cosmos", "postgres"],
        ["cost"] = ["cost", "costs", "bill", "billing", "spend", "spike", "dollar"],
        ["azure"] = ["azure", "blob", "cosmos", "app service", "front door"],
        ["test"] = ["test", "tests", "testing", "gate", "coderabbit"],
        ["testing"] = ["test", "tests", "testing", "gate", "coderabbit"],
        ["linux"] = ["linux", "mint", "server", "tailscale"],
        ["job"] = ["job", "jobs", "recruiter", "resume", "hiring"],
        ["architecture"] = ["architecture", "onion", "cqrs", "solid", "clean"],
    };

    /// <summary>The short aliases that stand only for what they name: ms is Microsoft, and is never looked for as ms.</summary>
    public static readonly IReadOnlySet<string> AliasOnly = new HashSet<string>(StringComparer.Ordinal) { "ms", "msft" };
    // #endregion synonyms

    /// <summary>
    /// The version of these rules and of the cut BlogText makes. A post's derived words, keywords, minutes and
    /// drawn body carry the version they were worked out with, and a post under an older one is derived again.
    /// </summary>
    public const int Version = 1;

    /// <summary>
    /// The words of a typed query that are matched, in the order typed: cut the way the text is cut, each at least
    /// two characters, a word a dot opens kept with its dot (".net") and not a second time without it.
    /// </summary>
    /// <param name="query">What the reader typed.</param>
    public static IReadOnlyList<string> QueryWords(string? query)
    {
        var cut = BlogText.Words(query ?? string.Empty);
        var words = new List<string>();
        for (int i = 0; i < cut.Count; i++)
        {
            words.Add(cut[i].Word);
            if (cut[i].Dotted)
            {
                i++;
            }
        }
        return [.. words.Where(word => word.Length > 1)];
    }

    /// <summary>
    /// The starter lists as a vocabulary: every topic, then every keyword, in the lists' order, and every synonym word
    /// with its terms, the word itself left out of them, a short alias marked as a stand-in only. A store adds the rows
    /// of it that it does not have; the blog reads it only while blog.Tag is not published yet.
    /// </summary>
    public static BlogVocabulary Starter()
    {
        int order = 0;
        var tags = Topics.Select(t => new BlogTag(t.Key, t.Label, BlogVocabulary.Topic, ++order, [], null, false, BlogVocabulary.Starter))
            .Concat(Keywords.Select(k => new BlogTag(k.Key, k.Label, BlogVocabulary.Keyword, ++order, k.Aliases, k.Minimum, k.CaseMatters, BlogVocabulary.Starter)))
            .ToList();
        var synonyms = Synonyms.Select(entry => new BlogSynonym(entry.Key, [.. entry.Value.Where(term => term != entry.Key)], AliasOnly.Contains(entry.Key), BlogVocabulary.Starter));
        return new BlogVocabulary(tags, synonyms);
    }
}
