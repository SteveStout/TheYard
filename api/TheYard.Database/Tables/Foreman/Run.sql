-- One night, one row: the lease and the record. The insert of a night's row starts its run, so a second process or a
-- second tick fails the insert and does nothing; a row left running past ten minutes, or failed, is taken again with
-- the next attempt, three a night at most. A run's cost is computed from its tokens and its prices when read, never kept.
CREATE TABLE [foreman].[Run] (
    [Night]        date           NOT NULL,  -- the Central date of the 02:00 the run is for
    [Attempt]      int            NOT NULL,  -- 1, 2 or 3
    [Status]       varchar(10)    NOT NULL,  -- running, done, skipped or failed
    [StartedMs]    bigint         NOT NULL,
    [FinishedMs]   bigint         NULL,
    [Version]      nvarchar(40)   NOT NULL,  -- the build that ran it
    [TokensIn]     bigint         NOT NULL,
    [TokensCached] bigint         NOT NULL,
    [TokensOut]    bigint         NOT NULL,
    [ToolCalls]    int            NOT NULL,
    [Retries]      int            NOT NULL,
    [PriceIn]      decimal(9, 4)  NOT NULL,  -- dollars a million input tokens, as read that night
    [PriceCached]  decimal(9, 4)  NOT NULL,
    [PriceOut]     decimal(9, 4)  NOT NULL,
    [TraceId]      varchar(64)    NULL,
    [PageJson]     nvarchar(max)  NULL,      -- the night's page, as the route answers it
    [Note]         nvarchar(400)  NULL,      -- why it failed or skipped the model
    CONSTRAINT [PK_Run] PRIMARY KEY ([Night])
);
GO
