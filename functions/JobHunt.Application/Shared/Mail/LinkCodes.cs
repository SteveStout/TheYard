using System.Globalization;

namespace JobHunt.Application.Shared.Mail;

/// <summary>
/// The link codes on the share, for any slice that mints one the make_ref.py way (RefCodes): every code already taken,
/// read from link-tokens.csv and its spool, and one spool row a code, named for the lane that minted it, which
/// opens_report.py folds as it folds a lane's.
/// </summary>
/// <param name="share">The share.</param>
public sealed class LinkCodes(IMergeStore share)
{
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

    /// <summary>The code's row in the link-tokens spool, with make_ref.py's columns.</summary>
    /// <param name="code">The code.</param>
    /// <param name="person">Who the message goes to.</param>
    /// <param name="company">Their company, or empty.</param>
    /// <param name="channel">Email or LinkedIn.</param>
    /// <param name="thread">The thread the message answers.</param>
    /// <param name="lane">The lane that minted it, which names the file and the row.</param>
    /// <param name="at">When.</param>
    /// <param name="ct">Cancellation.</param>
    public async Task SpoolAsync(string code, string person, string company, string channel, string thread, string lane, DateTimeOffset at, CancellationToken ct)
    {
        var inv = CultureInfo.InvariantCulture;
        string stamp = at.UtcDateTime.ToString("yyyyMMdd-HHmmss", inv) + "Z";
        await share.EnsureFolderAsync(RefCodes.Spool, ct);
        await share.WriteAsync($"{RefCodes.Spool}/{stamp}-{lane}-{code}.csv", TrackerCsvText.Encode(
            RefCodes.Header + "\r\n" + TrackerCsvText.Line([code, person, company, channel, "", thread, at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss", inv) + "Z", lane]) + "\r\n"), ct);
    }

    private async Task<string> TextAsync(string path, CancellationToken ct) =>
        await share.ExistsAsync(path, ct) ? TrackerCsvText.Decode(await share.ReadAsync(path, ct)) : string.Empty;
}
