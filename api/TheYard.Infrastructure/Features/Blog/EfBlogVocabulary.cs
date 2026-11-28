// The blog's tags and synonyms in the relational store (ADR: Tags and synonyms are data): blog.Tag and the words of
// blog.SearchSynonym read into a vocabulary, the starter's missing rows added, and the operator's writes. Its own
// type beside EfBlogStore, the way EfBlogIndex is, because the vocabulary changes for its own reasons. A database the
// new table and columns are not published to yet reads as no vocabulary, so the blog serves the starter until they are.
using Microsoft.EntityFrameworkCore;
using TheYard.Application.Features.Blog;
using TheYard.Domain.Features.Blog;

namespace TheYard.Infrastructure.Features.Blog;

/// <summary>Reads and writes blog.Tag and blog.SearchSynonym.</summary>
internal static class EfBlogVocabulary
{
    /// <summary>The tags and the synonym words kept as data; null when there are no tags, or the tables are not published yet.</summary>
    internal static async Task<BlogVocabulary?> ReadAsync(YardDbContext db, CancellationToken cancellation)
    {
        if (!await PublishedAsync(db, cancellation))
        {
            return null;
        }
        var tags = await db.Set<TagRow>().AsNoTracking().ToListAsync(cancellation);
        if (tags.Count == 0)
        {
            return null;
        }
        var rows = await db.Set<SearchSynonymRow>().AsNoTracking().Where(s => s.Source != null).ToListAsync(cancellation);
        var synonyms = rows.GroupBy(s => s.Word, StringComparer.Ordinal).Select(word => new BlogSynonym(
            word.Key, [.. word.Select(s => s.Term).Order(StringComparer.Ordinal)], word.Any(s => s.StandInOnly), word.First().Source!));
        return new BlogVocabulary(tags.Select(Of), synonyms);
    }

    /// <summary>How many published posts have each tag, saved (blog.PostTag) or found (blog.PostKeyword), each post once; and how many published posts there are.</summary>
    internal static async Task<(IReadOnlyDictionary<string, int> PerTag, int Posts)> CountsAsync(YardDbContext db, CancellationToken cancellation)
    {
        var published = db.Posts.AsNoTracking().Where(p => p.IsPublished).Select(p => p.Id);
        var saved = await db.PostTags.AsNoTracking().Where(t => published.Contains(t.PostId)).Select(t => new { t.PostId, Key = t.Tag }).ToListAsync(cancellation);
        var found = await db.Set<PostKeywordRow>().AsNoTracking().Where(k => published.Contains(k.PostId)).Select(k => new { k.PostId, Key = k.Keyword }).ToListAsync(cancellation);
        return (BlogListShape.PostsPerTag(saved.Concat(found).Select(p => (p.PostId, p.Key))), await published.CountAsync(cancellation));
    }

    /// <summary>
    /// Drops the synonym rows the search kept before they were data (Source null), then adds each starter tag and word
    /// with no row, changing none that has one; returns how many rows changed, or null when the tables are not published yet.
    /// </summary>
    internal static async Task<int?> SeedAsync(YardDbContext db, BlogVocabulary starter, CancellationToken cancellation)
    {
        if (!await PublishedAsync(db, cancellation))
        {
            return null;
        }
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
            int changed = await db.Set<SearchSynonymRow>().Where(s => s.Source == null).ExecuteDeleteAsync(cancellation);
            var have = await db.Set<TagRow>().Select(t => new { t.Key, t.SortOrder }).ToListAsync(cancellation);
            int last = have.Count == 0 ? 0 : have.Max(t => t.SortOrder);
            foreach (var tag in starter.Tags.Where(t => have.All(h => h.Key != t.Key)))
            {
                db.Set<TagRow>().Add(Row(have.Count == 0 ? tag : tag with { SortOrder = ++last }));
                changed++;
            }
            var words = await db.Set<SearchSynonymRow>().Select(s => s.Word).Distinct().ToListAsync(cancellation);
            foreach (var synonym in starter.Synonyms.Where(s => !words.Contains(s.Word)))
            {
                db.Set<SearchSynonymRow>().AddRange(Rows(synonym));
                changed++;
            }
            await db.SaveChangesAsync(cancellation);
            await transaction.CommitAsync(cancellation);
            return (int?)changed;
        });
    }

    /// <summary>Adds each tag, or replaces the row with its key.</summary>
    internal static async Task KeepTagsAsync(YardDbContext db, IReadOnlyList<BlogTag> tags, CancellationToken cancellation)
    {
        var keys = tags.Select(t => t.Key).ToList();
        var rows = await db.Set<TagRow>().Where(t => keys.Contains(t.Key)).ToDictionaryAsync(t => t.Key, cancellation);
        foreach (var tag in tags)
        {
            var row = Row(tag);
            if (rows.TryGetValue(tag.Key, out var kept))
            {
                db.Entry(kept).CurrentValues.SetValues(row);
            }
            else
            {
                db.Set<TagRow>().Add(row);
            }
        }
        await db.SaveChangesAsync(cancellation);
    }

    /// <summary>Removes a tag with every post's saved and found row of it, in one transaction; false when no tag has the key.</summary>
    internal static Task<bool> RemoveTagAsync(YardDbContext db, string key, CancellationToken cancellation) =>
        InTransactionAsync(db, async () =>
        {
            int removed = await db.Set<TagRow>().Where(t => t.Key == key).ExecuteDeleteAsync(cancellation);
            await db.PostTags.Where(t => t.Tag == key).ExecuteDeleteAsync(cancellation);
            await db.Set<PostKeywordRow>().Where(k => k.Keyword == key).ExecuteDeleteAsync(cancellation);
            return removed > 0;
        }, cancellation);

    /// <summary>Replaces a word's rows with one row a term, in one transaction.</summary>
    internal static Task KeepSynonymAsync(YardDbContext db, BlogSynonym synonym, CancellationToken cancellation) =>
        InTransactionAsync(db, async () =>
        {
            await db.Set<SearchSynonymRow>().Where(s => s.Word == synonym.Word).ExecuteDeleteAsync(cancellation);
            db.Set<SearchSynonymRow>().AddRange(Rows(synonym));
            await db.SaveChangesAsync(cancellation);
            return true;
        }, cancellation);

    /// <summary>Removes a word's rows; false when it had none.</summary>
    internal static async Task<bool> RemoveSynonymAsync(YardDbContext db, string word, CancellationToken cancellation) =>
        await db.Set<SearchSynonymRow>().Where(s => s.Word == word).ExecuteDeleteAsync(cancellation) > 0;

    /// <summary>Marks every derived post stale with version 0, which no rules carry, keeping that it was derived once.</summary>
    internal static Task MarkStaleAsync(YardDbContext db, CancellationToken cancellation) =>
        db.Posts.Where(p => p.DerivedWith != null).ExecuteUpdateAsync(set => set.SetProperty(p => p.DerivedWith, (int?)0), cancellation);

    /// <summary>Whether blog.Tag and blog.SearchSynonym's new columns are there to read.</summary>
    private static async Task<bool> PublishedAsync(YardDbContext db, CancellationToken cancellation)
    {
        try
        {
            await db.Set<TagRow>().AsNoTracking().Take(1).ToListAsync(cancellation);
            await db.Set<SearchSynonymRow>().AsNoTracking().Take(1).ToListAsync(cancellation);
            return true;
        }
        catch (Exception ex) when (!cancellation.IsCancellationRequested && ex is not OperationCanceledException)
        {
            return false;
        }
    }

    private static async Task<T> InTransactionAsync<T>(YardDbContext db, Func<Task<T>> work, CancellationToken cancellation) =>
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var transaction = await db.Database.BeginTransactionAsync(cancellation);
            var done = await work();
            await transaction.CommitAsync(cancellation);
            return done;
        });

    private static BlogTag Of(TagRow r) =>
        new(r.Key, r.Label, r.Kind, r.SortOrder, r.Aliases is { Length: > 0 } a ? [.. a.Split(',')] : [], r.Minimum, r.CaseMatters, r.Source);

    private static TagRow Row(BlogTag t) =>
        new() { Key = t.Key, Label = t.Label, Kind = t.Kind, SortOrder = t.SortOrder, Aliases = t.Aliases.Count == 0 ? null : string.Join(',', t.Aliases), Minimum = t.Minimum, CaseMatters = t.CaseMatters, Source = t.Source };

    private static IEnumerable<SearchSynonymRow> Rows(BlogSynonym s) =>
        s.Terms.Distinct(StringComparer.Ordinal).Select(term => new SearchSynonymRow { Word = s.Word, Term = term, StandInOnly = s.StandInOnly, Source = s.Source });
}
