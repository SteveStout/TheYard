using System.Globalization;

namespace JobHunt.Server.Infrastructure.Shared.Cli;

/// <summary>The box's uptime, read from the kernel's /proc/uptime (its first number is seconds since the boot).</summary>
/// <param name="path">The file read; tests hand a file of their own.</param>
public sealed class ProcUptime(string path = "/proc/uptime") : IUptime
{
    /// <inheritdoc/>
    public TimeSpan? Read()
    {
        try
        {
            string first = File.ReadAllText(path).Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
            return double.TryParse(first, NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) ? TimeSpan.FromSeconds(seconds) : null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
