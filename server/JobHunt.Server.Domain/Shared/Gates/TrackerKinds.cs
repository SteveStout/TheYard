using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Gates;

/// <summary>
/// What kind of LinkedIn row a tracker row is, read from its Notes the way outreach-limits.md says to count: the
/// channel column says LinkedIn for almost everything, so the opening words decide. A row reads as a message unless it
/// is an invite, an inbound, a rejection or an acceptance, because counting too many holds a send back and counting
/// too few is how a second touch goes out. Only the opening words are read: a message's body says "applied" as often
/// as not, and reading the whole note for that word hid sent messages from Rule 25. The 4 AM reply lane writes an accept
/// as "INVITE ACCEPTED", and read as a message it dropped every first follow-up after an accept as "Rule 25: already
/// messaged" (Zach Schumacher 11/27, Ivan Batanov 11/30): the follow-up it drafts is always its own row when it goes.
/// A draft record ("FOLLOW-UP DRAFTED, NOT SENT", "DRAFT IN GMAIL") and a record that says it is not a send are no
/// message either, and a link code read off a row stops a message only when that row is a send (Sent): the reply lane
/// writes its draft's code on the accept row, and that alone dropped Ivan Batanov on 12/1.
/// </summary>
public static partial class TrackerKinds
{
    /// <summary>The seven cells of a spool row of six, with the Count blank, so master and spool read alike.</summary>
    /// <param name="cells">A row's cells.</param>
    public static string[] Seven(string[] cells) => cells.Length == 6 ? ["", .. cells] : cells;

    /// <summary>The row's date, or null.</summary>
    /// <param name="row">Seven cells.</param>
    public static DateOnly? Day(string[] row) =>
        row.Length >= 7 && DateOnly.TryParseExact(row[4].Trim(), ["M/d/yyyy", "MM/dd/yyyy", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    /// <summary>True for a row on a LinkedIn channel.</summary>
    /// <param name="row">Seven cells.</param>
    public static bool IsLinkedIn(string[] row) =>
        row.Length >= 7 && row[3].Contains("LinkedIn", StringComparison.OrdinalIgnoreCase) && !row[3].Contains("Easy Apply", StringComparison.OrdinalIgnoreCase);

    /// <summary>True for a connection request this side sent.</summary>
    /// <param name="row">Seven cells.</param>
    public static bool IsInvite(string[] row) =>
        IsLinkedIn(row) && !Inbound(row) && (row[3].Contains("invite", StringComparison.OrdinalIgnoreCase) || Invite().IsMatch(Head(row)));

    /// <summary>True for a LinkedIn message this side sent.</summary>
    /// <param name="row">Seven cells.</param>
    public static bool IsMessage(string[] row) =>
        IsLinkedIn(row) && !IsInvite(row) && !Inbound(row) && Head(row).Length > 0 && !NoMessage().IsMatch(Head(row));

    /// <summary>
    /// True for a row that records something this side sent to a person, the row a link code on it proves went out: on
    /// LinkedIn a message (an invite note, an accept, a draft or a NOT SENT record is not one), on any other channel a row
    /// that is not an inbound, an application, a draft or a NOT SENT record.
    /// </summary>
    /// <param name="row">Seven cells.</param>
    public static bool Sent(string[] row) =>
        row.Length >= 7 && (IsLinkedIn(row) ? IsMessage(row) : !Inbound(row) && Head(row).Length > 0 && !NoMessage().IsMatch(Head(row)));

    /// <summary>True for a row where the person wrote in: an inbound message or a reply received, an accept is not one.</summary>
    /// <param name="row">Seven cells.</param>
    public static bool WroteIn(string[] row) => row.Length >= 7 && WrittenIn().IsMatch(Head(row));

    private static bool Inbound(string[] row) => NotOurs().IsMatch(Head(row));

    private static string Head(string[] row) => row[6].TrimStart()[..Math.Min(80, row[6].TrimStart().Length)];

    [GeneratedRegex(@"CONNECTION REQUEST|SCOPED INVITE|INVITE SENT|INVITE WITH NOTE SENT|CONNECT NOTE", RegexOptions.IgnoreCase)]
    private static partial Regex Invite();

    [GeneratedRegex(@"^\W*(NOT APPLIED|APPLIED|SUBMITTED|APPLICATION SUBMITTED|SKIPPED|DROPPED|NOT SENT|(RECORD, )?NOT A SEND\b|([\w-]+\s+){0,2}DRAFT(ED)?\b(?![^.]*\bAND SENT\b))", RegexOptions.IgnoreCase)]
    private static partial Regex NoMessage();

    [GeneratedRegex(@"^\W*(INBOUND|REJECTION|RECEIPT|AUTO-REPLY|CONNECTION ACCEPTED|INVITE ACCEPTED|INVITATION ACCEPTED|ACCEPTED|BOUNCE|REPLY RECEIVED)", RegexOptions.IgnoreCase)]
    private static partial Regex NotOurs();

    [GeneratedRegex(@"^\W*(INBOUND|REPLY RECEIVED)\b", RegexOptions.IgnoreCase)]
    private static partial Regex WrittenIn();
}
