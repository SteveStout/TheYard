-- How an opportunity ended, or that it has not (the outcomes pass). One code for a pull, PULLED_BY_THEM: the reason
-- row says why and the lead time says how late, so "last minute" is worked out in a view and never stored. Seeded with
-- fixed ids by Seeds/outcomes-seed.sql.
CREATE TABLE [jobhunt].[OutcomeType] (
    [OutcomeTypeId] tinyint      NOT NULL,
    [Code]          varchar(24)  NOT NULL,  -- OPEN, PULLED_BY_THEM, REJECTED, STEVE_WITHDREW, WENT_SILENT, OFFER
    [Label]         nvarchar(80) NOT NULL,
    [IsClosed]      bit          NOT NULL,
    CONSTRAINT [PK_OutcomeType] PRIMARY KEY ([OutcomeTypeId]),
    CONSTRAINT [UQ_OutcomeType_Code] UNIQUE ([Code])
);
GO
