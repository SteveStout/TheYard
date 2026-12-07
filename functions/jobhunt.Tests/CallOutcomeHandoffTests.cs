using JobHunt.Application.Features.Outcomes;
using JobHunt.Domain.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The call watch's hand-off to the outcomes pass (OutcomeHandoff, CancelHandoff; ADR: Outcomes and reasons: the model
/// proposes rows, code admits them, the addendum on the hand-off): a cancel notice that says the role ended leaves one
/// line in the share's outcomes/inbox/ in the model prompt's shape, with their quote and the Gmail id, its tracker row
/// names the message, and the next hourly plan and ingest admit the pull; a notice that only cancels a call, names a
/// new time, or cannot be placed on one open opportunity leaves no line. Fakes at every port (RULE 79), invented names.
/// </summary>
public sealed class CallOutcomeHandoffTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 19, 52, 0, TimeSpan.Zero);

    private static readonly BookedCall Screen = new(new DateTime(2026, 12, 1, 11, 30, 0), "Pat Lane and Steven Stout", ["pat@brightwell.example"]);

    private const string Master = """
        Count,Person,Company,Communication,Date,Phone/Email,Notes
        20,Application,Brightwell,Greenhouse,10/28/2026,,"APPLICATION SUBMITTED via Greenhouse: Staff Software Engineer, Remote US, Greenhouse 7770002002."
        22,Pat Lane,Brightwell,Email,11/24/2026,pat@brightwell.example,"INBOUND 12:59 PM CST 11/24 (Gmail msg 1bbbbbbbbbbbbbb1, thread 1bbbbbbbbbbbbbb1): interview request for Staff Software Engineer (the application, Count 20, Greenhouse 7770002002)."
        """;

    private const string Key = "brightwell|req:7770002002";

    private const string Said = "Steven, Unfortunately we filled this role now internally. As a result, I plan to cancel our interview planned tomorrow. Best, Pat";

    private static readonly InboxMessage Notice = new("1bbbbbbbbbbbbbb4", "1bbbbbbbbbbbbbb9", "Pat Lane <pat@brightwell.example>", "Interview tomorrow", Now.AddSeconds(-71), Said);

    private static readonly InboxMessage Twin = new("1bbbbbbbbbbbbbb5", "1bbbbbbbbbbbbbb8", "Pat Lane <pat@brightwell.example>", "Canceled: Pat Lane and Steven Stout", Now.AddSeconds(-90), "This event has been canceled.");

    [Fact]
    public async Task A_cancel_notice_leaves_one_line_with_the_quote_and_the_Gmail_id_and_the_next_hour_admits_the_pull()
    {
        var w = World(Notice);
        await w.Plan.PlanAsync(OutcomeMode.On, 1000, CancellationToken.None);

        await Watch(w).SeeAsync(Notice, true, [], Now, CancellationToken.None);

        string file = Assert.Single(w.Share.Files.Keys, p => p.StartsWith(OutcomePaths.Inbox + "/", StringComparison.Ordinal));
        Assert.Equal($"{OutcomePaths.Inbox}/20261130-195200Z-call-1bbbbbbbbbbbbbb4.jsonl", file);
        string text = TrackerCsvText.Decode(w.Share.Files[file]);
        Assert.Equal(
            "{\"key\":\"brightwell|req:7770002002\",\"company\":\"Brightwell\",\"agency\":null,\"role\":\"Staff Software Engineer\",\"req\":\"7770002002\",\"counts\":[20,22],"
            + "\"stage\":\"RECRUITER_SCREEN_BOOKED\",\"outcome\":\"PULLED_BY_THEM\",\"reasons\":[{\"code\":\"FILLED_INTERNAL\",\"stated_by\":\"Them\","
            + "\"quote\":\"Steven, Unfortunately we filled this role now internally\",\"evidence\":\"1bbbbbbbbbbbbbb4\"}],\"booked_evidence\":null,\"pull_evidence\":\"1bbbbbbbbbbbbbb4\"}\n",
            text);
        var line = OutcomeLine.Parse(text.Trim()).Line!;
        Assert.Equal((Key, "1bbbbbbbbbbbbbb4"), (line.Key, Assert.Single(line.Reasons).Evidence));
        Assert.Contains("handoff 1bbbbbbbbbbbbbb4 " + file + " key " + Key + " FILLED_INTERNAL", w.Share.Text(OutcomePaths.Log), StringComparison.Ordinal);

        // The merger gives the watch's row a Count; the next hourly tick plans it, then judges the line.
        string row = Spooled(w.Share).Single();
        Assert.Contains("Gmail thread 1bbbbbbbbbbbbbb9. Gmail message 1bbbbbbbbbbbbbb4.", row, StringComparison.Ordinal);
        w.Share.Put(MergePaths.Master, TrackerCsvText.Decode(w.Share.Files[MergePaths.Master]) + "26," + row + "\r\n");
        await w.Plan.PlanAsync(OutcomeMode.On, 1000, CancellationToken.None);
        string ingest = await new OutcomeIngest(w.Store, w.Share, w.Inbox, new Fixed(Now)).RunAsync(50, CancellationToken.None);

        Assert.StartsWith("ingest files 1 admitted 1 refused 0", ingest, StringComparison.Ordinal);
        var opp = w.Store.Opportunities[Key];
        Assert.Equal(("PULLED_BY_THEM", 3), (opp.OutcomeCode, opp.StageId));
        var primary = w.Store.Primaries[Key];
        Assert.Equal(("FILLED_INTERNAL", "Them", "1bbbbbbbbbbbbbb4", "High"), (primary.ReasonCode, primary.StatedBy, primary.EvidenceRef, primary.Confidence));
    }

    [Fact]
    public async Task A_call_s_twin_notices_hand_one_line_and_the_message_that_carries_it_gets_its_own_row()
    {
        var w = World(Notice, Twin);
        await w.Plan.PlanAsync(OutcomeMode.On, 1000, CancellationToken.None);
        var watch = Watch(w);

        await watch.SeeAsync(Twin, true, [], Now, CancellationToken.None);
        Assert.DoesNotContain(w.Share.Files.Keys, p => p.StartsWith(OutcomePaths.Inbox + "/", StringComparison.Ordinal));
        Assert.Contains("handoff 1bbbbbbbbbbbbbb5 none: no sentence says the role ended", w.Share.Text(OutcomePaths.Log), StringComparison.Ordinal);
        await watch.SeeAsync(Notice, true, [], Now, CancellationToken.None);
        await watch.SeeAsync(Notice with { Id = "1bbbbbbbbbbbbbb6" }, true, [], Now, CancellationToken.None);

        Assert.Single(w.Share.Files.Keys, p => p.StartsWith(OutcomePaths.Inbox + "/", StringComparison.Ordinal));
        var rows = Spooled(w.Share).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Contains(rows, r => r.Contains("Gmail message 1bbbbbbbbbbbbbb5.", StringComparison.Ordinal));
        Assert.Contains(rows, r => r.Contains("Gmail message 1bbbbbbbbbbbbbb4.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Shadow_hands_nothing_and_a_hand_off_that_throws_never_fails_the_pass()
    {
        var w = World(Notice);
        await new CallWatchPass(w.Share, new Calendar(), false) { Outcomes = new Handoff(new OutcomeHandoff(w.Store, w.Share, new Fixed(Now))) }
            .SeeAsync(Notice, true, [], Now, CancellationToken.None);
        Assert.DoesNotContain(w.Share.Files.Keys, p => p.StartsWith(OutcomePaths.Folder + "/", StringComparison.Ordinal));

        var broken = World(Notice);
        var verdict = await new CallWatchPass(broken.Share, new Calendar(), true) { Outcomes = new Throws() }.SeeAsync(Notice, true, [], Now, CancellationToken.None);
        Assert.Equal(CallChange.Cancelled, verdict!.Class);
        Assert.Single(Spooled(broken.Share));
    }

    [Theory]
    [InlineData("I need to cancel our call tomorrow, something came up. The role is a great fit.")]
    [InlineData("We have to cancel tomorrow; the position was filled? No, can we find a time next week instead?")]
    [InlineData("I have to cancel our interview. Sorry for the trouble.")]
    [InlineData("We filled our calendar this week, so I cancel our call.")]
    public void A_notice_that_only_cancels_or_moves_a_call_states_no_reason(string text) => Assert.Null(CancelHandoff.Reason(text));

    [Theory]
    [InlineData("Unfortunately the position is no longer available and we are closing the search.", "ROLE_CANCELED", "Unfortunately the position is no longer available and we are closing the search")]
    [InlineData("Hi Steven. We have decided to move forward with another candidate for this role.", "FILLED_EXTERNAL", "We have decided to move forward with another candidate for this role")]
    [InlineData("Hi Steven, I wanted to reach out personally and let you know that the hiring manager has put the role on hold for the rest of the quarter.", "HEADCOUNT_FROZEN", "hiring manager has put the role on hold for the rest of the quarter")]
    [InlineData("Due to a restructuring of the team, this position has been closed.", "RESTRUCTURE_OR_LAYOFF", "Due to a restructuring of the team, this position has been closed")]
    public void A_sentence_that_says_the_role_ended_gives_its_code_and_at_most_fourteen_of_its_words(string text, string code, string quote)
    {
        var reason = CancelHandoff.Reason(text);
        Assert.Equal((code, quote), reason);
        Assert.InRange(MessageText.Words(reason!.Value.Quote), OutcomeAdmission.FewestWords, OutcomeAdmission.MostWords);
    }

    [Fact]
    public void Two_open_opportunities_for_the_sender_and_none_for_the_thread_make_no_line()
    {
        OutcomeRow Row(int count, string notes) => OutcomeRow.Read([count.ToString(System.Globalization.CultureInfo.InvariantCulture), "Pat Lane", "Brightwell", "Email", "11/24/2026", "pat@brightwell.example", notes])!;
        OpportunityDraft Open(string key) => new() { Key = key, Company = "Brightwell", CompanyKey = "brightwell", FirstContact = new DateOnly(2026, 11, 1), BatchId = "t", OutcomeTypeId = 1, StageId = 2 };
        var rows = new[] { Row(1, "INBOUND about the staff role."), Row(2, "INBOUND about the principal role, thread 1ccccccccccccc02.") };
        EventLink[] events = [new(1, "brightwell|a", "start"), new(2, "brightwell|b", "start")];
        OpportunityDraft[] opps = [Open("brightwell|a"), Open("brightwell|b")];

        Assert.Null(CancelHandoff.Opportunity("pat@brightwell.example", "1ccccccccccccc09", "1ccccccccccccc10", rows, events, opps));
        Assert.Equal("brightwell|b", CancelHandoff.Opportunity("pat@brightwell.example", "1ccccccccccccc02", "1ccccccccccccc10", rows, events, opps)!.Key);
    }

    private static (OutcomePass Plan, MemoryOutcomeStore Store, MemoryShare Share, MemoryOutcomeInbox Inbox) World(params InboxMessage[] messages)
    {
        var store = new MemoryOutcomeStore();
        var share = new MemoryShare().Put(MergePaths.Master, Master.Replace("\n", "\r\n", StringComparison.Ordinal) + "\r\n");
        var inbox = new MemoryOutcomeInbox(messages);
        return (new OutcomePass(store, share, inbox, new Fixed(Now)), store, share, inbox);
    }

    private static CallWatchPass Watch((OutcomePass Plan, MemoryOutcomeStore Store, MemoryShare Share, MemoryOutcomeInbox Inbox) w) =>
        new(w.Share, new Calendar(), true) { Outcomes = new Handoff(new OutcomeHandoff(w.Store, w.Share, new Fixed(Now))) };

    /// <summary>The data line of every tracker row the watch spooled.</summary>
    private static IEnumerable<string> Spooled(MemoryShare share) =>
        share.Files.Where(f => f.Key.StartsWith(AtsSweep.Spool + "/", StringComparison.Ordinal)).Select(f => TrackerCsvText.Decode(f.Value).Split("\r\n")[1]);

    /// <summary>The host's bridge as the test builds it: a line written is a hand-off made.</summary>
    private sealed class Handoff(OutcomeHandoff handoff) : ICallOutcomes
    {
        public async Task<bool> CancelledAsync(InboxMessage message, bool booked, CancellationToken ct) => await handoff.CancelAsync(message, booked, ct) is not null;
    }

    private sealed class Throws : ICallOutcomes
    {
        public Task<bool> CancelledAsync(InboxMessage message, bool booked, CancellationToken ct) => throw new InvalidOperationException("the tables are out of reach");
    }

    private sealed class Calendar : ICallCalendar
    {
        public Task<IReadOnlyList<BookedCall>?> CallsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct) => Task.FromResult<IReadOnlyList<BookedCall>?>([Screen]);
    }

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
