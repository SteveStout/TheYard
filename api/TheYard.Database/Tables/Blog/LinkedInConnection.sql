-- The one LinkedIn connection the site posts with (ADR: LinkedIn posting through the self-serve API): whose account it
-- is, the 60-day token sealed with AES-GCM under a key derived from the session signing key, and what the connect
-- found out about the carousel and the first comment. One row, Id 1; a row that will not open reads as lapsed.
CREATE TABLE [blog].[LinkedInConnection] (
    [Id]               int            NOT NULL,  -- always 1
    [OwnerSub]         nvarchar(100)  NOT NULL,  -- LinkedIn's member id for this app, pinned by the keyed connect
    [OwnerName]        nvarchar(200)  NOT NULL,
    [SealedToken]      varbinary(max) NULL,      -- the token and its tag; null once lapsed
    [Nonce]            varbinary(12)  NULL,      -- fresh for every seal
    [ExpiresAt]        datetimeoffset NOT NULL,  -- from LinkedIn's expires_in, never a constant
    [ConnectedAt]      datetimeoffset NOT NULL,
    [Scopes]           varchar(200)   NOT NULL,
    [DocumentsAllowed] bit            NULL,      -- null not checked, 1 allowed, 0 refused
    [CommentRoute]     varchar(8)     NULL,      -- null not tried, rest, v2 or browser
    [UpdatedAt]        datetimeoffset NOT NULL,
    CONSTRAINT [PK_LinkedInConnection] PRIMARY KEY ([Id])
);
GO
