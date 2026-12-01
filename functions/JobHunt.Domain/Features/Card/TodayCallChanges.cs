using System.Globalization;

namespace JobHunt.Domain.Features.Card;

/// <summary>
/// The card's read of dispatch/CALL-CHANGES.md, which the reply pass's call watch writes newest first: the lines of the
/// last 72 hours, printed beside the DARK lines so nothing built for a cancelled or moved call reads as live. The path
/// and the line's shape are the watch's (CallChangeText), held equal by CallWatchTests.
/// </summary>
public static class TodayCallChanges
{
    /// <summary>The file the call watch writes.</summary>
    public const string Path = "dispatch/CALL-CHANGES.md";

    /// <summary>The hours the card prints.</summary>
    public const int Hours = 72;

    /// <summary>The file's lines of the last <see cref="Hours"/> hours, in the file's order, each line's leading "- " taken off.</summary>
    /// <param name="file">The file's text, or empty.</param>
    /// <param name="now">The card's clock.</param>
    public static IReadOnlyList<string> Recent(string file, DateTimeOffset now) =>
        [.. (file ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l[2..])
            .Where(l => l.Length >= 16 && DateTime.TryParseExact(l[..16], "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
                && CentralClock.Local(now) - at <= TimeSpan.FromHours(Hours))];
}
