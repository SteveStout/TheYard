-- One connect in flight: the state LinkedIn hands back, kept only as its SHA-256, with its mode (pin or reconnect),
-- the hash of the pin cookie a keyed connect sets, and ten minutes of life. Used once; rows past their life are
-- removed on every insert.
CREATE TABLE [blog].[LinkedInState] (
    [StateHash]  binary(32)     NOT NULL,
    [Mode]       varchar(10)    NOT NULL,  -- pin or reconnect
    [CookieHash] binary(32)     NULL,      -- a pin's cookie; null for a reconnect
    [ExpiresAt]  datetimeoffset NOT NULL,
    CONSTRAINT [PK_LinkedInState] PRIMARY KEY ([StateHash])
);
GO
