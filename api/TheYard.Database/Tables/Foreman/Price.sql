-- The last good read of the Azure Retail Prices API for the deployment's three meters, in one row. A read that fails
-- keeps the last good one, and the page says so when it is older than a day.
CREATE TABLE [foreman].[Price] (
    [Id]          int            NOT NULL,  -- always 1
    [PriceIn]     decimal(9, 4)  NOT NULL,  -- dollars a million input tokens
    [PriceCached] decimal(9, 4)  NOT NULL,  -- dollars a million cached input tokens
    [PriceOut]    decimal(9, 4)  NOT NULL,  -- dollars a million output tokens
    [ReadMs]      bigint         NOT NULL,
    CONSTRAINT [PK_Price] PRIMARY KEY ([Id])
);
GO
