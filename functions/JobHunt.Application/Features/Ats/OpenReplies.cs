using System.Globalization;

namespace JobHunt.Application.Features.Ats;

/// <summary>
/// One conversation, one item: the reply items still open for each person, so a second message from someone whose
/// item is open joins that item instead of queuing its own. Open means a marker queued in the last day with no placed,
/// stale or skipped file, whose lane has not closed (Closed). A person is the address, or on a LinkedIn relay (whose address is LinkedIn's, the same for
/// everyone) the display name. Outlook's mail and its "Canceled:" calendar twin, twelve seconds apart in two threads,
/// are the case it was built for. The share is listed once a pass, and only when a message is about to be queued.
/// </summary>
/// <param name="store">The job-hunt share.</param>
public sealed class OpenReplies(IShareReader store)
{
    /// <summary>How long a queued item stays open to a second message from the same person.</summary>
    public static readonly TimeSpan Span = TimeSpan.FromHours(24);

    private Dictionary<string, string>? open;

    /// <summary>Who a message is from, for matching: the address, or the display name on a relay; null when a relay message has no name.</summary>
    /// <param name="address">The address the message came from.</param>
    /// <param name="name">Its display name, or empty.</param>
    public static string? Person(string address, string name) =>
        address.Trim().Length == 0 ? null
        : ReplyDraft.IsLinkedIn(address) ? (name.Trim().Length > 0 ? "name:" + name.Trim().ToLowerInvariant() : null)
        : "address:" + address.Trim().ToLowerInvariant();

    /// <summary>The open item's message id for this person, or null.</summary>
    /// <param name="address">The address the new message came from.</param>
    /// <param name="name">Its display name.</param>
    /// <param name="now">Now.</param>
    /// <param name="ct">Cancellation.</param>
    public async Task<string?> FindAsync(string address, string name, DateTimeOffset now, CancellationToken ct)
    {
        if (Person(address, name) is not { } person)
        {
            return null;
        }
        open ??= await ReadAsync(now, ct);
        return open.GetValueOrDefault(person);
    }

    /// <summary>Records an item this pass queued, so a second message in the same pass joins it.</summary>
    /// <param name="reply">The message the item was queued for.</param>
    public void Add(WaitingReply reply)
    {
        if (Person(reply.To, reply.Name) is { } person && open is not null)
        {
            open.TryAdd(person, reply.Id);
        }
    }

    /// <summary>The text added under an open item's marker for a second message from the same person.</summary>
    /// <param name="reply">The second message.</param>
    public static string Joined(WaitingReply reply) =>
        $"\n--- also from the same person, to answer in the same draft: message {reply.Id}, thread {reply.ThreadId}, received {reply.At:O}, subject \"{reply.Subject}\" ---\n"
        + (reply.Text.Length > ReplyDraft.TextCap ? reply.Text[..ReplyDraft.TextCap] : reply.Text) + "\n";

    /// <summary>
    /// Whether the item's lane already closed: its DONE note is in the folder and no later item (a held decline's draft or a
    /// refused draft's fix) is waiting on it. A message joined to a closed item is never read, so it gets its own item.
    /// </summary>
    /// <param name="id">The item's message id.</param>
    /// <param name="names">The folder's file names.</param>
    public static bool Closed(string id, IReadOnlySet<string> names) =>
        names.Any(n => n.EndsWith($"-{id}-DONE.md", StringComparison.Ordinal))
        && !names.Contains($"{id}.decline.held") && !names.Contains($"{id}.refused");

    /// <summary>The open markers of the last day, by person, from one listing of the folder.</summary>
    private async Task<Dictionary<string, string>> ReadAsync(DateTimeOffset now, CancellationToken ct)
    {
        var found = new Dictionary<string, string>(StringComparer.Ordinal);
        var entries = await store.ListFilesAsync(ReplyDraft.Folder, ct);
        var names = entries.Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var entry in entries.Where(e => e.Name.EndsWith(".md", StringComparison.Ordinal) && e.LastWritten >= now - Span).OrderByDescending(e => e.Name, StringComparer.Ordinal))
        {
            string id = entry.Name[..^".md".Length];
            if (!ReplyDraftRow.IsMessageId(id) || ReplyDraftRow.FromFiles(id, names) != ReplyDraftRow.Queued || Closed(id, names))
            {
                continue;
            }
            var fields = ReplyDraft.MarkerFields(TrackerCsvText.Decode(await store.ReadAsync(ReplyDraft.Marker(id), ct)));
            if (DateTimeOffset.TryParse(fields.GetValueOrDefault("queued", ""), CultureInfo.InvariantCulture, DateTimeStyles.None, out var queued)
                && queued <= now && now - queued <= Span
                && Person(fields.GetValueOrDefault("to", ""), fields.GetValueOrDefault("name", "")) is { } person)
            {
                found.TryAdd(person, id);
            }
        }
        return found;
    }
}
