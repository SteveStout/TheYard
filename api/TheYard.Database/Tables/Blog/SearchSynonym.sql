-- What a typed word also finds before it is matched (ADR: Tags and synonyms are data): copilot also finds microsoft
-- copilot and github copilot; ms finds microsoft and never itself. Azure SQL Database cannot load a full-text
-- thesaurus file, and the search reads blog.PostWord rather than a full-text index, so the widening is a table.
-- These rows are the authority: the code's list only adds a word that has no rows (Source starter), and the
-- operator's routes add, change and remove words (Source data). A row with no Source is the copy the search kept
-- before the synonyms were data, and the starter pass drops it.
CREATE TABLE [blog].[SearchSynonym] (
    [Word]        nvarchar(40) NOT NULL,                -- what the reader typed, lower case
    [Term]        nvarchar(80) NOT NULL,                -- one thing it also finds
    [StandInOnly] bit          NOT NULL,                -- 1: never matched as itself (published with GenerateSmartDefaults, so the rows there read 0)
    [Source]      varchar(8)   NULL,                    -- starter or data
    CONSTRAINT [PK_SearchSynonym] PRIMARY KEY ([Word], [Term])
);
GO
