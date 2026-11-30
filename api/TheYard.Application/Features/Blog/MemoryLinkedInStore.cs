// LinkedIn posting's store in this process's memory (ADR: LinkedIn posting through the self-serve API), for the suite:
// the connection, the connects in flight and each post's parts, ending with the process. It can say the tables are
// not there yet, so a test sees what a database without the schema answers.

using TheYard.Domain.Features.Blog;

namespace TheYard.Application.Features.Blog;

/// <summary>The rows in memory.</summary>
/// <param name="blog">The blog posts, for the last post's title.</param>
/// <param name="ready">False to answer as a database the three tables are not published to.</param>
public sealed class MemoryLinkedInStore(IBlogReader blog, bool ready = true) : ILinkedInStore
{
    private readonly Lock _gate = new();
    private readonly List<LinkedInState> _states = [];
    private readonly Dictionary<int, LinkedInPostParts> _parts = [];
    private LinkedInConnection? _connection;

    /// <summary>How many times a row of parts was kept, so a test can see each step recorded.</summary>
    public int PartsKept { get; private set; }

    /// <summary>Whether the tables are there.</summary>
    public Task<bool> ReadyAsync(CancellationToken cancellation) => Task.FromResult(ready);

    /// <summary>The connection, or null.</summary>
    public Task<LinkedInConnection?> ConnectionAsync(CancellationToken cancellation)
    {
        lock (_gate)
        {
            return Task.FromResult(_connection);
        }
    }

    /// <summary>A post's parts, or null.</summary>
    public Task<LinkedInPostParts?> PartsAsync(int postId, CancellationToken cancellation)
    {
        lock (_gate)
        {
            return Task.FromResult(_parts.GetValueOrDefault(postId));
        }
    }

    /// <summary>The newest posted row with its blog post's title.</summary>
    public async Task<LinkedInLastPost?> LastPostAsync(CancellationToken cancellation)
    {
        LinkedInPostParts? newest;
        lock (_gate)
        {
            newest = _parts.Values.Where(p => p.PostedAt is not null).OrderByDescending(p => p.PostedAt).FirstOrDefault();
        }
        if (newest is null)
        {
            return null;
        }
        var post = (await blog.PostsAsync(cancellation)).FirstOrDefault(p => p.Id == newest.PostId);
        return new LinkedInLastPost(newest.PostedAt!.Value, post?.Title ?? "");
    }

    /// <summary>Keeps the connection.</summary>
    public Task KeepConnectionAsync(LinkedInConnection connection, CancellationToken cancellation)
    {
        lock (_gate)
        {
            _connection = connection;
            return Task.CompletedTask;
        }
    }

    /// <summary>Keeps an attempt, dropping those past their life.</summary>
    public Task KeepStateAsync(LinkedInState state, DateTimeOffset now, CancellationToken cancellation)
    {
        lock (_gate)
        {
            _states.RemoveAll(s => s.ExpiresAt <= now);
            _states.Add(state);
            return Task.CompletedTask;
        }
    }

    /// <summary>Takes an attempt away, answering it when it is still alive.</summary>
    public Task<LinkedInState?> TakeStateAsync(byte[] stateHash, DateTimeOffset now, CancellationToken cancellation)
    {
        lock (_gate)
        {
            var found = _states.FirstOrDefault(s => s.StateHash.AsSpan().SequenceEqual(stateHash));
            if (found is not null)
            {
                _states.Remove(found);
            }
            return Task.FromResult(found is not null && found.ExpiresAt > now ? found : null);
        }
    }

    /// <summary>Keeps a post's parts.</summary>
    public Task KeepPartsAsync(LinkedInPostParts parts, CancellationToken cancellation)
    {
        lock (_gate)
        {
            _parts[parts.PostId] = parts;
            PartsKept++;
            return Task.CompletedTask;
        }
    }
}
