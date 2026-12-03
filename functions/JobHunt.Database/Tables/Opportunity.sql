-- One real opportunity a row: an application, a human inbound about a named role, or a booked call, keyed by company
-- and requisition id, else company, role and the month of first contact (the outcomes pass). Written by the Function
-- only. The tracker rows about it are linked by their Count in OpportunityEvent; jobhunt.Tracker is never changed.
CREATE TABLE [jobhunt].[Opportunity] (
    [OpportunityId]     int            IDENTITY (1, 1) NOT NULL,
    [OpportunityKey]    nvarchar(300)  NOT NULL,  -- built by code: CompanyKey|req:<id>, else CompanyKey|<role>|<yyyy-MM>
    [Company]           nvarchar(200)  NOT NULL,
    [CompanyKey]        nvarchar(200)  NOT NULL,
    [Agency]            nvarchar(200)  NULL,
    [RoleTitle]         nvarchar(200)  NULL,
    [ReqId]             nvarchar(64)   NULL,
    [Source]            nvarchar(40)   NULL,      -- the first row's channel
    [FirstContact]      date           NOT NULL,
    [StageId]           tinyint        NOT NULL,  -- the furthest stage reached
    [OutcomeTypeId]     tinyint        NOT NULL,
    [OutcomeAt]         datetimeoffset NULL,
    [NextEventAt]       datetimeoffset NULL,      -- a booked call still ahead; cleared when it is held or cancelled
    [PulledAt]          datetimeoffset NULL,      -- the Date of the message that ended it, for PULLED_BY_THEM
    [PulledEventAt]     datetimeoffset NULL,      -- the booked call the pull cancelled, frozen at that moment
    [PulledEventSource] varchar(8)     NULL,      -- ics or tracker
    [LeadTimeMinutes]   AS DATEDIFF(MINUTE, [PulledAt], [PulledEventAt]),
    [ModelState]        varchar(8)     NOT NULL,  -- none, ask, asked, done
    [MatchScore]        tinyint        NULL,      -- RULE 87: the application row's MATCH marker, 1 to 10
    [MatchTier]         tinyint        NULL,      -- 1 at 8 to 10, 2 at 6 or 7, 3 at 5 or under or no score
    [OutreachArm]       varchar(24)    NULL,      -- NULL with no application, else applied_only or applied_plus_manager (OutreachArms.Derive only)
    [PairedAt]          datetimeoffset NULL,      -- the verified, same-day paired touch
    [PairedTrackerCount] int           NULL,      -- that touch's tracker Count
    [PairedLate]        bit            NOT NULL CONSTRAINT [DF_Opportunity_PairedLate] DEFAULT 0,
    [BumpDue]           date           NULL,      -- a tier 1 application's fifth business day; a record, never a send
    [BatchId]           varchar(40)    NOT NULL,
    [CreatedAt]         datetimeoffset NOT NULL,
    [UpdatedAt]         datetimeoffset NOT NULL,
    CONSTRAINT [PK_Opportunity] PRIMARY KEY ([OpportunityId]),
    CONSTRAINT [UQ_Opportunity_Key] UNIQUE ([OpportunityKey]),
    CONSTRAINT [FK_Opportunity_Stage] FOREIGN KEY ([StageId]) REFERENCES [jobhunt].[Stage] ([StageId]),
    CONSTRAINT [FK_Opportunity_OutcomeType] FOREIGN KEY ([OutcomeTypeId]) REFERENCES [jobhunt].[OutcomeType] ([OutcomeTypeId]),
    CONSTRAINT [CK_Opportunity_PulledEventSource] CHECK ([PulledEventSource] IS NULL OR [PulledEventSource] IN ('ics', 'tracker')),
    CONSTRAINT [CK_Opportunity_ModelState] CHECK ([ModelState] IN ('none', 'ask', 'asked', 'done')),
    CONSTRAINT [CK_Opportunity_PulledEvent] CHECK ([PulledEventAt] IS NULL OR [PulledAt] IS NOT NULL),
    CONSTRAINT [CK_Opportunity_OutreachArm] CHECK ([OutreachArm] IS NULL OR [OutreachArm] IN ('applied_only', 'applied_plus_manager')),
    CONSTRAINT [CK_Opportunity_Paired] CHECK ([OutreachArm] IS NULL OR [OutreachArm] <> 'applied_plus_manager' OR ([PairedAt] IS NOT NULL AND [PairedTrackerCount] IS NOT NULL)),
    CONSTRAINT [CK_Opportunity_MatchTier] CHECK ([MatchTier] IS NULL OR [MatchTier] BETWEEN 1 AND 3)
);
GO
CREATE INDEX [IX_Opportunity_CompanyKey] ON [jobhunt].[Opportunity] ([CompanyKey]);
GO
