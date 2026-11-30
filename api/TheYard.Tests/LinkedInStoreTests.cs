using Microsoft.EntityFrameworkCore;
using TheYard.Application.Features.Blog;
using TheYard.Infrastructure;
using TheYard.Infrastructure.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// LinkedIn posting's three tables in the relational store (ADR: LinkedIn posting through the self-serve API), on a
/// SQLite file born and thrown away with the test, because what is proved is the store's own queries: the one
/// connection row, a state used once and swept past its life, a post's parts with the newest posted one joined to its
/// title, the blog's narrow LinkedIn write keeping a post's pictures, and a database without the tables reading as not ready.
/// </summary>
public sealed class LinkedInStoreTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 15, 0, 0, TimeSpan.Zero);

    private readonly string _file = Path.Combine(Path.GetTempPath(), $"theyard-linkedin-{Guid.NewGuid():N}.db");

    private YardDbContext Context() => new(new YardConnection(YardProvider.Sqlite, $"Data Source={_file};Pooling=False").Options());

    private sealed class SqliteContexts(Func<YardDbContext> make) : IDbContextFactory<YardDbContext>
    {
        public YardDbContext CreateDbContext() => make();
    }

    private async Task<(EfLinkedInStore LinkedIn, EfBlogStore Blog)> MigratedAsync()
    {
        using (var db = Context())
        {
            await db.Database.MigrateAsync();
        }
        return (new EfLinkedInStore(() => new SqliteContexts(Context)), new EfBlogStore(() => new SqliteContexts(Context)));
    }

    [Fact]
    public async Task The_connection_is_one_row_replaced_whole()
    {
        var (store, _) = await MigratedAsync();
        Assert.True(await store.ReadyAsync(CancellationToken.None));
        Assert.Null(await store.ConnectionAsync(CancellationToken.None));
        var first = new LinkedInConnection("sub-a", "Steven W. Stout", [1, 2, 3], new byte[12], Now.AddDays(60), Now, LinkedInApi.Scopes, null, null, Now);
        await store.KeepConnectionAsync(first, CancellationToken.None);
        await store.KeepConnectionAsync(first with { DocumentsAllowed = true, CommentRoute = "browser", SealedToken = null }, CancellationToken.None);
        var kept = (await store.ConnectionAsync(CancellationToken.None))!;
        Assert.Equal(("sub-a", true, "browser", Now.AddDays(60)), (kept.OwnerSub, kept.DocumentsAllowed, kept.CommentRoute, kept.ExpiresAt));
        Assert.Null(kept.SealedToken);
        using var db = Context();
        Assert.Equal(1, await db.Set<LinkedInConnectionRow>().CountAsync());
    }

    [Fact]
    public async Task A_state_is_taken_once_and_rows_past_their_life_are_swept_on_insert()
    {
        var (store, _) = await MigratedAsync();
        byte[] live = [.. Enumerable.Repeat((byte)1, 32)], old = [.. Enumerable.Repeat((byte)2, 32)];
        await store.KeepStateAsync(new LinkedInState(old, LinkedInState.Pin, new byte[32], Now.AddMinutes(-1)), Now.AddMinutes(-20), CancellationToken.None);
        await store.KeepStateAsync(new LinkedInState(live, LinkedInState.Reconnect, null, Now.AddMinutes(10)), Now, CancellationToken.None);
        using (var db = Context())
        {
            Assert.Equal(1, await db.Set<LinkedInStateRow>().CountAsync());
        }
        Assert.Equal(LinkedInState.Reconnect, (await store.TakeStateAsync(live, Now, CancellationToken.None))!.Mode);
        Assert.Null(await store.TakeStateAsync(live, Now, CancellationToken.None));
        await store.KeepStateAsync(new LinkedInState(old, LinkedInState.Pin, null, Now.AddMinutes(10)), Now, CancellationToken.None);
        Assert.Null(await store.TakeStateAsync(old, Now.AddMinutes(11), CancellationToken.None));
    }

    [Fact]
    public async Task A_post_s_parts_round_trip_and_the_newest_posted_one_carries_its_title()
    {
        var (store, blog) = await MigratedAsync();
        var post = new BlogPost(0, "a-post", "A post", "Two lines.", "The body.", Now, "https://www.linkedin.com/in/x/?pending=a-post", null,
            [new BlogImage(1, "/api/blog/images/a.webp", "Slide one", 1080, 1350)], ["ai"]);
        int id = await blog.SaveAsync(post, PostDerivation.Of(TestVocabulary.Starter, post.Title, post.Summary, post.Body), Now, CancellationToken.None);
        Assert.Null(await store.LastPostAsync(CancellationToken.None));
        var parts = new LinkedInPostParts(id, "Feed", "Comment", "Title", "linkedin/abc.pdf", 5, false, LinkedInPostParts.Draft, null, null, LinkedInPostParts.None, null, null, Now);
        await store.KeepPartsAsync(parts, CancellationToken.None);
        await store.KeepPartsAsync(parts with { Status = LinkedInPostParts.Posted, ShareUrn = "urn:li:share:1", PostedAt = Now.AddHours(1) }, CancellationToken.None);
        var kept = (await store.PartsAsync(id, CancellationToken.None))!;
        Assert.Equal(("posted", "urn:li:share:1", 5, "linkedin/abc.pdf"), (kept.Status, kept.ShareUrn, kept.CarouselPages, kept.CarouselPdf));
        Assert.Equal(new LinkedInLastPost(Now.AddHours(1), "A post"), await store.LastPostAsync(CancellationToken.None));

        await blog.SetLinkedInAsync(id, "https://www.linkedin.com/feed/update/urn:li:share:1/", Now.AddHours(1), CancellationToken.None);
        var linked = (await blog.PostAsync("a-post", CancellationToken.None))!;
        Assert.Equal(("https://www.linkedin.com/feed/update/urn:li:share:1/", Now.AddHours(1), 1, "The body."), (linked.LinkedInUrl, linked.PublishedAt, linked.Images.Count, linked.Body));
        Assert.Equal(["ai"], linked.Tags);
    }

    [Fact]
    public async Task A_database_without_the_three_tables_reads_as_not_ready_and_a_store_not_attached_too()
    {
        using (var db = Context())
        {
            await db.Database.MigrateAsync();
            await db.Database.ExecuteSqlRawAsync("DROP TABLE LinkedInState");
        }
        Assert.False(await new EfLinkedInStore(() => new SqliteContexts(Context)).ReadyAsync(CancellationToken.None));
        Assert.False(await new EfLinkedInStore(() => null).ReadyAsync(CancellationToken.None));
    }

    public void Dispose()
    {
        if (File.Exists(_file))
        {
            File.Delete(_file);
        }
    }
}
