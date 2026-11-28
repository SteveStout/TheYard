using TheYard.Application.Features.Blog;

namespace TheYard.Api.Features.Blog;

// #region blog-tag-wire
/// <summary>
/// The Blog tags card's answer in snake_case (ADR: Tags and synonyms are data): every tag in chip order, topics then
/// keywords, every synonym by word, and every sentence the card shows, so the page types none of them.
/// </summary>
public static class BlogTagWire
{
    /// <summary>The card's report.</summary>
    /// <param name="Available">Whether the blog's store could be read.</param>
    /// <param name="Kept">Where the blog is kept, or why it cannot be read.</param>
    /// <param name="CountLine">"28 tags on 22 posts: 12 topics, 16 keywords. 3 added as data, 25 from the starter list."</param>
    /// <param name="SynonymsLine">"16 words widen a search. 2 added as data, 14 from the starter list."</param>
    /// <param name="Tags">Every tag, in chip order.</param>
    /// <param name="Synonyms">Every synonym word, by word.</param>
    public sealed record Report(bool Available, string Kept, string CountLine, string SynonymsLine, IReadOnlyList<Tag> Tags, IReadOnlyList<Synonym> Synonyms);

    /// <summary>One tag's row.</summary>
    /// <param name="Key">What the address carries.</param>
    /// <param name="Label">What the chip shows.</param>
    /// <param name="Kind">topic or keyword.</param>
    /// <param name="KindLabel">"Topic" or "Keyword".</param>
    /// <param name="Posts">Published posts that have it, saved or found.</param>
    /// <param name="FoundBy">"Saved on a post", or its words and the mentions it needs.</param>
    /// <param name="From">"Starter list" or "Added as data".</param>
    /// <param name="Aliases">The words that count as a mention, for the form.</param>
    /// <param name="Minimum">The mentions needed; null for 3.</param>
    /// <param name="CaseMatters">Whether only capitals count.</param>
    public sealed record Tag(string Key, string Label, string Kind, string KindLabel, int Posts, string FoundBy, string From, IReadOnlyList<string> Aliases, int? Minimum, bool CaseMatters);

    /// <summary>One synonym word's row.</summary>
    /// <param name="Word">The word typed.</param>
    /// <param name="Terms">What it also finds, for the form.</param>
    /// <param name="AlsoFinds">Its terms as the table shows them.</param>
    /// <param name="StandInOnly">Whether it is never matched as itself.</param>
    /// <param name="From">"Starter list" or "Added as data".</param>
    public sealed record Synonym(string Word, IReadOnlyList<string> Terms, string AlsoFinds, bool StandInOnly, string From);

    /// <summary>The report on the wire, or an empty one saying why the store cannot be read.</summary>
    /// <param name="report">What the handler read; null when it could not.</param>
    /// <param name="unavailable">The store's reason.</param>
    public static Report Of(BlogTagsReport? report, string? unavailable)
    {
        if (report is null)
        {
            return new(false, unavailable ?? "", "", "", [], []);
        }
        var v = report.Vocabulary;
        return new(true, "", TagCardLines.TagsLine(v, report.Posts), TagCardLines.SynonymsLine(v),
            [.. v.Topics.Concat(v.Keywords).Select(t => new Tag(t.Key, t.Label, t.Kind, TagCardLines.KindOf(t.Kind), report.PerTag.GetValueOrDefault(t.Key), TagCardLines.FoundBy(t), TagCardLines.From(t.Source), t.Aliases, t.Minimum, t.CaseMatters))],
            [.. v.Synonyms.Select(s => new Synonym(s.Word, s.Terms, TagCardLines.AlsoFinds(s), s.StandInOnly, TagCardLines.From(s.Source)))]);
    }
}
// #endregion blog-tag-wire
