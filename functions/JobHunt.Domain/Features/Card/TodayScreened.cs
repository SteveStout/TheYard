namespace JobHunt.Domain.Features.Card;

/// <summary>
/// The card's closing tally of the reply screen (the Ats slice's ReplyScreen writes the files): what was held back
/// yesterday and today, by company and reason, as information, never a question.
/// </summary>
public static class TodayScreened
{
    /// <summary>The reply screen's file of one Central day (ReplyScreen.ScreenedPath, held equal by ReplyScreenTests).</summary>
    /// <param name="day">The Central day.</param>
    public static string Path(DateOnly day) => $"inbox-pass/screened/{day:yyyy-MM-dd}.tsv";

    /// <summary>
    /// `Screened out (n): company reason, ...` from the files' lines (time, id, address, company, check, reason, done), one
    /// entry a company and reason with its count when more than one; null when nothing was screened.
    /// </summary>
    /// <param name="screened">The files' text.</param>
    public static string? Line(string screened)
    {
        var lines = (screened ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r').Split('\t')).Where(c => c.Length >= 6).ToList();
        if (lines.Count == 0)
        {
            return null;
        }
        var entries = lines.GroupBy(c => (Company: c[3], Reason: c[5])).Select(g => $"{g.Key.Company} {g.Key.Reason}{(g.Count() > 1 ? $" (x{g.Count()})" : "")}");
        return $"Screened out ({lines.Count}): {string.Join(", ", entries)}";
    }
}
