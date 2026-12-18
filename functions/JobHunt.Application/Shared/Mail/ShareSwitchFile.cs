using JobHunt.Application.Shared.Store;
using JobHunt.Domain.Shared.Mail;

namespace JobHunt.Application.Shared.Mail;

/// <summary>
/// Reads J:\dispatch\SWITCHES.md for the share switches (<see cref="ShareSwitch"/>). A file that is not there reads as no
/// line; one that cannot be read also reads as no line, so every switch it would have held falls back to off, and the
/// note says so for the pass line, rather than the read stopping the pass before its send.
/// </summary>
public static class ShareSwitchFile
{
    /// <summary>(the file's text or empty, empty or "switches not read: &lt;error&gt;").</summary>
    /// <param name="store">The share.</param>
    /// <param name="ct">Cancels the read.</param>
    public static async Task<(string Text, string Note)> ReadAsync(IShareReader store, CancellationToken ct)
    {
        try
        {
            return (await store.ExistsAsync(ShareSwitch.File, ct) ? TrackerCsvText.Decode(await store.ReadAsync(ShareSwitch.File, ct)) : string.Empty, string.Empty);
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return (string.Empty, $"switches not read: {error.GetType().Name}");
        }
    }
}
