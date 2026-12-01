-- Each sentence the agent wrote on a night, kept or dropped by the check, with what it cited as JSON.
CREATE TABLE [foreman].[Finding] (
    [Id]            int            NOT NULL IDENTITY,
    [Night]         date           NOT NULL,
    [Ordinal]       int            NOT NULL,  -- its place in the answer, from 1
    [Text]          nvarchar(400)  NOT NULL,
    [CitationsJson] nvarchar(max)  NOT NULL,
    [Kept]          bit            NOT NULL,
    CONSTRAINT [PK_Finding] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Finding_Run] FOREIGN KEY ([Night]) REFERENCES [foreman].[Run] ([Night])
);
GO
-- The foreign key's own index: a night's sentences, in order.
CREATE INDEX [IX_Finding_Night] ON [foreman].[Finding] ([Night], [Ordinal]);
GO
