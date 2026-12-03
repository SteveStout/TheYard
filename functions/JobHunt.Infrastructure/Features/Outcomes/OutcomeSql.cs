namespace JobHunt.Infrastructure.Features.Outcomes;

/// <summary>
/// The statements the outcomes store sends, one a table, each taking its rows as one JSON array (OPENJSON), so a plan of a
/// thousand tracker rows is a handful of round trips. Every write is keyed: an opportunity by its key, a link by its
/// Count, a reason by its opportunity, code and evidence, a staged line by its file and number; a rerun adds nothing.
/// The stage only moves forward and a pull's times, once written, are kept. Nothing here deletes or names jobhunt.Tracker.
/// </summary>
internal static class OutcomeSql
{
    /// <summary>Every opportunity.</summary>
    public const string Opportunities = """
        SELECT o.[OpportunityId], o.[OpportunityKey], o.[Company], o.[CompanyKey], o.[Agency], o.[RoleTitle], o.[ReqId], o.[Source], o.[FirstContact],
            o.[StageId], o.[OutcomeTypeId], o.[OutcomeAt], o.[NextEventAt], o.[PulledAt], o.[PulledEventAt], o.[PulledEventSource], o.[ModelState], o.[BatchId],
            o.[MatchScore], o.[MatchTier], o.[OutreachArm], o.[PairedAt], o.[PairedTrackerCount], o.[PairedLate], o.[BumpDue]
        FROM [jobhunt].[Opportunity] o;
        """;

    /// <summary>Every link, with its opportunity's key.</summary>
    public const string Events = """
        SELECT e.[TrackerCount], o.[OpportunityKey], e.[LinkRule]
        FROM [jobhunt].[OpportunityEvent] e JOIN [jobhunt].[Opportunity] o ON o.[OpportunityId] = e.[OpportunityId];
        """;

    /// <summary>Every reason, with its opportunity's key and its code.</summary>
    public const string Reasons = """
        SELECT o.[OpportunityKey], t.[Code], r.[StatedBy], r.[Quote], r.[EvidenceKind], r.[EvidenceRef], r.[Confidence], r.[CapturedAt], r.[CapturedBy]
        FROM [jobhunt].[OpportunityReason] r
        JOIN [jobhunt].[Opportunity] o ON o.[OpportunityId] = r.[OpportunityId]
        JOIN [jobhunt].[ReasonType] t ON t.[ReasonTypeId] = r.[ReasonTypeId];
        """;

    /// <summary>The watermark, or nothing before the seed wrote its row.</summary>
    public const string Watermark = "SELECT [PlannedThroughCount] FROM [jobhunt].[OutcomeState] WHERE [Id] = 1;";

    /// <summary>Writes the opportunities in @rows by key: the stage only forward, a pull's times kept once written.</summary>
    public const string MergeOpportunities = """
        MERGE [jobhunt].[Opportunity] AS t
        USING (SELECT * FROM OPENJSON(@rows) WITH (
            [OpportunityKey] nvarchar(300) '$.key', [Company] nvarchar(200) '$.company', [CompanyKey] nvarchar(200) '$.company_key',
            [Agency] nvarchar(200) '$.agency', [RoleTitle] nvarchar(200) '$.role', [ReqId] nvarchar(64) '$.req', [Source] nvarchar(40) '$.source',
            [FirstContact] date '$.first', [StageId] tinyint '$.stage', [OutcomeTypeId] tinyint '$.outcome', [OutcomeAt] datetimeoffset '$.outcome_at',
            [NextEventAt] datetimeoffset '$.next_event_at', [PulledAt] datetimeoffset '$.pulled_at', [PulledEventAt] datetimeoffset '$.pulled_event_at',
            [PulledEventSource] varchar(8) '$.pulled_event_source', [ModelState] varchar(8) '$.model', [BatchId] varchar(40) '$.batch',
            [MatchScore] tinyint '$.match_score', [MatchTier] tinyint '$.match_tier', [OutreachArm] varchar(24) '$.outreach_arm', [PairedAt] datetimeoffset '$.paired_at',
            [PairedTrackerCount] int '$.paired_count', [PairedLate] bit '$.paired_late', [BumpDue] date '$.bump_due')) AS s
        ON t.[OpportunityKey] = s.[OpportunityKey]
        WHEN MATCHED THEN UPDATE SET
            t.[Company] = s.[Company], t.[Agency] = COALESCE(t.[Agency], s.[Agency]), t.[RoleTitle] = COALESCE(t.[RoleTitle], s.[RoleTitle]),
            t.[StageId] = CASE WHEN s.[StageId] > t.[StageId] THEN s.[StageId] ELSE t.[StageId] END,
            t.[OutcomeTypeId] = s.[OutcomeTypeId], t.[OutcomeAt] = s.[OutcomeAt], t.[NextEventAt] = s.[NextEventAt],
            t.[PulledAt] = COALESCE(t.[PulledAt], s.[PulledAt]),
            t.[PulledEventAt] = CASE WHEN t.[PulledAt] IS NULL THEN s.[PulledEventAt] ELSE t.[PulledEventAt] END,
            t.[PulledEventSource] = CASE WHEN t.[PulledAt] IS NULL THEN s.[PulledEventSource] ELSE t.[PulledEventSource] END,
            t.[ModelState] = s.[ModelState], t.[BatchId] = s.[BatchId], t.[UpdatedAt] = @at,
            t.[MatchScore] = s.[MatchScore], t.[MatchTier] = s.[MatchTier], t.[OutreachArm] = s.[OutreachArm], t.[PairedAt] = s.[PairedAt],
            t.[PairedTrackerCount] = s.[PairedTrackerCount], t.[PairedLate] = s.[PairedLate], t.[BumpDue] = s.[BumpDue]
        WHEN NOT MATCHED THEN INSERT ([OpportunityKey], [Company], [CompanyKey], [Agency], [RoleTitle], [ReqId], [Source], [FirstContact], [StageId],
            [OutcomeTypeId], [OutcomeAt], [NextEventAt], [PulledAt], [PulledEventAt], [PulledEventSource], [ModelState], [BatchId], [CreatedAt], [UpdatedAt],
            [MatchScore], [MatchTier], [OutreachArm], [PairedAt], [PairedTrackerCount], [PairedLate], [BumpDue])
        VALUES (s.[OpportunityKey], s.[Company], s.[CompanyKey], s.[Agency], s.[RoleTitle], s.[ReqId], s.[Source], s.[FirstContact], s.[StageId],
            s.[OutcomeTypeId], s.[OutcomeAt], s.[NextEventAt], s.[PulledAt], s.[PulledEventAt], s.[PulledEventSource], s.[ModelState], s.[BatchId], @at, @at,
            s.[MatchScore], s.[MatchTier], s.[OutreachArm], s.[PairedAt], s.[PairedTrackerCount], ISNULL(s.[PairedLate], 0), s.[BumpDue]);
        """;

    /// <summary>Links the Counts in @rows to their opportunities; a Count already linked is left as it is.</summary>
    public const string InsertEvents = """
        INSERT INTO [jobhunt].[OpportunityEvent] ([TrackerCount], [OpportunityId], [LinkRule], [CreatedAt], [BatchId])
        SELECT s.[TrackerCount], o.[OpportunityId], s.[LinkRule], @at, @batch
        FROM OPENJSON(@rows) WITH ([TrackerCount] int '$.count', [OpportunityKey] nvarchar(300) '$.key', [LinkRule] varchar(24) '$.rule') s
        JOIN [jobhunt].[Opportunity] o ON o.[OpportunityKey] = s.[OpportunityKey]
        WHERE NOT EXISTS (SELECT 1 FROM [jobhunt].[OpportunityEvent] e WHERE e.[TrackerCount] = s.[TrackerCount]);
        """;

    /// <summary>Adds the reasons in @rows, not primary; one already there by opportunity, code and evidence is left.</summary>
    public const string InsertReasons = """
        INSERT INTO [jobhunt].[OpportunityReason] ([OpportunityId], [ReasonTypeId], [StatedBy], [Quote], [EvidenceKind], [EvidenceRef], [IsPrimary],
            [Confidence], [CapturedAt], [CapturedBy], [BatchId])
        SELECT o.[OpportunityId], t.[ReasonTypeId], s.[StatedBy], s.[Quote], s.[EvidenceKind], s.[EvidenceRef], 0, s.[Confidence], @at, s.[CapturedBy], @batch
        FROM OPENJSON(@rows) WITH ([OpportunityKey] nvarchar(300) '$.key', [Code] varchar(32) '$.code', [StatedBy] varchar(8) '$.stated_by',
            [Quote] nvarchar(300) '$.quote', [EvidenceKind] varchar(8) '$.kind', [EvidenceRef] varchar(40) '$.ref', [Confidence] varchar(6) '$.confidence',
            [CapturedBy] nvarchar(64) '$.by') s
        JOIN [jobhunt].[Opportunity] o ON o.[OpportunityKey] = s.[OpportunityKey]
        JOIN [jobhunt].[ReasonType] t ON t.[Code] = s.[Code]
        WHERE NOT EXISTS (SELECT 1 FROM [jobhunt].[OpportunityReason] r
            WHERE r.[OpportunityId] = o.[OpportunityId] AND r.[ReasonTypeId] = t.[ReasonTypeId] AND r.[EvidenceRef] = s.[EvidenceRef]);
        """;

    /// <summary>Makes the reason named in each element of @rows its opportunity's one primary.</summary>
    public const string SetPrimaries = """
        UPDATE r SET r.[IsPrimary] = 0
        FROM [jobhunt].[OpportunityReason] r
        JOIN [jobhunt].[Opportunity] o ON o.[OpportunityId] = r.[OpportunityId]
        JOIN OPENJSON(@rows) WITH ([OpportunityKey] nvarchar(300) '$.key') s ON s.[OpportunityKey] = o.[OpportunityKey]
        WHERE r.[IsPrimary] = 1;
        UPDATE r SET r.[IsPrimary] = 1
        FROM [jobhunt].[OpportunityReason] r
        JOIN [jobhunt].[Opportunity] o ON o.[OpportunityId] = r.[OpportunityId]
        JOIN [jobhunt].[ReasonType] t ON t.[ReasonTypeId] = r.[ReasonTypeId]
        JOIN OPENJSON(@rows) WITH ([OpportunityKey] nvarchar(300) '$.key', [Code] varchar(32) '$.code', [EvidenceRef] varchar(40) '$.ref') s
            ON s.[OpportunityKey] = o.[OpportunityKey] AND s.[Code] = t.[Code] AND s.[EvidenceRef] = r.[EvidenceRef];
        """;

    /// <summary>Moves the watermark forward only, and stamps the pass.</summary>
    public const string MoveWatermark = """
        UPDATE [jobhunt].[OutcomeState] SET [PlannedThroughCount] = CASE WHEN @n > [PlannedThroughCount] THEN @n ELSE [PlannedThroughCount] END, [LastPassAt] = @at WHERE [Id] = 1;
        IF @@ROWCOUNT = 0 INSERT INTO [jobhunt].[OutcomeState] ([Id], [PlannedThroughCount], [LastPassAt]) VALUES (1, @n, @at);
        """;

    /// <summary>Sets the model state of the opportunities whose keys are in @keys.</summary>
    public const string Mark = """
        UPDATE o SET o.[ModelState] = @state, o.[UpdatedAt] = @at
        FROM [jobhunt].[Opportunity] o JOIN OPENJSON(@keys) s ON s.[value] = o.[OpportunityKey];
        """;

    /// <summary>Stages a file's lines as pending; a line already staged stays as it is.</summary>
    public const string Stage = """
        INSERT INTO [jobhunt].[OutcomeStaging] ([BatchId], [Line], [Kind], [Payload], [Verdict])
        SELECT @batch, s.[Line], s.[Kind], s.[Payload], 'pending'
        FROM OPENJSON(@rows) WITH ([Line] int '$.line', [Kind] varchar(16) '$.kind', [Payload] nvarchar(max) '$.payload') s
        WHERE NOT EXISTS (SELECT 1 FROM [jobhunt].[OutcomeStaging] g WHERE g.[BatchId] = @batch AND g.[Line] = s.[Line]);
        """;

    /// <summary>Writes each staged line's verdict and why.</summary>
    public const string Verdicts = """
        UPDATE g SET g.[Verdict] = s.[Verdict], g.[Why] = s.[Why], g.[CheckedAt] = @at
        FROM [jobhunt].[OutcomeStaging] g
        JOIN OPENJSON(@rows) WITH ([Line] int '$.line', [Verdict] varchar(10) '$.verdict', [Why] nvarchar(400) '$.why') s ON s.[Line] = g.[Line]
        WHERE g.[BatchId] = @batch;
        """;

    /// <summary>Every opportunity as the tabs read it, from the view.</summary>
    public const string ReportOpportunities = """
        SELECT l.[Company], l.[Agency], l.[RoleTitle], l.[ReqId], l.[Source], l.[FirstContact], l.[Stage], l.[OutcomeCode], l.[Outcome], l.[OutcomeAt],
            l.[ReasonCode], l.[ReasonCategory], l.[Quote], l.[EvidenceKind], l.[EvidenceRef], l.[Confidence], l.[PulledEventAt], l.[PulledAt],
            l.[LeadTimeMinutes], l.[PulledAfterBooking], l.[LastMinute], l.[TrackerCounts],
            o.[MatchScore], o.[MatchTier], o.[OutreachArm], o.[PairedAt], o.[PairedTrackerCount], o.[PairedLate], o.[BumpDue]
        FROM [jobhunt].[vw_OpportunityLatest] l
        JOIN [jobhunt].[Opportunity] o ON o.[OpportunityKey] = l.[OpportunityKey];
        """;

    /// <summary>Every reason as the Reasons tab reads it.</summary>
    public const string ReportReasons = """
        SELECT o.[Company], o.[RoleTitle], t.[Code], t.[Category], r.[StatedBy], r.[Quote], r.[EvidenceKind], r.[EvidenceRef], r.[IsPrimary], r.[Confidence], r.[CapturedAt]
        FROM [jobhunt].[OpportunityReason] r
        JOIN [jobhunt].[Opportunity] o ON o.[OpportunityId] = r.[OpportunityId]
        JOIN [jobhunt].[ReasonType] t ON t.[ReasonTypeId] = r.[ReasonTypeId];
        """;

    /// <summary>The counts by month, from the view.</summary>
    public const string ReportStats = """
        SELECT s.[Month], s.[OutcomeCode], s.[StageCode], s.[ReasonCategory], s.[ReasonCode], s.[Opportunities], s.[PulledAfterBooking], s.[LastMinute]
        FROM [jobhunt].[vw_OutcomeStats] s;
        """;

    /// <summary>The coverage, from the view.</summary>
    public const string ReportCoverage = "SELECT c.[Kind], c.[TrackerRows] FROM [jobhunt].[vw_OutcomeCoverage] c;";

    /// <summary>The watermark and the hashes last written.</summary>
    public const string ReportState = "SELECT [PlannedThroughCount], [SheetHash], [StatsHash] FROM [jobhunt].[OutcomeState] WHERE [Id] = 1;";

    /// <summary>Keeps the hashes just written.</summary>
    public const string SaveHashes = "UPDATE [jobhunt].[OutcomeState] SET [SheetHash] = @sheet, [StatsHash] = @stats, [LastPassAt] = @at WHERE [Id] = 1;";
}
