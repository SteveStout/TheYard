using System.Globalization;
using System.Text;

namespace JobHunt.Domain.Shared.Mail;

/// <summary>FOLLOWUP7's mode, read from J:\dispatch\SWITCHES.md: on drafts into Gmail, shadow only lists, off does nothing.</summary>
public enum WeekMode
{
    /// <summary>Nothing runs.</summary>
    Off,

    /// <summary>The day's list is written with every would-draft; nothing reaches Gmail.</summary>
    Shadow,

    /// <summary>Each due thread gets a Gmail draft in the thread for Steve's tap; nothing sends.</summary>
    On,
}

/// <summary>One line of the day's list: what happened to one person.</summary>
/// <param name="Status">drafted, would-draft, skipped or dropped.</param>
/// <param name="Name">The person's whole name.</param>
/// <param name="Company">The company as the row reads it.</param>
/// <param name="Channel">Email or LinkedIn.</param>
/// <param name="QuietDays">Whole days since the newest message.</param>
/// <param name="Detail">The draft's id, or the reason it was skipped or dropped.</param>
/// <param name="Link">The thread's address in Gmail, or the LinkedIn conversation.</param>
/// <param name="Live">True when the company has an application of the last 60 days, which ranks it first.</param>
public sealed record WeekLine(string Status, string Name, string Company, string Channel, int QuietDays, string Detail, string Link, bool Live = false);

/// <summary>FOLLOWUP7's files on the share and its switch line (RULE 89 items 7 and 8).</summary>
public static class WeekFiles
{
    /// <summary>The folder of the day's lists.</summary>
    public const string Folder = "networklog/followup7";

    /// <summary>The ledger of drafts this pass wrote, re-read every day so a draft Steve answered around is dropped.</summary>
    public const string Ledger = Folder + "/drafted.tsv";

    /// <summary>The switches file the pass reads FOLLOWUP7 from.</summary>
    public const string Switches = "dispatch/SWITCHES.md";

    /// <summary>The lane's own topic lines (PersonKey, tab, clause) for rows the 4 AM lane has not given one.</summary>
    public const string Topics = "dispatch/followup7/topics.tsv";

    /// <summary>The day's list, one tab-separated line a person, which the card and the box's 06:45 timer read.</summary>
    public static string ListPath(DateOnly day) => $"{Folder}/{day:yyyy-MM-dd}.tsv";

    /// <summary>The day's drafts in full, for reading.</summary>
    public static string TextPath(DateOnly day) => $"{Folder}/{day:yyyy-MM-dd}.md";

    /// <summary>FOLLOWUP7's mode from the switches file's line "FOLLOWUP7: on|shadow|off"; a missing line reads on (RULE 89 item 8).</summary>
    public static WeekMode Mode(string switches)
    {
        foreach (string raw in (switches ?? string.Empty).Split('\n'))
        {
            string line = raw.Replace("`", string.Empty, StringComparison.Ordinal).Trim().TrimStart('-', '*', ' ');
            if (!line.StartsWith("FOLLOWUP7", StringComparison.OrdinalIgnoreCase) || line.Length < 10 || line[9] is not (':' or '='))
            {
                continue;
            }
            // Only a line whose value is one of the three is the switch; a sentence about it is read past.
            switch (line[10..].Trim().Split(' ', '\t', '.', ',', ';')[0].ToLowerInvariant())
            {
                case "on":
                    return WeekMode.On;
                case "shadow":
                    return WeekMode.Shadow;
                case "off":
                    return WeekMode.Off;
            }
        }
        return WeekMode.On;
    }

    /// <summary>The Gmail address of a thread.</summary>
    public static string GmailLink(string threadId) => $"https://mail.google.com/mail/u/0/#all/{threadId}";

    /// <summary>The day's list as the card reads it: a header, then the drafted first by rank, then the rest.</summary>
    public static string ListText(IEnumerable<WeekLine> lines)
    {
        var text = new StringBuilder("Status\tName\tCompany\tChannel\tQuietDays\tDetail\tLink\tLive\n");
        foreach (var l in Ranked(lines))
        {
            string[] cells = [l.Status, l.Name, l.Company, l.Channel, l.QuietDays.ToString(CultureInfo.InvariantCulture), l.Detail, l.Link, l.Live ? "live" : ""];
            text.Append(string.Join('\t', cells.Select(c => c.Replace('\t', ' ').Replace('\n', ' ')))).Append('\n');
        }
        return text.ToString();
    }

    /// <summary>The lines of a list file.</summary>
    public static IReadOnlyList<WeekLine> Parse(string text) =>
        [.. (text ?? string.Empty).Split('\n').Skip(1).Select(l => l.TrimEnd('\r').Split('\t')).Where(c => c.Length >= 7)
            .Select(c => new WeekLine(c[0], c[1], c[2], c[3], int.TryParse(c[4], NumberStyles.None, CultureInfo.InvariantCulture, out int d) ? d : 0, c[5], c[6], c.Length > 7 && c[7] == "live"))];

    /// <summary>Waiting drafts first, a live process ahead of the rest, then the shortest silence; everything else after.</summary>
    public static IReadOnlyList<WeekLine> Ranked(IEnumerable<WeekLine> lines) =>
        [.. lines.OrderBy(l => Waiting(l) ? 0 : 1).ThenBy(l => l.Live ? 0 : 1).ThenBy(l => l.QuietDays).ThenBy(l => l.Name, StringComparer.Ordinal)];

    /// <summary>True when the line is a draft waiting on Steve's tap (or, in shadow, would be).</summary>
    public static bool Waiting(WeekLine line) => line.Status is "drafted" or "would-draft";

    /// <summary>The card's line: "FOLLOW-UPS WAITING: n (top 3: names)", or null when none wait.</summary>
    public static string? CardLine(IReadOnlyList<WeekLine> lines)
    {
        var waiting = Ranked(lines).Where(Waiting).ToList();
        if (waiting.Count == 0)
        {
            return null;
        }
        string shadow = waiting.All(l => l.Status == "would-draft") ? " [shadow: not in Gmail]" : string.Empty;
        return $"FOLLOW-UPS WAITING: {waiting.Count} (top 3: {string.Join(", ", waiting.Take(3).Select(l => l.Company.Length > 0 ? $"{l.Name} ({l.Company})" : l.Name))}){shadow}";
    }
}
