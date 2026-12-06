namespace JobHunt.Domain.Features.Campaign;

/// <summary>
/// The decision makers named for a posted role before any application is in (RULE 25 as amended for the campaign's decision makers):
/// nightly/posted-contacts-&lt;date&gt;.tsv, written by the leaders lane at 04:40 (leaders.py add --not-applied) and by the
/// 6 AM program when the browser is down. A row is the Track A contact file's eighteen cells (TrackAContacts), then the
/// day the posting was first seen and the first touch: "linkedin" when a Day 0 invite or InMail goes first, "email" when
/// the browser was down and the email goes without one. A row that does not read whole is skipped and counted.
/// </summary>
public static class PostedContacts
{
    /// <summary>The two cells after the Lane cell, in order.</summary>
    public static readonly IReadOnlyList<string> More = ["FirstSeen", "FirstTouch"];

    /// <summary>The first touch for a row whose email goes with no Day 0 on LinkedIn.</summary>
    public const string Email = "email";

    /// <summary>The file for a Central day.</summary>
    public static string File(DateOnly day) => $"nightly/posted-contacts-{day:yyyy-MM-dd}.tsv";

    /// <summary>The rows that read whole, and how many did not.</summary>
    public static (IReadOnlyList<PostedContact> Rows, int Unread) Parse(string text)
    {
        var rows = new List<PostedContact>();
        int unread = 0;
        foreach (string raw in (text ?? string.Empty).Replace("\r", "", StringComparison.Ordinal).Split('\n'))
        {
            if (raw.Trim().Length == 0 || raw.StartsWith("Company\t", StringComparison.Ordinal))
            {
                continue;
            }
            var (read, missed) = TrackAContacts.Parse(raw);
            if (missed > 0 || read.Count == 0)
            {
                unread++;
                continue;
            }
            string[] c = raw.Split('\t').Select(cell => cell.Trim()).ToArray();
            int seen = TrackAContacts.Columns.Count + 1;
            DateOnly? firstSeen = c.Length > seen && DateOnly.TryParseExact(c[seen], "yyyy-MM-dd", out var day) ? day : null;
            bool emailFirst = c.Length > seen + 1 && string.Equals(c[seen + 1], Email, StringComparison.OrdinalIgnoreCase);
            rows.Add(new PostedContact(read[0], firstSeen, emailFirst));
        }
        return (rows, unread);
    }
}

/// <summary>One named decision maker for a posted role.</summary>
/// <param name="Contact">The person, the role and the tagged links, as a Track A contact row carries them.</param>
/// <param name="FirstSeen">The day the posting was first seen, or null.</param>
/// <param name="EmailFirst">True when the email goes with no Day 0 on LinkedIn (the browser was down).</param>
public sealed record PostedContact(TrackAContact Contact, DateOnly? FirstSeen, bool EmailFirst);
