// What a tag is called and what the operator may send for one (ADR: Tags and synonyms are data): the key a label
// becomes, the shape of an alias and of a synonym's term, and the one sentence wrong with a tag or a synonym before
// a store is asked to keep it. Pure, so the routes, the save and the tests read one set of rules.
using System.Text.RegularExpressions;

namespace TheYard.Domain.Features.Blog;

/// <summary>A tag's key, and what a tag or a synonym may hold.</summary>
public static partial class TagKeys
{
    /// <summary>The longest key: blog.PostKeyword's column.</summary>
    public const int LongestKey = 40;

    /// <summary>The longest label a chip shows.</summary>
    public const int LongestLabel = 60;

    /// <summary>The most aliases or terms one row holds.</summary>
    public const int MostWords = 20;

    /// <summary>A label's key: BlogRules.SlugOf, cut to forty characters; empty when the label has no letter or digit.</summary>
    /// <param name="label">A label or a key.</param>
    public static string Of(string label)
    {
        string slug = BlogRules.SlugOf(label);
        return slug.Length <= LongestKey ? slug : slug[..LongestKey].TrimEnd('-');
    }

    /// <summary>A label as a chip keeps it: trimmed, a leading # dropped, sixty characters at most.</summary>
    /// <param name="typed">What was typed or saved.</param>
    public static string LabelOf(string typed)
    {
        string label = typed.Trim().TrimStart('#').Trim();
        return label.Length <= LongestLabel ? label : label[..LongestLabel].TrimEnd();
    }

    /// <summary>A list as typed: split on commas, trimmed, lower case, empties dropped, each once.</summary>
    /// <param name="typed">The words as typed, or already split.</param>
    public static IReadOnlyList<string> Words(IEnumerable<string>? typed) =>
        [.. (typed ?? []).SelectMany(t => t.Split(',')).Select(t => Regex.Replace(t.Trim().ToLowerInvariant(), @"\s+", " ")).Where(t => t.Length > 0).Distinct(StringComparer.Ordinal)];

    /// <summary>The keys a post's saved tags are kept under, each once, and the tags no row had, to add.</summary>
    /// <param name="vocabulary">The tags now.</param>
    /// <param name="saved">The tags as the save sent them.</param>
    public static (IReadOnlyList<string> Keys, IReadOnlyList<BlogTag> Added) OfSave(BlogVocabulary vocabulary, IEnumerable<string> saved)
    {
        var keys = new List<string>();
        var added = new List<BlogTag>();
        int last = vocabulary.Tags.Count == 0 ? 0 : vocabulary.Tags.Max(t => t.SortOrder);
        foreach (string label in saved.Select(TagKeys.LabelOf))
        {
            string key = vocabulary.Find(label)?.Key ?? added.FirstOrDefault(t => string.Equals(t.Label, label, StringComparison.OrdinalIgnoreCase) || t.Key == TagKeys.Of(label))?.Key ?? TagKeys.Of(label);
            if (key.Length == 0 || keys.Contains(key))
            {
                continue;
            }
            if (vocabulary.Find(key) is null && added.All(t => t.Key != key))
            {
                added.Add(new BlogTag(key, label, BlogVocabulary.Topic, last + added.Count + 1, [], null, false, BlogVocabulary.Data));
            }
            keys.Add(key);
        }
        return (keys, added);
    }

    /// <summary>The one sentence wrong with a tag, or null when the rules admit it.</summary>
    /// <param name="label">Its label as kept.</param>
    /// <param name="kind">topic or keyword.</param>
    /// <param name="aliases">Its aliases as kept.</param>
    /// <param name="minimum">Its minimum; null for the default.</param>
    public static string? WrongTag(string label, string kind, IReadOnlyList<string> aliases, int? minimum) =>
        label.Length == 0 || Of(label).Length == 0 ? "the label is 1 to 60 characters with a letter or a digit in it"
        : kind is not (BlogVocabulary.Topic or BlogVocabulary.Keyword) ? "the kind is topic or keyword"
        : aliases.Count > MostWords ? $"a tag has at most {MostWords} words that count as a mention"
        : aliases.FirstOrDefault(a => !Alias().IsMatch(a)) is { } bad ? $"\"{bad}\" is not one word or two words with one space"
        : minimum is < 1 or > 99 ? "the mentions needed are 1 to 99"
        : null;

    /// <summary>The one sentence wrong with a synonym, or null when the rules admit it.</summary>
    /// <param name="word">The word typed, as kept.</param>
    /// <param name="terms">What it also finds, as kept.</param>
    public static string? WrongSynonym(string word, IReadOnlyList<string> terms) =>
        !SynonymWord().IsMatch(word) ? "the word typed is one word of 2 to 40 letters, digits or #"
        : terms.Count is 0 or > MostWords ? $"a word finds 1 to {MostWords} terms"
        : terms.FirstOrDefault(t => !Term().IsMatch(t)) is { } bad ? $"\"{bad}\" is not one word or two words with one space"
        : terms.Contains(word) ? "a word always finds itself; list only what else it finds"
        : null;

    [GeneratedRegex(@"^[a-z0-9#]{1,38}( [a-z0-9#]{1,38})?$")]
    private static partial Regex Alias();

    [GeneratedRegex(@"^\.?[a-z0-9#]{2,40}$")]
    private static partial Regex SynonymWord();

    [GeneratedRegex(@"^\.?[a-z0-9#]{1,38}( [a-z0-9#]{1,38})?$")]
    private static partial Regex Term();
}
