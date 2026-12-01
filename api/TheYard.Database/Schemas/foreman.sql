-- The Foreman's own schema (ADR: The Foreman gets a model): each night's run, the sentences the agent wrote and whether
-- the check kept them, the grades a person gave them, and the price a token cost when the night was read. Nothing the
-- night writes lands outside it, and the site's user reads and writes it through the database-wide roles it already holds.
CREATE SCHEMA [foreman];
GO
