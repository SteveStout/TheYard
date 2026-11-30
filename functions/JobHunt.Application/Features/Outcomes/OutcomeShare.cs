using System.Globalization;
using System.Text.Json;
using JobHunt.Domain.Features.Outcomes;

namespace JobHunt.Application.Features.Outcomes;

/// <summary>
/// The share as the outcomes pass reads and writes it: the master's data rows read the way the Sheet mirror reads them
/// (MergePaths.Master through TrackerCsvText), the moved-out file beside it, a whole file written by a temp file and one
/// rename, one log line a call, and a Gmail message cut to the facts code judges by.
/// </summary>
public static class OutcomeShare
{
    /// <summary>How the pass writes JSON: snake case, so a model reads the same names in every file.</summary>
    public static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    /// <summary>The master's data rows, the header left out.</summary>
    public static async Task<IReadOnlyList<string[]>> MasterAsync(IShareReader share, CancellationToken ct) =>
        Data(TrackerCsvText.Parse(TrackerCsvText.Decode(await share.ReadAsync(MergePaths.Master, ct))));

    /// <summary>The moved-out file's data rows, or none when it is absent.</summary>
    public static async Task<IReadOnlyList<string[]>> MovedOutAsync(IShareReader share, CancellationToken ct) =>
        await share.ExistsAsync(MergePaths.MovedOut, ct) ? Data(TrackerCsvText.Parse(TrackerCsvText.Decode(await share.ReadAsync(MergePaths.MovedOut, ct)))) : [];

    /// <summary>Writes a whole file through a temp file and one rename, so a reader never sees half of it.</summary>
    public static async Task WriteAsync(IMergeStore share, string path, string text, CancellationToken ct)
    {
        await share.EnsureFolderAsync(path[..path.LastIndexOf('/')], ct);
        await share.WriteAsync(MergePaths.Temp(path), TrackerCsvText.Encode(text), ct);
        await share.ReplaceAsync(MergePaths.Temp(path), path, ct);
    }

    /// <summary>Appends one line to outcomes/outcomes.log, stamped in Central time.</summary>
    public static async Task LogAsync(IMergeStore share, DateTimeOffset at, string line, CancellationToken ct)
    {
        await share.EnsureFolderAsync(OutcomePaths.Folder, ct);
        await share.AppendAsync(OutcomePaths.Log, TrackerCsvText.Encode($"{CentralClock.Local(at).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} {line}\n"), ct);
    }

    /// <summary>A message cut to what admission judges: sender, sent time (the Date header, else Gmail's), new text, calendar part.</summary>
    public static ReadMessage Facts(InboxMessage message)
    {
        var sent = MessageText.Date(message.DateHeader) ?? message.At;
        var (start, method) = MessageText.Calendar(message.Calendar);
        var facts = new MessageFacts(message.Id, message.ThreadId, message.Address, sent, MessageText.New(message.Text), start, method);
        return new ReadMessage(facts, message.Address, sent, message.Subject, facts.NewText);
    }

    private static List<string[]> Data(List<string[]> rows) =>
        [.. rows.Where(r => r.Length >= 7 && !TrackerCsvText.Letters(r[0]).Equals("Count", StringComparison.OrdinalIgnoreCase))];
}

/// <summary>One message as the pass read it: the facts, and the parts a worklist line shows.</summary>
/// <param name="Facts">What admission judges by.</param>
/// <param name="From">The sender's address.</param>
/// <param name="Sent">When it was sent.</param>
/// <param name="Subject">Its subject.</param>
/// <param name="NewText">Its new text.</param>
public sealed record ReadMessage(MessageFacts Facts, string From, DateTimeOffset Sent, string Subject, string NewText);
