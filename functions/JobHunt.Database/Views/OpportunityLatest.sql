-- One row an opportunity, as the Sheet's Opportunities tab and the stats file read it (the outcomes pass): its stage and
-- outcome by name, the Central months it opened and closed, its primary reason with the words and the evidence, the
-- lead time of a pull in hours, the bucket it falls in, and the two flags the headline counts. Last minute is one line
-- here and nowhere else: a pull of a booked call 72 hours or less before it, or after its start (LeadTime in the Domain
-- holds the same number, and a test holds the two equal).
CREATE VIEW [jobhunt].[vw_OpportunityLatest]
AS
WITH [Base] AS (
    SELECT o.[OpportunityId], o.[OpportunityKey], o.[Company], o.[Agency], o.[RoleTitle], o.[ReqId], o.[Source], o.[FirstContact],
        DATEFROMPARTS(YEAR(o.[FirstContact]), MONTH(o.[FirstContact]), 1) AS [FirstContactMonth],
        s.[Code] AS [StageCode], s.[Name] AS [Stage], s.[SortOrder] AS [StageOrder],
        t.[Code] AS [OutcomeCode], t.[Label] AS [Outcome], t.[IsClosed],
        o.[OutcomeAt],
        CASE WHEN o.[OutcomeAt] IS NULL THEN NULL
            ELSE DATEFROMPARTS(YEAR(o.[OutcomeAt] AT TIME ZONE 'Central Standard Time'), MONTH(o.[OutcomeAt] AT TIME ZONE 'Central Standard Time'), 1) END AS [ClosedMonth],
        o.[NextEventAt], o.[PulledAt], o.[PulledEventAt], o.[PulledEventSource], o.[LeadTimeMinutes],
        CAST(ROUND(o.[LeadTimeMinutes] / 60.0, 1) AS decimal(9, 1)) AS [LeadTimeHours],
        CASE WHEN t.[Code] = 'PULLED_BY_THEM' AND o.[PulledEventAt] IS NOT NULL THEN 1 ELSE 0 END AS [PulledAfterBooking],
        CASE
            WHEN o.[PulledEventAt] IS NULL OR o.[PulledAt] IS NULL THEN NULL
            WHEN o.[LeadTimeMinutes] < 0 THEN 'after the call time'
            WHEN o.[LeadTimeMinutes] < 1440 THEN 'under 24 h'
            WHEN o.[LeadTimeMinutes] <= 4320 THEN '24 to 72 h'
            WHEN o.[LeadTimeMinutes] <= 10080 THEN '3 to 7 days'
            ELSE 'over 7 days'
        END AS [LeadBucket],
        rt.[Category] AS [ReasonCategory], rt.[Code] AS [ReasonCode], rt.[Label] AS [ReasonLabel],
        r.[StatedBy], r.[Quote], r.[EvidenceKind], r.[EvidenceRef], r.[Confidence],
        (SELECT STRING_AGG(CAST(e.[TrackerCount] AS varchar(12)), ' ') WITHIN GROUP (ORDER BY e.[TrackerCount])
            FROM [jobhunt].[OpportunityEvent] e WHERE e.[OpportunityId] = o.[OpportunityId]) AS [TrackerCounts],
        o.[ModelState], o.[BatchId]
    FROM [jobhunt].[Opportunity] o
    JOIN [jobhunt].[Stage] s ON s.[StageId] = o.[StageId]
    JOIN [jobhunt].[OutcomeType] t ON t.[OutcomeTypeId] = o.[OutcomeTypeId]
    LEFT JOIN [jobhunt].[OpportunityReason] r ON r.[OpportunityId] = o.[OpportunityId] AND r.[IsPrimary] = 1
    LEFT JOIN [jobhunt].[ReasonType] rt ON rt.[ReasonTypeId] = r.[ReasonTypeId]
)
SELECT b.*,
    CASE WHEN b.[PulledAfterBooking] = 1 AND b.[LeadBucket] IN ('after the call time', 'under 24 h', '24 to 72 h') THEN 1 ELSE 0 END AS [LastMinute]
FROM [Base] b;
GO
