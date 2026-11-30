-- How much of the tracker the outcomes rest on (the outcomes pass): tracker rows linked to an opportunity, the rows not
-- linked by kind (cold outreach, a post or a record, no company, anything else), and link rows whose Count is no longer in
-- the master, so a count can never quietly rest on a fraction of the rows. The tracker is read here, never written.
CREATE VIEW [jobhunt].[vw_OutcomeCoverage]
AS
WITH [Rows] AS (
    SELECT TRY_CONVERT(int, t.[Count]) AS [TrackerCount], LTRIM(RTRIM(t.[Company])) AS [Company], UPPER(LTRIM(t.[Notes])) AS [Note]
    FROM [jobhunt].[Tracker] t
),
[Kinds] AS (
    SELECT
        CASE
            WHEN e.[TrackerCount] IS NOT NULL THEN 'linked'
            WHEN r.[Note] LIKE '%NOT A SEND%' OR r.[Note] LIKE 'LINKEDIN FEED POST%' OR r.[Note] LIKE '%LINKEDIN POST%' OR r.[Company] LIKE 'LinkedIn post%' THEN 'not linked: post or record'
            WHEN r.[Company] = '' OR r.[Company] = '-' OR r.[Company] = 'NA' OR r.[Company] LIKE 'NA (%' OR r.[Company] LIKE '(%' THEN 'not linked: no company'
            WHEN r.[Note] LIKE '%CONNECTION REQUEST%' OR r.[Note] LIKE '%INVITE%' OR r.[Note] LIKE '%CAMPAIGN EMAIL SENT%'
                OR r.[Note] LIKE '%FOLLOW-UP%' OR r.[Note] LIKE '%CONNECTION ACCEPTED%' OR r.[Note] LIKE '%OUTREACH%' THEN 'not linked: cold outreach'
            ELSE 'not linked: other'
        END AS [Kind]
    FROM [Rows] r
    LEFT JOIN [jobhunt].[OpportunityEvent] e ON e.[TrackerCount] = r.[TrackerCount]
)
SELECT k.[Kind], COUNT(*) AS [TrackerRows]
FROM [Kinds] k
GROUP BY k.[Kind]
UNION ALL
SELECT 'link to a Count no longer in the master', COUNT(*)
FROM [jobhunt].[OpportunityEvent] e
WHERE NOT EXISTS (SELECT 1 FROM [jobhunt].[Tracker] t WHERE TRY_CONVERT(int, t.[Count]) = e.[TrackerCount]);
GO
