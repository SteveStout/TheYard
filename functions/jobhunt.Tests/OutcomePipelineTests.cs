using JobHunt.Application.Features.Outcomes;
using JobHunt.Application.Shared.Runs;
using JobHunt.Domain.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The outcomes pipeline end to end on fakes (ADR: Outcomes and reasons: the model proposes rows, code admits them): a
/// shadow plan writes one file and no row; the plan moves its watermark only as far as it read and a third call is
/// unchanged; the worklist reads each message once, cuts the quoted history and keeps the calendar part's start; and a
/// model's line for a pull is admitted with every time set by code, so a pull 21.7 hours before its call reads 1,300
/// minutes. The tracker's spool is never written. Invented names only.
/// </summary>
public sealed class OutcomePipelineTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 21, 33, 0, TimeSpan.Zero);

    private const string Master = """
        Count,Person,Company,Communication,Date,Phone/Email,Notes
        10,Application,Zentrix,Greenhouse,9/1/2026,,"APPLICATION SUBMITTED. Zentrix, Principal Software Engineer - AI, Greenhouse requisition 5550001001."
        11,NA,Zentrix (Zentrix Holdings INC),Email,9/14/2026,,"REJECTED, generic. Principal Software Engineer - AI (application submitted 9/1, Count 10). No real reason named."
        20,Application,Zentrix,Greenhouse,10/28/2026,,"APPLICATION SUBMITTED. Zentrix, Principal Software Engineer - AI, Greenhouse 5550002002."
        21,,Zentrix,Application,11/4/2026,,"APPLICATION SUBMITTED by Claude via Greenhouse: Principal Software Engineer - AI, Remote US."
        22,Dana Vale,Zentrix,Email,11/24/2026,,"INBOUND 12:59 PM CST 11/24 (Gmail msg 1aaaaaaaaaaaaaa1, thread 1aaaaaaaaaaaaaa1): interview request for Principal Software Engineer - AI (the 11/4 application, Count 21, Greenhouse 5550002002)."
        24,Dana Vale,Zentrix,Email,11/28/2026,,"INBOUND 4:43 PM CST 11/28 (Gmail msg 1aaaaaaaaaaaaaa3), Calendly confirmation: Recruiter Teams Video Interview, Tue 12/1 11:30 AM CST."
        25,Dana Vale,Zentrix,Email,11/30/2026,,"Email received: recruiter screen CANCELLED, role filled internally. Gmail messages 1aaaaaaaaaaaaaa4 and 1aaaaaaaaaaaaaa5 (thread 1aaaaaaaaaaaaaa1), Greenhouse 5550002002."
        30,NA,Quillmark,Lever,11/20/2026,,"APPLIED 11/20. Staff Software Engineer."
        """;

    private static readonly InboxMessage Request = new("1aaaaaaaaaaaaaa1", "1aaaaaaaaaaaaaa1", "Dana Vale <dana@zentrix.example>", "Interview request", Now.AddDays(-6), "Could we set up a 30 minute call?");

    private static readonly InboxMessage Invite = new("1aaaaaaaaaaaaaa3", "1aaaaaaaaaaaaaa3", "Calendly <notifications@calendly.example>", "Confirmed", Now.AddDays(-2), "Your event is scheduled.")
    {
        Calendar = "BEGIN:VCALENDAR\r\nMETHOD:REQUEST\r\nBEGIN:VEVENT\r\nDTSTART;TZID=Central Standard Time:20261201T113000\r\nEND:VEVENT\r\nEND:VCALENDAR",
    };

    private static readonly InboxMessage Pull = new("1aaaaaaaaaaaaaa4", "1aaaaaaaaaaaaaa1", "Dana Vale <dana@zentrix.example>", "Re: Interview request", Now, "Hi Steve, I am sorry to share that we have filled this role now internally as a Principal Software Engineer. On Fri, Nov 28, 2026 at 5:04 PM Steve wrote: looking forward to it, the backfill is internal to the team")
    {
        DateHeader = "Mon, 30 Nov 2026 13:50:49 -0600",
    };

    private static readonly InboxMessage Cancel = new("1aaaaaaaaaaaaaa5", "1aaaaaaaaaaaaaa1", "Dana Vale <dana@zentrix.example>", "Canceled: Recruiter screen", Now, "This event has been canceled.")
    {
        Calendar = "BEGIN:VCALENDAR\nMETHOD:CANCEL\nBEGIN:VEVENT\nDTSTART:20261201T173000Z\nEND:VEVENT\nEND:VCALENDAR",
    };

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static (OutcomePass Pass, OutcomeIngest Ingest, MemoryOutcomeStore Store, MemoryShare Share, MemoryOutcomeInbox Inbox) World()
    {
        var store = new MemoryOutcomeStore();
        var share = new MemoryShare().Put(MergePaths.Master, Master.Replace("\n", "\r\n", StringComparison.Ordinal));
        var inbox = new MemoryOutcomeInbox(Request, Invite, Pull, Cancel);
        var clock = new Clock(Now);
        return (new OutcomePass(store, share, inbox, clock), new OutcomeIngest(store, share, inbox, clock), store, share, inbox);
    }

    [Fact]
    public async Task A_shadow_plan_writes_its_file_and_no_row()
    {
        var w = World();
        string line = await w.Pass.PlanAsync(OutcomeMode.Shadow, 1, CancellationToken.None);
        Assert.StartsWith("shadow read 8 through 30", line, StringComparison.Ordinal);
        Assert.Equal(0, w.Store.Writes);
        Assert.Equal(0, w.Store.Watermark);
        Assert.Equal([MergePaths.Temp(OutcomePaths.Shadow), OutcomePaths.Shadow], w.Share.Touched);
        Assert.Contains("zentrix|req:5550002002\tZentrix\tAPPLIED\tOPEN\task\t20 21 22 24 25", w.Share.Text(OutcomePaths.Shadow), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_plan_moves_its_watermark_as_far_as_it_read_and_a_third_call_is_unchanged()
    {
        var w = World();
        Assert.StartsWith("plan read 4 through 21", await w.Pass.PlanAsync(OutcomeMode.On, 4, CancellationToken.None), StringComparison.Ordinal);
        Assert.Equal(21, w.Store.Watermark);
        Assert.StartsWith("plan read 4 through 30", await w.Pass.PlanAsync(OutcomeMode.On, 1000, CancellationToken.None), StringComparison.Ordinal);
        Assert.StartsWith("unchanged read 0", await w.Pass.PlanAsync(OutcomeMode.On, 1000, CancellationToken.None), StringComparison.Ordinal);
        Assert.Equal(30, w.Store.Watermark);
        Assert.Equal(3, w.Store.Opportunities.Count);
        Assert.Equal([20, 21, 22, 24, 25], w.Store.Events.Values.Where(e => e.OpportunityKey == "zentrix|req:5550002002").Select(e => e.TrackerCount).Order());
        Assert.Equal("REJECTED", w.Store.Opportunities["zentrix|req:5550001001"].OutcomeCode);
        Assert.Equal("REJECTED_NO_REASON", w.Store.Primaries["zentrix|req:5550001001"].ReasonCode);
        Assert.DoesNotContain(w.Share.Touched, p => p.StartsWith("tracker-inbox", StringComparison.Ordinal) || p.StartsWith("inbox/", StringComparison.Ordinal) || p == MergePaths.Master);
    }

    [Fact]
    public async Task The_worklist_reads_each_message_once_cuts_the_history_and_keeps_the_call_s_start()
    {
        var w = World();
        await w.Pass.PlanAsync(OutcomeMode.On, 1000, CancellationToken.None);
        string line = await w.Pass.WorklistAsync(100, CancellationToken.None);
        Assert.Equal("worklist 20261130-213300Z opportunities 1 booked 1 rest 0 reads 4 left 0", line);
        Assert.Equal(4, w.Inbox.Reads);
        string booked = w.Share.Text($"{OutcomePaths.Worklist}/20261130-213300Z-booked.jsonl");
        Assert.Contains("\"key\":\"zentrix|req:5550002002\"", booked, StringComparison.Ordinal);
        Assert.Contains("we have filled this role now internally", booked, StringComparison.Ordinal);
        Assert.DoesNotContain("backfill", booked, StringComparison.Ordinal);
        Assert.Contains("\"calendar_start\":\"2026-12-01T11:30:00.0000000-06:00\"", booked, StringComparison.Ordinal);
        Assert.Contains("\"calendar_method\":\"CANCEL\"", booked, StringComparison.Ordinal);
        Assert.Equal("asked", w.Store.Opportunities["zentrix|req:5550002002"].ModelState);
        Assert.Equal("unchanged worklist 0", await w.Pass.WorklistAsync(100, CancellationToken.None));
    }

    [Fact]
    public async Task A_model_s_pull_is_admitted_with_every_time_set_by_code()
    {
        var w = World();
        await w.Pass.PlanAsync(OutcomeMode.On, 1000, CancellationToken.None);
        var line = new OutcomeLine
        {
            Key = "zentrix|req:5550002002", Company = "Zentrix", Role = "Principal Software Engineer - AI", Req = "5550002002", Counts = [20, 21, 22, 24, 25],
            Stage = "RECRUITER_SCREEN_BOOKED", Outcome = "PULLED_BY_THEM", BookedEvidence = "1aaaaaaaaaaaaaa3", PullEvidence = "1aaaaaaaaaaaaaa4", SecondPass = "agree",
            Reasons = [new OutcomeLineReason { Code = "FILLED_INTERNAL", StatedBy = "Them", Quote = "we have filled this role now internally", Evidence = "1aaaaaaaaaaaaaa4" }],
        };
        w.Share.Put($"{OutcomePaths.Inbox}/20261130-220000Z-lane.jsonl", line.Json() + "\nnot json\n");

        string result = await w.Ingest.RunAsync(100, CancellationToken.None);

        Assert.StartsWith("ingest files 1 admitted 1 refused 1 reads 2 left 0", result, StringComparison.Ordinal);
        var opp = w.Store.Opportunities["zentrix|req:5550002002"];
        Assert.Equal(("PULLED_BY_THEM", 3, "done"), (opp.OutcomeCode, opp.StageId, opp.ModelState));
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 19, 50, 49, TimeSpan.Zero), opp.PulledAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 17, 30, 0, TimeSpan.Zero), opp.PulledEventAt);
        Assert.Equal("ics", opp.PulledEventSource);
        Assert.Equal(1300, LeadTime.Minutes(opp.PulledAt, opp.PulledEventAt));
        var primary = w.Store.Primaries[opp.Key];
        Assert.Equal(("FILLED_INTERNAL", "Them", "gmail", "1aaaaaaaaaaaaaa4", "High"), (primary.ReasonCode, primary.StatedBy, primary.EvidenceKind, primary.EvidenceRef, primary.Confidence));
        Assert.Equal("admitted", w.Store.Staged[("20261130-220000Z-lane", 1)].Verdict);
        Assert.Equal("refused", w.Store.Staged[("20261130-220000Z-lane", 2)].Verdict);
        Assert.True(w.Share.Files.ContainsKey($"{OutcomePaths.Merged}/20261130-220000Z-lane.jsonl"));
        Assert.False(w.Share.Files.ContainsKey($"{OutcomePaths.Inbox}/20261130-220000Z-lane.jsonl"));
        Assert.Contains("ingest 20261130-220000Z-lane.jsonl lines 2 admitted 1 refused 1", w.Share.Text(OutcomePaths.Log), StringComparison.Ordinal);
        Assert.Equal("unchanged ingest 0", await w.Ingest.RunAsync(100, CancellationToken.None));
    }

    [Fact]
    public async Task A_file_with_no_line_that_reads_goes_to_rejected()
    {
        var w = World();
        w.Share.Put($"{OutcomePaths.Inbox}/20261130-230000Z-lane.jsonl", "{ not json\n");
        Assert.StartsWith("ingest files 1 admitted 0 refused 1", await w.Ingest.RunAsync(100, CancellationToken.None), StringComparison.Ordinal);
        Assert.True(w.Share.Files.ContainsKey($"{OutcomePaths.Rejected}/20261130-230000Z-lane.jsonl"));
    }

    [Fact]
    public void The_switch_reads_shadow_on_and_off_and_the_health_route_names_both_switches()
    {
        Assert.Equal(OutcomeMode.On, OutcomesTimer.Mode(" ON "));
        Assert.Equal(OutcomeMode.Shadow, OutcomesTimer.Mode("shadow"));
        Assert.Equal(OutcomeMode.Off, OutcomesTimer.Mode(null));
        Assert.Equal(OutcomeMode.Off, OutcomesTimer.Mode("yes"));
        Assert.Contains("OUTCOMES", MergerWatch.SwitchNames);
        Assert.Contains("OUTCOME_SHEET", MergerWatch.SwitchNames);
        Assert.Equal(100, OutcomesTimer.Max("500", 100, 100));
        Assert.Equal(25, OutcomesTimer.Max("25", 100, 100));
        Assert.Equal(1000, OutcomesTimer.Max("x", 1000, 1000));
        Assert.NotNull(RunFloors.For("Outcomes"));
        Assert.NotNull(RunFloors.For("OutcomesRun"));
    }
}
