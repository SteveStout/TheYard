namespace JobHunt.Infrastructure.Features.Campaign;

/// <summary>
/// Every statement SqlCampaignStore sends (ADR-118, Decision 2), as constants with their parameters, so
/// CampaignSqlTests can hold every column they name to a column the SQL project declares.
/// </summary>
internal static class CampaignSql
{
    internal const string FindCompany = """
        SELECT c.[Id], c.[Key], c.[ParentKey], c.[Names], c.[RemoteStance], c.[LastDotNetPostingAt], c.[LastDotNetPostingTitle], c.[DoNotEmail],
               (SELECT COUNT(*) FROM [campaign].[CompanyEvidence] v WHERE v.[CompanyId] = c.[Id]) AS [Evidence]
        FROM [campaign].[Companies] c WHERE c.[Key] = @key
        """;

    internal const string DoNotEmail = """
        UPDATE [campaign].[Companies] SET [DoNotEmail] = 1, [DoNotEmailAt] = @at, [UpdatedAt] = @at WHERE [Id] = @id AND [DoNotEmail] = 0
        """;

    internal const string OpenLeads = """
        SELECT l.[Id], l.[Track], l.[Company], l.[RoleTitle], l.[WhatTheyDo], l.[FirstName], l.[ContactName], l.[ContactTitle],
               l.[ContactEmail], l.[EmailSource], l.[MxChecked], l.[Verified], l.[AppliedAt], l.[LinkedInInviteSentAt], l.[LinkedInAcceptedAt],
               l.[ProofKey], l.[FollowUpPostSlug], l.[GhostScore], l.[BandTop], l.[FirstSeen], l.[StrengthStep], l.[RefCode],
               l.[ResumeLink], l.[SiteLink], l.[GitHubLink], l.[LinkedInLink], l.[AboutLink], l.[CreatedAt], l.[CreatedBy],
               l.[PostingUrl], l.[AskFor1], l.[AskFor2],
               c.[Id] AS [CompanyId], c.[Key], c.[ParentKey], c.[Names], c.[RemoteStance], c.[LastDotNetPostingAt], c.[LastDotNetPostingTitle], c.[DoNotEmail],
               (SELECT COUNT(*) FROM [campaign].[CompanyEvidence] v WHERE v.[CompanyId] = c.[Id]) AS [Evidence],
               (SELECT COUNT(*) FROM [campaign].[EmailsSent] e WHERE e.[LeadId] = l.[Id] AND e.[Shadow] = 0
                  AND (e.[To] = l.[ContactEmail] OR NOT (CHARINDEX('@', e.[To]) > 1 AND LEFT(e.[To], CHARINDEX('@', e.[To]) - 1) IN (SELECT [value] FROM STRING_SPLIT(@boxes, ','))))) AS [Touches]
        FROM [campaign].[Leads] l JOIN [campaign].[Companies] c ON c.[Id] = l.[CompanyId]
        WHERE l.[Blocked] IS NULL
        ORDER BY l.[CreatedAt], l.[Id]
        """;

    internal const string Block = """
        UPDATE [campaign].[Leads] SET [Blocked] = @reason, [UpdatedAt] = SYSDATETIMEOFFSET() WHERE [Id] = @id
        """;

    internal const string Unverify = """
        UPDATE [campaign].[Leads] SET [Verified] = 0, [VerifiedReason] = @reason, [UpdatedAt] = SYSDATETIMEOFFSET() WHERE [Id] = @id
        """;

    internal const string Since = """
        SELECT e.[LeadId], e.[Key], e.[ParentKey], e.[Company], e.[CentralDay], e.[Shadow], e.[To],
               e.[Touch], e.[TemplateId], e.[TemplateVersion], e.[Subject], e.[GmailThreadId], e.[RfcMessageId], e.[Bounced], e.[ReplyReceivedAt], e.[SentAt]
        FROM [campaign].[EmailsSent] e WHERE e.[CentralDay] >= @day
        """;

    internal const string OnDays = """
        SELECT DISTINCT e.[CentralDay] FROM [campaign].[EmailsSent] e WHERE e.[Shadow] = 0
        """;

    internal const string Count = """
        SELECT COUNT(*) FROM [campaign].[EmailsSent] e WHERE e.[CentralDay] = @day AND e.[Shadow] = @shadow
        """;

    internal const string Write = """
        INSERT INTO [campaign].[EmailsSent] ([LeadId], [Key], [ParentKey], [Company], [To], [TemplateId], [TemplateVersion], [Subject], [BodyText], [BodyHtml],
            [SentAt], [CentralDay], [Touch], [Shadow], [RefCode], [GmailMessageId], [GmailThreadId], [RfcMessageId], [Bounced], [ProofKey])
        OUTPUT INSERTED.[Id]
        VALUES (@lead, @key, @parent, @company, @to, @template, @version, @subject, @text, @html,
            @sent, @day, @touch, @shadow, @ref, @message, @thread, @rfc, 0, @proof)
        """;

    // A real send is recorded before it is made, with no Gmail ids, and stamped once Gmail answers. A row still without
    // ids is a send whose outcome is not known yet; only recent ones are read, so a row from before this order is never
    // judged by it.
    internal const string Unstamped = """
        SELECT e.[Id], e.[LeadId], e.[To], e.[Subject], e.[SentAt] FROM [campaign].[EmailsSent] e
        WHERE e.[Shadow] = 0 AND e.[GmailMessageId] IS NULL AND e.[SentAt] >= @since
        """;

    internal const string Stamp = """
        UPDATE [campaign].[EmailsSent] SET [GmailMessageId] = @message, [GmailThreadId] = @thread, [RfcMessageId] = @rfc
        WHERE [Id] = @id AND [GmailMessageId] IS NULL
        """;

    // A recorded send that never went is kept, with its reason, as Shadow = 1: every count of real sends, the 30 days
    // and the unique index on (LeadId, Touch, To) read Shadow = 0 only, so the lead is free again and nothing is deleted.
    internal const string NotSent = """
        UPDATE [campaign].[EmailsSent] SET [Shadow] = 1, [BounceReason] = @reason
        WHERE [Id] = @id AND [Shadow] = 0 AND [GmailMessageId] IS NULL
        """;

    internal const string Threads = """
        SELECT e.[Id], e.[LeadId], e.[Key], e.[To], e.[GmailThreadId], e.[CentralDay], e.[Bounced], e.[ReplyReceivedAt] FROM [campaign].[EmailsSent] e
        WHERE e.[CentralDay] >= @day AND e.[Shadow] = 0 AND e.[GmailThreadId] IS NOT NULL
        """;

    internal const string Bounce = """
        UPDATE [campaign].[EmailsSent] SET [Bounced] = 1, [BounceReason] = @reason WHERE [Id] = @id AND [Bounced] = 0
        """;

    internal const string Reply = """
        UPDATE [campaign].[EmailsSent] SET [ReplyReceivedAt] = @at WHERE [GmailThreadId] = @thread AND [Shadow] = 0 AND [ReplyReceivedAt] IS NULL
        """;

    internal const string SaveCompany = """
        MERGE [campaign].[Companies] AS c
        USING (SELECT @key AS [Key]) AS s ON c.[Key] = s.[Key]
        WHEN MATCHED THEN UPDATE SET [ParentKey] = @parent, [Names] = @names, [RemoteStance] = @stance,
            [LastDotNetPostingAt] = COALESCE(@lastAt, c.[LastDotNetPostingAt]), [LastDotNetPostingTitle] = COALESCE(@lastTitle, c.[LastDotNetPostingTitle]),
            [BoardKind] = @board, [BoardToken] = @token, [UpdatedAt] = @at
        WHEN NOT MATCHED THEN INSERT ([Key], [ParentKey], [Names], [RemoteStance], [LastDotNetPostingAt], [LastDotNetPostingTitle], [BoardKind], [BoardToken], [DoNotEmail], [CreatedAt], [CreatedBy], [UpdatedAt])
            VALUES (@key, @parent, @names, @stance, @lastAt, @lastTitle, @board, @token, 0, @at, @run, @at)
        OUTPUT INSERTED.[Id];
        """;

    internal const string SaveEvidence = """
        IF NOT EXISTS (SELECT 1 FROM [campaign].[CompanyEvidence] v WHERE v.[CompanyId] = @company AND v.[Url] = @url)
            INSERT INTO [campaign].[CompanyEvidence] ([CompanyId], [Kind], [Title], [Url], [SeenAt]) VALUES (@company, @kind, @title, @url, @seen)
        """;

    internal const string Boards = """
        SELECT c.[Id], c.[BoardKind], c.[BoardToken], c.[Key], c.[ScannedAt] FROM [campaign].[Companies] c WHERE c.[BoardKind] IS NOT NULL AND c.[BoardToken] IS NOT NULL AND c.[DoNotEmail] = 0
        ORDER BY c.[ScannedAt]
        """;

    internal const string Scanned = """
        UPDATE [campaign].[Companies] SET [ScannedAt] = @at, [UpdatedAt] = @at,
            [LastDotNetPostingAt] = COALESCE(@lastAt, [LastDotNetPostingAt]), [LastDotNetPostingTitle] = COALESCE(@lastTitle, [LastDotNetPostingTitle])
        WHERE [Id] = @id
        """;

    internal const string SaveLead = """
        MERGE [campaign].[Leads] AS l
        USING (SELECT @company AS [CompanyId], @contact AS [ContactName]) AS s ON l.[CompanyId] = s.[CompanyId] AND l.[ContactName] = s.[ContactName]
        WHEN MATCHED THEN UPDATE SET [Track] = @track, [Company] = @name, [RoleTitle] = @role, [PostingUrl] = @posting, [WhatTheyDo] = @what,
            [FirstName] = @first, [ContactTitle] = @title, [ContactEmail] = @email, [EmailSource] = @source,
            [MxChecked] = CASE WHEN @email IS NULL THEN NULL WHEN l.[ContactEmail] = @email AND @mx IS NULL THEN l.[MxChecked] ELSE @mx END,
            [MxCheckedAt] = CASE WHEN @mx IS NULL THEN l.[MxCheckedAt] ELSE @at END,
            [Verified] = CASE WHEN l.[ContactEmail] = @email THEN l.[Verified] ELSE NULL END,
            [AppliedAt] = @applied, [AppliedCount] = @count, [LinkedInInviteSentAt] = @invited, [LinkedInAcceptedAt] = @accepted,
            [ProofKey] = @proof, [FollowUpPostSlug] = @slug, [GhostScore] = @ghost, [BandTop] = @band, [Strength] = @strength, [StrengthStep] = @step,
            [StrengthWhy] = COALESCE(@why, l.[StrengthWhy]), [RankInputsHash] = @hash, [RankedAt] = @at, [Blocked] = @blocked,
            [RefCode] = @ref, [ResumeLink] = @resume, [SiteLink] = @site, [GitHubLink] = @github, [LinkedInLink] = @linkedin, [AboutLink] = @about, [UpdatedAt] = @at,
            [AskFor1] = @ask1, [AskFor2] = @ask2
        WHEN NOT MATCHED THEN INSERT ([CompanyId], [Track], [Company], [RoleTitle], [PostingUrl], [WhatTheyDo], [FirstName], [ContactName], [ContactTitle],
            [ContactEmail], [EmailSource], [MxChecked], [MxCheckedAt], [AppliedAt], [AppliedCount], [LinkedInInviteSentAt], [LinkedInAcceptedAt], [ProofKey],
            [FollowUpPostSlug], [GhostScore], [BandTop], [FirstSeen], [Strength], [StrengthStep], [StrengthWhy], [RankInputsHash], [RankedAt], [Blocked],
            [RefCode], [ResumeLink], [SiteLink], [GitHubLink], [LinkedInLink], [AboutLink], [CreatedAt], [CreatedBy], [UpdatedAt], [AskFor1], [AskFor2])
            VALUES (@company, @track, @name, @role, @posting, @what, @first, @contact, @title,
            @email, @source, @mx, CASE WHEN @mx IS NULL THEN NULL ELSE @at END, @applied, @count, @invited, @accepted, @proof,
            @slug, @ghost, @band, @day, @strength, @step, @why, @hash, @at, @blocked,
            @ref, @resume, @site, @github, @linkedin, @about, @at, @run, @at, @ask1, @ask2);
        """;

    // A lead waits on the finder when it has no address, or only a shared box (@boxes, TrackAContacts.GeneralBoxes with
    // commas) under a named person's greeting, and has had no real email: an emailed lead's next email is the follow-up in
    // its own thread (DaySeven), never a new address, so the month's few calls go to first emails.
    internal const string WaitingLeads = """
        SELECT l.[Id], c.[Key], l.[ContactName]
        FROM [campaign].[Leads] l JOIN [campaign].[Companies] c ON c.[Id] = l.[CompanyId]
        WHERE l.[Blocked] IS NULL AND l.[FirstName] <> N'' AND c.[DoNotEmail] = 0
          AND NOT EXISTS (SELECT 1 FROM [campaign].[EmailsSent] e WHERE e.[LeadId] = l.[Id] AND e.[Shadow] = 0 AND NOT (CHARINDEX('@', e.[To]) > 1 AND LEFT(e.[To], CHARINDEX('@', e.[To]) - 1) IN (SELECT [value] FROM STRING_SPLIT(@boxes, ','))))
          AND (l.[ContactEmail] IS NULL
               OR (CHARINDEX('@', l.[ContactEmail]) > 1 AND l.[ContactTitle] <> N'Company mailbox'
                   AND LEFT(l.[ContactEmail], CHARINDEX('@', l.[ContactEmail]) - 1) IN (SELECT [value] FROM STRING_SPLIT(@boxes, ','))))
        ORDER BY CASE WHEN EXISTS (SELECT 1 FROM [campaign].[EmailsSent] e WHERE e.[LeadId] = l.[Id] AND e.[Shadow] = 0) THEN 1 ELSE 0 END, CASE WHEN l.[Track] = 'A' THEN 0 ELSE 1 END, l.[Strength] DESC, l.[CreatedAt], l.[Id]
        """;

    // The finder's address replaces no address, or a shared box; never a person's address already on the row.
    internal const string SetAddress = """
        UPDATE [campaign].[Leads] SET [ContactEmail] = @email, [EmailSource] = @source, [MxChecked] = @mx, [MxCheckedAt] = @at, [Verified] = NULL, [UpdatedAt] = @at
        WHERE [Id] = @id AND ([ContactEmail] IS NULL
               OR (CHARINDEX('@', [ContactEmail]) > 1
                   AND LEFT([ContactEmail], CHARINDEX('@', [ContactEmail]) - 1) IN (SELECT [value] FROM STRING_SPLIT(@boxes, ','))))
        """;

    // Found means a person's address: a shared box the lead already had is not what the finder was asked for.
    internal const string WithAddress = """
        SELECT COUNT(*) FROM [campaign].[Leads]
        WHERE [ContactEmail] IS NOT NULL AND [Id] IN (SELECT CAST([value] AS bigint) FROM STRING_SPLIT(@ids, ','))
          AND NOT (CHARINDEX('@', [ContactEmail]) > 1
                   AND LEFT([ContactEmail], CHARINDEX('@', [ContactEmail]) - 1) IN (SELECT [value] FROM STRING_SPLIT(@boxes, ',')))
        """;

    // The domain search's targets (LeaderSearch), in its order. Kind 0: the week's applications the outcomes pass read with no
    // manager touch (OutreachArm applied_only) and no Track A lead at the company; kind 1: a .NET posting in the board scan's last
    // 14 days and no lead in 30, with the posting's link; kind 2: a company with leads, none with a person's address, no send in 30.
    // An application's company is asked by its domain when the book names it (one of its Names is the application's company,
    // whole), so the finder searches the domain and a leader at another domain is dropped; else by its name as before.
    internal const string LeaderTargets = """
        SELECT 0 AS [Kind], o.[Company],
               (SELECT TOP 1 c.[Key] FROM [campaign].[Companies] c WHERE c.[DoNotEmail] = 0
                AND CHARINDEX(N' | ' + o.[Company] + N' | ', N' | ' + c.[Names] + N' | ') > 0 ORDER BY c.[Id]) AS [Key], o.[RoleTitle], CAST(NULL AS nvarchar(500)) AS [Url], o.[FirstContact] AS [Day], o.[OpportunityId] AS [Id]
        FROM [jobhunt].[Opportunity] o
        WHERE o.[OutreachArm] = 'applied_only' AND o.[FirstContact] >= @week
          AND NOT EXISTS (SELECT 1 FROM [campaign].[Leads] l WHERE l.[Track] = 'A' AND l.[AppliedAt] >= @weekAt AND l.[Company] = o.[Company])
        UNION ALL
        SELECT 1, c.[Names], c.[Key], c.[LastDotNetPostingTitle],
               (SELECT TOP 1 p.[Url] FROM [jobhunt].[Postings] p WHERE p.[CompanyKey] = c.[Key] AND p.[ClosedAt] IS NULL
                ORDER BY CASE WHEN p.[Title] = c.[LastDotNetPostingTitle] THEN 0 ELSE 1 END, p.[FirstSeenAt] DESC), c.[LastDotNetPostingAt], c.[Id]
        FROM [campaign].[Companies] c
        WHERE c.[LastDotNetPostingAt] >= @fortnight AND c.[DoNotEmail] = 0
          AND NOT EXISTS (SELECT 1 FROM [campaign].[Leads] l WHERE l.[CompanyId] = c.[Id] AND l.[CreatedAt] >= @monthAt)
        UNION ALL
        SELECT 2, c.[Names], c.[Key], NULL, NULL, NULL, c.[Id]
        FROM [campaign].[Companies] c
        WHERE c.[DoNotEmail] = 0 AND EXISTS (SELECT 1 FROM [campaign].[Leads] l WHERE l.[CompanyId] = c.[Id] AND l.[Blocked] IS NULL)
          AND NOT EXISTS (SELECT 1 FROM [campaign].[Leads] l WHERE l.[CompanyId] = c.[Id] AND l.[ContactEmail] IS NOT NULL
                          AND NOT (CHARINDEX('@', l.[ContactEmail]) > 1 AND LEFT(l.[ContactEmail], CHARINDEX('@', l.[ContactEmail]) - 1) IN (SELECT [value] FROM STRING_SPLIT(@boxes, ','))))
          AND NOT EXISTS (SELECT 1 FROM [campaign].[EmailsSent] e WHERE e.[Key] = c.[Key] AND e.[Shadow] = 0 AND e.[CentralDay] >= @monthDay)
        ORDER BY [Kind], [Day], [Id]
        """;

    // The leads the WhatTheyDo fill reads (WhatTheyDoFill): open, an address, no real email, an empty clause, each with the
    // clauses the company's other leads carry, newest first, one row a pair.
    internal const string WaitingClauses = """
        SELECT l.[Id], l.[Company], c.[Key], c.[Names], s.[Id] AS [OtherId], s.[WhatTheyDo] AS [OtherClause]
        FROM [campaign].[Leads] l JOIN [campaign].[Companies] c ON c.[Id] = l.[CompanyId]
        LEFT JOIN [campaign].[Leads] s ON s.[CompanyId] = l.[CompanyId] AND s.[Id] <> l.[Id] AND LEN(s.[WhatTheyDo]) > 0
        WHERE l.[Blocked] IS NULL AND l.[WhatTheyDo] = N'' AND l.[ContactEmail] IS NOT NULL
          AND NOT EXISTS (SELECT 1 FROM [campaign].[EmailsSent] e WHERE e.[LeadId] = l.[Id] AND e.[Shadow] = 0)
        ORDER BY l.[CreatedAt], l.[Id], s.[Id] DESC
        """;

    internal const string FillClause = """
        UPDATE [campaign].[Leads] SET [WhatTheyDo] = @clause, [UpdatedAt] = @at WHERE [Id] = @id AND [WhatTheyDo] = N'' AND [Blocked] IS NULL
        """;

    internal const string LeaderPosting = """
        SELECT TOP 1 p.[Url] FROM [jobhunt].[Postings] p WHERE p.[CompanyKey] = @key AND p.[Title] = @title ORDER BY p.[FirstSeenAt] DESC
        """;

    // The newest stored description of each posting named by link (@urls, one a line), for the fit line's phrases.
    internal const string PostingTexts = """
        SELECT p.[Url], d.[Text] FROM [jobhunt].[Postings] p
        CROSS APPLY (SELECT TOP 1 x.[Text] FROM [jobhunt].[PostingDescriptions] x WHERE x.[PostingKey] = p.[Id] ORDER BY x.[SeenAt] DESC) d
        WHERE p.[Url] IN (SELECT [value] FROM STRING_SPLIT(@urls, NCHAR(10)))
        """;

    // The stored workplace read of each posting asked for, the newest seen first, for the email's arrangement (RoleArrangement).
    internal const string PostingStances = """
        SELECT p.[Url], p.[RemoteStance] FROM [jobhunt].[Postings] p
        WHERE p.[Url] IN (SELECT [value] FROM STRING_SPLIT(@urls, NCHAR(10)))
        ORDER BY p.[LastSeenAt] DESC
        """;

    // The sequence pass replaces every row (SequenceTouch is rebuilt from the tracker and EmailsSent each time).
    internal const string ClearSequence = """
        DELETE s FROM [campaign].[SequenceTouch] s
        """;

    internal const string AddSequenceTouch = """
        INSERT INTO [campaign].[SequenceTouch] ([PersonKey], [CompanyKey], [RoleTitle], [TouchNo], [Channel], [SentAt], [TrackerCount])
        VALUES (@person, @company, @role, @no, @channel, @sent, @count)
        """;
}
