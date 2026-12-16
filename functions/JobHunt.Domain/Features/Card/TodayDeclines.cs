namespace JobHunt.Domain.Features.Card;

/// <summary>
/// The card's tally of the polite nos that sent themselves (the Ats slice's DeclineLedger writes the files): the people
/// and their companies, a result and never a question.
/// </summary>
public static class TodayDeclines
{
    /// <summary>The sent ledger of one Central day (DeclineLedger.SentPath, held equal by DeclineLedgerTests).</summary>
    /// <param name="day">The Central day.</param>
    public static string Path(DateOnly day) => $"inbox-pass/declines-sent/{day:yyyy-MM-dd}.tsv";

    /// <summary>
    /// `Below-range replies sent (n): name, company; ...` for class B (LOWBALL-v1), then `Polite nos sent (n): name,
    /// company; ...` for every other class, from the ledger lines (time, id, thread, address, name, company, class, status,
    /// message, code) whose status is sent, one entry a message, each line only when it has one; null when none sent.
    /// </summary>
    /// <param name="ledger">The files' text.</param>
    public static string? Line(string ledger)
    {
        var sent = (ledger ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r').Split('\t'))
            .Where(c => c.Length >= 10 && c[7] == "sent").DistinctBy(c => c[1]).ToList();
        var below = sent.Where(c => c[6] == "B").ToList();
        var nos = sent.Where(c => c[6] != "B").ToList();
        string[] lines =
        [
            .. below.Count == 0 ? [] : new[] { $"Below-range replies sent ({below.Count}): {string.Join("; ", below.Select(c => $"{c[4]}, {c[5]}"))}" },
            .. nos.Count == 0 ? [] : new[] { $"Polite nos sent ({nos.Count}): {string.Join("; ", nos.Select(c => $"{c[4]}, {c[5]}"))}" },
        ];
        return lines.Length == 0 ? null : string.Join("\n", lines);
    }
}
