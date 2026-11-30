-- Each line a model proposed, as it wrote it, and what code decided about it (the outcomes pass): admitted, refused with
-- the check that failed, or pending. The audit behind every reason row; nothing is promoted that has no line here.
CREATE TABLE [jobhunt].[OutcomeStaging] (
    [BatchId]   varchar(40)    NOT NULL,  -- the inbox file's stem
    [Line]      int            NOT NULL,
    [Kind]      varchar(16)    NOT NULL,  -- opportunity, second-pass
    [Payload]   nvarchar(max)  NOT NULL,
    [Verdict]   varchar(10)    NOT NULL,  -- pending, admitted, refused
    [Why]       nvarchar(400)  NULL,
    [CheckedAt] datetimeoffset NULL,
    CONSTRAINT [PK_OutcomeStaging] PRIMARY KEY ([BatchId], [Line]),
    CONSTRAINT [CK_OutcomeStaging_Verdict] CHECK ([Verdict] IN ('pending', 'admitted', 'refused'))
);
GO
