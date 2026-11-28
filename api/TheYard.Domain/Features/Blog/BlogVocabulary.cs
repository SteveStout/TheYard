// The blog's tags and synonyms as the database holds them (ADR: Tags and synonyms are data): blog.Tag is the
// authority for which tags exist, what each is called, its order and the words that count as a mention of it, and
// blog.SearchSynonym for what a typed word is widened to. A store reads the rows into this record and every rule
// that names a tag or widens a word reads it from here, so a tag added as data needs no release. The code's lists
// (KeywordRules) are only a starter that fills a missing row.
namespace TheYard.Domain.Features.Blog;

/// <summary>One tag, a row of blog.Tag.</summary>
/// <param name="Key">The key the address carries: lower-case words joined by dashes.</param>
/// <param name="Label">What the chip shows, kept as typed ("DevOps", "Windows 11").</param>
/// <param name="Kind">topic or keyword.</param>
/// <param name="SortOrder">Its place among the tags.</param>
/// <param name="Aliases">The words or two-word phrases that count as a mention, lower case; none means it is never found from the words.</param>
/// <param name="Minimum">The mentions the text needs when the title does not name it; null reads as 3.</param>
/// <param name="CaseMatters">True when only the capitals count (SOLID, and not "a solid plan").</param>
/// <param name="Source">starter when the code's list added it, data when a save or the operator did.</param>
public sealed record BlogTag(string Key, string Label, string Kind, int SortOrder, IReadOnlyList<string> Aliases, int? Minimum, bool CaseMatters, string Source);

/// <summary>One word a search widens, a word's rows of blog.SearchSynonym.</summary>
/// <param name="Word">What the reader types, lower case.</param>
/// <param name="Terms">What it also finds, lower case; the word itself is not one of them.</param>
/// <param name="StandInOnly">True when the word finds its terms and is never matched as itself (ms finds Microsoft, never "39 ms").</param>
/// <param name="Source">starter or data.</param>
public sealed record BlogSynonym(string Word, IReadOnlyList<string> Terms, bool StandInOnly, string Source);

/// <summary>The blog's tags and synonyms, and the rules that read them.</summary>
public sealed class BlogVocabulary
{
    /// <summary>A tag's kind: a topic the operator files a post under.</summary>
    public const string Topic = "topic";

    /// <summary>A tag's kind: a keyword the post's words name.</summary>
    public const string Keyword = "keyword";

    /// <summary>A row the code's starter list added.</summary>
    public const string Starter = "starter";

    /// <summary>A row a save or the operator added or changed.</summary>
    public const string Data = "data";

    /// <summary>The mentions a tag with no minimum needs.</summary>
    public const int DefaultMinimum = 3;

    private readonly Dictionary<string, BlogSynonym> _synonyms;

    /// <summary>The vocabulary over a store's rows.</summary>
    /// <param name="tags">blog.Tag's rows, in any order.</param>
    /// <param name="synonyms">blog.SearchSynonym's words, in any order.</param>
    public BlogVocabulary(IEnumerable<BlogTag> tags, IEnumerable<BlogSynonym> synonyms)
    {
        Tags = [.. tags.OrderBy(t => t.SortOrder).ThenBy(t => t.Key, StringComparer.Ordinal)];
        Synonyms = [.. synonyms.OrderBy(s => s.Word, StringComparer.Ordinal)];
        _synonyms = Synonyms.ToDictionary(s => s.Word, StringComparer.Ordinal);
        Topics = [.. Tags.Where(t => t.Kind == Topic)];
        Keywords = [.. Tags.Where(t => t.Kind == Keyword)];
        Phrases = [.. Synonyms.SelectMany(s => s.Terms).Concat(Tags.SelectMany(t => t.Aliases)).Where(term => term.Contains(' ')).Distinct(StringComparer.Ordinal)];
    }

    /// <summary>Every tag, in its order.</summary>
    public IReadOnlyList<BlogTag> Tags { get; }

    /// <summary>The topics, in the order the chips show them.</summary>
    public IReadOnlyList<BlogTag> Topics { get; }

    /// <summary>The keywords, in their order.</summary>
    public IReadOnlyList<BlogTag> Keywords { get; }

    /// <summary>Every synonym word, by word.</summary>
    public IReadOnlyList<BlogSynonym> Synonyms { get; }

    /// <summary>The terms and aliases of two words: the only pairs a post keeps and a search can land on.</summary>
    public IReadOnlyList<string> Phrases { get; }

    /// <summary>Whether a pair of words is one a phrase lands on: it starts with one of the phrases.</summary>
    /// <param name="pair">Two words with one space between.</param>
    public bool IsPhrasePair(string pair) => Phrases.Any(phrase => pair.StartsWith(phrase, StringComparison.Ordinal));

    /// <summary>The tag a saved tag names: by its key or its label, case ignored; null when none does.</summary>
    /// <param name="named">A key or a label.</param>
    public BlogTag? Find(string named)
    {
        string wanted = named.Trim();
        string key = TagKeys.Of(wanted);
        return Tags.FirstOrDefault(t => string.Equals(t.Key, wanted, StringComparison.OrdinalIgnoreCase) || string.Equals(t.Label, wanted, StringComparison.OrdinalIgnoreCase))
            ?? Tags.FirstOrDefault(t => key.Length > 0 && t.Key == key);
    }

    /// <summary>The synonym row of a word, or null.</summary>
    /// <param name="word">The word, lower case.</param>
    public BlogSynonym? SynonymOf(string word) => _synonyms.GetValueOrDefault(word);

    /// <summary>
    /// The terms one typed word is matched as, in ordinal order: the word, its terms, and the word without a final s
    /// with its terms, so scams widens as scam does; a stand-in only is its terms and never itself.
    /// </summary>
    /// <param name="word">One typed word, lower case.</param>
    public IReadOnlyList<string> Expand(string word)
    {
        var own = _synonyms.GetValueOrDefault(word);
        var terms = new List<string>();
        if (own is { StandInOnly: true })
        {
            terms.AddRange(own.Terms);
        }
        else
        {
            terms.Add(word);
            terms.AddRange(own?.Terms ?? []);
            if (word.EndsWith('s') && _synonyms.GetValueOrDefault(word[..^1]) is { } single)
            {
                // The word without its s as the singular widens: itself, unless a stand-in only, and its terms.
                if (!single.StandInOnly)
                {
                    terms.Add(single.Word);
                }
                terms.AddRange(single.Terms);
            }
        }
        return [.. terms.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    /// <summary>The keys among these that are topics, in the chips' order, each once.</summary>
    /// <param name="keys">A post's saved and found tags' keys.</param>
    public IReadOnlyList<string> TopicsAmong(IEnumerable<string> keys) => Among(Topics, keys);

    /// <summary>The keys among these that are keywords, in their order, each once.</summary>
    /// <param name="keys">A post's saved and found tags' keys.</param>
    public IReadOnlyList<string> KeywordsAmong(IEnumerable<string> keys) => Among(Keywords, keys);

    private static IReadOnlyList<string> Among(IReadOnlyList<BlogTag> kind, IEnumerable<string> keys)
    {
        var have = keys.ToHashSet(StringComparer.Ordinal);
        return [.. kind.Select(t => t.Key).Where(have.Contains)];
    }
}
