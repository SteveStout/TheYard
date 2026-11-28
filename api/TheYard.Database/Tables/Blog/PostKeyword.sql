-- The tags a post's words name, worked out on save by the Domain's keyword rule over blog.Tag (its aliases and
-- minimum mentions; ADR: Tags and synonyms are data): a row is kept when the title names the tag or the text names
-- it at least its minimum. The chips filter on it and count it, together with the tags saved on the post.
CREATE TABLE [blog].[PostKeyword] (
    [PostId]   int         NOT NULL,
    [Keyword]  varchar(40) NOT NULL,  -- the keyword's key, as the address carries it: copilot, sql, onion
    [Mentions] int         NOT NULL,
    CONSTRAINT [PK_PostKeyword] PRIMARY KEY ([PostId], [Keyword]),
    CONSTRAINT [FK_PostKeyword_Post] FOREIGN KEY ([PostId]) REFERENCES [blog].[Post] ([Id]) ON DELETE CASCADE
);
GO
-- A keyword chip: the posts with that keyword, and its count among the posts the other filters leave.
CREATE INDEX [IX_PostKeyword_Keyword] ON [blog].[PostKeyword] ([Keyword], [PostId]);
GO
