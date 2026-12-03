using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Results;

/// <summary>
/// Holds a claimed send to its evidence. The model's word is not a verification: an invite needs Pending and the note
/// read back; a message needs the sent bubble read back with its link and its blank lines; an application needs the
/// confirmation page. A message and an application also need a saved screenshot. An invite needs one only when Pending
/// or the note read back is missing: those two are read as page text, and a screenshot is the call that times out on
/// the box while LinkedIn's dialogs are open, so the invites lane takes its one screenshot after the dialog closed as
/// best effort, and an invite proven twice by text is not sent back to a person to read by hand for lack of a picture.
/// An invite row the lane sent as an InMail (<see cref="InMail"/>) is held to a message's evidence.
/// An invite's toast lasts seconds, so it is recorded on the row when the lane saw it and is never needed; the person a
/// send names is still held to the row. A claim that fails is still recorded, marked UNVERIFIED, because a send that
/// happened and went unrecorded is how a second touch goes out.
/// </summary>
public static partial class EvidenceCheck
{
    /// <summary>Everything missing from a claimed send, empty when it stands.</summary>
    /// <param name="action">The worklist row's action.</param>
    /// <param name="expected">The text the row should have sent with its placeholders filled, empty for an application.</param>
    /// <param name="result">What the model reported.</param>
    /// <param name="inMailOnly">True for a row worklist.tsv gave as "inmail": anything but an InMail is a claim that fails.</param>
    public static IReadOnlyList<string> Missing(WorkAction action, string expected, RowResult result, bool inMailOnly = false)
    {
        if (inMailOnly && !InMail.Sent(result))
        {
            return ["an inmail row was not sent as an InMail"];
        }
        RowEvidence? evidence = result.Evidence;
        if (action == WorkAction.Invite && InMail.Sent(result))
        {
            return Missing(WorkAction.Message, expected, result);
        }
        var missing = new List<string>();
        bool readTwice = action == WorkAction.Invite && evidence?.Pending == true && Same(expected, evidence.ReadBack);
        if (string.IsNullOrWhiteSpace(evidence?.Screenshot) && !readTwice)
        {
            missing.Add("no screenshot");
        }
        switch (action)
        {
            case WorkAction.Invite:
                if (evidence?.Pending != true)
                {
                    missing.Add("button not read as Pending");
                }
                if (!Same(expected, evidence?.ReadBack))
                {
                    missing.Add("note read back differs from the worklist text");
                }
                break;
            case WorkAction.Message:
                if (!SameLines(expected, evidence?.ReadBack))
                {
                    missing.Add("sent bubble differs from the worklist text");
                }
                break;
            default:
                if (string.IsNullOrWhiteSpace(evidence?.Confirmation))
                {
                    missing.Add("no confirmation page");
                }
                break;
        }
        return missing;
    }

    /// <summary>What is wrong with the person a send names, or null.</summary>
    /// <param name="row">The worklist row.</param>
    /// <param name="result">What the model reported.</param>
    public static string? WrongPerson(WorkRow row, RowResult result)
    {
        string said = PersonGate.Name(result.Person ?? string.Empty);
        if (said.Length == 0)
        {
            return null;
        }
        if (row.Person.Length > 0)
        {
            return said == PersonGate.Name(row.Person) ? null : $"reported {result.Person}, the worklist names {row.Person}";
        }
        return row.Avoid.Split(';', '/').Any(name => PersonGate.Name(name) == said) ? $"{result.Person} is on the row's avoid list" : null;
    }

    /// <summary>The text with a found name in place of [First name].</summary>
    /// <param name="text">The worklist text.</param>
    /// <param name="person">The person the lane reported.</param>
    public static string Filled(string text, string? person)
    {
        string first = (person ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
        return first.Length == 0 ? text : text.Replace("[First name]", first, StringComparison.Ordinal);
    }

    private static bool Same(string expected, string? actual) =>
        actual is not null && Space().Replace(expected, " ").Trim() == Space().Replace(actual, " ").Trim();

    private static bool SameLines(string expected, string? actual) =>
        actual is not null && Lines(expected) == Lines(actual);

    private static string Lines(string text) => Blank().Replace(text.Replace("\r", string.Empty).Trim(), "\n\n");

    [GeneratedRegex(@"\s+")]
    private static partial Regex Space();

    [GeneratedRegex(@"\n[ \t]*\n[ \t\n]*")]
    private static partial Regex Blank();
}
