using System.Globalization;
using JobHunt.Server.Application.Features.Probe;

namespace JobHunt.Server.Infrastructure.Shared.Cli;

/// <summary>
/// The browser check after a freeze, run as the same probe the probe command runs: Chrome is started if it is down, then
/// a cheap model opens its own tab on example.com and reports whether the extension answered. The probe's stream is kept
/// in a folder of its own in the day's folder on the share, named for the minute it started, so the morning's notes and the
/// proof sit side by side.
/// </summary>
/// <param name="claude">The CLI.</param>
/// <param name="desktop">The desktop.</param>
/// <param name="share">The share the day's folder is on.</param>
/// <param name="time">The clock.</param>
public sealed class BrowserProbeCheck(IClaudeCli claude, IDesktop desktop, IShare share, TimeProvider time) : IBrowserCheck
{
    /// <inheritdoc/>
    public async Task<(bool Ok, string Line)> CheckAsync(CancellationToken ct)
    {
        DateTimeOffset now = time.GetUtcNow();
        string minute = RunSlot.Local(now).ToString("HHmm", CultureInfo.InvariantCulture);
        string folder = share.Full($"{RunSlot.DayFolder(RunSlot.Day(now))}/{minute}-probe-after-freeze");
        (int exit, string output) = await new BrowserProbe(claude, desktop, folder).ExecuteAsync(ct);
        string passed = RunSlot.Local(time.GetUtcNow()).ToString("HH:mm", CultureInfo.InvariantCulture);
        return exit == 0 ? (true, $"the browser probe passed at {passed}") : (false, output);
    }
}
