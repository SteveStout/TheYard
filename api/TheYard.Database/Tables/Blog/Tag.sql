-- Every tag the blog knows (ADR: Tags and synonyms are data): the authority for which tags exist, what each chip
-- says, its order, and the words that count as a mention of it. blog.PostTag (saved on a post) and blog.PostKeyword
-- (found in its words) hold the key. The code's list only adds a row that is missing (Source starter); a save with a
-- tag no row knows adds a topic, and the operator's routes add, change and remove tags (Source data).
CREATE TABLE [blog].[Tag] (
    [Key]         varchar(40)   NOT NULL,  -- what the address carries: lower-case words joined by dashes
    [Label]       nvarchar(60)  NOT NULL,  -- what the chip shows, as typed: DevOps, Windows 11
    [Kind]        varchar(8)    NOT NULL,  -- topic or keyword
    [SortOrder]   int           NOT NULL,
    [Aliases]     nvarchar(800) NULL,      -- the words or two-word phrases that count as a mention, comma apart
    [Minimum]     int           NULL,      -- the mentions needed when the title does not name it; null for 3
    [CaseMatters] bit           NOT NULL,  -- 1: only the capitals count (SOLID)
    [Source]      varchar(8)    NOT NULL,  -- starter or data
    CONSTRAINT [PK_Tag] PRIMARY KEY ([Key])
);
GO
