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
    [BatchId]           varchar(40)    NOT NULL,
    [CreatedAt]         datetimeoffset NOT NULL,
    [UpdatedAt]         datetimeoffset NOT NULL,
    CONSTRAINT [PK_Opportunity] PRIMARY KEY ([OpportunityId]),
    CONSTRAINT [UQ_Opportunity_Key] UNIQUE ([OpportunityKey]),
    CONSTRAINT [FK_Opportunity_Stage] FOREIGN KEY ([StageId]) REFERENCES [jobhunt].[Stage] ([StageId]),
    CONSTRAINT [FK_Opportunity_OutcomeType] FOREIGN KEY ([OutcomeTypeId]) REFERENCES [jobhunt].[OutcomeType] ([OutcomeTypeId]),
    CONSTRAINT [CK_Opportunity_PulledEventSource] CHECK ([PulledEventSource] IS NULL OR [PulledEventSource] IN ('ics', 'tracker')),
    CONSTRAINT [CK_Opportunity_ModelState] CHECK ([ModelState] IN ('none', 'ask', 'asked', 'done')),
    CONSTRAINT [CK_Opportunity_PulledEvent] CHECK ([PulledEventAt] IS NULL OR [PulledAt] IS NOT NULL)
);
GO
CREATE INDEX [IX_Opportunity_CompanyKey] ON [jobhunt].[Opportunity] ([CompanyKey]);
GO
