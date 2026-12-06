-- One verified outbound touch of a campaign sequence (RULE 25 as amended 12/5): a person's LinkedIn rows the program verified
-- and the campaign's real emails, numbered in the order they went. The Function fills it from the tracker and EmailsSent on each
-- sequence pass and can rebuild it from them at any time (it replaces every row), so nothing here is the record of a send.
CREATE TABLE [campaign].[SequenceTouch] (
    [Id]           bigint         NOT NULL IDENTITY,
    [PersonKey]    nvarchar(400)  NOT NULL,  -- the company's key, a slash, the person's name lower-cased
    [CompanyKey]   nvarchar(253)  NOT NULL,
    [RoleTitle]    nvarchar(300)  NULL,
    [TouchNo]      tinyint        NOT NULL,  -- 1 the first touch
    [Channel]      nvarchar(16)   NOT NULL,  -- email, linkedin
    [SentAt]       datetimeoffset NOT NULL,
    [TrackerCount] int            NULL,      -- a LinkedIn touch's tracker Count
    CONSTRAINT [PK_SequenceTouch] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_SequenceTouch_Channel] CHECK ([Channel] IN (N'email', N'linkedin'))
);
GO
CREATE INDEX [IX_SequenceTouch_Person] ON [campaign].[SequenceTouch] ([PersonKey], [SentAt]);
GO
