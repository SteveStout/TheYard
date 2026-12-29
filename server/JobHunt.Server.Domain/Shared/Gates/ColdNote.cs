namespace JobHunt.Server.Domain.Shared.Gates;

/// <summary>
/// The message lane's thread line for a cold follow-up (RULE 89 item 9): the person's thread already holds our one first
/// message, the message the follow-up follows, and the invite note before it when there was one. A lane that read that
/// message as a second touch skipped the follow-up as "thread not empty" (12/29: Steven Reiter, 0 of 1 sent). The line
/// names the message by its Count, its date and its first line, and the note by its Count and date.
/// </summary>
public static class ColdNote
{
    /// <summary>The line for the worklist's thread cell.</summary>
    /// <param name="message">The one message of ours the tracker holds, seven cells.</param>
    /// <param name="invite">The person's newest invite row, or null when there was none.</param>
    public static string Line(string[] message, string[]? invite)
    {
        string first = InviteNote.First(message[6]);
        string quoted = first.Length > 0 ? $"; it begins \"{first}\"" : string.Empty;
        string note = invite is null ? string.Empty : $", after the invite note (Count {invite[0].Trim()}, sent {invite[4].Trim()})";
        return $"cold follow-up: the first message (Count {message[0].Trim()}, sent {message[4].Trim()}) is the one message from this side the tracker holds{note}{quoted}. "
            + "The tracker holds no message from them. This row follows that message up (RULE 89 item 9), so a thread whose messages from this side are only that note and that one message is the thread it expects: send";
    }
}
