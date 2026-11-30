-- The outcomes pass's lookups with their fixed ids, and its one state row (ADR: Outcomes and reasons: the model proposes rows, code admits them). Run by hand
-- with the publish script, never by the Function and never by a model; a new code, or a widened cue, is a reviewed
-- change to this file. OutcomeCodes in the Domain holds the same rows, and OutcomeSqlTests holds the two equal.
-- Outside the DACPAC's build (JobHunt.Database.sqlproj): a seed is data, not schema.
SET NOCOUNT ON;
MERGE [jobhunt].[Stage] AS t
USING (VALUES
    (1, 'CONTACT_ONLY', N'Contact only, no application', 1),
    (2, 'APPLIED', N'Applied', 2),
    (3, 'RECRUITER_SCREEN_BOOKED', N'Recruiter screen booked', 3),
    (4, 'RECRUITER_SCREEN_HELD', N'Recruiter screen held', 4),
    (5, 'HIRING_MANAGER_ROUND', N'Hiring manager round', 5),
    (6, 'PANEL_OR_TECHNICAL_ROUND', N'Panel or technical round', 6),
    (7, 'FINAL_ROUND', N'Final round', 7),
    (8, 'OFFER', N'Offer', 8)
) AS s ([StageId], [Code], [Name], [SortOrder])
ON t.[StageId] = s.[StageId]
WHEN MATCHED THEN UPDATE SET t.[Code] = s.[Code], t.[Name] = s.[Name], t.[SortOrder] = s.[SortOrder]
WHEN NOT MATCHED THEN INSERT ([StageId], [Code], [Name], [SortOrder]) VALUES (s.[StageId], s.[Code], s.[Name], s.[SortOrder]);
MERGE [jobhunt].[OutcomeType] AS t
USING (VALUES
    (1, 'OPEN', N'Open', 0),
    (2, 'PULLED_BY_THEM', N'Pulled by them', 1),
    (3, 'REJECTED', N'Rejected', 1),
    (4, 'STEVE_WITHDREW', N'Steve withdrew', 1),
    (5, 'WENT_SILENT', N'Went silent', 1),
    (6, 'OFFER', N'Offer', 1)
) AS s ([OutcomeTypeId], [Code], [Label], [IsClosed])
ON t.[OutcomeTypeId] = s.[OutcomeTypeId]
WHEN MATCHED THEN UPDATE SET t.[Code] = s.[Code], t.[Label] = s.[Label], t.[IsClosed] = s.[IsClosed]
WHEN NOT MATCHED THEN INSERT ([OutcomeTypeId], [Code], [Label], [IsClosed]) VALUES (s.[OutcomeTypeId], s.[Code], s.[Label], s.[IsClosed]);
MERGE [jobhunt].[ReasonType] AS t
USING (VALUES
    (1, 'FILLED_INTERNAL', 'Them', N'Filled by an internal candidate', N'internal'),
    (2, 'FILLED_EXTERNAL', 'Them', N'Filled by another candidate', N'filled|another candidate|accepted|offer'),
    (3, 'HEADCOUNT_FROZEN', 'Them', N'Headcount frozen or on hold', N'freeze|frozen|hold|paused|headcount'),
    (4, 'ROLE_CANCELED', 'Them', N'Role cancelled or closed', N'cancel|closed|no longer'),
    (5, 'RESTRUCTURE_OR_LAYOFF', 'Them', N'Restructure or layoff', N'restructur|layoff|laid off|reorg'),
    (6, 'WENT_SILENT', 'Them', N'Went silent', NULL),
    (7, 'REJECTED_NO_REASON', 'Them', N'Rejected with no reason given', NULL),
    (8, 'UNICORN_POSTING', 'Them', N'A posting no one could fill', NULL),
    (9, 'PAY_BELOW_FLOOR', 'Fit', N'Pay below the floor', N'salary|pay|compensation|budget|range'),
    (10, 'NOT_REMOTE', 'Fit', N'Not remote', N'remote|onsite|on-site|hybrid|relocat'),
    (11, 'ASSESSMENT_FIRST', 'Fit', N'An assessment before any human', N'assessment|test|take-home|coding challenge'),
    (12, 'DOWNLEVELED', 'Fit', N'Downleveled', N'level|senior|title'),
    (13, 'STEVE_WITHDREW', 'Steve', N'Steve withdrew', NULL),
    (14, 'OTHER_STATED', 'Any', N'Another stated reason, in the quote', NULL)
) AS s ([ReasonTypeId], [Code], [Category], [Label], [Cues])
ON t.[ReasonTypeId] = s.[ReasonTypeId]
WHEN MATCHED THEN UPDATE SET t.[Code] = s.[Code], t.[Category] = s.[Category], t.[Label] = s.[Label], t.[Cues] = s.[Cues]
WHEN NOT MATCHED THEN INSERT ([ReasonTypeId], [Code], [Category], [Label], [Cues]) VALUES (s.[ReasonTypeId], s.[Code], s.[Category], s.[Label], s.[Cues]);
IF NOT EXISTS (SELECT 1 FROM [jobhunt].[OutcomeState] WHERE [Id] = 1)
    INSERT INTO [jobhunt].[OutcomeState] ([Id], [PlannedThroughCount]) VALUES (1, 0);
