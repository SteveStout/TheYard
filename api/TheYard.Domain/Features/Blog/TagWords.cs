// The keyword rule over the data (ADR: Tags and synonyms are data): a tag is on a post when the title names it, or
// when the words a reader reads (link text, never a link's address) name it at least its minimum, 3 when it has
// none. A mention is one of the tag's aliases: one whole word, or two words with one space between ("windows 11"),
// each with a plural s counted too. A tag with no aliases is never found from the words; it is on a post only when a
// save names it.
namespace TheYard.Domain.Features.Blog;

/// <summary>Finds the tags a post's words name.</summary>
public static class TagWords
{
    /// <summary>The tags a post really talks about, in the vocabulary's order, each with its mentions in the title, the summary and the body's plain text.</summary>
    /// <param name="vocabulary">The tags.</param>
    /// <param name="title">The post's title.</param>
    /// <param name="summary">Its summary.</param>
    /// <param name="plainBody">Its body's plain text (BlogMarkdown.Plain).</param>
    public static IReadOnlyList<(string Key, int Mentions)> Found(BlogVocabulary vocabulary, string title, string summary, string plainBody)
    {
        var found = new List<(string, int)>();
        foreach (var tag in vocabulary.Tags.Where(t => t.Aliases.Count > 0))
        {
            int inTitle = Mentions(tag, title);
            int mentions = inTitle + Mentions(tag, summary) + Mentions(tag, plainBody);
            if (inTitle > 0 || mentions >= (tag.Minimum ?? BlogVocabulary.DefaultMinimum))
            {
                found.Add((tag.Key, mentions));
            }
        }
        return found;
    }

    /// <summary>How many whole words, or pairs of words, of a text are one of the tag's aliases or its plural.</summary>
    /// <param name="tag">The tag.</param>
    /// <param name="text">Any text.</param>
    public static int Mentions(BlogTag tag, string text)
    {
        var words = Cut(text, tag.CaseMatters);
        int count = 0;
        string? previous = null;
        foreach (var (word, afterOneSpace) in words)
        {
            string? pair = afterOneSpace && previous is not null ? previous + " " + word : null;
            // A word counts once however many aliases it is, and so does a pair.
            count += tag.Aliases.Any(alias => !alias.Contains(' ') && Is(tag, alias, word)) ? 1 : 0;
            count += pair is not null && tag.Aliases.Any(alias => alias.Contains(' ') && Is(tag, alias, pair)) ? 1 : 0;
            previous = word;
        }
        return count;
    }

    /// <summary>Whether a word or a pair is the alias or its plural, in capitals when they matter.</summary>
    private static bool Is(BlogTag tag, string alias, string candidate)
    {
        string wanted = tag.CaseMatters ? alias.ToUpperInvariant() : alias;
        return candidate == wanted || candidate == wanted + (tag.CaseMatters ? "S" : "s");
    }

    /// <summary>The words of a text as BlogText cuts them, dotted words left out, lower case or with their capitals kept, each with whether one space stands before it.</summary>
    private static List<(string Word, bool AfterOneSpace)> Cut(string text, bool keepCase)
    {
        var kept = new List<(string, bool)>();
        int at = 0;
        foreach (var (word, dotted, afterOneSpace) in BlogText.Words(text))
        {
            if (dotted)
            {
                continue;
            }
            if (!keepCase)
            {
                kept.Add((word, afterOneSpace));
                continue;
            }
            int start = text.IndexOf(word, at, StringComparison.OrdinalIgnoreCase);
            if (start >= 0)
            {
                at = start + word.Length;
                kept.Add((text.Substring(start, word.Length), afterOneSpace));
            }
        }
        return kept;
    }
}
