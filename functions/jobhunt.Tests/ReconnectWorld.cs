namespace JobHunt.Functions.Tests;

/// <summary>
/// A made-up Monday for the reconnect tests: rows at example.com, example.org and example.net, their threads, a mail
/// port that records and can miss, a draft port, and the share in a folder thrown away with the test.
/// </summary>
public sealed class ReconnectWorld : IDisposable
{
    /// <summary>A Monday at 06:00 Central.</summary>
    public static readonly DateTimeOffset Monday = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The Monday's Central day.</summary>
    public static readonly DateOnly Day = new(2026, 11, 23);

    /// <summary>The share's folder.</summary>
    public string Root { get; } = Directory.CreateTempSubdirectory("reconnect-world-").FullName;

    /// <summary>The rows.</summary>
    public NetworkFakes.Rows Rows { get; } = new();

    /// <summary>Gmail's threads.</summary>
    public NetworkFakes.Gmail Gmail { get; } = new();

    /// <summary>The draft port.</summary>
    public NetworkFakes.Drafts Drafts { get; } = new();

    /// <summary>The mail port and the Sent read-back.</summary>
    public SendPort Mail { get; } = new();

    /// <summary>The share.</summary>
    public FolderMergeStore Share => new(Root);

    /// <inheritdoc />
    public void Dispose() => Directory.Delete(Root, recursive: true);

    /// <summary>A due row: a person who wrote 26 days before the Monday and whom Steve answered the day after.</summary>
    public static Conversation Due(string address, long id, string company = "Acme", string first = "Pat", int daysAgo = 26) => new()
    {
        Id = id,
        PersonKey = address,
        FirstName = first,
        FullName = first + " Lee",
        Company = company,
        CompanyKey = address[(address.IndexOf('@', StringComparison.Ordinal) + 1)..],
        Email = address,
        Source = "gmail",
        ThreadIds = ["t-" + id],
        FirstTwoWayAt = Monday.AddDays(-40),
        LastInboundAt = Monday.AddDays(-daysAgo),
        LastOutboundAt = Monday.AddDays(-daysAgo + 1),
        LastChannel = Channel.Email,
        LastSubject = "Re: Platform role",
        TopicLine = "the platform consolidation on .NET 10",
    };

    /// <summary>Stores the row and its thread: the person's message, then Steve's answer a day later.</summary>
    public async Task<Conversation> AddAsync(Conversation row, string? subject = null)
    {
        await Rows.UpsertAsync(row, Monday, CancellationToken.None);
        foreach (string id in row.ThreadIds)
        {
            Thread(id, subject ?? "Platform role",
                new ThreadMessage($"{row.FullName} <{row.Email}>", row.LastInboundAt!.Value, false, false, "", "stevenstout11@gmail.com", $"<a-{id}@example.com>"),
                new ThreadMessage("Steven Stout <stevenstout11@gmail.com>", row.LastOutboundAt!.Value, true, false, "", row.Email!, $"<s-{id}@gmail.com>"));
        }
        return Rows.Store[row.PersonKey];
    }

    /// <summary>Sets a thread's messages.</summary>
    public void Thread(string id, string subject, params ThreadMessage[] messages) => Gmail.Threads[id] = new ThreadSummary(id, subject, messages);

    /// <summary>Adds a message to a thread.</summary>
    public void Add(string id, ThreadMessage message) => Gmail.Threads[id] = Gmail.Threads[id] with { Messages = [.. Gmail.Threads[id].Messages, message] };

    /// <summary>A message from Steve at a time.</summary>
    public static ThreadMessage Steve(DateTimeOffset at) => new("Steven Stout <stevenstout11@gmail.com>", at, true, false, "", "", $"<s-{at.ToUnixTimeSeconds()}@gmail.com>");

    /// <summary>The reconnects in a mode at a clock.</summary>
    public Reconnects Reconnects(SendMode mode, DateTimeOffset at) =>
        new(Rows, Gmail, Drafts, Share, new NetworkFakes.FixedTime(at)) { Mode = mode, Mail = Mail, SentBox = Mail, Spacing = TimeSpan.Zero };

    /// <summary>Monday's build in `on`, its reconnects in the mode.</summary>
    public Task<MondayResult> MondayAsync(SendMode mode = SendMode.On) =>
        MondayAt(mode, Monday);

    /// <summary>Monday's build at a clock.</summary>
    public async Task<MondayResult> MondayAt(SendMode mode, DateTimeOffset at) =>
        await new MondayDrafts(Rows, Gmail, Drafts, Share, new NetworkFakes.Blog()) { Reconnect = Reconnects(mode, at) }
            .RunAsync(NetworkMode.On, DateOnly.FromDateTime(CentralClock.Local(at)), await Rows.OpenAsync(CancellationToken.None), at, CancellationToken.None);

    /// <summary>Writes a file on the share.</summary>
    public void Write(string path, string text)
    {
        string full = Path.Combine(Root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    /// <summary>Reads a file on the share, empty when absent.</summary>
    public string Read(string path) => File.Exists(Path.Combine(Root, path)) ? File.ReadAllText(Path.Combine(Root, path)) : string.Empty;

    /// <summary>The mail port, recording; a message id in <see cref="NotInSent"/> never shows under Sent.</summary>
    public sealed class SendPort : IMailSender, ISentReader
    {
        /// <summary>Every mail sent.</summary>
        public List<OutgoingMail> Sent { get; } = [];

        /// <summary>When true, no send shows under Sent.</summary>
        public bool Missing { get; set; }

        /// <summary>The message ids that never show under Sent.</summary>
        public HashSet<string> NotInSent { get; } = new(StringComparer.Ordinal);

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            Sent.Add(mail);
            return Task.FromResult(new SentMail($"s-{Sent.Count}", mail.ThreadId ?? "new", $"<s{Sent.Count}@gmail.com>"));
        }

        public Task<bool> InSentAsync(string messageId, CancellationToken ct) => Task.FromResult(!Missing && !NotInSent.Contains(messageId));
    }
}
