// The Blog analytics card's numbers in the relational store: each post's numbers over a window, and the reads by
// source. Its own type beside EfBlogStore, the way EfBlogList and EfBlogIndex are, because the numbers read the two
// logs and nothing a save writes.
using Microsoft.EntityFrameworkCore;
using TheYard.Application.Features.Blog;

namespace TheYard.Infrastructure.Features.Blog;

/// <summary>The blog's numbers, read in SQL.</summary>
internal static class EfBlogStats
{
    /// <summary>
    /// Each published post's numbers over a window, bots left out. The window and the bots are cut in SQL, through
    /// the filtered window indexes, and the funnel's arithmetic stays in BlogNumbers, the one place it lives: the
    /// rows a window holds are the reads and events of thirty days at most, never the whole of either log.
    /// </summary>
    /// <param name="db">The context.</param>
    /// <param name="now">The moment the seven-day count is measured back from, handed in so the store keeps no clock of its own.</param>
    /// <param name="since">The start of the window.</param>
    /// <param name="withParts">The store's read of the posts' images and tags.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    internal static async Task<IReadOnlyList<BlogStat>> StatsAsync(YardDbContext db, DateTimeOffset now, DateTimeOffset since, Func<YardDbContext, List<PostRow>, CancellationToken, Task<IReadOnlyList<BlogPost>>> withParts, CancellationToken cancellation)
    {
        var posts = await db.Posts.AsNoTracking().Where(p => p.IsPublished).OrderByDescending(p => p.PublishedAt).ThenByDescending(p => p.Id).ToListAsync(cancellation);
        var reads = (await db.PostViews.AsNoTracking().Where(v => !v.IsBot && v.ViewedAt >= since).ToListAsync(cancellation)).Select(Read).ToLookup(r => r.PostId);
        var events = (await db.PostEvents.AsNoTracking().Where(e => !e.IsBot && e.At >= since).ToListAsync(cancellation))
            .Select(e => new BlogEvent(e.PostId, e.SessionHash, e.At, e.Type, e.Value, e.IsBot)).ToLookup(e => e.PostId);
        var parts = await withParts(db, posts, cancellation);
        return [.. parts.Select(p => BlogNumbers.Of(p, reads[p.Id], events[p.Id], now))];
    }

    /// <summary>Reads of the blog by where they came from since a moment, most read first, bots left out, counted in SQL.</summary>
    /// <param name="db">The context.</param>
    /// <param name="since">The start of the window.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    internal static async Task<IReadOnlyList<BlogSourceCount>> SourcesAsync(YardDbContext db, DateTimeOffset since, CancellationToken cancellation)
    {
        var counts = await db.PostViews.AsNoTracking().Where(v => !v.IsBot && v.ViewedAt >= since)
            .GroupBy(v => v.Source).Select(g => new { Source = g.Key, Reads = g.Count() }).ToListAsync(cancellation);
        return [.. counts.OrderByDescending(c => c.Reads).ThenBy(c => c.Source, StringComparer.Ordinal).Select(c => new BlogSourceCount(c.Source, c.Reads))];
    }

    private static BlogRead Read(PostViewRow v) =>
        new(v.PostId, v.ViewedAt, v.Source, v.RefCode, v.ReferrerHost, v.UtmSource, v.UtmMedium, v.UtmCampaign, v.Device, v.Country, v.SessionHash, v.IsBot);
}
