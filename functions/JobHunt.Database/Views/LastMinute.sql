-- Every pull of a booked call, last minute or not (the outcomes pass): who, what, when it was pulled, when the call was,
-- how many hours ahead, the bucket, the primary reason in their words and where the words are.
CREATE VIEW [jobhunt].[vw_LastMinute]
AS
SELECT l.[OpportunityId], l.[Company], l.[Agency], l.[RoleTitle], l.[ReqId], l.[Stage], l.[PulledAt], l.[PulledEventAt], l.[PulledEventSource],
    l.[LeadTimeMinutes], l.[LeadTimeHours], l.[LeadBucket], l.[LastMinute],
    l.[ReasonCategory], l.[ReasonCode], l.[ReasonLabel], l.[StatedBy], l.[Quote], l.[EvidenceKind], l.[EvidenceRef], l.[Confidence], l.[TrackerCounts]
FROM [jobhunt].[vw_OpportunityLatest] l
WHERE l.[PulledAfterBooking] = 1;
GO
