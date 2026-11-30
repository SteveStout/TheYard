-- Why an opportunity ended, as someone stated it (the outcomes pass). Cues are the words a quote must hold at least one
-- of before a reason of this code is admitted, separated by a bar; OTHER_STATED has none. Seeded with fixed ids by
-- Seeds/outcomes-seed.sql; a cue is widened there only for a quote a person has read.
CREATE TABLE [jobhunt].[ReasonType] (
    [ReasonTypeId] smallint      NOT NULL,
    [Code]         varchar(32)   NOT NULL,
    [Category]     varchar(8)    NOT NULL,  -- Them, Steve, Fit, Any
    [Label]        nvarchar(120) NOT NULL,
    [Cues]         nvarchar(400) NULL,
    CONSTRAINT [PK_ReasonType] PRIMARY KEY ([ReasonTypeId]),
    CONSTRAINT [UQ_ReasonType_Code] UNIQUE ([Code]),
    CONSTRAINT [CK_ReasonType_Category] CHECK ([Category] IN ('Them', 'Steve', 'Fit', 'Any'))
);
GO
