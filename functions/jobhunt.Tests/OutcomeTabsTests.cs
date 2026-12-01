using System.Reflection;
using JobHunt.Application.Features.Outcomes;
using JobHunt.Domain.Features.Outcomes;
using JobHunt.Infrastructure.Features.Outcomes;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The Sheet tabs and the stats file (ADR: Outcomes and reasons: the model proposes rows, code admits them): the port is
/// three methods and its adapter writes three named tabs and refuses every other, Sheet1 first; the tabs are drawn from
/// the views with Central times; the headline counts only High and Medium pulls inside the six months; a refresh writes
/// only what changed, reads each tab back after writing it, and keeps the old hash on a mismatch so the next pass retries;
/// and the sweep places a cancel notice by its row, its company or not at all. Fakes and invented names only.
/// </summary>
public sealed class OutcomeTabsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 22, 0, 0, TimeSpan.Zero);

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static OpportunityView Pull(string company, int lead, string confidence, DateTimeOffset pulled, string reason = "FILLED_INTERNAL") => new()
    {
        Company = company, Role = "Staff Engineer", FirstContact = new DateOnly(2026, 10, 1), Stage = "Recruiter screen booked", OutcomeCode = "PULLED_BY_THEM",
        Outcome = "Pulled by them", ClosedAt = pulled, ReasonCode = reason, ReasonCategory = "Them", Quote = "filled this role now internally", Evidence = "gmail 1aaaaaaaaaaaaaa4",
        Confidence = confidence, PulledAt = pulled, BookedCall = pulled.AddMinutes(lead), LeadMinutes = lead, PulledAfterBooking = true, LastMinute = lead <= LeadTime.LastMinuteMinutes, Counts = "20 21 25",
    };

    private static OutcomeReport Report() => new(
        [
            Pull("Zentrix", 1300, "High", new DateTimeOffset(2026, 11, 30, 19, 50, 49, TimeSpan.Zero)),
            Pull("Ostrava", 73, "Medium", new DateTimeOffset(2026, 10, 20, 14, 47, 0, TimeSpan.Zero), "FILLED_EXTERNAL"),
            Pull("Quillmark", 6000, "High", new DateTimeOffset(2026, 9, 2, 15, 0, 0, TimeSpan.Zero)),
            Pull("Tallowby", 600, "Low", new DateTimeOffset(2026, 9, 3, 15, 0, 0, TimeSpan.Zero)),
            Pull("Nordhaven", 300, "High", new DateTimeOffset(2026, 5, 20, 15, 0, 0, TimeSpan.Zero)),
            new OpportunityView { Company = "Brindle Labs", FirstContact = new DateOnly(2026, 11, 2), Stage = "Applied", OutcomeCode = "OPEN", Outcome = "Open" },
        ],
        [new ReasonView("Zentrix", "Staff Engineer", "FILLED_INTERNAL", "Them", "Them", "filled this role now internally", "gmail", "1aaaaaaaaaaaaaa4", true, "High", Now)],
        [new StatsView(new DateOnly(2026, 11, 1), "PULLED_BY_THEM", "RECRUITER_SCREEN_BOOKED", "Them", "FILLED_INTERNAL", 1, 1, 1)],
        [("linked", 1774), ("not linked: cold outreach", 1500)], 4041, null, null);

    [Fact]
    public void The_port_is_three_methods_and_the_adapter_writes_three_tabs_and_refuses_every_other()
    {
        Assert.Equal(["EnsureAsync", "ReadAsync", "ReplaceAsync"], typeof(IOutcomeTabs).GetMethods().Select(m => m.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["Opportunities", "Reasons", "Stats"], OutcomeTabs.Names);
        foreach (string tab in OutcomeTabs.Names)
        {
            GoogleOutcomeTabs.Allowed(tab);
        }
        foreach (string tab in new[] { "Sheet1", "Sheet2", "Sheet4", "Moved Out", "stats", "" })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => GoogleOutcomeTabs.Allowed(tab));
        }
        Assert.Equal("'Stats'!A:Z", GoogleOutcomeTabs.Range("Stats"));
        Assert.DoesNotContain(typeof(ISheetGrid).GetMethods(), m => m.Name.Contains("Replace", StringComparison.Ordinal) || m.Name.Contains("Ensure", StringComparison.Ordinal));
        Assert.DoesNotContain(typeof(GoogleOutcomeTabs).GetFields(BindingFlags.NonPublic | BindingFlags.Static).Select(f => f.GetValue(null)?.ToString() ?? ""), v => v.Contains("Sheet1", StringComparison.Ordinal));
    }

    [Fact]
    public void The_headline_counts_High_and_Medium_pulls_inside_six_months()
    {
        var today = new DateOnly(2026, 11, 30);
        Assert.Equal((new DateOnly(2026, 6, 1), today), OutcomeTabs.Window(today));
        Assert.Equal("Last-minute pulls in 6 months: 2 (all pulls after a booked call: 3). Top reason: FILLED_INTERNAL (2).", OutcomeTabs.Headline(Report(), today));
        var two = Report() with { Opportunities = [.. Report().Opportunities.Where(o => o.Company is "Zentrix" or "Ostrava")] };
        Assert.Equal("FILLED_EXTERNAL (1) among pulls after a booked call; FILLED_EXTERNAL (1) among all pulls by them", OutcomeTabs.TopReason(two, today));
    }

    [Fact]
    public void The_tabs_are_drawn_from_the_views_with_Central_times_newest_first()
    {
        var opportunities = OutcomeTabs.Opportunities(Report());
        Assert.Equal(OutcomeTabs.OpportunityHeader, opportunities[0]);
        Assert.Equal("Brindle Labs", opportunities[1][0]);
        var zentrix = opportunities.Single(r => r[0] == "Zentrix");
        Assert.Equal(["2026-11-30 13:50", "2026-12-01 11:30", "21.7", "under 24 h", "yes", "20 21 25"], new[] { zentrix[14], zentrix[13], zentrix[15], zentrix[16], zentrix[17], zentrix[18] });
        var reasons = OutcomeTabs.Reasons(Report());
        Assert.Equal(OutcomeTabs.ReasonHeader, reasons[0]);
        Assert.Equal(["Zentrix", "Staff Engineer", "FILLED_INTERNAL", "Them", "Them", "filled this role now internally", "gmail", "1aaaaaaaaaaaaaa4", "yes", "High", "2026-11-30 16:00"], reasons[1]);
        var stats = OutcomeTabs.Stats(Report(), Now);
        Assert.Equal("Refreshed 2026-11-30 16:00 Central, through tracker Count 4041", stats[0][0]);
        Assert.Contains(stats, r => r.Count == 2 && r[0] == "Held out at Low confidence" && r[1] == "1");
        Assert.Contains(stats, r => r.Count == 2 && r[0] == "linked" && r[1] == "1774");
        string file = OutcomeTabs.StatsFile(Report(), Now);
        Assert.StartsWith("> RULES FIRST", file, StringComparison.Ordinal);
        Assert.Contains("\nLast-minute pulls in 6 months: 2 (all pulls after a booked call: 3). Top reason: FILLED_INTERNAL (2).\n", file, StringComparison.Ordinal);
        Assert.Contains("| Ostrava | Staff Engineer | Recruiter screen booked | 2026-10-20 09:47 | 2026-10-20 11:00 | 1.2 | under 24 h | yes |", file, StringComparison.Ordinal);
        Assert.DoesNotContain("\u2014", file, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refresh_writes_what_changed_reads_it_back_and_then_rests()
    {
        var store = new MemoryOutcomeStore { Report = Report() };
        var share = new MemoryShare();
        var tabs = new MemoryOutcomeTabs();
        var refresh = new OutcomeRefresh(store, share, tabs, new Clock(Now));

        string first = await refresh.RunAsync(CancellationToken.None);
        Assert.StartsWith("refresh tabs written stats written opportunities 6 reasons 1", first, StringComparison.Ordinal);
        Assert.Equal(["ensure Opportunities", "replace Opportunities", "read Opportunities", "ensure Reasons", "replace Reasons", "read Reasons", "ensure Stats", "replace Stats", "read Stats"], tabs.Calls);
        Assert.StartsWith("> RULES FIRST", share.Text(OutcomePaths.Stats), StringComparison.Ordinal);
        Assert.Single(store.Hashes);

        var later = new OutcomeRefresh(store, share, tabs, new Clock(Now.AddHours(1)));
        Assert.StartsWith("unchanged refresh tabs unchanged stats unchanged", await later.RunAsync(CancellationToken.None), StringComparison.Ordinal);
        Assert.Equal(9, tabs.Calls.Count);
        Assert.Single(store.Hashes);
    }

    [Fact]
    public async Task A_tab_that_reads_back_different_keeps_the_old_hash_and_says_mismatch()
    {
        var store = new MemoryOutcomeStore { Report = Report() };
        var tabs = new MemoryOutcomeTabs { CorruptNextRead = "Reasons" };
        string line = await new OutcomeRefresh(store, new MemoryShare(), tabs, new Clock(Now)).RunAsync(CancellationToken.None);
        Assert.StartsWith("blocked: mismatch refresh tabs mismatch stats written", line, StringComparison.Ordinal);
        Assert.Null(store.Report.SheetHash);
        Assert.NotNull(store.Report.StatsHash);
        Assert.DoesNotContain("replace Stats", tabs.Calls);
    }

    [Fact]
    public async Task With_the_Sheet_off_only_the_stats_file_is_kept()
    {
        var store = new MemoryOutcomeStore { Report = Report() };
        var share = new MemoryShare();
        string line = await new OutcomeRefresh(store, share, null, new Clock(Now)).RunAsync(CancellationToken.None);
        Assert.StartsWith("refresh tabs off stats written", line, StringComparison.Ordinal);
        Assert.Null(store.Report.SheetHash);
        Assert.True(share.Files.ContainsKey(OutcomePaths.Stats));
        Assert.False(OutcomesTimer.SheetOn("shadow"));
        Assert.True(OutcomesTimer.SheetOn(" on"));
        Assert.True(OutcomesTimer.RefreshDue(quiet: false, Now));
        Assert.False(OutcomesTimer.RefreshDue(quiet: true, Now));
        Assert.True(OutcomesTimer.RefreshDue(quiet: true, new DateTimeOffset(2026, 12, 1, 6, 33, 0, TimeSpan.Zero)));
        Assert.False(OutcomesTimer.RefreshDue(quiet: true, new DateTimeOffset(2026, 12, 1, 7, 33, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void A_grid_reads_back_trimmed_the_way_the_Sheet_hands_it_back()
    {
        var trimmed = OutcomeTabs.Trimmed([["a", "", ""], [], ["b", "c"], ["", ""], []]);
        Assert.Equal([["a"], [], ["b", "c"]], trimmed);
        Assert.Equal(OutcomeTabs.Hash([["a", "b"]]), OutcomeTabs.Hash([["a", "b"]]));
        Assert.NotEqual(OutcomeTabs.Hash([["a", "b"]]), OutcomeTabs.Hash([["ab"]]));
        Assert.Equal(64, OutcomeTabs.Hash([]).Length);
    }

    [Fact]
    public async Task The_sweep_places_a_cancel_by_its_row_by_its_company_or_not_at_all()
    {
        var store = new MemoryOutcomeStore();
        store.Opportunities["zentrix|req:1"] = new OpportunityDraft { Key = "zentrix|req:1", Company = "Zentrix", CompanyKey = "zentrix", FirstContact = new DateOnly(2026, 11, 1), BatchId = "x" };
        store.Opportunities["ostrava|req:2"] = new OpportunityDraft { Key = "ostrava|req:2", Company = "Ostrava", CompanyKey = "ostrava", FirstContact = new DateOnly(2026, 11, 1), BatchId = "x" };
        store.Events[25] = new EventLink(25, "zentrix|req:1", "requisition");
        var share = new MemoryShare().Put(MergePaths.Master, "Count,Person,Company,Communication,Date,Phone/Email,Notes\r\n25,Dana Vale,Zentrix,Email,11/30/2026,,Email received (Gmail msg 1aaaaaaaaaaaab10)\r\n");
        var inbox = new MemoryOutcomeInbox(
            new InboxMessage("1aaaaaaaaaaaab10", "1aaaaaaaaaaaab10", "Dana Vale <dana@zentrix.example>", "Canceled: Recruiter screen", Now, "") { Calendar = "METHOD:CANCEL\nBEGIN:VEVENT\nDTSTART:20261201T173000Z\nEND:VEVENT" },
            new InboxMessage("1aaaaaaaaaaaab11", "1aaaaaaaaaaaab11", "Lia Moss <lia@ostrava.example>", "Cancelled: Ostrava phone screen", Now, ""),
            new InboxMessage("1aaaaaaaaaaaab12", "1aaaaaaaaaaaab12", "Bo Lin <bo@nowhere.example>", "Canceled: Coffee", Now, ""));

        string line = await new OutcomeSweep(store, share, inbox, new Clock(Now)).RunAsync(new DateTimeOffset(2026, 6, 1, 5, 0, 0, TimeSpan.Zero), 100, CancellationToken.None);

        Assert.StartsWith("sweep found 3 read 3 linked 1 company 1 unmatched 1", line, StringComparison.Ordinal);
        string tsv = share.Text(OutcomeSweep.File);
        Assert.Contains("1aaaaaaaaaaaab10\t2026-11-30 16:00\tdana@zentrix.example\tCanceled: Recruiter screen\t2026-12-01 11:30\tCANCEL\tlinked\tzentrix|req:1", tsv, StringComparison.Ordinal);
        Assert.Contains("\tcompany\tostrava|req:2\n", tsv, StringComparison.Ordinal);
        Assert.Contains("\tunmatched\t\n", tsv, StringComparison.Ordinal);
        Assert.Equal(new DateTimeOffset(2026, 6, 1, 5, 0, 0, TimeSpan.Zero), OutcomesRun.Since(null));
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 5, 0, 0, TimeSpan.Zero), OutcomesRun.Since("2026-07-01"));
    }
}

/// <summary>
/// The Google adapter of the outcome tabs over a fake HTTP handler (RULE 79: no request leaves the test): a missing tab is
/// added at the end and an existing one left alone, a replace clears the tab and writes from A1 as raw text, a read hands
/// the cells back, and a refused name sends no request at all.
/// </summary>
public sealed class GoogleOutcomeTabsTests
{
    private sealed class Recorder(params string[] tabs) : HttpMessageHandler, IHttpClientFactory
    {
        public List<string> Requests { get; } = [];

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string url = Uri.UnescapeDataString(request.RequestUri!.ToString());
            string body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            Requests.Add($"{request.Method} {url} {body}".Trim());
            string answer = url.Contains("oauth2", StringComparison.Ordinal) ? """{"access_token":"t"}"""
                : url.Contains("?fields=", StringComparison.Ordinal) ? "{\"sheets\":[" + string.Join(',', tabs.Select((t, i) => $"{{\"properties\":{{\"title\":\"{t}\",\"index\":{i}}}}}")) + "]}"
                : request.Method == HttpMethod.Get ? """{"values":[["Company","Agency"],["Zentrix"],[]]}"""
                : "{}";
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(answer) };
        }
    }

    private static GoogleOutcomeTabs Tabs(Recorder recorder) => new(recorder, new GoogleCredentials("id", "secret", "refresh"), "sheet-1");

    [Fact]
    public async Task A_missing_tab_is_added_after_the_last_and_an_existing_one_is_left()
    {
        var recorder = new Recorder("Sheet1", "Sheet4", "Moved Out", "Sheet2");
        await Tabs(recorder).EnsureAsync("Stats", CancellationToken.None);
        Assert.Contains(recorder.Requests, r => r.StartsWith("POST https://sheets.googleapis.com/v4/spreadsheets/sheet-1:batchUpdate", StringComparison.Ordinal)
            && r.Contains("\"title\":\"Stats\",\"index\":4", StringComparison.Ordinal));
        var again = new Recorder("Sheet1", "Stats");
        await Tabs(again).EnsureAsync("Stats", CancellationToken.None);
        Assert.DoesNotContain(again.Requests, r => r.Contains("batchUpdate", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_replace_clears_the_tab_and_writes_raw_from_A1_and_a_read_hands_the_cells_back()
    {
        var recorder = new Recorder("Sheet1", "Opportunities");
        await Tabs(recorder).ReplaceAsync("Opportunities", [["Company", "Agency"], ["Zentrix", ""]], CancellationToken.None);
        Assert.Contains(recorder.Requests, r => r.StartsWith("POST https://sheets.googleapis.com/v4/spreadsheets/sheet-1/values/'Opportunities'!A:Z:clear", StringComparison.Ordinal));
        Assert.Contains(recorder.Requests, r => r.StartsWith("PUT https://sheets.googleapis.com/v4/spreadsheets/sheet-1/values/'Opportunities'!A1?valueInputOption=RAW", StringComparison.Ordinal)
            && r.Contains("\"values\":[[\"Company\",\"Agency\"],[\"Zentrix\",\"\"]]", StringComparison.Ordinal));
        var cells = await Tabs(recorder).ReadAsync("Opportunities", CancellationToken.None);
        Assert.Equal([["Company", "Agency"], ["Zentrix"], []], cells);
        Assert.DoesNotContain(recorder.Requests, r => r.Contains("Sheet1!", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_refused_name_sends_no_request()
    {
        var recorder = new Recorder("Sheet1");
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Tabs(recorder).ReplaceAsync("Sheet1", [["x"]], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Tabs(recorder).EnsureAsync("Moved Out", CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Tabs(recorder).ReadAsync("Sheet2", CancellationToken.None));
        Assert.Empty(recorder.Requests);
    }
}

/// <summary>
/// The stats file and the headline at their edges (ADR: Outcomes and reasons: the model proposes rows, code admits them):
/// a window that crosses a year, a headline with no pull at all, ties broken by code, a quote holding a bar kept out of
/// the table's columns, the file's four tables, and the report SQL reading the views and writing only the state row.
/// </summary>
public sealed class OutcomeStatsFileTests
{
    private static readonly DateTimeOffset Now = new(2027, 2, 10, 15, 0, 0, TimeSpan.Zero);

    private static OpportunityView Pull(string company, string reason, string quote, DateTimeOffset at, int lead) => new()
    {
        Company = company, FirstContact = new DateOnly(2026, 12, 1), Stage = "Recruiter screen booked", OutcomeCode = "PULLED_BY_THEM", Outcome = "Pulled by them",
        ReasonCode = reason, Quote = quote, Confidence = "High", PulledAt = at, BookedCall = at.AddMinutes(lead), LeadMinutes = lead, PulledAfterBooking = true,
        LastMinute = lead <= LeadTime.LastMinuteMinutes, Evidence = "gmail 1aaaaaaaaaaaaac1",
    };

    [Fact]
    public void The_window_crosses_a_year_and_an_empty_report_says_none()
    {
        Assert.Equal((new DateOnly(2026, 9, 1), new DateOnly(2027, 2, 10)), OutcomeTabs.Window(new DateOnly(2027, 2, 10)));
        var empty = new OutcomeReport([], [], [], [], 0, null, null);
        Assert.Equal("Last-minute pulls in 6 months: 0 (all pulls after a booked call: 0). Top reason: none among pulls after a booked call; none among all pulls by them.", OutcomeTabs.Headline(empty, new DateOnly(2027, 2, 10)));
    }

    [Fact]
    public void A_tie_is_broken_by_the_code_and_three_pulls_name_one_top_reason()
    {
        var report = new OutcomeReport(
        [
            Pull("Zentrix", "ROLE_CANCELED", "the role is closed", new DateTimeOffset(2027, 1, 5, 15, 0, 0, TimeSpan.Zero), 600),
            Pull("Ostrava", "FILLED_EXTERNAL", "we filled it", new DateTimeOffset(2026, 12, 5, 15, 0, 0, TimeSpan.Zero), 9000),
            Pull("Quillmark", "ROLE_CANCELED", "a | b closed", new DateTimeOffset(2026, 10, 5, 15, 0, 0, TimeSpan.Zero), 100),
            Pull("Tallowby", "FILLED_EXTERNAL", "another candidate", new DateTimeOffset(2026, 8, 5, 15, 0, 0, TimeSpan.Zero), 100),
        ], [], [], [], 7, null, null);
        Assert.Equal("ROLE_CANCELED (2)", OutcomeTabs.TopReason(report, new DateOnly(2027, 2, 10)));
        var tied = report with { Opportunities = [.. report.Opportunities.Take(2)] };
        Assert.Equal("FILLED_EXTERNAL (1) among pulls after a booked call; FILLED_EXTERNAL (1) among all pulls by them", OutcomeTabs.TopReason(tied, new DateOnly(2027, 2, 10)));
    }

    [Fact]
    public void The_stats_file_holds_four_tables_and_keeps_a_bar_out_of_its_columns()
    {
        var report = new OutcomeReport(
            [Pull("Quillmark", "ROLE_CANCELED", "a | b closed", new DateTimeOffset(2026, 10, 5, 15, 0, 0, TimeSpan.Zero), 100)],
            [], [new StatsView(new DateOnly(2026, 10, 1), "PULLED_BY_THEM", "RECRUITER_SCREEN_BOOKED", "Them", "ROLE_CANCELED", 1, 1, 1)], [("linked", 3)], 7, null, null);
        string file = OutcomeTabs.StatsFile(report, Now);
        Assert.Equal(4, file.Split('\n').Count(l => l.StartsWith("| --- |", StringComparison.Ordinal) || l.StartsWith("| --- | --- |", StringComparison.Ordinal) || l == "| --- |"));
        Assert.Contains("a / b closed", file, StringComparison.Ordinal);
        Assert.Contains("| 2026-10 | PULLED_BY_THEM | RECRUITER_SCREEN_BOOKED | Them | ROLE_CANCELED | 1 | 1 | 1 |", file, StringComparison.Ordinal);
        Assert.Contains("| linked | 3 |", file, StringComparison.Ordinal);
        Assert.Contains("Refreshed 2027-02-10 09:00 Central, through tracker Count 7.", file, StringComparison.Ordinal);
        Assert.Equal(4, file.Split('\n').Count(l => l.Length > 0 && l.Replace(" ", "", StringComparison.Ordinal).Trim('|').Split('|').All(c => c == "---")));
    }

    [Fact]
    public void The_report_reads_the_views_and_writes_only_the_state_row()
    {
        var sql = typeof(SqlOutcomeStore).Assembly.GetType("JobHunt.Infrastructure.Features.Outcomes.OutcomeSql", throwOnError: true)!
            .GetFields(BindingFlags.Public | BindingFlags.Static).ToDictionary(f => f.Name, f => (string)f.GetValue(null)!);
        Assert.Contains("FROM [jobhunt].[vw_OpportunityLatest] l", sql["ReportOpportunities"], StringComparison.Ordinal);
        Assert.Contains("FROM [jobhunt].[vw_OutcomeStats] s", sql["ReportStats"], StringComparison.Ordinal);
        Assert.Contains("FROM [jobhunt].[vw_OutcomeCoverage] c", sql["ReportCoverage"], StringComparison.Ordinal);
        Assert.Equal("UPDATE [jobhunt].[OutcomeState] SET [SheetHash] = @sheet, [StatsHash] = @stats, [LastPassAt] = @at WHERE [Id] = 1;", sql["SaveHashes"]);
        Assert.All(new[] { "ReportOpportunities", "ReportReasons", "ReportStats", "ReportCoverage", "ReportState" }, name => Assert.StartsWith("SELECT", sql[name].TrimStart(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_quote_in_a_moved_out_row_still_counts_when_the_row_is_linked()
    {
        var store = new MemoryOutcomeStore();
        store.Opportunities["ostrava|req:9"] = new OpportunityDraft { Key = "ostrava|req:9", Company = "Ostrava", CompanyKey = "ostrava", FirstContact = new DateOnly(2026, 9, 1), BatchId = "x", ModelState = "asked" };
        store.Events[5] = new EventLink(5, "ostrava|req:9", "application");
        store.Events[6] = new EventLink(6, "ostrava|req:9", "backref");
        var share = new MemoryShare()
            .Put(MergePaths.Master, "Count,Person,Company,Communication,Date,Phone/Email,Notes\r\n5,NA,Ostrava,Ashby,9/1/2026,,APPLIED 9/1. Ashby 0a1b2c3d-1111-2222-3333-444455559999.\r\n")
            .Put(MergePaths.MovedOut, MergePaths.MovedOutHeader + "\r\n6,Lia Moss,Ostrava,LinkedIn,9/20/2026,,\"LinkedIn reply 2:10 PM CST: 'the headcount was frozen this week, sorry' [MOVED:x]\"\r\n");
        var line = new OutcomeLine { Key = "ostrava|req:9", Counts = [5, 6], Outcome = "PULLED_BY_THEM", Reasons = [new OutcomeLineReason { Code = "HEADCOUNT_FROZEN", StatedBy = "Them", Quote = "the headcount was frozen this week", Evidence = "6" }] };
        share.Put($"{OutcomePaths.Inbox}/c.jsonl", line.Json() + "\n");

        string result = await new OutcomeIngest(store, share, new MemoryOutcomeInbox(), TimeProvider.System).RunAsync(100, CancellationToken.None);

        Assert.StartsWith("ingest files 1 admitted 1 refused 0", result, StringComparison.Ordinal);
        var opp = store.Opportunities["ostrava|req:9"];
        Assert.Equal(("PULLED_BY_THEM", (DateTimeOffset?)new DateTimeOffset(2026, 9, 20, 19, 10, 0, TimeSpan.Zero), (DateTimeOffset?)null), (opp.OutcomeCode, opp.PulledAt, opp.PulledEventAt));
        Assert.Equal(("tracker", "Medium"), (store.Primaries[opp.Key].EvidenceKind, store.Primaries[opp.Key].Confidence));
    }
}

/// <summary>
/// The files the model reads and writes keep their shape (ADR: Outcomes and reasons: the model proposes rows, code admits
/// them): a worklist message serialises in snake case, a model's line survives a round trip with every field, and an
/// empty master plans nothing and says it caught up.
/// </summary>
public sealed class OutcomeFileShapeTests
{
    [Fact]
    public void A_worklist_message_is_written_in_snake_case()
    {
        string json = System.Text.Json.JsonSerializer.Serialize(new WorklistMessage("1aaaaaaaaaaaaad1", "dana@zentrix.example", "2026-11-30T13:50:49-06:00", "Re: call", "We filled it.", "2026-12-01T11:30:00-06:00", "CANCEL"), OutcomeShare.Json);
        Assert.Equal("{\"id\":\"1aaaaaaaaaaaaad1\",\"from\":\"dana@zentrix.example\",\"date\":\"2026-11-30T13:50:49-06:00\",\"subject\":\"Re: call\",\"text\":\"We filled it.\",\"calendar_start\":\"2026-12-01T11:30:00-06:00\",\"calendar_method\":\"CANCEL\"}", json);
    }

    [Fact]
    public void A_model_s_line_survives_a_round_trip_with_every_field()
    {
        var line = new OutcomeLine
        {
            Key = "zentrix|req:1", Company = "Zentrix", Agency = "Brightpath Staffing", Role = "Staff Engineer", Req = "1", Counts = [1, 2], Stage = "FINAL_ROUND",
            Outcome = "PULLED_BY_THEM", BookedEvidence = "2", PullEvidence = "1aaaaaaaaaaaaad2", SecondPass = "unsure",
            Reasons = [new OutcomeLineReason { Code = "HEADCOUNT_FROZEN", StatedBy = "Them", Quote = "the headcount is on hold", Evidence = "1aaaaaaaaaaaaad2" }],
        };
        var back = OutcomeLine.Parse(line.Json()).Line!;
        Assert.Equal((line.Key, line.Company, line.Agency, line.Role, line.Req, line.Stage, line.Outcome, line.BookedEvidence, line.PullEvidence, line.SecondPass),
            (back.Key, back.Company, back.Agency, back.Role, back.Req, back.Stage, back.Outcome, back.BookedEvidence, back.PullEvidence, back.SecondPass));
        Assert.Equal(line.Counts, back.Counts);
        Assert.Equal(line.Reasons.Single(), back.Reasons.Single());
        Assert.Contains("\"booked_evidence\":\"2\"", line.Json(), StringComparison.Ordinal);
        Assert.Contains("\"stated_by\":\"Them\"", line.Json(), StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_master_plans_nothing_and_says_it_caught_up()
    {
        var plan = new OutcomePlanner([], [], [], CompanyHints.None, "empty").Plan([], 0, 1000, new DateOnly(2026, 11, 30));
        Assert.True(plan.CaughtUp);
        Assert.Equal((0, 0, 0), (plan.Read, plan.PlannedThrough, plan.Unlinked));
        Assert.Equal("read 0 through 0 linked 0 () unlinked 0 opportunities 0 new 0 reasons 0 ask 0 merges 0", plan.Line());
        var header = new OutcomePlanner([], [], [], CompanyHints.None, "header").Plan([["Count", "Person", "Company", "Communication", "Date", "Phone/Email", "Notes"]], 0, 1000, new DateOnly(2026, 11, 30));
        Assert.Equal(0, header.Read);
    }

    [Fact]
    public void Every_code_is_found_by_its_name_and_no_other()
    {
        Assert.All(OutcomeCodes.Stages, s => Assert.Equal(s, OutcomeCodes.Stage(s.Code)));
        Assert.All(OutcomeCodes.Outcomes, o => Assert.Equal(o, OutcomeCodes.Outcome(o.Code)));
        Assert.All(OutcomeCodes.Reasons, r => Assert.Equal(r, OutcomeCodes.Reason(r.Code)));
        Assert.Null(OutcomeCodes.Reason("filled_internal"));
        Assert.Null(OutcomeCodes.Stage((string?)null));
        Assert.Equal(["STEVE_WITHDREW"], OutcomeCodes.Reasons.Where(r => r.Category == "Steve").Select(r => r.Code));
        Assert.Equal(["OTHER_STATED"], OutcomeCodes.Reasons.Where(r => r.Category == "Any").Select(r => r.Code));
        Assert.Equal(["outcomes/worklist", "outcomes/inbox", "outcomes/merged", "outcomes/rejected"], new[] { OutcomePaths.Worklist, OutcomePaths.Inbox, OutcomePaths.Merged, OutcomePaths.Rejected });
        Assert.StartsWith(OutcomePaths.Folder + "/", OutcomePaths.Stats, StringComparison.Ordinal);
    }
}

/// <summary>Every bucket edge the view writes, held against the Domain's buckets one minute at a time (ADR: Outcomes and reasons: the model proposes rows, code admits them).</summary>
public sealed class OutcomeBucketTests
{
    [Theory]
    [InlineData(-1, "after the call time", true)]
    [InlineData(0, "under 24 h", true)]
    [InlineData(1439, "under 24 h", true)]
    [InlineData(1440, "24 to 72 h", true)]
    [InlineData(4320, "24 to 72 h", true)]
    [InlineData(4321, "3 to 7 days", false)]
    [InlineData(10080, "3 to 7 days", false)]
    [InlineData(10081, "over 7 days", false)]
    public void Each_edge_falls_in_one_bucket(int minutes, string bucket, bool lastMinute)
    {
        Assert.Equal(bucket, LeadTime.Bucket(minutes));
        Assert.Equal(lastMinute, LeadTime.IsLastMinute(minutes));
        Assert.Equal(Math.Round(minutes / 60.0m, 1), LeadTime.Hours(minutes));
    }
}
