namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>
/// The apply list's fresh supply: the roles the night's picker passed (nightly/jobs-candidates-&lt;day&gt;.tsv, above its
/// FAILED line) that were posted or first seen in the last three days, read from the employer's own board, with no hold
/// the jobs lane must clear first. They follow the jobs lane's READY rows, and every gate the 6 AM list holds a READY
/// row to (applied, RULE 50, an account wall, one a company a morning) holds them too. A title the one title test
/// (RoleTitle) fails stays out, so a picker file written before the pick read it brings no people, product or sales seat.
/// Each row carries its arrangement group from the file's Remote column (WorkArrangement), and the same column is the
/// second reading a READY row's arrangement gets (Arrangements, PostingArrangement).
/// </summary>
public static class FreshPostings
{
    /// <summary>How fresh a picker row must be, in days since posted or first seen.</summary>
    public const int FreshDays = 3;

    /// <summary>The picker's candidates file for a day, from the share's root.</summary>
    /// <param name="day">The Central day.</param>
    public static string PathFor(DateOnly day) => $"nightly/jobs-candidates-{day:yyyy-MM-dd}.tsv";

    /// <summary>The fresh passed rows as postings, in the file's order.</summary>
    /// <param name="name">The file's path, for each row's source.</param>
    /// <param name="tsv">The file's text.</param>
    /// <param name="today">The Central day.</param>
    public static IReadOnlyList<Posting> Read(string name, string tsv, DateOnly today)
    {
        string[] lines = tsv.Replace("\r", string.Empty).Split('\n');
        if (Columns(lines) is not ({ } header, { } column))
        {
            return [];
        }
        string[] needed = ["Company", "Title", "Url", "BoardKind", "Posted", "Confirmed", "Hold"];
        if (needed.Any(cell => !column.ContainsKey(cell)))
        {
            return [];
        }
        var postings = new List<Posting>();
        for (int i = header + 1; i < lines.Length && !lines[i].StartsWith('#'); i++)
        {
            string[] cells = lines[i].Split('\t');
            if (cells.Length < column.Count)
            {
                continue;
            }
            string posted = cells[column["Posted"]];
            bool fresh = posted.Length >= 10 && DateOnly.TryParseExact(posted[..10], "yyyy-MM-dd", out DateOnly day) && today.DayNumber - day.DayNumber <= FreshDays;
            if (fresh && cells[column["Confirmed"]] == "feed" && cells[column["Hold"]].Trim().Length == 0 && RoleTitle.IsEngineering(cells[column["Title"]]))
            {
                int? arrangement = column.TryGetValue("Remote", out int remote) && cells[remote].Trim().Length > 0 ? WorkArrangement.Group(cells[remote].Trim()) : null;
                postings.Add(new Posting(cells[column["Company"]], cells[column["Title"]], cells[column["Url"]], cells[column["BoardKind"]], $"{name}:{i + 1}", posted,
                    BandTop: column.TryGetValue("Band", out int band) ? SeniorMix.BandTop(cells[band]) : null, Arrangement: arrangement, Remote: arrangement is null ? null : arrangement == WorkArrangement.Remote));
            }
        }
        return postings;
    }

    /// <summary>
    /// The picker's Remote column as arrangement groups (WorkArrangement.Group), by ApplySkips.Key of each passed row's
    /// address: the second reading a READY row's arrangement gets (PostingArrangement). An empty cell gives no entry.
    /// </summary>
    /// <param name="tsv">The candidates file's text.</param>
    public static IReadOnlyDictionary<string, int> Arrangements(string tsv)
    {
        var groups = new Dictionary<string, int>(StringComparer.Ordinal);
        string[] lines = tsv.Replace("\r", string.Empty).Split('\n');
        if (Columns(lines) is not ({ } header, { } column) || !column.TryGetValue("Url", out int url) || !column.TryGetValue("Remote", out int remote))
        {
            return groups;
        }
        for (int i = header + 1; i < lines.Length && !lines[i].StartsWith('#'); i++)
        {
            string[] cells = lines[i].Split('\t');
            if (cells.Length > Math.Max(url, remote) && cells[url].Trim().Length > 0 && cells[remote].Trim().Length > 0)
            {
                groups.TryAdd(ApplySkips.Key(cells[url]), WorkArrangement.Group(cells[remote].Trim()));
            }
        }
        return groups;
    }

    private static (int? Header, Dictionary<string, int>? Column) Columns(string[] lines)
    {
        int header = Array.FindIndex(lines, line => line.StartsWith("Source\t", StringComparison.Ordinal));
        return header < 0 ? (null, null) : (header, lines[header].Split('\t').Select((cell, i) => (cell, i)).ToDictionary(c => c.cell, c => c.i, StringComparer.Ordinal));
    }
}
