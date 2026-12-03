namespace JobHunt.Infrastructure.Features.Outcomes;

/// <summary>
/// The one read the outcomes pass makes outside its own tables, for RULE 87's tag: the campaign's real emails. Reading
/// only, kept apart from OutcomeSql so that class names the outcomes tables and nothing else.
/// </summary>
internal static class OutreachSql
{
    /// <summary>
    /// The campaign emails sent for real in the last ten Central days to a lead written for an application: never a shadow,
    /// a follow-up or a bounce. One is a paired touch when it went the application's Central day (OutreachArms).
    /// </summary>
    public const string PairedEmails = """
        SELECT l.[AppliedCount], e.[RefCode], e.[SentAt], e.[CentralDay]
        FROM [campaign].[EmailsSent] e JOIN [campaign].[Leads] l ON l.[Id] = e.[LeadId]
        WHERE e.[Shadow] = 0 AND e.[Bounced] = 0 AND e.[Touch] = 1 AND l.[AppliedCount] IS NOT NULL
            AND e.[CentralDay] >= DATEADD(DAY, -10, CAST(SYSDATETIMEOFFSET() AT TIME ZONE 'Central Standard Time' AS date));
        """;
}
