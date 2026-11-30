-- The outcomes pass's own state, one row (the shape of TrackerHeader): the highest tracker Count the plan step has
-- settled, when the last pass ran, and the hashes of the last Sheet tabs and stats file it wrote, so a pass with nothing
-- new makes no Google call and writes no file.
CREATE TABLE [jobhunt].[OutcomeState] (
    [Id]                  int            NOT NULL,  -- always 1
    [PlannedThroughCount] int            NOT NULL,
    [LastPassAt]          datetimeoffset NULL,
    [SheetHash]           char(64)       NULL,
    [StatsHash]           char(64)       NULL,
    CONSTRAINT [PK_OutcomeState] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_OutcomeState_One] CHECK ([Id] = 1)
);
GO
