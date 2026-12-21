namespace JobHunt.Domain.Features.Campaign;

/// <summary>
/// LinkedIn before email (the review, 8.2 item 3): a lead whose manager accepted Steve's invite goes first, then
/// one whose invite has been out more than three days, then the rest (no invite, or one sent in the last three
/// days, which gets its three days before an email follows it). Still one email a company in 30 days.
/// </summary>
public static class LinkedInOrder
{
    /// <summary>The days an invite is given before an email follows it.</summary>
    public const int InviteDays = 3;

    /// <summary>0 accepted, 1 invite out more than three days, 2 the rest; lower sends first.</summary>
    public static int Rank(DateTimeOffset? acceptedAt, DateTimeOffset? inviteSentAt, DateTimeOffset now) =>
        acceptedAt is not null ? 0
        : inviteSentAt is { } sent && now - sent > TimeSpan.FromDays(InviteDays) ? 1
        : 2;
}

/// <summary>One lead as the send order reads it.</summary>
public sealed record RankedLead(long LeadId, int LinkedInRank, int Strength, DateTimeOffset CreatedAt)
{
    /// <summary>A or B.</summary>
    public char Track { get; init; } = 'B';

    /// <summary>When Steve applied, for a Track A lead.</summary>
    public DateTimeOffset? AppliedAt { get; init; }

    /// <summary>A posted lead: a Track A lead whose application is not in yet (PostedFeed).</summary>
    public bool Posted { get; init; }

    /// <summary>A posted lead's Day 0, the day its first touch went (or was due), for the order among posted leads.</summary>
    public DateOnly? DayZero { get; init; }

    /// <summary>A follow-up's first email day, for the order among follow-ups (oldest first); null for a first email.</summary>
    public DateOnly? FirstEmail { get; init; }

    /// <summary>The company-fit score (IcpScore), higher first inside a first touch's group; a follow-up's is not read.</summary>
    public int Icp { get; init; }
}

/// <summary>
/// The order the day's sends go in, after every hold: inside each group of first touches the company-fit score first, higher
/// first (IcpScore, an order and nothing else); then Track A first, the oldest application first, because the
/// email after an application is worth most while the application is fresh and its seven days run out; then the posted
/// leads (a decision maker for a posting with no application yet), the oldest Day 0 first; then the Day 7 follow-ups, the oldest
/// first email first (RULE 25 as amended 12/5, counted in the cap); then Template B by the
/// LinkedIn rank, then Strength high to low, then the oldest lead first (F9: ties break on CreatedAt), then the
/// lead's id so the order is total.
/// </summary>
public static class SendOrder
{
    /// <summary>The leads in send order.</summary>
    public static IReadOnlyList<RankedLead> Sort(IEnumerable<RankedLead> leads) =>
        [.. leads.OrderBy(Group).ThenByDescending(l => Group(l) == 2 ? 0 : l.Icp).ThenBy(l => Group(l) == 0 ? l.AppliedAt ?? DateTimeOffset.MaxValue : DateTimeOffset.MinValue)
            .ThenBy(l => Group(l) == 1 ? l.DayZero ?? DateOnly.MaxValue : DateOnly.MinValue)
            .ThenBy(l => Group(l) == 2 ? l.FirstEmail ?? DateOnly.MaxValue : DateOnly.MinValue)
            .ThenBy(l => l.LinkedInRank).ThenByDescending(l => l.Strength).ThenBy(l => l.CreatedAt).ThenBy(l => l.LeadId)];

    /// <summary>0 Track A firsts, 1 posted firsts, 2 follow-ups, 3 Template B.</summary>
    private static int Group(RankedLead lead) => lead.FirstEmail is not null ? 2 : lead.Track != 'A' ? 3 : lead.Posted ? 1 : 0;
}
