namespace JobHunt.Domain.Features.Card;

/// <summary>
/// The card's follow-ups section (RULE 89 item 7): "FOLLOW-UPS WAITING: n (top 3: names)" from the day's FOLLOWUP7
/// list, then each waiting draft with its thread's link, so chasing anyone costs Steve one tap. Nothing when none wait.
/// </summary>
public static class WeekCard
{
    /// <summary>The section's heading.</summary>
    public const string Heading = "## Follow-ups waiting (RULE 89)";

    /// <summary>The most drafts the section lists by name; the rest are in the day's file.</summary>
    public const int Most = 10;

    /// <summary>The section from the day's list text, or empty when no draft waits.</summary>
    /// <param name="list">networklog/followup7/&lt;day&gt;.tsv's text.</param>
    public static string Section(string? list)
    {
        var lines = WeekFiles.Parse(list ?? string.Empty);
        if (WeekFiles.CardLine(lines) is not { } line)
        {
            return string.Empty;
        }
        var waiting = WeekFiles.Ranked(lines).Where(WeekFiles.Waiting).Take(Most).ToList();
        string rows = string.Concat(waiting.Select(l => $"- {l.Name}{(l.Company.Length > 0 ? $" ({l.Company})" : string.Empty)}, quiet {l.QuietDays} days: {l.Link}\n"));
        return $"{Heading}\n\n{line} (J:\\networklog\\followup7, drafts under Follow-up/Ready; your tap sends)\n\n{rows}\n";
    }
}
