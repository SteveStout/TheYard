-- The child table, the why: one row a stated reason, with the speaker's words and where they are (the outcomes pass).
-- A model proposes a reason; code admits it only when the quote is found in the evidence it names. A reason a rule wrote
-- (a generic rejection, silence, a withdrawal) is Inferred and needs no quote. Exactly one primary a reasoned
-- opportunity, held by the filtered index and by code at admission; a rerun adds nothing (UQ_OpportunityReason_Evidence).
CREATE TABLE [jobhunt].[OpportunityReason] (
    [ReasonId]      int            IDENTITY (1, 1) NOT NULL,
    [OpportunityId] int            NOT NULL,
    [ReasonTypeId]  smallint       NOT NULL,
    [StatedBy]      varchar(8)     NOT NULL,  -- Them, Steve, Inferred
    [Quote]         nvarchar(300)  NULL,      -- the speaker's words, under 15
    [EvidenceKind]  varchar(8)     NOT NULL,  -- gmail or tracker
    [EvidenceRef]   varchar(40)    NOT NULL,  -- a Gmail message id, or the tracker Count as digits
    [IsPrimary]     bit            NOT NULL,
    [Confidence]    varchar(6)     NOT NULL,  -- High, Medium, Low
    [CapturedAt]    datetimeoffset NOT NULL,
    [CapturedBy]    nvarchar(64)   NOT NULL,  -- the lane or pass that proposed it
    [BatchId]       varchar(40)    NOT NULL,
    CONSTRAINT [PK_OpportunityReason] PRIMARY KEY ([ReasonId]),
    CONSTRAINT [FK_OpportunityReason_Opportunity] FOREIGN KEY ([OpportunityId]) REFERENCES [jobhunt].[Opportunity] ([OpportunityId]),
    CONSTRAINT [FK_OpportunityReason_ReasonType] FOREIGN KEY ([ReasonTypeId]) REFERENCES [jobhunt].[ReasonType] ([ReasonTypeId]),
    CONSTRAINT [UQ_OpportunityReason_Evidence] UNIQUE ([OpportunityId], [ReasonTypeId], [EvidenceRef]),
    CONSTRAINT [CK_OpportunityReason_StatedBy] CHECK ([StatedBy] IN ('Them', 'Steve', 'Inferred')),
    CONSTRAINT [CK_OpportunityReason_Quote] CHECK ([StatedBy] = 'Inferred' OR [Quote] IS NOT NULL),
    CONSTRAINT [CK_OpportunityReason_EvidenceKind] CHECK ([EvidenceKind] IN ('gmail', 'tracker')),
    CONSTRAINT [CK_OpportunityReason_Confidence] CHECK ([Confidence] IN ('High', 'Medium', 'Low'))
);
GO
CREATE UNIQUE INDEX [UX_OpportunityReason_Primary] ON [jobhunt].[OpportunityReason] ([OpportunityId]) WHERE [IsPrimary] = 1;
GO
