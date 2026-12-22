using System.Globalization;

namespace JobHunt.Domain.Features.NetworkLog;

/// <summary>One line of networklog/holds.tsv: whose row, the Central day it may go again, and why.</summary>
/// <param name="PersonKey">The row's key or address, lower case.</param>
/// <param name="Until">The first Central day the row is no longer held.</param>
/// <param name="Why">Steve's words or the reason, as written.</param>
public sealed record DatedHold(string PersonKey, DateOnly Until, string Why);

/// <summary>
/// The dated holds both the reconnect guards and the week's follow-up gate read: a row named here gets no automatic
/// email while the Central day is before its date, and is not closed, so it goes on its date. A line is the key, a tab,
/// "until YYYY-MM-DD", a tab and why; a line starting # is a comment. A date that does not read holds the row with no
/// end, since a false hold only leaves it waiting. A missing file holds nothing.
/// </summary>
public static class DatedHolds
{
    /// <summary>The file on the share.</summary>
    public const string Path = "networklog/holds.tsv";

    /// <summary>The guard's reason when a dated hold holds a reconnect.</summary>
    public const string Reason = "dated hold";

    /// <summary>The file's rows.</summary>
    /// <param name="text">The file's text, empty when there is none.</param>
    public static IReadOnlyList<DatedHold> Read(string text) =>
        [.. (text ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#'))
            .Select(l => l.Split('\t')).Where(c => c.Length >= 2 && c[0].Trim().Length > 0 && c[0].Trim() != "PersonKey")
            .Select(c => new DatedHold(c[0].Trim().ToLowerInvariant(), Day(c[1]), c.Length > 2 ? c[2].Trim() : string.Empty))];

    /// <summary>The hold on the row that still holds on the Central day, or null.</summary>
    /// <param name="row">The row, matched by its key or its address.</param>
    /// <param name="holds">The file's rows.</param>
    /// <param name="today">The Central day.</param>
    public static DatedHold? For(Conversation row, IReadOnlyList<DatedHold> holds, DateOnly today)
    {
        string key = row.PersonKey.Trim().ToLowerInvariant();
        string email = (row.Email ?? string.Empty).Trim().ToLowerInvariant();
        return holds.FirstOrDefault(h => today < h.Until && (h.PersonKey == key || (email.Length > 0 && h.PersonKey == email)));
    }

    private static DateOnly Day(string cell)
    {
        string text = cell.Trim();
        text = text.StartsWith("until", StringComparison.OrdinalIgnoreCase) ? text[5..].Trim() : text;
        return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : DateOnly.MaxValue;
    }
}
