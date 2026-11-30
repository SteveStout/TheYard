// LinkedIn posting's store in the relational store (ADR: LinkedIn posting through the self-serve API), beside the blog's
// because its rows join the blog's posts. Like every table on SQL Server, the three are published by a person from the
// SQL project, so this store asks whether they are there and answers "not ready" rather than throwing on every read:
// the site starts and the status reads not_set_up until they land.
using Microsoft.EntityFrameworkCore;
using TheYard.Application.Features.Blog;
using TheYard.Domain.Features.Blog;

namespace TheYard.Infrastructure.Features.Blog;

/// <summary>The rows of blog.LinkedInConnection, blog.LinkedInState and blog.LinkedInPost.</summary>
/// <param name="factory">The relational store's contexts; null while the store is not attached.</param>
public sealed class EfLinkedInStore(Func<IDbContextFactory<YardDbContext>?> factory) : ILinkedInStore
{
    private bool _ready;

    /// <summary>Whether the three tables are there; a yes is kept, a no is asked again, so it turns to yes the moment they land.</summary>
    /// <param name="cancellation">The caller's cancellation.</param>
    public async Task<bool> ReadyAsync(CancellationToken cancellation)
    {
        if (_ready || factory() is not { } contexts)
        {
            return _ready;
        }
        try
        {
            using var db = await contexts.CreateDbContextAsync(cancellation);
            await db.Set<LinkedInConnectionRow>().AsNoTracking().Take(1).ToListAsync(cancellation);
            await db.Set<LinkedInStateRow>().AsNoTracking().Take(1).ToListAsync(cancellation);
            await db.Set<LinkedInPostRow>().AsNoTracking().Take(1).ToListAsync(cancellation);
            return _ready = true;
        }
        catch (Exception ex) when (!cancellation.IsCancellationRequested && ex is not OperationCanceledException)
        {
            return false;
        }
    }

    /// <summary>The connection, or null.</summary>
    /// <param name="cancellation">The caller's cancellation.</param>
    public Task<LinkedInConnection?> ConnectionAsync(CancellationToken cancellation) => WithAsync(async db =>
        await db.Set<LinkedInConnectionRow>().AsNoTracking().FirstOrDefaultAsync(r => r.Id == 1, cancellation) is { } r
            ? new LinkedInConnection(r.OwnerSub, r.OwnerName, r.SealedToken, r.Nonce, r.ExpiresAt, r.ConnectedAt, r.Scopes, r.DocumentsAllowed, r.CommentRoute, r.UpdatedAt)
            : null, cancellation);

    /// <summary>A post's parts, or null.</summary>
    /// <param name="postId">The blog post.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    public Task<LinkedInPostParts?> PartsAsync(int postId, CancellationToken cancellation) => WithAsync(async db =>
        await db.Set<LinkedInPostRow>().AsNoTracking().FirstOrDefaultAsync(r => r.PostId == postId, cancellation) is { } r
            ? new LinkedInPostParts(r.PostId, r.FeedText, r.FirstComment, r.DocumentTitle, r.CarouselPdf, r.CarouselPages, r.TagsPeople, r.Status,
                r.DocumentUrn, r.ShareUrn, r.CommentState, r.PostedAt, r.LastError, r.UpdatedAt)
            : null, cancellation);

    /// <summary>The newest posted row with its blog post's title.</summary>
    /// <param name="cancellation">The caller's cancellation.</param>
    public Task<LinkedInLastPost?> LastPostAsync(CancellationToken cancellation) => WithAsync(async db =>
    {
        var newest = await db.Set<LinkedInPostRow>().AsNoTracking().Where(r => r.PostedAt != null).OrderByDescending(r => r.PostedAt)
            .Join(db.Posts.AsNoTracking(), r => r.PostId, p => p.Id, (r, p) => new { r.PostedAt, p.Title }).FirstOrDefaultAsync(cancellation);
        return newest is null ? null : new LinkedInLastPost(newest.PostedAt!.Value, newest.Title);
    }, cancellation);

    /// <summary>Keeps the connection, replacing row 1.</summary>
    /// <param name="connection">The row.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    public Task KeepConnectionAsync(LinkedInConnection connection, CancellationToken cancellation) => WithAsync(async db =>
    {
        var row = await db.Set<LinkedInConnectionRow>().FirstOrDefaultAsync(r => r.Id == 1, cancellation);
        if (row is null)
        {
            row = new LinkedInConnectionRow { Id = 1, OwnerSub = connection.OwnerSub, OwnerName = connection.OwnerName, Scopes = connection.Scopes };
            db.Add(row);
        }
        (row.OwnerSub, row.OwnerName, row.SealedToken, row.Nonce, row.ExpiresAt, row.ConnectedAt) =
            (connection.OwnerSub, connection.OwnerName, connection.SealedToken, connection.Nonce, connection.ExpiresAt, connection.ConnectedAt);
        (row.Scopes, row.DocumentsAllowed, row.CommentRoute, row.UpdatedAt) = (connection.Scopes, connection.DocumentsAllowed, connection.CommentRoute, connection.UpdatedAt);
        return await db.SaveChangesAsync(cancellation);
    }, cancellation);

    /// <summary>Keeps an attempt, removing every row past its life first.</summary>
    /// <param name="state">The attempt.</param>
    /// <param name="now">The instant rows are judged against.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    public Task KeepStateAsync(LinkedInState state, DateTimeOffset now, CancellationToken cancellation) => WithAsync(async db =>
    {
        await db.Set<LinkedInStateRow>().Where(r => r.ExpiresAt <= now).ExecuteDeleteAsync(cancellation);
        db.Add(new LinkedInStateRow { StateHash = state.StateHash, Mode = state.Mode, CookieHash = state.CookieHash, ExpiresAt = state.ExpiresAt });
        return await db.SaveChangesAsync(cancellation);
    }, cancellation);

    /// <summary>Takes an attempt away in one statement, so two callbacks with the same state cannot both have it; answers it when it was still alive.</summary>
    /// <param name="stateHash">SHA-256 of the state.</param>
    /// <param name="now">The instant its life is judged against.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    public Task<LinkedInState?> TakeStateAsync(byte[] stateHash, DateTimeOffset now, CancellationToken cancellation) => WithAsync(async db =>
    {
        var row = await db.Set<LinkedInStateRow>().AsNoTracking().FirstOrDefaultAsync(r => r.StateHash == stateHash, cancellation);
        if (row is null || await db.Set<LinkedInStateRow>().Where(r => r.StateHash == stateHash).ExecuteDeleteAsync(cancellation) == 0)
        {
            return null;
        }
        return row.ExpiresAt > now ? new LinkedInState(row.StateHash, row.Mode, row.CookieHash, row.ExpiresAt) : null;
    }, cancellation);

    /// <summary>Keeps a post's parts, replacing its row.</summary>
    /// <param name="parts">The row.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    public Task KeepPartsAsync(LinkedInPostParts parts, CancellationToken cancellation) => WithAsync(async db =>
    {
        var row = await db.Set<LinkedInPostRow>().FirstOrDefaultAsync(r => r.PostId == parts.PostId, cancellation);
        if (row is null)
        {
            row = new LinkedInPostRow { PostId = parts.PostId, FeedText = parts.FeedText, Status = parts.Status, CommentState = parts.CommentState };
            db.Add(row);
        }
        (row.FeedText, row.FirstComment, row.DocumentTitle, row.CarouselPdf, row.CarouselPages, row.TagsPeople, row.Status) =
            (parts.FeedText, parts.FirstComment, parts.DocumentTitle, parts.CarouselPdf, parts.CarouselPages, parts.TagsPeople, parts.Status);
        (row.DocumentUrn, row.ShareUrn, row.CommentState, row.PostedAt, row.LastError, row.UpdatedAt) =
            (parts.DocumentUrn, parts.ShareUrn, parts.CommentState, parts.PostedAt, parts.LastError, parts.UpdatedAt);
        return await db.SaveChangesAsync(cancellation);
    }, cancellation);

    private async Task<T> WithAsync<T>(Func<YardDbContext, Task<T>> work, CancellationToken cancellation)
    {
        var contexts = factory() ?? throw new InvalidOperationException("the relational store is not attached");
        using var db = await contexts.CreateDbContextAsync(cancellation);
        return await work(db);
    }
}
