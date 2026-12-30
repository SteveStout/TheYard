using System.Globalization;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>The poster an application's Track A email goes to, as the 6 AM program hands it to leaders.py add --paired.</summary>
/// <param name="Company">The company.</param>
/// <param name="CompanyKey">Its registrable domain, as the feed read it.</param>
/// <param name="Role">The posting's title.</param>
/// <param name="PostingUrl">The posting's link.</param>
/// <param name="Person">The poster's name.</param>
/// <param name="Title">The poster's title, read live on the profile today.</param>
/// <param name="Profile">The profile's address, the seat's source dated today.</param>
/// <param name="Lane">The Lane cell: paired-&lt;yyyyMMdd&gt;, which picks Template A v2, or leaders-&lt;yyyyMMdd&gt; for RULE 73's leader found as the poster, which picks Template A v3.</param>
/// <param name="Day">The Central day.</param>
public sealed record PairedContact(string Company, string CompanyKey, string Role, string PostingUrl, string Person, string Title, string Profile, string Lane, DateOnly Day);

/// <summary>One application's email leg: the contact to write, or why none.</summary>
/// <param name="Company">The company.</param>
/// <param name="Contact">The contact, or null.</param>
/// <param name="Reason">Why no row, or null.</param>
public sealed record EmailLegStep(string Company, PairedContact? Contact, string? Reason);

/// <summary>
/// RULE 87's email leg (answer A12): after the apply lane, one Track A contact row for each application sent this run that
/// verified, whose tier is 1 or 2, whose READY row reads remote (both templates say "Remote", answer A20), and whose poster
/// the feed found today with the profile read live and the company's domain read, and whose posting the jobs lane did
/// not reject (RejectedPostings). Everything else is a reason line. The
/// row goes through leaders.py add --paired, so the week's one row a company, the shared-mailbox rule and RULE 25's tracker
/// check are the leaders lane's own; the address is hunter_find.py's KEEP, its month count and log as they are.
/// </summary>
public static class EmailLeg
{
    /// <summary>The last Central minute a row is counted same-day: the campaign sends in the 8 o'clock hour.</summary>
    public static readonly TimeSpan SameDay = new(7, 55, 0);

    /// <summary>The Lane cell for a poster's row, which TemplateRender reads as Template A v2.</summary>
    /// <param name="day">The Central day.</param>
    public static string Lane(DateOnly day) => "paired-" + day.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    /// <summary>The Lane cell for RULE 73's leader found as the poster (rung c), which TemplateRender reads as Template A v3.</summary>
    /// <param name="day">The Central day.</param>
    public static string LeaderLane(DateOnly day) => "leaders-" + day.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    /// <summary>The step for each application sent.</summary>
    /// <param name="sent">The application rows sent this run, with whether each verified.</param>
    /// <param name="blocks">The open queue blocks.</param>
    /// <param name="day">The Central day.</param>
    /// <param name="rejected">The jobs lane's rejected postings, none when null: a rejected posting gets no row.</param>
    public static IReadOnlyList<EmailLegStep> Plan(IEnumerable<(WorkRow Row, bool Verified)> sent, IReadOnlyList<QueueBlock> blocks, DateOnly day, RejectedPostings? rejected = null)
    {
        string today = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var steps = new List<EmailLegStep>();
        foreach ((WorkRow row, bool verified) in sent.Where(pair => pair.Row.Action == WorkAction.Apply))
        {
            int? match = Pairing.Match(row.Pair);
            QueueBlock? poster = blocks.FirstOrDefault(block => block.Slot == Pairing.Poster && block.Posting.Length > 0
                && Pairing.SamePosting(block.Posting, row.Url)
                && block.Person.Length > 0 && block.Url.StartsWith("https://", StringComparison.Ordinal)
                && (block.Source.StartsWith($"QUEUE-hotmgr-{today}", StringComparison.Ordinal) || block.Source.StartsWith($"QUEUE-pounce-{today}", StringComparison.Ordinal)));
            string? reason = !verified ? "the application did not verify"
                : rejected?.Holds(row.Url) is { } turnedDown ? RejectedPostings.Reason(turnedDown)
                : Pairing.Tier(match) == 3 ? $"tier 3 (MATCH {(match is { } n ? n.ToString(CultureInfo.InvariantCulture) : "none")}): the poster on LinkedIn only"
                : row.Remote != true ? "the READY row does not read remote, and Templates A v2 and A v3 say Remote (A20)"
                : poster is null ? "no poster the feed read live today for this posting; the leaders lane is the fallback"
                : poster.CompanyKey.Length == 0 ? "the feed read no company domain; the leaders lane is the fallback"
                : null;
            steps.Add(reason is not null || poster is null
                ? new EmailLegStep(row.Company, null, reason)
                : new EmailLegStep(row.Company, new PairedContact(row.Company, poster.CompanyKey, row.Role, row.Url, poster.Person, poster.Seat, poster.Url, poster.FoundBy == Pairing.RungC ? LeaderLane(day) : Lane(day), day), null));
        }
        return steps;
    }
}
