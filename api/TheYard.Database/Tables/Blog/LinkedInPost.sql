-- A blog post's LinkedIn parts (ADR: LinkedIn posting through the self-serve API): the feed text, the first comment,
-- the carousel and its title as saved by a chat, and every step of a publish recorded before the next, so a post is
-- never sent twice and a retry carries on from the first step not recorded.
CREATE TABLE [blog].[LinkedInPost] (
    [PostId]        int            NOT NULL,
    [FeedText]      nvarchar(max)  NOT NULL,
    [FirstComment]  nvarchar(max)  NULL,
    [DocumentTitle] nvarchar(58)   NULL,      -- 58 characters at most
    [CarouselPdf]   nvarchar(200)  NULL,      -- the Blob name, under linkedin/
    [CarouselPages] int            NULL,
    [TagsPeople]    bit            NOT NULL,
    [Status]        varchar(8)     NOT NULL,  -- draft, posted, refused or unknown
    [DocumentUrn]   nvarchar(200)  NULL,
    [ShareUrn]      nvarchar(200)  NULL,
    [CommentState]  varchar(8)     NOT NULL,  -- none, added, refused or unknown
    [PostedAt]      datetimeoffset NULL,
    [LastError]     nvarchar(400)  NULL,
    [UpdatedAt]     datetimeoffset NOT NULL,
    CONSTRAINT [PK_LinkedInPost] PRIMARY KEY ([PostId]),
    CONSTRAINT [FK_LinkedInPost_Post] FOREIGN KEY ([PostId]) REFERENCES [blog].[Post] ([Id]) ON DELETE CASCADE
);
GO
