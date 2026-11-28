// The sentences the Admin tab's Blog tags card shows (ADR: Tags and synonyms are data), written here so the page
// types none of them: the two count lines, each tag's "Found by" and "From", and each synonym's "Also finds".
using System.Globalization;

namespace TheYard.Domain.Features.Blog;

/// <summary>The Blog tags card's words.</summary>
public static class TagCardLines
{
    /// <summary>"28 tags on 22 posts: 12 topics, 16 keywords. 3 added as data, 25 from the starter list."</summary>
    /// <param name="vocabulary">The tags.</param>
    /// <param name="posts">How many published posts there are.</param>
    public static string TagsLine(BlogVocabulary vocabulary, int posts)
    {
        int data = vocabulary.Tags.Count(t => t.Source == BlogVocabulary.Data);
        return string.Create(CultureInfo.InvariantCulture,
            $"{Count(vocabulary.Tags.Count, "tag", "tags")} on {Count(posts, "post", "posts")}: {Count(vocabulary.Topics.Count, "topic", "topics")}, {Count(vocabulary.Keywords.Count, "keyword", "keywords")}. {data} added as data, {vocabulary.Tags.Count - data} from the starter list.");
    }

    /// <summary>"16 words widen a search. 2 added as data, 14 from the starter list."</summary>
    /// <param name="vocabulary">The synonyms.</param>
    public static string SynonymsLine(BlogVocabulary vocabulary)
    {
        int all = vocabulary.Synonyms.Count, data = vocabulary.Synonyms.Count(s => s.Source == BlogVocabulary.Data);
        return string.Create(CultureInfo.InvariantCulture,
            $"{Count(all, "word widens", "words widen")} a search. {data} added as data, {all - data} from the starter list.");
    }

    /// <summary>How a tag comes to be on a post: "Saved on a post", or its aliases and the mentions it needs ("sql · 4 or more mentions").</summary>
    /// <param name="tag">The tag.</param>
    public static string FoundBy(BlogTag tag)
    {
        if (tag.Aliases.Count == 0)
        {
            return "Saved on a post";
        }
        string aliases = string.Join(", ", tag.Aliases.Select(a => tag.CaseMatters ? a.ToUpperInvariant() : a)) + (tag.CaseMatters ? ", capitals only" : "");
        string words = string.Create(CultureInfo.InvariantCulture, $"{aliases} · {tag.Minimum ?? BlogVocabulary.DefaultMinimum} or more mentions");
        return tag.Kind == BlogVocabulary.Topic ? "Saved on a post, or " + words : words;
    }

    /// <summary>Where a row came from: "Starter list" or "Added as data".</summary>
    /// <param name="source">starter or data.</param>
    public static string From(string source) => source == BlogVocabulary.Starter ? "Starter list" : "Added as data";

    /// <summary>A tag's kind as the table shows it: "Topic" or "Keyword".</summary>
    /// <param name="kind">topic or keyword.</param>
    public static string KindOf(string kind) => kind == BlogVocabulary.Topic ? "Topic" : "Keyword";

    /// <summary>What a word also finds: its terms, comma apart, and "(stand-in only)" when it is never matched as itself.</summary>
    /// <param name="synonym">The word's row.</param>
    public static string AlsoFinds(BlogSynonym synonym) =>
        string.Join(", ", synonym.Terms) + (synonym.StandInOnly ? " (stand-in only)" : "");

    private static string Count(int n, string one, string many) => string.Create(CultureInfo.InvariantCulture, $"{n} {(n == 1 ? one : many)}");
}
