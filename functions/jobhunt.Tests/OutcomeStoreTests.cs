using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using JobHunt.Application.Features.Outcomes;
using JobHunt.Domain.Features.Outcomes;
using JobHunt.Infrastructure.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The outcomes store and the reads around it (ADR: Outcomes and reasons: the model proposes rows, code admits them): the
/// SQL the store sends, held as text (every write keyed, nothing deleted, the tracker never named, the stage only forward,
/// a pull's times kept, the watermark only forward, and the JSON the store builds matching the paths the SQL reads); the
/// Gmail adapter's calendar part; the read caps of the worklist and the ingest; and a pass run twice that changes nothing.
/// No database, no share and no Gmail are opened (RULE 79).
/// </summary>
public sealed partial class OutcomeStoreTests
{
    private static IEnumerable<(string Name, string Sql)> Statements() =>
        typeof(SqlOutcomeStore).Assembly.GetType("JobHunt.Infrastructure.Features.Outcomes.OutcomeSql", throwOnError: true)!
            .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
            .Select(f => (f.Name, (string)f.GetValue(null)!));

    private static string Sql(string name) => Statements().Single(s => s.Name == name).Sql;

    [Fact]
    public void Every_statement_stays_inside_the_outcomes_tables_and_deletes_nothing()
    {
        Assert.Equal(18, Statements().Count());
        foreach (var (name, sql) in Statements())
        {
            Assert.DoesNotMatch(@"\b(DELETE|TRUNCATE|DROP)\b", sql);
            Assert.DoesNotContain("[jobhunt].[Tracker]", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("TrackerHeader", sql, StringComparison.Ordinal);
            Assert.True(TableRefs().Matches(sql).All(m => Outcome().IsMatch(m.Groups[1].Value)), name + " names a table outside the outcomes pass");
        }
    }

    [Fact]
    public void Every_write_is_keyed_so_a_rerun_adds_nothing()
    {
        Assert.Contains("ON t.[OpportunityKey] = s.[OpportunityKey]", Sql("MergeOpportunities"), StringComparison.Ordinal);
        Assert.Contains("WHERE NOT EXISTS (SELECT 1 FROM [jobhunt].[OpportunityEvent] e WHERE e.[TrackerCount] = s.[TrackerCount])", Sql("InsertEvents"), StringComparison.Ordinal);
        Assert.Contains("r.[OpportunityId] = o.[OpportunityId] AND r.[ReasonTypeId] = t.[ReasonTypeId] AND r.[EvidenceRef] = s.[EvidenceRef]", Sql("InsertReasons"), StringComparison.Ordinal);
        Assert.Contains("g.[BatchId] = @batch AND g.[Line] = s.[Line]", Sql("Stage"), StringComparison.Ordinal);
        Assert.Contains("SET r.[IsPrimary] = 0", Sql("SetPrimaries"), StringComparison.Ordinal);
        Assert.True(Sql("SetPrimaries").IndexOf("SET r.[IsPrimary] = 0", StringComparison.Ordinal) < Sql("SetPrimaries").IndexOf("SET r.[IsPrimary] = 1", StringComparison.Ordinal), "the old primary is cleared before the new one is set, so the filtered index never sees two");
    }

    [Fact]
    public void The_stage_only_moves_forward_a_pull_s_times_are_kept_and_the_watermark_never_goes_back()
    {
        string merge = Sql("MergeOpportunities");
        Assert.Contains("t.[StageId] = CASE WHEN s.[StageId] > t.[StageId] THEN s.[StageId] ELSE t.[StageId] END", merge, StringComparison.Ordinal);
        Assert.Contains("t.[PulledAt] = COALESCE(t.[PulledAt], s.[PulledAt])", merge, StringComparison.Ordinal);
        Assert.Contains("t.[PulledEventAt] = CASE WHEN t.[PulledAt] IS NULL THEN s.[PulledEventAt] ELSE t.[PulledEventAt] END", merge, StringComparison.Ordinal);
        Assert.Contains("CASE WHEN @n > [PlannedThroughCount] THEN @n ELSE [PlannedThroughCount] END", Sql("MoveWatermark"), StringComparison.Ordinal);
        Assert.DoesNotContain("[CompanyKey] = s.", merge, StringComparison.Ordinal);
    }

    [Fact]
    public void The_JSON_the_store_builds_carries_every_path_the_merge_reads()
    {
        var opp = new OpportunityDraft
        {
            Key = "zentrix|req:1", Company = "Zentrix", CompanyKey = "zentrix", FirstContact = new DateOnly(2026, 10, 28), BatchId = "plan-x",
            PulledAt = new DateTimeOffset(2026, 11, 30, 19, 50, 49, TimeSpan.Zero), RoleTitle = new string('r', 250),
        };
        using var json = JsonDocument.Parse(SqlOutcomeStore.OpportunityJson([opp]));
        var element = json.RootElement[0];
        var written = element.EnumerateObject().Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
        var read = JsonPath().Matches(Sql("MergeOpportunities")).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(read.Order(StringComparer.Ordinal), written.Order(StringComparer.Ordinal));
        Assert.Equal(200, element.GetProperty("role").GetString()!.Length);
        Assert.Equal("2026-10-28", element.GetProperty("first").GetString());
        Assert.Equal(1, element.GetProperty("outcome").GetInt32());
        Assert.Equal(JsonValueKind.Null, element.GetProperty("pulled_event_at").ValueKind);
    }

    [Fact]
    public void Gmail_s_calendar_part_is_read_inline_or_named_as_an_attachment()
    {
        string ics = "BEGIN:VCALENDAR\r\nMETHOD:REQUEST\r\nBEGIN:VEVENT\r\nDTSTART:20261201T173000Z\r\nEND:VEVENT\r\nEND:VCALENDAR";
        string data = Convert.ToBase64String(Encoding.UTF8.GetBytes(ics)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        string hello = Convert.ToBase64String(Encoding.UTF8.GetBytes("Hello"));
        using var inline = JsonDocument.Parse("{\"id\":\"1\",\"threadId\":\"1\",\"internalDate\":\"1796068249000\",\"payload\":{\"mimeType\":\"multipart/alternative\","
            + "\"headers\":[{\"name\":\"From\",\"value\":\"Dana Vale <dana@zentrix.example>\"},{\"name\":\"Date\",\"value\":\"Mon, 30 Nov 2026 13:50:49 -0600\"}],"
            + "\"parts\":[{\"mimeType\":\"text/plain\",\"body\":{\"data\":\"" + hello + "\"}},{\"mimeType\":\"text/calendar\",\"body\":{\"data\":\"" + data + "\"}}]}}");
        var message = GmailInbox.Message("1", inline.RootElement);
        Assert.Equal(ics, message.Calendar);
        Assert.Equal("Mon, 30 Nov 2026 13:50:49 -0600", message.DateHeader);
        Assert.Equal("Hello", message.Text.Split('\n')[0].Trim());
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 17, 30, 0, TimeSpan.Zero), MessageText.Calendar(message.Calendar).Start);
        using var attached = JsonDocument.Parse("""{"mimeType":"multipart/mixed","parts":[{"mimeType":"text/plain","body":{"data":"SGk"}},{"mimeType":"application/ics","filename":"invite.ics","body":{"attachmentId":"ANGjdJ9"}}]}""");
        Assert.Equal("", GmailInbox.InlineCalendar(attached.RootElement));
        Assert.Equal("ANGjdJ9", GmailInbox.CalendarAttachment(attached.RootElement));
        using var plain = JsonDocument.Parse("""{"mimeType":"text/plain","body":{"data":"SGk"}}""");
        Assert.Null(GmailInbox.CalendarAttachment(plain.RootElement));
    }

    [Fact]
    public async Task The_worklist_stops_at_its_read_cap_and_leaves_the_rest_marked_for_the_next_call()
    {
        var store = new MemoryOutcomeStore();
        foreach (var (key, count) in new[] { ("a|req:1", 1), ("b|req:2", 2) })
        {
            store.Opportunities[key] = new OpportunityDraft { Key = key, Company = key[..1], CompanyKey = key[..1], FirstContact = new DateOnly(2026, 11, count), BatchId = "x", ModelState = "ask" };
            store.Events[count] = new EventLink(count, key, "application");
        }
        string master = "Count,Person,Company,Communication,Date,Phone/Email,Notes\r\n"
            + "1,Ann Lee,A,Email,11/1/2026,,INBOUND (Gmail msg 1aaaaaaaaaaaaa01 and 1aaaaaaaaaaaaa02)\r\n"
            + "2,Bo Lin,B,Email,11/2/2026,,INBOUND (Gmail msg 1aaaaaaaaaaaaa03 and 1aaaaaaaaaaaaa04)\r\n";
        var share = new MemoryShare().Put(MergePaths.Master, master);
        var mail = new[] { "1aaaaaaaaaaaaa01", "1aaaaaaaaaaaaa02", "1aaaaaaaaaaaaa03", "1aaaaaaaaaaaaa04" }
            .Select(id => new InboxMessage(id, id, "Ann Lee <ann@a.example>", "Re", DateTimeOffset.UnixEpoch, "Let us talk.")).ToArray();
        var inbox = new MemoryOutcomeInbox(mail);
        var pass = new OutcomePass(store, share, inbox, new Fixed(new DateTimeOffset(2026, 11, 30, 22, 0, 0, TimeSpan.Zero)));

        string line = await pass.WorklistAsync(3, CancellationToken.None);

        Assert.EndsWith("opportunities 1 booked 0 rest 1 reads 2 left 1", line, StringComparison.Ordinal);
        Assert.Equal(("asked", "ask"), (store.Opportunities["a|req:1"].ModelState, store.Opportunities["b|req:2"].ModelState));
        Assert.Equal(2, inbox.Reads);
    }

    [Fact]
    public async Task A_second_line_for_one_key_in_one_file_is_refused_and_a_missing_message_refuses_only_its_line()
    {
        var store = new MemoryOutcomeStore();
        store.Opportunities["zentrix|req:1"] = new OpportunityDraft { Key = "zentrix|req:1", Company = "Zentrix", CompanyKey = "zentrix", FirstContact = new DateOnly(2026, 11, 1), BatchId = "x", ModelState = "asked" };
        store.Events[1] = new EventLink(1, "zentrix|req:1", "application");
        var share = new MemoryShare().Put(MergePaths.Master, "Count,Person,Company,Communication,Date,Phone/Email,Notes\r\n1,NA,Zentrix,Greenhouse,11/1/2026,,APPLIED. Greenhouse 1.\r\n");
        var open = new OutcomeLine { Key = "zentrix|req:1", Counts = [1], Stage = "APPLIED", Outcome = "OPEN" }.Json();
        var missing = new OutcomeLine { Key = "zentrix|req:1", Outcome = "PULLED_BY_THEM", Reasons = [new OutcomeLineReason { Code = "ROLE_CANCELED", StatedBy = "Them", Quote = "the role was cancelled today", Evidence = "1fffffffffffff00" }] }.Json();
        share.Put($"{OutcomePaths.Inbox}/a.jsonl", open + "\n" + open + "\n").Put($"{OutcomePaths.Inbox}/b.jsonl", missing + "\n");
        var ingest = new OutcomeIngest(store, share, new MemoryOutcomeInbox(), new Fixed(DateTimeOffset.UnixEpoch));

        string line = await ingest.RunAsync(100, CancellationToken.None);

        Assert.StartsWith("ingest files 2 admitted 1 refused 2 reads 1 left 0", line, StringComparison.Ordinal);
        Assert.Equal("a second line for the same key in one file", store.Staged[("a", 2)].Why);
        Assert.Equal("(c) message 1fffffffffffff00 was not read", store.Staged[("b", 1)].Why);
        Assert.Equal("done", store.Opportunities["zentrix|req:1"].ModelState);
        Assert.Equal("OPEN", store.Opportunities["zentrix|req:1"].OutcomeCode);
        store.Opportunities["zentrix|req:1"].ModelState = "asked";
        share.Put($"{OutcomePaths.Inbox}/d.jsonl", missing + "\n");
        await ingest.RunAsync(100, CancellationToken.None);
        Assert.Equal("refused", store.Staged[("d", 1)].Verdict);
        Assert.Equal("done", store.Opportunities["zentrix|req:1"].ModelState);
    }

    [Fact]
    public void A_plan_run_twice_over_what_it_wrote_changes_nothing()
    {
        string[][] rows =
        [
            ["1", "Application", "Zentrix", "Greenhouse", "9/1/2026", "", "APPLICATION SUBMITTED. Greenhouse 5550001001."],
            ["2", "NA", "Zentrix", "Email", "9/14/2026", "", "REJECTED, generic. (application submitted 9/1, Count 1). No real reason named."],
            ["3", "Lee Park", "Zentrix", "LinkedIn", "9/15/2026", "", "CONNECTION REQUEST SENT. Note about the role."],
        ];
        var first = new OutcomePlanner([], [], [], CompanyHints.None, "one").Plan(rows, 0, 1000, new DateOnly(2026, 11, 30));
        var again = new OutcomePlanner(first.Touched, first.Events, first.Reasons, CompanyHints.None, "two").Plan(rows, 0, 1000, new DateOnly(2026, 11, 30));
        Assert.Equal(2, first.Events.Count);
        Assert.Empty(again.Events);
        Assert.Empty(again.Reasons);
        Assert.Empty(again.Touched);
        Assert.Equal(1, first.Unlinked);
    }

    [Fact]
    public void A_row_reads_its_kind_from_its_opening()
    {
        var inbound = OutcomeRow.Read(["1", "Lee Park", "Zentrix", "Email", "11/1/2026", "", "INBOUND 9:00 AM: a phone screen request for the Staff Engineer role."])!;
        Assert.True(inbound.IsHumanInbound && inbound.HasBookingSign && !inbound.IsApplication);
        var machine = OutcomeRow.Read(["2", "NA", "Zentrix", "Email", "11/1/2026", "", "INBOUND notification from the portal."])!;
        Assert.False(machine.IsHumanInbound);
        var invite = OutcomeRow.Read(["3", "Lee Park", "Zentrix", "LinkedIn", "11/1/2026", "", "CONNECTION REQUEST SENT. Applied 10/30 to the Staff Engineer role."])!;
        Assert.False(invite.IsApplication);
        Assert.Null(OutcomeRow.Read(["Count", "Person", "Company", "Communication", "Date", "Phone/Email", "Notes"]));
        Assert.Null(OutcomeRow.Read(["4", "x"]));
        Assert.Equal("5550001001", OutcomeRow.Read(["5", "NA", "Zentrix", "Email", "11/1/2026", "", "see https://job-boards.greenhouse.io/zentrix/jobs/5550001001 and req 77"])!.ReqId);
        Assert.Equal("JR000487", OutcomeRowText.ReqId("Senior Software Engineer JR-000487, remote"));
        Assert.Equal("REQ025560", OutcomeRowText.ReqId("Portal REQ-025560 - Applied"));
        Assert.Equal("91B090FAE5", OutcomeRowText.ReqId("https://apply.workable.com/zentrix/j/91B090FAE5 ."));
        Assert.Equal([12, 14, 16], OutcomeRowText.BackRefs("REJECTION, generic: applications on file: Counts 12, 14 and 16."));
        Assert.Equal(["1aaaaaaaaaaaaa01"], OutcomeRowText.ThreadIds("msg 1aaaaaaaaaaaaa02, thread 1aaaaaaaaaaaaa01"));
    }

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [GeneratedRegex(@"\[jobhunt\]\.\[(\w+)\]")]
    private static partial Regex TableRefs();

    [GeneratedRegex(@"^(Opportunity|OpportunityEvent|OpportunityReason|OutcomeStaging|OutcomeState|ReasonType|vw_OpportunityLatest|vw_OutcomeStats|vw_OutcomeCoverage)$")]
    private static partial Regex Outcome();

    [GeneratedRegex(@"'\$\.(\w+)'")]
    private static partial Regex JsonPath();
}
