-- How far an opportunity got, furthest first by SortOrder (the outcomes pass; ADR: Outcomes and reasons: the model proposes rows, code admits them). Seeded with
-- fixed ids by Seeds/outcomes-seed.sql; a new stage comes only through a reviewed change to that script, never from a
-- model at run time. A round counts as reached when it is booked.
CREATE TABLE [jobhunt].[Stage] (
    [StageId]   tinyint       NOT NULL,
    [Code]      varchar(32)   NOT NULL,  -- CONTACT_ONLY, APPLIED, RECRUITER_SCREEN_BOOKED ... OFFER
    [Name]      nvarchar(80)  NOT NULL,
    [SortOrder] tinyint       NOT NULL,
    CONSTRAINT [PK_Stage] PRIMARY KEY ([StageId]),
    CONSTRAINT [UQ_Stage_Code] UNIQUE ([Code])
);
GO
