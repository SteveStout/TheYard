-- A person's grade of one finding: agree, wrong or not_incident, and the real cause when it was wrong.
CREATE TABLE [foreman].[Grade] (
    [Id]        int            NOT NULL IDENTITY,
    [FindingId] int            NOT NULL,
    [Verdict]   varchar(16)    NOT NULL,  -- agree, wrong or not_incident
    [RealCause] nvarchar(400)  NULL,
    [AtMs]      bigint         NOT NULL,
    CONSTRAINT [PK_Grade] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Grade_Finding] FOREIGN KEY ([FindingId]) REFERENCES [foreman].[Finding] ([Id])
);
GO
-- The foreign key's own index: a finding's grades.
CREATE INDEX [IX_Grade_FindingId] ON [foreman].[Grade] ([FindingId]);
GO
