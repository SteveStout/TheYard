using System.Globalization;

namespace JobHunt.Domain.Features.Card;

/// <summary>
/// The card's cold follow-ups line (COLDFOLLOWUP): "cold follow-ups sent n, held m (why)" for the day
/// before, from its ledger and the tracker's LinkedIn rows that carry the sequence mark, with DARK in front when rows were
/// due and none went (RULE 86). Nothing when the day had no ledger.
/// </summary>
public static class ColdCard
{
    /// <summary>The section's heading.</summary>
    public const string Heading = "## Cold follow-ups (COLDFOLLOWUP)";

    /// <summary>The ledger's path for a day, the campaign's campaign/coldfu/&lt;day&gt;.tsv (its ColdFollowUp.LedgerPath).</summary>
    public static string LedgerPath(DateOnly day) => string.Create(CultureInfo.InvariantCulture, $"campaign/coldfu/{day:yyyy-MM-dd}.tsv");

    /// <summary>The prefix the campaign's ledger puts on every hold of a follow-up already due (its ColdFollowUp.HeldPrefix).</summary>
    public const string Held = "cold follow-up held: ";

    /// <summary>The mark the 06:00 program ends a LinkedIn follow-up's tracker row on.</summary>
    public const string Mark = "SEQUENCE: day 7";

    /// <summary>The section, or empty.</summary>
    /// <param name="ledger">The day before's ledger text.</param>
    /// <param name="tracker">The tracker's rows.</param>
    public static string Section(string? ledger, IReadOnlyList<string[]> tracker)
    {
        string? dayCell = (ledger ?? string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n').Skip(1).Select(l => l.Split('\t')[0]).FirstOrDefault(c => c.Length == 10);
        if (dayCell is null || !DateOnly.TryParseExact(dayCell, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
        {
            return string.Empty;
        }
        int linkedIn = tracker.Count(row => row.Length >= 7 && row[6].Contains(Mark, StringComparison.Ordinal) && row[3].Contains("LinkedIn", StringComparison.OrdinalIgnoreCase)
            && DateOnly.TryParseExact(row[4].Trim(), ["M/d/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) && at == day);
        return Line(ledger, linkedIn) is { } line
            ? string.Create(CultureInfo.InvariantCulture, $"{Heading}\n\n{day:MM/dd}: {line} (J:\\campaign\\coldfu)\n\n")
            : string.Empty;
    }

    /// <summary>
    /// The 07:30 card's line from a day's ledger: "cold follow-ups sent n, held m (why)", with DARK in front when rows were
    /// due and none went (RULE 86). Shadow rows count as held ("shadow"). A person a pass listed twice counts once, sent
    /// first, else their last line. Null when the day had no row at all.
    /// </summary>
    /// <param name="ledger">The day's ledger text, or null when there is none.</param>
    /// <param name="linkedInSent">The LinkedIn follow-ups the tracker shows sent that day.</param>
    public static string? Line(string? ledger, int linkedInSent = 0)
    {
        var rows = (ledger ?? string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n').Skip(1)
            .Select(l => l.Split('\t')).Where(c => c.Length >= 6)
            .GroupBy(c => c[1] + "|" + c[3].ToLowerInvariant() + "|" + c[4].ToLowerInvariant())
            .Select(g => g.LastOrDefault(c => c[2] == "sent") ?? g.Last()).ToList();
        int sent = rows.Count(c => c[2] == "sent") + linkedInSent;
        var held = rows.Where(c => c[2] != "sent" && c[2] != "queued").GroupBy(c => c[2] == "shadow" ? "shadow" : c[5].Replace(Held, string.Empty, StringComparison.Ordinal))
            .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Count()} {g.Key}").ToList();
        int heldCount = rows.Count(c => c[2] != "sent" && c[2] != "queued");
        int queued = rows.Count(c => c[2] == "queued");
        if (rows.Count == 0 && linkedInSent == 0)
        {
            return null;
        }
        string why = held.Count == 0 ? string.Empty : $" ({string.Join(", ", held)})";
        string line = string.Create(CultureInfo.InvariantCulture, $"cold follow-ups sent {sent}, held {heldCount}{why}");
        line += queued > 0 ? string.Create(CultureInfo.InvariantCulture, $", {queued} queued for LinkedIn") : string.Empty;
        return sent == 0 && rows.Count > 0 && rows.Any(c => c[2] != "shadow") ? "**DARK** " + line : line;
    }
}
