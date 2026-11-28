using Microsoft.EntityFrameworkCore;
using TheYard.Application.Features.Blog;
using TheYard.Infrastructure;
using TheYard.Infrastructure.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// blog.Tag and blog.SearchSynonym in the relational store (ADR: Tags and synonyms are data), on a SQLite file born
/// and thrown away with the test, because what is proved is the store's own queries: the starter's rows added and the
/// old synonym copy dropped, the operator's writes, the counts over saved and found tags, the filters over both, and
/// a database without blog.Tag still serving the blog.
/// </summary>
public sealed class BlogTagStoreTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"theyard-blogtags-{Guid.NewGuid():N}.db");

    private YardDbContext Context() => new(new YardConnection(YardProvider.Sqlite, $"Data Source={_file};Pooling=False").Options());

    private sealed class SqliteContexts(Func<YardDbContext> make) : IDbContextFactory<YardDbContext>
    {
        public YardDbContext CreateDbContext() => make();
    }

    private async Task<EfBlogStore> MigratedAsync()
    {
        using (var db = Context())
        {
            await db.Database.MigrateAsync();
        }
        return new EfBlogStore(() => new SqliteContexts(Context));
    }

    private static BlogPost Post(string slug, string body, params string[] tags) =>
        new(0, slug, $"A post called {slug}", "Two lines about it.", body, Now, $"https://www.linkedin.com/posts/{slug}", null, [], tags);

    [Fact]
    public async Task The_starter_drops_the_old_synonym_copy_adds_what_is_missing_and_changes_nothing_after()
    {
        var store = await MigratedAsync();
        using (var db = Context())
        {
            db.Set<SearchSynonymRow>().AddRange(new SearchSynonymRow { Word = "microsofts", Term = "microsoft" }, new SearchSynonymRow { Word = "ms", Term = "microsoft" });
            await db.SaveChangesAsync();
        }
        Assert.Null(await store.VocabularyAsync(CancellationToken.None));
        var starter = KeywordRules.Starter();
        int changed = (await store.SeedAsync(starter, CancellationToken.None))!.Value;
        Assert.Equal(2 + starter.Tags.Count + starter.Synonyms.Count, changed);
        Assert.Equal(0, await store.SeedAsync(starter, CancellationToken.None));

        var vocabulary = (await store.VocabularyAsync(CancellationToken.None))!;
        Assert.Equal(starter.Tags.Select(t => (t.Key, t.Label, t.Kind, t.SortOrder, string.Join(',', t.Aliases), t.Minimum, t.CaseMatters, t.Source)),
            vocabulary.Tags.Select(t => (t.Key, t.Label, t.Kind, t.SortOrder, string.Join(',', t.Aliases), t.Minimum, t.CaseMatters, t.Source)));
        Assert.Equal(starter.Synonyms.Select(s => (s.Word, string.Join(',', s.Terms.Order(StringComparer.Ordinal)), s.StandInOnly)),
            vocabulary.Synonyms.Select(s => (s.Word, string.Join(',', s.Terms), s.StandInOnly)));
        using (var db = Context())
        {
            Assert.False(await db.Set<SearchSynonymRow>().AnyAsync(s => s.Source == null || s.Word == "microsofts"));
        }

        // A row the data changed outlives the starter; a starter row that is gone comes back after the last.
        await store.KeepTagsAsync([vocabulary.Find("cost")! with { Label = "Cloud spend", SortOrder = 90, Source = BlogVocabulary.Data }], CancellationToken.None);
        await store.KeepSynonymAsync(new BlogSynonym("ai", ["llm"], false, BlogVocabulary.Data), CancellationToken.None);
        Assert.True(await store.RemoveTagAsync("openai", CancellationToken.None));
        Assert.Equal(1, await store.SeedAsync(starter, CancellationToken.None));
        var after = (await store.VocabularyAsync(CancellationToken.None))!;
        Assert.Equal(("Cloud spend", 90), (after.Find("cost")!.Label, after.Find("cost")!.SortOrder));
        Assert.Equal(["llm"], after.SynonymOf("ai")!.Terms);
        Assert.Equal((91, BlogVocabulary.Starter), (after.Find("openai")!.SortOrder, after.Find("openai")!.Source));
    }

    [Fact]
    public async Task A_tag_s_posts_count_saved_and_found_once_and_both_filters_read_both()
    {
        var store = await MigratedAsync();
        var vocabularies = new BlogVocabularyCache(store, TimeProvider.System);
        await new DerivePostsHandler(store, vocabularies).HandleAsync(new DerivePostsCommand(new Dictionary<string, IReadOnlyList<string>>()), CancellationToken.None);
        var save = new SavePostHandler(store, TimeProvider.System, vocabularies);
        await save.HandleAsync(new SavePostCommand(Post("saved-and-found", "Claude, Claude and Claude.", "Claude", "ai")), CancellationToken.None);
        await save.HandleAsync(new SavePostCommand(Post("saved-only", "Nothing named.", "claude")), CancellationToken.None);
        await save.HandleAsync(new SavePostCommand(Post("on-a-server", "The server, the server, the server.")), CancellationToken.None);

        var (perTag, posts) = await store.TagCountsAsync(CancellationToken.None);
        Assert.Equal((2, 1, 3), (perTag["claude"], perTag["ai"], posts));

        // A topic with aliases is found from the words, and filters as a topic; a keyword saved on a post filters as a keyword.
        var infrastructure = await new KeepTagHandler(store, vocabularies).HandleAsync(new KeepTagCommand("Infrastructure", "topic", ["server"], 3, false, "Azure"), CancellationToken.None);
        Assert.Equal(new BlogVocabularyWrite("infrastructure", Derived: 3), infrastructure);
        var vocabulary = await vocabularies.FreshAsync(CancellationToken.None);
        var byTopic = await store.ListAsync(new BlogFilter(null, "infrastructure", null, null, null, "new", null), vocabulary, Now, CancellationToken.None);
        Assert.Equal(["on-a-server"], byTopic.Cards.Select(c => c.Slug));
        Assert.Equal(["infrastructure"], byTopic.Cards[0].Topics);
        Assert.Contains(new BlogFacet("infrastructure", "Infrastructure", 1), byTopic.Topics);
        var byKeyword = await store.ListAsync(new BlogFilter(null, null, "claude", null, null, "new", null), vocabulary, Now, CancellationToken.None);
        Assert.Equal(["saved-only", "saved-and-found"], byKeyword.Cards.Select(c => c.Slug).Order(StringComparer.Ordinal).Reverse());
        Assert.Equal(new BlogFacet("claude", "Claude", 2), byKeyword.Keywords.Single(k => k.Key == "claude"));
        var page = (await store.PostPageAsync("saved-and-found", vocabulary, Now, CancellationToken.None))!;
        Assert.Equal(["ai"], page.Topics);
        Assert.Equal(["claude"], page.Keywords);

        // Removing a tag takes every post's saved and found rows of it.
        Assert.True(await store.RemoveTagAsync("claude", CancellationToken.None));
        Assert.False(await store.RemoveTagAsync("claude", CancellationToken.None));
        using (var db = Context())
        {
            Assert.False(await db.PostTags.AnyAsync(t => t.Tag == "claude"));
            Assert.False(await db.Set<PostKeywordRow>().AnyAsync(k => k.Keyword == "claude"));
        }
    }

    [Fact]
    public async Task A_synonym_is_replaced_whole_removed_and_every_derived_post_marked_stale_keeps_that_it_was_derived()
    {
        var store = await MigratedAsync();
        await store.SeedAsync(KeywordRules.Starter(), CancellationToken.None);
        await store.KeepSynonymAsync(new BlogSynonym("win11", ["windows 11", "windows"], true, BlogVocabulary.Data), CancellationToken.None);
        await store.KeepSynonymAsync(new BlogSynonym("win11", ["windows 11"], true, BlogVocabulary.Data), CancellationToken.None);
        var win11 = (await store.VocabularyAsync(CancellationToken.None))!.SynonymOf("win11")!;
        Assert.Equal(["windows 11"], win11.Terms);
        Assert.Equal((true, BlogVocabulary.Data), (win11.StandInOnly, win11.Source));
        Assert.True(await store.RemoveSynonymAsync("win11", CancellationToken.None));
        Assert.False(await store.RemoveSynonymAsync("win11", CancellationToken.None));

        var vocabulary = (await store.VocabularyAsync(CancellationToken.None))!;
        var post = Post("one", "The text.");
        await store.SaveAsync(post, PostDerivation.Of(vocabulary, post.Title, post.Summary, post.Body), Now, CancellationToken.None);
        await store.MarkStaleAsync(CancellationToken.None);
        Assert.Equal([("one", false)], (await store.StaleAsync(KeywordRules.Version, CancellationToken.None)).Select(s => (s.Post.Slug, s.Never)));
        using var db = Context();
        Assert.Equal(0, (await db.Posts.SingleAsync()).DerivedWith);
    }

    [Fact]
    public async Task A_database_without_blog_Tag_yet_serves_the_blog_with_the_starter()
    {
        var store = await MigratedAsync();
        using (var db = Context())
        {
            await db.Database.ExecuteSqlRawAsync("DROP TABLE \"Tag\"");
        }
        Assert.True((await store.AvailabilityAsync(CancellationToken.None)).Available);
        Assert.Null(await store.VocabularyAsync(CancellationToken.None));
        Assert.Null(await store.SeedAsync(KeywordRules.Starter(), CancellationToken.None));

        var vocabularies = new BlogVocabularyCache(store, TimeProvider.System);
        var post = Post("cqrs-post", "CQRS and CQRS.", "architecture");
        await store.SaveAsync(post, PostDerivation.Of(TestVocabulary.Starter, post.Title, post.Summary, post.Body), Now, CancellationToken.None);
        Assert.Equal(0, await new DerivePostsHandler(store, vocabularies).HandleAsync(new DerivePostsCommand(new Dictionary<string, IReadOnlyList<string>>()), CancellationToken.None));
        var (page, unavailable) = await new ListPostsHandler(store, TimeProvider.System, vocabularies).HandleAsync(new ListPostsQuery(new BlogFilter(null, null, null, null, null, "new", null)), CancellationToken.None);
        Assert.Null(unavailable);
        Assert.Equal(KeywordRules.Topics.Select(t => t.Label), page!.Topics.Select(t => t.Label));
        Assert.Equal([new BlogFacet("cqrs", "CQRS", 1)], page.Keywords);
        Assert.Equal(["architecture"], page.Cards.Single().Topics);
    }

    public void Dispose()
    {
        if (File.Exists(_file))
        {
            File.Delete(_file);
        }
    }
}
