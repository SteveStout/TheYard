using System.Globalization;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>One person of the campaign's sequence file, as the Function wrote them.</summary>
/// <param name="Name">The person's full name as the tracker has it.</param>
/// <param name="Company">The company.</param>
/// <param name="RoleTitle">The posting's title, with no "Remote" added.</param>
/// <param name="TouchCount">Verified outbound touches in the last 14 days.</param>
/// <param name="State">open or closed.</param>
/// <param name="Due">none, email or linkedin.</param>
/// <param name="ThreadUrl">A LinkedIn profile or thread address when the Function knew one, else a Gmail thread or empty.</param>
/// <param name="FollowUpText">The whole LinkedIn follow-up the Function wrote for a person due on LinkedIn, sent as written; empty when none.</param>
public sealed record SequencePerson(string Name, string Company, string RoleTitle, int TouchCount, string State, string Due, string ThreadUrl, string FollowUpText = "");

/// <summary>
/// The campaign's sequence file (RULE 25 as amended for the campaign): campaign/sequence-&lt;day&gt;.tsv, written by the Function in the
/// 5 o'clock Central hour, one row a person with a sequence open or closed in the last 30 days. The Function's Sequence is
/// the only code that decides who is due; this side only reads its answer. Three things follow from it here: a person due on
/// LinkedIn gets the follow-up as a message row, its whole text the Function's FollowUpText column (no model writes it,
/// and the box adds no word); a person in the file gets no other message (the accept follow-up, the opens question); and the
/// invites leave out a person whose sequence is closed or at three touches. Columns are read by the header's names, so a
/// column the Function adds later moves nothing. With no file for today, the newest of the two days before is read.
/// </summary>
public static class SequenceFile
{
    /// <summary>How many days back a missing file is looked for.</summary>
    public const int Days = 2;

    /// <summary>The reason a message is left out for a person in the file.</summary>
    public const string MessageReason = "in a campaign sequence";

    /// <summary>The reason an invite is left out for a person whose sequence is closed or at three touches.</summary>
    public const string InviteReason = "in a campaign sequence: three touches or 30 quiet days";

    /// <summary>The marker the Day 7 follow-up's tracker row ends on, which the Function reads as the sequence's follow-up.</summary>
    public const string Mark = " | SEQUENCE: day 7";

    /// <summary>The most touches a person has in 14 days.</summary>
    public const int Ceiling = 3;

    /// <summary>The file for a Central day.</summary>
    /// <param name="day">The Central day.</param>
    public static string For(DateOnly day) => string.Create(CultureInfo.InvariantCulture, $"campaign/sequence-{day:yyyy-MM-dd}.tsv");

    /// <summary>The follow-up's text, Steve's approved words: the first name, the role, the question, a blank line and his name.</summary>
    /// <param name="name">The person's full name.</param>
    /// <param name="roleTitle">The posting's title.</param>
    public static string FollowUp(string name, string roleTitle) =>
        $"{First(name)}, following up on the {roleTitle.Trim()} role. Have you already filled it?\n\nSteve";

    /// <summary>The people of a file, read by its header; a file with no Name or State column reads as nobody.</summary>
    /// <param name="text">The file's text.</param>
    public static IReadOnlyList<SequencePerson> Parse(string text)
    {
        string[] lines = (text ?? string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal).TrimStart('﻿').Split('\n');
        string[] header = lines[0].Split('\t').Select(cell => cell.Trim()).ToArray();
        int name = Array.IndexOf(header, "Name"), state = Array.IndexOf(header, "State");
        if (name < 0 || state < 0)
        {
            return [];
        }
        string Cell(string[] cells, string column) => Array.IndexOf(header, column) is int at and >= 0 && at < cells.Length ? cells[at].Trim() : string.Empty;
        var people = new List<SequencePerson>();
        foreach (string[] cells in lines.Skip(1).Where(line => line.Trim().Length > 0).Select(line => line.Split('\t')))
        {
            if (Cell(cells, "Name").Length == 0)
            {
                continue;
            }
            int touches = int.TryParse(Cell(cells, "TouchCount"), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
            people.Add(new SequencePerson(Cell(cells, "Name"), Cell(cells, "Company"), Cell(cells, "RoleTitle"), touches,
                Cell(cells, "State").ToLowerInvariant(), Cell(cells, "Due").ToLowerInvariant(), Cell(cells, "ThreadUrl"),
                Cell(cells, "FollowUpText").Replace("\\n", "\n", StringComparison.Ordinal)));
        }
        return people;
    }

    /// <summary>The file's person by name and company, or null.</summary>
    /// <param name="people">The file's people.</param>
    /// <param name="person">The person.</param>
    /// <param name="company">The company.</param>
    public static SequencePerson? Find(IReadOnlyList<SequencePerson> people, string person, string company) =>
        person.Trim().Length == 0 ? null
            : people.FirstOrDefault(p => CampaignContacts.Key(p.Name) == CampaignContacts.Key(person) && (company.Trim().Length == 0 || ApplicationCap.Same(p.Company, company)));

    /// <summary>Why a message other than the sequence's own may not go to this person, or null: a person in the file is the sequence's.</summary>
    /// <param name="people">The file's people.</param>
    /// <param name="person">The person.</param>
    /// <param name="company">The company.</param>
    public static string? Message(IReadOnlyList<SequencePerson> people, string person, string company) =>
        Find(people, person, company) is { State: "open" or "closed" } ? MessageReason : null;

    /// <summary>Why an invite may not go to this person, or null: their sequence is closed, or at three touches.</summary>
    /// <param name="people">The file's people.</param>
    /// <param name="person">The person.</param>
    /// <param name="company">The company.</param>
    public static string? Invite(IReadOnlyList<SequencePerson> people, string person, string company) =>
        Find(people, person, company) is { } found && (found.State == "closed" || found.TouchCount >= Ceiling) ? InviteReason : null;

    /// <summary>
    /// The people due a LinkedIn follow-up today with the Function's text (COLDFOLLOWUP): a due row with no
    /// FollowUpText is left out, so the program never words a follow-up itself.
    /// </summary>
    /// <param name="people">The file's people.</param>
    public static IReadOnlyList<SequencePerson> DueOnLinkedIn(IReadOnlyList<SequencePerson> people) =>
        [.. people.Where(p => p.State == "open" && p.Due == "linkedin" && p.FollowUpText.Trim().Length > 0 && p.TouchCount < Ceiling)];

    private static string First(string name) => name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? string.Empty;
}
