using System.Globalization;
using JobHunt.Application.Shared.Walls;
using JobHunt.Domain.Shared.Companies;

namespace JobHunt.Application.Features.NetworkLog;

/// <summary>What the reconnect guards read from the share at the start of a pass: BLACKLIST.md, the tracker and every code already taken.</summary>
/// <param name="Blacklist">BLACKLIST.md's rows.</param>
/// <param name="Tracker">The tracker's rows of seven cells or more.</param>
/// <param name="Taken">Every code link-tokens.csv and its spool hold.</param>
public sealed record ReconnectInputs(Blacklist Blacklist, IReadOnlyList<string[]> Tracker, HashSet<string> Taken);

/// <summary>
/// The reconnects' files on the share: what the guards read, the HTML that would send, a send's records (the code's
/// spool row, the tracker fragment and the day's sent line), the day's held file and the not-working line.
/// </summary>
/// <param name="share">The share.</param>
public sealed class ReconnectFiles(IMergeStore share)
{
    /// <summary>BLACKLIST.md, the tracker and the codes taken, read once a pass.</summary>
    public async Task<ReconnectInputs> InputsAsync(CancellationToken ct) => new(
        Blacklist.Read(await TextAsync(Blacklist.File, ct)),
        TrackerCsvText.Parse(await TextAsync(MergePaths.Master, ct)).Where(r => r.Length >= 7).ToList(),
        await TakenAsync(ct));

    /// <summary>The exact HTML that would send, one file a row under the day's would-sends folder.</summary>
    public async Task WouldSendAsync(DateOnly day, Conversation row, FollowUpDraft mail, CancellationToken ct)
    {
        string folder = NetworkFiles.WouldSendsFolder(day);
        await share.EnsureFolderAsync(NetworkFiles.WouldSends, ct);
        await share.EnsureFolderAsync(folder, ct);
        string file = $"{NetworkFiles.Safe(row.ThreadIds[0])}.html";
        await share.WriteAsync($"{folder}/{file}", TrackerCsvText.Encode(NetworkFiles.WouldSendText(row, mail)), ct);
        await share.AppendAsync(NetworkFiles.WouldSendsIndex(day), TrackerCsvText.Encode($"{file}\t{row.FullName.Replace('\t', ' ')}\t{row.Email}\t{mail.Subject.Replace('\t', ' ')}\n"), ct);
    }

    /// <summary>The HTML a row's shadow draft was written with, the file's first comment line taken off; null when there is no file.</summary>
    public async Task<string?> WouldSendHtmlAsync(DateOnly day, string threadId, CancellationToken ct)
    {
        string path = $"{NetworkFiles.WouldSendsFolder(day)}/{NetworkFiles.Safe(threadId)}.html";
        if (!await share.ExistsAsync(path, ct))
        {
            return null;
        }
        string text = TrackerCsvText.Decode(await share.ReadAsync(path, ct));
        int line = text.IndexOf('\n', StringComparison.Ordinal);
        return line < 0 ? string.Empty : text[(line + 1)..];
    }

    /// <summary>A send's records on the share: the code's row, the tracker fragment and the day's sent line.</summary>
    public async Task RecordAsync(DateOnly day, Conversation row, string code, ReconnectQuestion question, string threadId, string messageId, DateTimeOffset at, CancellationToken ct)
    {
        await SpoolCodeAsync(row, code, threadId, at, ct);
        var local = CentralClock.Local(at);
        var inv = CultureInfo.InvariantCulture;
        string stamp = at.UtcDateTime.ToString("yyyyMMdd-HHmmss", inv) + "Z";
        string note = $"SENT by NetworkLogPass {local.ToString("h:mm tt", inv)} CST {local.ToString("M/d", inv)}: email reconnect {ReconnectTemplate.Version} ({question} question), Gmail msg {messageId}, thread {threadId}, code {code}, read back in Sent.";
        await share.EnsureFolderAsync(NetworkFiles.TrackerSpool, ct);
        await share.WriteAsync($"{NetworkFiles.TrackerSpool}/{stamp}-networklog-{messageId}.csv", TrackerCsvText.Encode(
            "Person,Company,Communication,Date,Phone/Email,Notes\r\n" + TrackerCsvText.Line([row.FullName, row.Company ?? row.CompanyKey ?? "", "Email", local.ToString("M/d/yyyy", inv), row.Email!, note]) + "\r\n"), ct);
        await share.EnsureFolderAsync(NetworkFiles.Sent, ct);
        await share.AppendAsync(NetworkFiles.SentPath(day), TrackerCsvText.Encode(NetworkFiles.SentLine(local, row, threadId, messageId, code)), ct);
    }

    /// <summary>The code's row in the link-tokens spool, for a draft written or a send read back.</summary>
    public async Task SpoolCodeAsync(Conversation row, string code, string threadId, DateTimeOffset at, CancellationToken ct)
    {
        var inv = CultureInfo.InvariantCulture;
        string stamp = at.UtcDateTime.ToString("yyyyMMdd-HHmmss", inv) + "Z";
        await share.EnsureFolderAsync(RefCodes.Spool, ct);
        await share.WriteAsync($"{RefCodes.Spool}/{stamp}-{RefCodes.Lane}-{code}.csv", TrackerCsvText.Encode(
            RefCodes.Header + "\r\n" + TrackerCsvText.Line([code, row.FullName, row.Company ?? row.CompanyKey ?? "", "Email", "", threadId, at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss", inv) + "Z", RefCodes.Lane]) + "\r\n"), ct);
    }

    /// <summary>The day's held and failed rows, every reason on each line, appended so a second pass the same day adds to it.</summary>
    public async Task HeldAsync(DateOnly day, IReadOnlyList<(Conversation Row, IReadOnlyList<string> Reasons)> held, CancellationToken ct)
    {
        if (held.Count == 0)
        {
            return;
        }
        await share.EnsureFolderAsync(NetworkFiles.Held, ct);
        await share.AppendAsync(NetworkFiles.HeldPath(day), TrackerCsvText.Encode(string.Concat(held.Select(h => NetworkFiles.HeldLine(h.Row, h.Reasons)))), ct);
    }

    /// <summary>One line for a reconnect that did not send twice, which the card says as NOT WORKING.</summary>
    public async Task NotWorkingAsync(DateOnly day, Conversation row, CancellationToken ct)
    {
        await share.EnsureFolderAsync(NetworkFiles.Folder, ct);
        await share.AppendAsync(NetworkFiles.NotWorking, TrackerCsvText.Encode(NetworkFiles.NotWorkingLine(day, row)), ct);
    }

    /// <summary>Every code link-tokens.csv and its spool hold, so a new one is new.</summary>
    public async Task<HashSet<string>> TakenAsync(CancellationToken ct)
    {
        var taken = new HashSet<string>(RefCodes.In(await TextAsync(RefCodes.Tokens, ct)), StringComparer.Ordinal);
        foreach (var entry in (await share.ListFilesAsync(RefCodes.Spool, ct)).Where(e => e.Name.EndsWith(".csv", StringComparison.Ordinal)))
        {
            taken.UnionWith(RefCodes.In(TrackerCsvText.Decode(await share.ReadAsync($"{RefCodes.Spool}/{entry.Name}", ct))));
        }
        return taken;
    }

    private async Task<string> TextAsync(string path, CancellationToken ct) =>
        await share.ExistsAsync(path, ct) ? TrackerCsvText.Decode(await share.ReadAsync(path, ct)) : string.Empty;
}
