-- Opportunities counted by month, outcome, stage and primary reason (the outcomes pass): a closed one under the Central
-- month it closed, an open one under the month it opened. Counts only; the Stats tab and the stats file read it.
CREATE VIEW [jobhunt].[vw_OutcomeStats]
AS
SELECT
    CASE WHEN l.[IsClosed] = 1 THEN COALESCE(l.[ClosedMonth], l.[FirstContactMonth]) ELSE l.[FirstContactMonth] END AS [Month],
    l.[OutcomeCode], l.[StageCode], l.[ReasonCategory], l.[ReasonCode],
    COUNT(*) AS [Opportunities],
    SUM(l.[PulledAfterBooking]) AS [PulledAfterBooking],
    SUM(l.[LastMinute]) AS [LastMinute]
FROM [jobhunt].[vw_OpportunityLatest] l
GROUP BY CASE WHEN l.[IsClosed] = 1 THEN COALESCE(l.[ClosedMonth], l.[FirstContactMonth]) ELSE l.[FirstContactMonth] END,
    l.[OutcomeCode], l.[StageCode], l.[ReasonCategory], l.[ReasonCode];
GO
