using TheYard.Application.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// The blog's tags and synonyms as data (ADR: Tags and synonyms are data), through the handlers over the memory
/// store with no host: a save's unknown tag becomes a chip, the starter never overwrites a row, a two-word alias and a
/// stand-in synonym find a post, and every change works the posts out again at once.
/// </summary>
public sealed class BlogTagHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<string>> NoBackfill = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>A clock that stands still until a test moves it.</summary>
    private sealed class StillClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = BlogTagHandlerTests.Now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>A memory store the starter has filled, and one vocabulary copy every handler shares, as the host's is.</summary>
    private static async Task<(MemoryBlogStore Store, BlogVocabularyCache Vocabularies)> SeededAsync()
    {
        var store = new MemoryBlogStore("in memory, for the test");
        var vocabularies = new BlogVocabularyCache(store, new StillClock());
        Assert.Equal(0, await new DerivePostsHandler(store, vocabularies).HandleAsync(new DerivePostsCommand(NoBackfill), CancellationToken.None));
        return (store, vocabularies);
    }

    private static BlogPost Post(string slug, string body, params string[] tags) =>
        new(0, slug, $"A post called {slug}", "Two lines about it.", body, Now, $"https://www.linkedin.com/posts/{slug}", null, [], tags);

    private static Task<(int? Id, string? Wrong, string? Unavailable)> Save(MemoryBlogStore store, BlogVocabularyCache vocabularies, BlogPost post) =>
        new SavePostHandler(store, new StillClock(), vocabularies).HandleAsync(new SavePostCommand(post), CancellationToken.None);

    private static async Task<BlogListPage> List(MemoryBlogStore store, BlogVocabularyCache vocabularies, string? q = null, string? topic = null, string? keyword = null) =>
        (await new ListPostsHandler(store, new StillClock(), vocabularies).HandleAsync(new ListPostsQuery(new BlogFilter(q, topic, keyword, null, null, "new", null)), CancellationToken.None)).Page!;

    private static async Task<BlogPostPage> Read(MemoryBlogStore store, BlogVocabularyCache vocabularies, string slug) =>
        (await new ReadPostHandler(store, new StillClock(), vocabularies).HandleAsync(new ReadPostQuery(slug), CancellationToken.None))!;

    [Fact]
    public async Task An_unknown_tag_on_a_save_becomes_a_topic_chip_with_its_label_as_typed()
    {
        var (store, vocabularies) = await SeededAsync();
        Assert.NotNull((await Save(store, vocabularies, Post("my-dads-pc", "The text.", "DevOps", "security", "AI"))).Id);

        var devops = (await vocabularies.FreshAsync(CancellationToken.None)).Find("devops")!;
        Assert.Equal(("devops", "DevOps", BlogVocabulary.Topic, BlogVocabulary.Data), (devops.Key, devops.Label, devops.Kind, devops.Source));
        Assert.Equal(KeywordRules.Topics.Count + KeywordRules.Keywords.Count + 1, devops.SortOrder);
        Assert.Contains(new BlogFacet("devops", "DevOps", 1), (await List(store, vocabularies)).Topics);
        Assert.Equal(["ai", "security", "devops"], (await Read(store, vocabularies, "my-dads-pc")).Topics);
        Assert.Equal(["ai", "devops"], (await List(store, vocabularies, topic: "devops")).Cards.Single().Topics.Where(t => t is "ai" or "devops"));

        // A saved tag names a row by its key or its label, case ignored, and adds no second row.
        Assert.NotNull((await Save(store, vocabularies, Post("another", "The text.", "DEVOPS", "devops", "Cloud COST", "#Job search"))).Id);
        var after = await vocabularies.FreshAsync(CancellationToken.None);
        Assert.Single(after.Tags, t => t.Source == BlogVocabulary.Data);
        Assert.Equal(["cost", "job-search", "devops"], (await Read(store, vocabularies, "another")).Topics);
    }

    [Fact]
    public async Task The_starter_never_overwrites_a_tag_or_a_synonym_and_adds_one_that_is_missing()
    {
        var (store, vocabularies) = await SeededAsync();
        await store.KeepTagsAsync([new BlogTag("cost", "Cloud spend", BlogVocabulary.Topic, 99, ["bill"], 2, false, BlogVocabulary.Data)], CancellationToken.None);
        await store.KeepSynonymAsync(new BlogSynonym("ai", ["llm"], false, BlogVocabulary.Data), CancellationToken.None);
        Assert.True(await store.RemoveTagAsync("openai", CancellationToken.None));

        await new DerivePostsHandler(store, vocabularies).HandleAsync(new DerivePostsCommand(NoBackfill), CancellationToken.None);

        var vocabulary = await vocabularies.FreshAsync(CancellationToken.None);
        var cost = vocabulary.Find("cost")!;
        Assert.Equal(("Cloud spend", 99, 2, BlogVocabulary.Data), (cost.Label, cost.SortOrder, cost.Minimum, cost.Source));
        Assert.Equal(["bill"], cost.Aliases);
        Assert.Equal(["llm"], vocabulary.SynonymOf("ai")!.Terms);
        var openai = vocabulary.Find("openai")!;
        Assert.Equal((BlogVocabulary.Starter, 100), (openai.Source, openai.SortOrder));
        Assert.Equal(0, new MemoryBlogVocabulary().Seed(new BlogVocabulary([], [])));
    }

    [Fact]
    public async Task A_two_word_alias_and_a_stand_in_synonym_find_a_post_with_no_restart()
    {
        var (store, vocabularies) = await SeededAsync();
        await Save(store, vocabularies, Post("patching", "Windows 11 came late. Windows 11 again, and Windows 11 at last."));
        await Save(store, vocabularies, Post("other", "Nothing about it."));
        Assert.Empty((await List(store, vocabularies, q: "win11")).Cards);

        var tag = await new KeepTagHandler(store, vocabularies).HandleAsync(new KeepTagCommand("Windows 11", "keyword", ["Windows 11"], 3, false, "Microsoft"), CancellationToken.None);
        Assert.Equal(new BlogVocabularyWrite("windows-11", Derived: 2), tag);
        var synonym = await new KeepSynonymHandler(store, vocabularies).HandleAsync(new KeepSynonymCommand("win11", ["windows 11"], true), CancellationToken.None);
        Assert.Equal(new BlogVocabularyWrite("win11", Derived: 2), synonym);

        var found = await List(store, vocabularies, q: "win11");
        Assert.Equal(["patching"], found.Cards.Select(c => c.Slug));
        Assert.Equal(["windows 11"], found.Terms);
        Assert.Contains("Windows 11", found.Cards[0].Matched);
        Assert.Equal([new BlogFacet("windows-11", "Windows 11", 1)], (await List(store, vocabularies)).Keywords);
        Assert.Equal(["windows-11"], (await Read(store, vocabularies, "patching")).Keywords);
        Assert.Equal(["patching"], (await List(store, vocabularies, keyword: "windows-11")).Cards.Select(c => c.Slug));
        var order = (await vocabularies.FreshAsync(CancellationToken.None)).Keywords.Select(k => k.Key).ToList();
        Assert.Equal(order.IndexOf("microsoft") + 1, order.IndexOf("windows-11"));

        Assert.Equal("win11", (await new RemoveSynonymHandler(store, vocabularies).HandleAsync(new RemoveSynonymCommand("WIN11"), CancellationToken.None)).Kept);
        Assert.Empty((await List(store, vocabularies, q: "win11")).Cards);
        Assert.Equal("windows-11", (await new RemoveTagHandler(store, vocabularies).HandleAsync(new RemoveTagCommand("Windows 11"), CancellationToken.None)).Kept);
        Assert.Empty((await List(store, vocabularies)).Keywords);
        Assert.Empty((await Read(store, vocabularies, "patching")).Keywords);
    }

    [Fact]
    public async Task A_tag_saved_on_a_post_and_found_in_its_words_is_shown_once()
    {
        var (store, vocabularies) = await SeededAsync();
        await Save(store, vocabularies, Post("claude-post", "Claude, Claude and Claude.", "Claude", "ai"));
        var page = await Read(store, vocabularies, "claude-post");
        Assert.Equal(["claude"], page.Keywords);
        Assert.Equal(["ai"], page.Topics);
        Assert.Equal([new BlogFacet("claude", "Claude", 1)], (await List(store, vocabularies)).Keywords);
        var report = (await new ReadBlogTagsHandler(store, vocabularies).HandleAsync(new ReadBlogTagsQuery(), CancellationToken.None)).Report!;
        Assert.Equal(1, report.PerTag["claude"]);
        Assert.Equal(1, report.Posts);
    }

    [Fact]
    public async Task A_write_the_rules_refuse_says_why_and_changes_nothing()
    {
        var (store, vocabularies) = await SeededAsync();
        var keep = new KeepTagHandler(store, vocabularies);
        Assert.Equal("the label is 1 to 60 characters with a letter or a digit in it", (await keep.HandleAsync(new KeepTagCommand("  ", "topic", [], null, false, null), CancellationToken.None)).Wrong);
        Assert.Equal("the kind is topic or keyword", (await keep.HandleAsync(new KeepTagCommand("DevOps", "category", [], null, false, null), CancellationToken.None)).Wrong);
        Assert.Equal("no tag is called Nope", (await keep.HandleAsync(new KeepTagCommand("DevOps", "topic", [], null, false, "Nope"), CancellationToken.None)).Wrong);
        Assert.Equal("a tag cannot go after itself", (await keep.HandleAsync(new KeepTagCommand("Azure", "topic", [], null, false, "azure"), CancellationToken.None)).Wrong);
        Assert.Equal("no tag is called devops", (await new RemoveTagHandler(store, vocabularies).HandleAsync(new RemoveTagCommand("devops"), CancellationToken.None)).Wrong);
        Assert.Equal("a word always finds itself; list only what else it finds", (await new KeepSynonymHandler(store, vocabularies).HandleAsync(new KeepSynonymCommand("win11", ["win11"], false), CancellationToken.None)).Wrong);
        Assert.Equal("no synonym is kept for win11", (await new RemoveSynonymHandler(store, vocabularies).HandleAsync(new RemoveSynonymCommand("win11"), CancellationToken.None)).Wrong);
        Assert.Equal(KeywordRules.Starter().Tags.Select(t => (t.Key, t.Label, t.SortOrder)), (await vocabularies.FreshAsync(CancellationToken.None)).Tags.Select(t => (t.Key, t.Label, t.SortOrder)));
    }

    [Fact]
    public async Task The_kept_vocabulary_is_read_a_minute_and_dropped_on_a_change()
    {
        var store = new MemoryBlogStore("in memory, for the test");
        var clock = new StillClock();
        var vocabularies = new BlogVocabularyCache(store, clock);
        // Nothing kept yet: the starter stands in, as it does before blog.Tag is published.
        Assert.Equal(KeywordRules.Starter().Tags.Select(t => t.Key), (await vocabularies.GetAsync(CancellationToken.None)).Tags.Select(t => t.Key));
        await store.SeedAsync(KeywordRules.Starter(), CancellationToken.None);
        await store.KeepTagsAsync([new BlogTag("devops", "DevOps", BlogVocabulary.Topic, 50, [], null, false, BlogVocabulary.Data)], CancellationToken.None);
        Assert.Null((await vocabularies.GetAsync(CancellationToken.None)).Find("devops"));
        clock.Now += BlogVocabularyCache.Lifetime;
        Assert.NotNull((await vocabularies.GetAsync(CancellationToken.None)).Find("devops"));
        await store.RemoveTagAsync("devops", CancellationToken.None);
        vocabularies.Clear();
        Assert.Null((await vocabularies.GetAsync(CancellationToken.None)).Find("devops"));
    }

    [Fact]
    public async Task Working_every_post_out_again_marks_each_stale_and_keeps_that_it_was_derived_once()
    {
        var (store, vocabularies) = await SeededAsync();
        await Save(store, vocabularies, Post("one", "Claude, Claude and Claude."));
        await store.MarkStaleAsync(CancellationToken.None);
        Assert.Equal([("one", false)], (await store.StaleAsync(KeywordRules.Version, CancellationToken.None)).Select(s => (s.Post.Slug, s.Never)));
        Assert.Equal(1, await BlogRederive.AllAsync(store, await vocabularies.FreshAsync(CancellationToken.None), CancellationToken.None));
        Assert.Empty(await store.StaleAsync(KeywordRules.Version, CancellationToken.None));
    }
}
