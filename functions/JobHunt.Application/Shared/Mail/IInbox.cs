namespace JobHunt.Application.Shared.Mail;

/// <summary>
/// The Gmail inbox as the ATS sweep sees it: messages found by a query, one message read whole, the
/// senders of its thread, and an archive that removes the INBOX label. There is no fourth method on
/// purpose: nothing here can send, draft, trash or delete (the red line in BOOKKEEPING-LANE.md), and
/// AtsSweepTests holds the port to these four.
/// </summary>
public interface IInbox : IInboxReader, IMessageArchive;

/// <summary>
/// The inbox's one write, alone: the reply screen is handed this, so it can take a screened message out of the inbox
/// and still cannot send, draft, trash or delete.
/// </summary>
public interface IMessageArchive
{
    /// <summary>Removes the INBOX label from one message, and returns true when its labels read back without it.</summary>
    Task<bool> ArchiveAsync(string id, CancellationToken ct);
}

/// <summary>
/// The reading half of the inbox: a use case that only reads, the triage window,
/// is handed this, so it cannot archive; the archive is the one write, and IInbox adds it.
/// </summary>
public interface IInboxReader
{
    /// <summary>The ids of the messages a search finds, newest first, at most <paramref name="max"/>; the adapter writes the search in its service's syntax.</summary>
    Task<IReadOnlyList<string>> FindAsync(MailSearch search, int max, CancellationToken ct);

    /// <summary>
    /// The same messages with the thread each sits in, read off the list itself, so a caller can tell a message's
    /// thread without reading the message. An inbox whose list does not say answers each thread as null.
    /// </summary>
    async Task<IReadOnlyList<(string Id, string? ThreadId)>> FindInThreadsAsync(MailSearch search, int max, CancellationToken ct) =>
        [.. (await FindAsync(search, max, ct)).Select(id => (id, (string?)null))];

    /// <summary>One message: its headers, its date and its text.</summary>
    Task<InboxMessage> ReadAsync(string id, CancellationToken ct);

    /// <summary>The From address of every message in a thread.</summary>
    Task<IReadOnlyList<string>> ThreadSendersAsync(string threadId, CancellationToken ct);

    /// <summary>
    /// True when a draft sits in the thread, which means a reply is already written and waiting to be
    /// approved, so nothing here should offer to write a second one. An inbox that cannot tell says no,
    /// because the cost of asking twice is one duplicate draft and the cost of staying silent is a person
    /// left waiting.
    /// </summary>
    Task<bool> ThreadHasDraftAsync(string threadId, CancellationToken ct) => Task.FromResult(false);

    /// <summary>
    /// The From of the newest message in a thread that is not a draft, or null for an empty thread: when it is Steve,
    /// the thread is answered. An inbox that lists a thread's senders oldest first answers it from that list.
    /// </summary>
    async Task<string?> ThreadNewestSenderAsync(string threadId, CancellationToken ct) =>
        (await ThreadSendersAsync(threadId, ct)).LastOrDefault();
}
