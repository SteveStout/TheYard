namespace TheYard.Tests;

/// <summary>
/// The pure rules of the tags and synonyms as data (ADR: Tags and synonyms are data): a label's key, what a tag or a
/// synonym may hold, where a tag goes, a saved tag matched to its row, and the Blog tags card's sentences.
/// </summary>
public sealed class BlogVocabularyRulesTests
{
    private static readonly BlogVocabulary Starter = TestVocabulary.Starter;

    [Theory]
    [InlineData("Windows 11", "windows-11")]
    [InlineData("DevOps", "devops")]
    [InlineData(".NET", "net")]
    [InlineData("  #!  ", "")]
    [InlineData("A label far longer than any key the address should ever carry for a chip", "a-label-far-longer-than-any-key-the-addr")]
    public void A_label_s_key_is_its_slug_cut_to_forty(string label, string key) => Assert.Equal(key, TagKeys.Of(label));

    [Fact]
    public void A_label_is_kept_as_typed_trimmed_without_its_hash_and_sixty_at_most()
    {
        Assert.Equal("DevOps", TagKeys.LabelOf("  #DevOps "));
        Assert.Equal(60, TagKeys.LabelOf(new string('x', 90)).Length);
        Assert.Equal(["windows 11", "win11"], TagKeys.Words(["Windows   11, win11 ,, windows 11", " "]));
        Assert.Empty(TagKeys.Words(null));
    }

    [Fact]
    public void A_tag_or_a_synonym_the_rules_refuse_comes_back_with_one_sentence()
    {
        Assert.Null(TagKeys.WrongTag("Windows 11", "keyword", ["windows 11"], 3));
        Assert.Equal("the kind is topic or keyword", TagKeys.WrongTag("Windows 11", "chip", [], null));
        Assert.Equal("\"windows 11 pro\" is not one word or two words with one space", TagKeys.WrongTag("Windows 11", "keyword", ["windows 11 pro"], null));
        Assert.Equal("the mentions needed are 1 to 99", TagKeys.WrongTag("Windows 11", "keyword", [], 0));
        Assert.Equal("a tag has at most 20 words that count as a mention", TagKeys.WrongTag("Many", "keyword", [.. Enumerable.Range(0, 21).Select(i => $"w{i}")], null));
        Assert.Null(TagKeys.WrongSynonym("win11", ["windows 11"]));
        Assert.Null(TagKeys.WrongSynonym("dotnet", [".net", "c#"]));
        Assert.Equal("the word typed is one word of 2 to 40 letters, digits or #", TagKeys.WrongSynonym("windows 11", ["win"]));
        Assert.Equal("a word finds 1 to 20 terms", TagKeys.WrongSynonym("win11", []));
        Assert.Equal("\"a b c\" is not one word or two words with one space", TagKeys.WrongSynonym("win11", ["a b c"]));
    }

    [Fact]
    public void A_saved_tag_is_kept_under_its_row_s_key_and_an_unknown_one_is_a_new_topic_after_the_last()
    {
        var (keys, added) = TagKeys.OfSave(Starter, ["Security", "DevOps", "devops", "AI", "Windows 11", "  ", ".NET"]);
        Assert.Equal(["security", "devops", "ai", "windows-11", "dotnet"], keys);
        Assert.Equal([("devops", "DevOps", 26), ("windows-11", "Windows 11", 27)], added.Select(t => (t.Key, t.Label, t.SortOrder)));
        Assert.All(added, t => Assert.Equal((BlogVocabulary.Topic, BlogVocabulary.Data), (t.Kind, t.Source)));
    }

    [Fact]
    public void A_tag_goes_after_the_one_named_or_keeps_its_place_or_goes_last_and_only_moved_rows_are_kept()
    {
        var infrastructure = new BlogTag("infrastructure", "Infrastructure", BlogVocabulary.Topic, 0, [], null, false, BlogVocabulary.Data);
        var (rows, wrong) = TagOrder.Place(Starter, infrastructure, "Azure");
        Assert.Null(wrong);
        var placed = new BlogVocabulary(Starter.Tags.Where(t => rows.All(r => r.Key != t.Key)).Concat(rows), []);
        Assert.Equal(["ai", "architecture", "dotnet", "azure", "infrastructure", "cost"], placed.Topics.Take(6).Select(t => t.Key));
        Assert.DoesNotContain(rows, r => r.Key is "ai" or "azure");
        Assert.All(rows.Where(r => r.Key != "infrastructure"), r => Assert.Equal(BlogVocabulary.Starter, r.Source));

        var (last, _) = TagOrder.Place(Starter, infrastructure, null);
        Assert.Equal([("infrastructure", 26)], last.Select(r => (r.Key, r.SortOrder)));
        var (same, _) = TagOrder.Place(Starter, Starter.Find("azure")! with { Label = "Microsoft Azure" }, " ");
        Assert.Equal([("azure", 4, "Microsoft Azure")], same.Select(r => (r.Key, r.SortOrder, r.Label)));
        Assert.Equal("no tag is called Nope", TagOrder.Place(Starter, infrastructure, "Nope").Wrong);
    }

    [Fact]
    public void The_card_s_sentences_are_written_from_the_data()
    {
        var windows = new BlogTag("windows-11", "Windows 11", BlogVocabulary.Keyword, 99, ["windows 11"], 3, false, BlogVocabulary.Data);
        var vocabulary = new BlogVocabulary([.. Starter.Tags, windows], [.. Starter.Synonyms, new BlogSynonym("win11", ["windows 11"], true, BlogVocabulary.Data)]);
        Assert.Equal("26 tags on 22 posts: 10 topics, 16 keywords. 1 added as data, 25 from the starter list.", TagCardLines.TagsLine(vocabulary, 22));
        Assert.Equal("23 words widen a search. 1 added as data, 22 from the starter list.", TagCardLines.SynonymsLine(vocabulary));
        Assert.Equal("1 tag on 1 post: 1 topic, 0 keywords. 0 added as data, 1 from the starter list.", TagCardLines.TagsLine(new BlogVocabulary([Starter.Find("ai")!], []), 1));
        Assert.Equal("Saved on a post", TagCardLines.FoundBy(Starter.Find("ai")!));
        Assert.Equal("microsoft, msft · 3 or more mentions", TagCardLines.FoundBy(Starter.Find("microsoft")!));
        Assert.Equal("SOLID, capitals only · 3 or more mentions", TagCardLines.FoundBy(Starter.Find("solid")!));
        Assert.Equal("sql · 4 or more mentions", TagCardLines.FoundBy(Starter.Find("sql")!));
        Assert.Equal("Saved on a post, or server · 3 or more mentions", TagCardLines.FoundBy(new BlogTag("infra", "Infra", BlogVocabulary.Topic, 1, ["server"], null, false, BlogVocabulary.Data)));
        Assert.Equal(("Starter list", "Added as data"), (TagCardLines.From(BlogVocabulary.Starter), TagCardLines.From(BlogVocabulary.Data)));
        Assert.Equal(("Topic", "Keyword"), (TagCardLines.KindOf(BlogVocabulary.Topic), TagCardLines.KindOf(BlogVocabulary.Keyword)));
        Assert.Equal("windows 11 (stand-in only)", TagCardLines.AlsoFinds(vocabulary.SynonymOf("win11")!));
        Assert.Equal("msft", TagCardLines.AlsoFinds(vocabulary.SynonymOf("microsoft")!));
    }

    [Fact]
    public void A_post_s_tags_split_into_topics_and_keywords_in_the_vocabulary_s_order_each_once()
    {
        Assert.Equal(["ai", "security"], Starter.TopicsAmong(["security", "claude", "ai", "unknown", "ai"]));
        Assert.Equal(["microsoft", "claude"], Starter.KeywordsAmong(["claude", "security", "microsoft"]));
        Assert.Equal("dotnet", Starter.Find(".net")!.Key);
        Assert.Equal("job-search", Starter.Find("Job Search")!.Key);
        Assert.Null(Starter.Find("devops"));
    }
}
