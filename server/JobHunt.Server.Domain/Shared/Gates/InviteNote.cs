namespace JobHunt.Server.Domain.Shared.Gates;

/// <summary>
/// The message lane's thread line for a person whose invite note is all this side has sent. LinkedIn shows the note in
/// the thread as a message from this side, dated the day they accepted, and a lane that read it as a sent message skipped
/// the first follow-up as "thread not empty" (12/11: Matt Francis and Rod Ratajczak, 0 of 3 sent). The line names the
/// note by its Count and date, and by its first line when the tracker kept the text.
/// </summary>
public static class InviteNote
{
    private const int Longest = 100;
    private const string TextSent = "Text sent:";

    /// <summary>The line for the worklist's thread cell.</summary>
    /// <param name="invite">The person's newest invite row, seven cells.</param>
    public static string Line(string[] invite)
    {
        string first = First(invite[6]);
        string quoted = first.Length > 0 ? $"; the note begins \"{first}\"" : string.Empty;
        return $"only the invite note (Count {invite[0].Trim()}, sent {invite[4].Trim()}) is from this side: the tracker holds no message to them and none from them. "
            + $"LinkedIn shows that note as a message from this side, dated the day they accepted{quoted}. A thread whose one message from this side is that note is empty: send";
    }

    /// <summary>The first line after the greeting of the text a row kept after "Text sent:", at most a hundred characters; empty when it kept none.</summary>
    /// <param name="notes">The row's Notes cell.</param>
    internal static string First(string notes)
    {
        int at = notes.IndexOf(TextSent, StringComparison.Ordinal);
        if (at < 0)
        {
            return string.Empty;
        }
        string line = notes[(at + TextSent.Length)..].Split('\n').Skip(1).Select(part => part.Trim()).FirstOrDefault(part => part.Length > 0) ?? string.Empty;
        return line.Length > Longest ? line[..Longest] : line;
    }
}
