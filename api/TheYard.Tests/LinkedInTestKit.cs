using TheYard.Application.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// LinkedIn played by a script (ADR: LinkedIn posting through the self-serve API), the way ScriptedGmail plays Gmail:
/// each call answers what the test set, every call is written down, and a call can be told to throw, which is how a
/// test crashes a publish between two steps. Nothing here opens a socket.
/// </summary>
public sealed class ScriptedLinkedIn : ILinkedInClient
{
    public List<string> Calls { get; } = [];

    public LinkedInAnswer<LinkedInToken> Token { get; set; } = new(new LinkedInToken("the-test-token", 5184000, LinkedInApi.Scopes), 200);

    public LinkedInAnswer<LinkedInMember> Member { get; set; } = new(new LinkedInMember("sub-steve", "Steven W. Stout"), 200);

    public LinkedInAnswer<LinkedInUploadSlot> Slot { get; set; } = new(new LinkedInUploadSlot(new Uri("https://upload.example.test/slot"), "urn:li:document:D1"), 200);

    public LinkedInAnswer<string> Upload { get; set; } = new("uploaded", 201);

    public Queue<LinkedInAnswer<string>> Statuses { get; } = new();

    public LinkedInAnswer<string> Post { get; set; } = new("urn:li:share:7600000000000000001", 201);

    public Dictionary<string, LinkedInAnswer<string>> Comments { get; } = new(StringComparer.Ordinal)
    {
        ["rest"] = new("urn:li:comment:(urn:li:share:7600000000000000001,1)", 201),
        ["v2"] = new("urn:li:comment:(urn:li:share:7600000000000000001,2)", 201),
    };

    /// <summary>The call that throws instead of answering, as if the process died there.</summary>
    public string? CrashAt { get; set; }

    public string? LastPostBody { get; private set; }

    public string? LastToken { get; private set; }

    private T Answer<T>(string call, string token, T answer)
    {
        Calls.Add(call);
        LastToken = token;
        if (CrashAt == call)
        {
            CrashAt = null;
            throw new InvalidOperationException("the process stopped at " + call);
        }
        return answer;
    }

    public Task<LinkedInAnswer<LinkedInToken>> TokenAsync(string code, string redirect, CancellationToken cancellation) => Task.FromResult(Answer("token", code, Token));

    public Task<LinkedInAnswer<LinkedInMember>> MemberAsync(string token, CancellationToken cancellation) => Task.FromResult(Answer("userinfo", token, Member));

    public Task<LinkedInAnswer<LinkedInUploadSlot>> InitializeUploadAsync(string token, string owner, CancellationToken cancellation) => Task.FromResult(Answer("initializeUpload", token, Slot));

    public Task<LinkedInAnswer<string>> UploadAsync(string token, Uri slot, byte[] pdf, CancellationToken cancellation) => Task.FromResult(Answer("upload", token, Upload));

    public Task<LinkedInAnswer<string>> DocumentStatusAsync(string token, string document, CancellationToken cancellation) =>
        Task.FromResult(Answer("documentStatus", token, Statuses.Count > 0 ? Statuses.Dequeue() : new LinkedInAnswer<string>("AVAILABLE", 200)));

    public Task<LinkedInAnswer<string>> CreatePostAsync(string token, string body, CancellationToken cancellation)
    {
        LastPostBody = body;
        return Task.FromResult(Answer("post", token, Post));
    }

    public Task<LinkedInAnswer<string>> CommentAsync(string token, string route, string post, string body, CancellationToken cancellation) =>
        Task.FromResult(Answer("comment:" + route, token, Comments[route]));
}

/// <summary>A clock the test moves by hand.</summary>
public sealed class LinkedInClockForTests(DateTimeOffset start) : TimeProvider
{
    public DateTimeOffset Now { get; set; } = start;

    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Everything a LinkedIn handler is handed, in memory: a blog with one post, its picture store, the LinkedIn rows, the script and a clock.</summary>
public sealed class LinkedInKit
{
    /// <summary>Monday, 09:00 Central: the first connect.</summary>
    public static readonly DateTimeOffset Monday = new(2026, 11, 30, 15, 0, 0, TimeSpan.Zero);

    public const string Slug = "what-a-60-day-token-costs-me";

    public const string Pending = "https://www.linkedin.com/in/stevenwstout/recent-activity/all/?pending=what-a-60-day-token-costs-me";

    public LinkedInClockForTests Clock { get; } = new(Monday);

    public MemoryBlogStore Blog { get; } = new("in memory, for the test");

    public MemoryBlogImageStore Files { get; } = new();

    public MemoryLinkedInStore Store { get; }

    public ScriptedLinkedIn LinkedIn { get; } = new();

    public LinkedInTools Tools { get; }

    public LinkedInKit(bool setUp = true, bool ready = true, string signingKey = "a signing key for the test, long enough to be real", string origin = "")
    {
        Store = new MemoryLinkedInStore(Blog, ready);
        Tools = new LinkedInTools(new LinkedInApp(setUp ? "client-id" : null, setUp ? "client-secret" : "__LINKEDIN__", origin),
            new LinkedInTokenSeal(signingKey), Clock, new LinkedInStatusCache(), (_, _) => Task.CompletedTask);
    }

    /// <summary>A five-page PDF, as small as a page tree allows.</summary>
    public static byte[] Pdf(int pages = 5) => System.Text.Encoding.ASCII.GetBytes(
        "%PDF-1.7\n1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n2 0 obj << /Type /Pages /Kids [] /Count " + pages + " >> endobj\n%%EOF\n");

    /// <summary>Saves the blog post, with two pictures, and answers its id.</summary>
    public async Task<int> PostAsync(string linkedInUrl = Pending)
    {
        var post = new BlogPost(0, Slug, "What a 60-day token costs me", "The summary.", "The body.", Monday.AddDays(-1), linkedInUrl, null,
            [new BlogImage(1, "/api/blog/images/a.webp", "Slide one", 1080, 1350), new BlogImage(2, "/api/blog/images/b.webp", "Slide two", 1080, 1350)], ["ai"]);
        return await Blog.SaveAsync(post, PostDerivation.Of(TestVocabulary.Starter, post.Title, post.Summary, post.Body), Monday, CancellationToken.None);
    }

    /// <summary>A pinned connection, as a keyed connect leaves it.</summary>
    public async Task ConnectAsync(bool? documents = true, string? commentRoute = null, DateTimeOffset? at = null)
    {
        var when = at ?? Clock.Now;
        var (token, nonce) = Tools.Seal.Seal("the-test-token");
        await Store.KeepConnectionAsync(new LinkedInConnection("sub-steve", "Steven W. Stout", token, nonce, when.AddDays(60), when, LinkedInApi.Scopes, documents, commentRoute, when), CancellationToken.None);
    }

    /// <summary>The post with its LinkedIn parts and its carousel saved, as a chat leaves it.</summary>
    public async Task<int> DraftAsync(string feed = "Feed text with (parentheses) and #DevOps", string? comment = "The first comment.", bool tagsPeople = false, string linkedInUrl = Pending)
    {
        int id = await PostAsync(linkedInUrl);
        await new SaveLinkedInPostHandler(Store, Blog, Tools).HandleAsync(new SaveLinkedInPostCommand(Slug, feed, comment, "Why a token lasts 60 days", tagsPeople), CancellationToken.None);
        await new SaveLinkedInCarouselHandler(Store, Blog, Files, Tools).HandleAsync(new SaveLinkedInCarouselCommand(Slug, Pdf(), "application/pdf"), CancellationToken.None);
        return id;
    }

    /// <summary>The dry run's hash for the post now.</summary>
    public async Task<string> HashAsync()
    {
        var (run, _) = await new DryRunLinkedInHandler(Store, Blog, Files, Tools).HandleAsync(new DryRunLinkedInQuery(Slug), CancellationToken.None);
        return run!.BodyHash;
    }

    /// <summary>Publishes with a hash, the right one unless one is given.</summary>
    public async Task<LinkedInPublished> PublishAsync(string? hash = null) =>
        await new PublishLinkedInHandler(Store, Blog, Files, LinkedIn, Tools).HandleAsync(new PublishLinkedInCommand(Slug, hash ?? await HashAsync()), CancellationToken.None);
}
