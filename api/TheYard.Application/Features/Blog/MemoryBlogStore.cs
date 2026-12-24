// The blog kept in this process's memory: for a process with no relational store, and for the tests. It answers the
// list the way the relational store does, from the same rules and the same shaping (BlogListShape), so the shared
// test table holds the two to one answer; only the counting is LINQ here and SQL there.
using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>
/// The blog kept in this process's memory. Bounded like every log the site keeps in memory, so a flood of reads cannot
/// grow it without end.
/// </summary>
/// <param name="reason">What the Admin tab says about where the blog is kept.</param>
public sealed class MemoryBlogStore(string reason) : IBlogStore
{
    /// <summary>The most reads and events each kept before the oldest go.</summary>
    public const int MaxRows = 20_000;

    private readonly Lock _gate = new();
    private readonly List<BlogPost> _posts = [];
    private readonly Dictionary<int, BlogDerived> _derived = [];
    private readonly Queue<BlogRead> _reads = new();
    private readonly Queue<BlogEvent> _events = new();
    private readonly MemoryBlogVocabulary _vocabulary = new();

    /// <summary>Always available, and says it is kept in memory.</summary>
    public Task<BlogAvailability> AvailabilityAsync(CancellationToken cancellation) => Task.FromResult(new BlogAvailability(true, reason));

    /// <summary>Every post, newest first, for the feed.</summary>
    public Task<IReadOnlyList<BlogPost>> PostsAsync(CancellationToken cancellation)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<BlogPost>>([.. _posts.OrderByDescending(p => p.PublishedAt)]);
        }
    }

    /// <summary>One post by its slug, or null.</summary>
    public Task<BlogPost?> PostAsync(string slug, CancellationToken cancellation)
    {
        lock (_gate)
        {
            return Task.FromResult(_posts.FirstOrDefault(p => p.Slug == slug));
        }
    }

    /// <summary>Adds the post or replaces the one with its slug, keeping what was worked out from it beside it.</summary>
    public Task<int> SaveAsync(BlogPost post, BlogDerived derived, DateTimeOffset at, CancellationToken cancellation)
    {
        lock (_gate)
        {
            int index = _posts.FindIndex(p => p.Slug == post.Slug);
            int id = index >= 0 ? _posts[index].Id : _posts.Count == 0 ? 1 : _posts.Max(p => p.Id) + 1;
            var kept = post with { Id = id };
            if (index >= 0)
            {
                _posts[index] = kept;
            }
            else if (_posts.Count < MaxRows)
            {
                _posts.Add(kept);
            }
            _derived[id] = derived;
            return Task.FromResult(id);
        }
    }

    /// <summary>The posts kept under another version of the rules, or none, each with whether it never was derived.</summary>
    public Task<IReadOnlyList<(BlogPost Post, bool Never)>> StaleAsync(int version, CancellationToken cancellation)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<(BlogPost, bool)>>([.. _posts
                .Where(p => !_derived.TryGetValue(p.Id, out var d) || d.Version != version)
                .Select(p => (p, !_derived.ContainsKey(p.Id)))]);
        }
    }

    /// <summary>One post's page: its drawn body, its counts, the posts either side of it newest first, and up to three that share a topic.</summary>
    public Task<BlogPostPage?> PostPageAsync(string slug, BlogVocabulary vocabulary, DateTimeOffset now, CancellationToken cancellation)
    {
        lock (_gate)
        {
            var newestFirst = _posts.OrderByDescending(p => p.PublishedAt).ThenByDescending(p => p.Id).ToList();
            int at = newestFirst.FindIndex(p => p.Slug == slug);
            if (at < 0)
            {
                return Task.FromResult<BlogPostPage?>(null);
            }
            var post = newestFirst[at];
            var topics = vocabulary.TopicsAmong(TagsOf(post));
            var related = newestFirst.Where(p => p.Id != post.Id && vocabulary.TopicsAmong(TagsOf(p)).Intersect(topics).Any()).Take(BlogListRules.Related);
            var derived = _derived.GetValueOrDefault(post.Id);
            var card = Card(post, vocabulary, now, []);
            return Task.FromResult<BlogPostPage?>(new BlogPostPage(post, derived?.BodyHtml ?? "", card.ReadingMinutes, topics, card.Keywords, card.Reads, card.Reads7d,
                at + 1 < newestFirst.Count ? Card(newestFirst[at + 1], vocabulary, now, []) : null, at > 0 ? Card(newestFirst[at - 1], vocabulary, now, []) : null,
                [.. related.Select(p => Card(p, vocabulary, now, []))]));
        }
    }

    /// <summary>Keeps a post's derived parts, and its topics when they are given.</summary>
    public Task KeepDerivedAsync(int postId, BlogDerived derived, IReadOnlyList<string>? topics, CancellationToken cancellation)
    {
        lock (_gate)
        {
            int index = _posts.FindIndex(p => p.Id == postId);
            if (index >= 0)
            {
                _derived[postId] = derived;
                if (topics is not null)
                {
                    _posts[index] = _posts[index] with { Tags = topics };
                }
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>The tags and synonyms; null until the starter or a write has kept any.</summary>
    public Task<BlogVocabulary?> VocabularyAsync(CancellationToken cancellation) => Locked(_vocabulary.Read);

    /// <summary>How many posts have each tag, saved or found, and how many posts there are.</summary>
    public Task<(IReadOnlyDictionary<string, int> PerTag, int Posts)> TagCountsAsync(CancellationToken cancellation) =>
        Locked<(IReadOnlyDictionary<string, int>, int)>(() => (BlogListShape.PostsPerTag(_posts.SelectMany(p => TagsOf(p).Select(key => (p.Id, key)))), _posts.Count));

    /// <summary>Adds the starter rows that are missing, changing none.</summary>
    public Task<int?> SeedAsync(BlogVocabulary starter, CancellationToken cancellation) => Locked<int?>(() => _vocabulary.Seed(starter));

    /// <summary>Adds or replaces each tag.</summary>
    public Task KeepTagsAsync(IReadOnlyList<BlogTag> tags, CancellationToken cancellation) => Locked(() => _vocabulary.Keep(tags));

    /// <summary>Removes a tag, and it from every post's saved and found tags.</summary>
    public Task<bool> RemoveTagAsync(string key, CancellationToken cancellation)
    {
        lock (_gate)
        {
            if (!_vocabulary.RemoveTag(key))
            {
                return Task.FromResult(false);
            }
            for (int i = 0; i < _posts.Count; i++)
            {
                _posts[i] = _posts[i] with { Tags = [.. _posts[i].Tags.Where(t => t != key)] };
            }
            foreach (var (id, derived) in _derived.ToList())
            {
                _derived[id] = derived with { Keywords = [.. derived.Keywords.Where(k => k.Key != key)] };
            }
            return Task.FromResult(true);
        }
    }

    /// <summary>Adds or replaces a synonym word.</summary>
    public Task KeepSynonymAsync(BlogSynonym synonym, CancellationToken cancellation) => Locked(() => _vocabulary.Keep(synonym));

    /// <summary>Removes a synonym word.</summary>
    public Task<bool> RemoveSynonymAsync(string word, CancellationToken cancellation) => Locked(() => _vocabulary.RemoveSynonym(word));

    /// <summary>Marks every derived post stale, keeping that it was derived once.</summary>
    public Task MarkStaleAsync(CancellationToken cancellation) => Locked(() =>
    {
        foreach (var (id, derived) in _derived.ToList())
        {
            _derived[id] = derived with { Version = 0 };
        }
    });

    /// <summary>Keeps a read, dropping the oldest past the bound.</summary>
    public Task KeepReadAsync(BlogRead read, CancellationToken cancellation)
    {
        lock (_gate)
        {
            _reads.Enqueue(read);
            while (_reads.Count > MaxRows)
            {
                _reads.Dequeue();
            }
        }
        return Task.CompletedTask;
    }

    /// <summary>Keeps an event, dropping the oldest past the bound.</summary>
    public Task KeepEventAsync(BlogEvent blogEvent, CancellationToken cancellation)
    {
        lock (_gate)
        {
            _events.Enqueue(blogEvent);
            while (_events.Count > MaxRows)
            {
                _events.Dequeue();
            }
        }
        return Task.CompletedTask;
    }

    // #region memory-list
    /// <summary>One page of the list, counted in LINQ the way the relational store counts in SQL.</summary>
    public Task<BlogListPage> ListAsync(BlogFilter filter, BlogVocabulary vocabulary, DateTimeOffset now, CancellationToken cancellation)
    {
        lock (_gate)
        {
            var words = KeywordRules.QueryWords(filter.Q);
            var scores = words.Count == 0 ? null : _posts
                .Select(p => (p.Id, Score: SearchRules.Score(words, vocabulary.TopicsAmong(TagsOf(p)), vocabulary.KeywordsAmong(TagsOf(p)), Mentions(p.Id), vocabulary)))
                .Where(s => s.Score is not null).ToDictionary(s => s.Id, s => s.Score!);
            var month = BlogListRules.MonthRange(filter.Month);
            var year = BlogListRules.YearRange(filter.Year);
            bool Matches(BlogPost p, string? except) =>
                (except == "topic" || filter.Topic is null || TagsOf(p).Contains(filter.Topic, StringComparer.Ordinal))
                && (except == "keyword" || filter.Keyword is null || TagsOf(p).Contains(filter.Keyword, StringComparer.Ordinal))
                && (except == "month" || ((month is null || (p.PublishedAt >= month.Value.From && p.PublishedAt < month.Value.To))
                    && (filter.Year is null || (year is not null && p.PublishedAt >= year.Value.From && p.PublishedAt < year.Value.To))))
                && (scores is null || scores.ContainsKey(p.Id));
            var matching = _posts.Where(p => Matches(p, null)).ToList();
            char order = BlogListRules.OrderOf(filter.Sort, words.Count > 0);
            var people = _reads.Where(r => !r.IsBot).ToLookup(r => r.PostId);
            var places = matching.Select(p => BlogListRules.Place(order, order == 'r' ? people[p.Id].Count() : order == 's' ? scores![p.Id].Tenths : 0, p.PublishedAt, p.Id));
            var (page, next) = BlogListShape.Page(places, BlogListRules.Read(filter.After, order));
            var cards = page.Select(place => Card(_posts.Single(post => post.Id == place.Id), vocabulary, now, scores?.GetValueOrDefault(place.Id)?.Why ?? [])).ToList();
            Dictionary<string, int> Count(IEnumerable<BlogPost> posts) => BlogListShape.PostsPerTag(posts.SelectMany(p => TagsOf(p).Select(key => (p.Id, key))));
            return Task.FromResult(new BlogListPage(cards, matching.Count,
                BlogListShape.Topics(vocabulary, Count(_posts.Where(p => Matches(p, "topic")))),
                BlogListShape.Keywords(vocabulary, Count(_posts), Count(_posts.Where(p => Matches(p, "keyword")))),
                BlogListShape.Months(_posts.Select(p => p.PublishedAt), _posts.Where(p => Matches(p, "month")).Select(p => p.PublishedAt)),
                next));
        }
    }

    /// <summary>A post as a card: its cover, its slides, its minutes, its topics and keywords, and its reads, people only.</summary>
    private BlogCard Card(BlogPost p, BlogVocabulary vocabulary, DateTimeOffset now, IReadOnlyList<string> why)
    {
        var reads = _reads.Where(r => r.PostId == p.Id && !r.IsBot).ToList();
        var slides = p.Images.OrderBy(i => i.Position).ToList();
        return new BlogCard(p.Id, p.Slug, p.Title, p.Summary, p.PublishedAt, slides.FirstOrDefault(), slides.Count,
            _derived.GetValueOrDefault(p.Id)?.ReadingMinutes ?? 1, vocabulary.TopicsAmong(TagsOf(p)), vocabulary.KeywordsAmong(TagsOf(p)), reads.Count, reads.Count(r => r.At > now.AddDays(-7)), why,
            [.. slides.Select(i => i.Url)]);
    }

    private Task<T> Locked<T>(Func<T> read)
    {
        lock (_gate)
        {
            return Task.FromResult(read());
        }
    }

    private Task Locked(Action write)
    {
        lock (_gate)
        {
            write();
        }
        return Task.CompletedTask;
    }

    /// <summary>A post's tags, saved and found together: what its topics and keywords are read from.</summary>
    private IReadOnlyList<string> TagsOf(BlogPost p) => [.. p.Tags.Concat(_derived.GetValueOrDefault(p.Id)?.Keywords.Select(k => k.Key) ?? []).Distinct(StringComparer.Ordinal)];

    private Func<string, byte, int> Mentions(int id)
    {
        var words = _derived.GetValueOrDefault(id)?.Words ?? [];
        return (term, field) => BlogText.Mentions(words.Where(w => w.Field == field).Select(w => (w.Word, w.Mentions)), term);
    }
    // #endregion memory-list

    /// <summary>Sets a post's LinkedIn address and published instant, its pictures and everything else kept.</summary>
    public Task SetLinkedInAsync(int postId, string linkedInUrl, DateTimeOffset publishedAt, CancellationToken cancellation) =>
        Locked(() => _posts[_posts.FindIndex(p => p.Id == postId)] = _posts.Single(p => p.Id == postId) with { LinkedInUrl = linkedInUrl, PublishedAt = publishedAt });

    /// <summary>Each post's numbers over the window, through BlogNumbers.</summary>
    public Task<IReadOnlyList<BlogStat>> StatsAsync(DateTimeOffset now, DateTimeOffset since, CancellationToken cancellation)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<BlogStat>>([.. _posts.OrderByDescending(p => p.PublishedAt)
                .Select(p => BlogNumbers.Of(p, _reads.Where(r => r.PostId == p.Id && r.At >= since), _events.Where(e => e.PostId == p.Id && e.At >= since), now))]);
        }
    }

    /// <summary>Reads by source since an instant, bots left out.</summary>
    public Task<IReadOnlyList<BlogSourceCount>> SourcesAsync(DateTimeOffset since, CancellationToken cancellation)
    {
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<BlogSourceCount>>([.. _reads.Where(r => !r.IsBot && r.At >= since)
                .GroupBy(r => r.Source).Select(g => new BlogSourceCount(g.Key, g.Count())).OrderByDescending(s => s.Reads)]);
        }
    }
}
