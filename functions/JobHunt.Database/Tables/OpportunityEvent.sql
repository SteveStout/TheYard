-- The link to the tracker: one tracker row, by its Count, belongs to one opportunity at most (the outcomes pass). No
-- foreign key to jobhunt.Tracker, whose key is the row's place in the file and shifts when rows move out; a Count is
-- never reused, so it is the stable link. vw_OutcomeCoverage lists a link whose Count has left the master.
CREATE TABLE [jobhunt].[OpportunityEvent] (
    [TrackerCount]  int            NOT NULL,
    [OpportunityId] int            NOT NULL,
    [LinkRule]      varchar(24)    NOT NULL,  -- application, requisition, backref, thread, only-open, model
    [CreatedAt]     datetimeoffset NOT NULL,
    [BatchId]       varchar(40)    NOT NULL,
    CONSTRAINT [PK_OpportunityEvent] PRIMARY KEY ([TrackerCount]),
    CONSTRAINT [FK_OpportunityEvent_Opportunity] FOREIGN KEY ([OpportunityId]) REFERENCES [jobhunt].[Opportunity] ([OpportunityId])
);
GO
CREATE INDEX [IX_OpportunityEvent_Opportunity] ON [jobhunt].[OpportunityEvent] ([OpportunityId]);
GO
