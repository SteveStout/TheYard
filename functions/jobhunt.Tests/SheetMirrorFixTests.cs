using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// A fix-&lt;Count&gt; file merged after the Sheet mirror placed its row reaches the Sheet: the mirror reads merge.log's
/// FIXED lines it has not read, rewrites columns B to G of each fixed row the Sheet holds from the master and reads them
/// back, writes nothing when the row's Person or Company is not the master's, and holds every rewrite while the Sheet has
/// drifted elsewhere. Every row here is made up; the grids are in memory and the share is a throwaway folder (RULE 79).
/// </summary>
public sealed class SheetMirrorFixTests
{
    private static readonly DateTimeOffset Pass = new(2026, 12, 7, 6, 22, 0, TimeSpan.Zero);

    private static string[] Row(int count, string person = "Ann Example", string company = "Acme", string comm = "Email", string notes = "read 00:2x CST 12/7") =>
        [count.ToString(CultureInfo.InvariantCulture), person, company, comm, "12/7/2026", "ann@acme.example", notes];

    private static List<IReadOnlyList<string>> Grid(params string[][] rows)
    {
        var grid = new List<IReadOnlyList<string>> { new[] { "Count", "Person", "Company", "Communication", "Date", "Phone/Email", "Notes" } };
        for (int i = 0; i < rows.Length; i++)
        {
            grid.Add([(i + 1).ToString(CultureInfo.InvariantCulture), .. rows[i][1..]]);
        }
        return grid;
    }

    private static string Csv(params string[][] rows) => string.Join("\r\n", rows.Select(TrackerCsvText.Line)) + "\r\n";

    private const string Merged = "2026-12-07 00:06:03 MERGED tracker-inbox/day21-3668.csv -> Count 2\r\n";

    private static string FixedLine(int count, string at = "00:08:03") =>
        $"2026-12-07 {at} FIXED Count {count} in place from fix-{count}-bookkeeping1207-0000-readtime.csv; master now 2732446 B\r\n";

    /// <summary>A share whose merge.log holds <paramref name="before"/> already read and <paramref name="after"/> not yet read.</summary>
    private static Scratch Share(string[][] master, string before, string after)
    {
        var scratch = new Scratch();
        scratch.Master(Csv(master));
        scratch.Write(MergePaths.Log, before + after);
        scratch.Write(SheetFixLog.Cursor, Encoding.UTF8.GetByteCount(before).ToString(CultureInfo.InvariantCulture));
        return scratch;
    }

    private static string Kept(Scratch scratch) => File.ReadAllText(Path.Combine(scratch.Root, "sheet-mirror", "fixes-read.txt"));

    [Fact]
    public async Task A_fix_merged_after_its_row_was_placed_rewrites_that_row_alone_from_the_master_and_reads_it_back()
    {
        string[] fixedRow = Row(2, "Bo Example", notes: "read 00:04 CST 12/7 [FIX:fix-2-bookkeeping1207-0000-readtime]");
        using var scratch = Share([Row(1), fixedRow, Row(3, "Cy Example"), Row(4, "Di Example")], Merged, FixedLine(2));
        var grid = new RecordingGrid(Grid(Row(1), Row(2, "Bo Example"), Row(3, "Cy Example")));
        string line = await new SheetMirror(scratch.Store, grid, new FixedTime(Pass)).RunAsync(SheetMode.On, CancellationToken.None);

        Assert.Equal([3], grid.Rewritten.Select(r => r.SheetRow));
        Assert.Equal(fixedRow.Skip(1), grid.Rows[2].Skip(1));
        Assert.Equal(Grid(Row(1))[1], grid.Rows[1]);
        Assert.Equal(Grid(Row(1), Row(2), Row(3, "Cy Example"))[3], grid.Rows[3]);
        Assert.Contains("add 1 (Counts 4 to 4) | VERIFIED 4 rows", line, StringComparison.Ordinal);
        Assert.EndsWith("REWROTE 1 fixed (Counts 2), B to G read back cell for cell", line, StringComparison.Ordinal);
        Assert.Equal(("success", null), SheetMirrorTimer.Outcome(line, SheetMode.On));
        Assert.Equal(Encoding.UTF8.GetByteCount(Merged + FixedLine(2)).ToString(CultureInfo.InvariantCulture), Kept(scratch));
    }

    [Fact]
    public async Task A_fixed_row_whose_person_or_company_is_not_the_master_s_is_a_mismatch_and_nothing_is_written()
    {
        using var scratch = Share([Row(1), Row(2, "Bo Example", notes: "fixed"), Row(3, "Cy Example", "Other Co", notes: "fixed")], Merged, FixedLine(2) + FixedLine(3, "00:08:05"));
        var grid = new RecordingGrid(Grid(Row(1), Row(2, "Someone Else"), Row(3, "Cy Example", "Acme")));
        string line = await new SheetMirror(scratch.Store, grid, new FixedTime(Pass)).RunAsync(SheetMode.On, CancellationToken.None);

        Assert.Empty(grid.Rewritten);
        Assert.Contains("MISMATCH: fixed Count 2 is at Sheet display 2, which holds Someone Else at Acme where the master holds Bo Example at Acme", line, StringComparison.Ordinal);
        Assert.Contains("MISMATCH: fixed Count 3 is at Sheet display 3", line, StringComparison.Ordinal);
        Assert.Equal(("blocked", "mismatch"), SheetMirrorTimer.Outcome(line, SheetMode.On));
    }

    [Fact]
    public async Task A_fix_to_a_placed_row_s_communication_is_rewritten_and_the_append_goes_on_behind_it()
    {
        // Before this, a fix in Communication or Date left the Sheet's old cell there and stopped every later append as drift.
        using var scratch = Share([Row(1), Row(2, comm: "LinkedIn"), Row(3, "Cy Example")], Merged, FixedLine(2));
        var grid = new RecordingGrid(Grid(Row(1), Row(2, comm: "Email")));
        string line = await new SheetMirror(scratch.Store, grid, new FixedTime(Pass)).RunAsync(SheetMode.On, CancellationToken.None);

        Assert.Equal("LinkedIn", grid.Rows[2][3]);
        Assert.StartsWith("ON sheet 2 master 3 add 1 (Counts 3 to 3) | VERIFIED 3 rows", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_sheet_drifted_elsewhere_holds_every_rewrite_and_keeps_the_offset_for_the_next_pass()
    {
        using var scratch = Share([Row(1), Row(2, notes: "fixed")], Merged, FixedLine(2));
        var grid = new RecordingGrid(Grid(Row(1, "Moved Out"), Row(2)));
        string line = await new SheetMirror(scratch.Store, grid, new FixedTime(Pass)).RunAsync(SheetMode.On, CancellationToken.None);

        Assert.Empty(grid.Rewritten);
        Assert.Contains("fixed rows held, the offset kept for the next pass", line, StringComparison.Ordinal);
        Assert.Equal(Encoding.UTF8.GetByteCount(Merged).ToString(CultureInfo.InvariantCulture), Kept(scratch));
    }

    [Fact]
    public async Task The_next_pass_reads_only_the_new_lines_and_a_line_still_being_written_waits()
    {
        using var scratch = Share([Row(1), Row(2, notes: "fixed once")], Merged, FixedLine(2));
        var grid = new RecordingGrid(Grid(Row(1), Row(2)));
        var mirror = new SheetMirror(scratch.Store, grid, new FixedTime(Pass));
        await mirror.RunAsync(SheetMode.On, CancellationToken.None);
        Assert.Single(grid.Rewritten);

        // A later fix, then the start of a line the merger has not finished.
        scratch.Master(Csv(Row(1, notes: "fixed later"), Row(2, notes: "fixed once")));
        File.AppendAllText(Path.Combine(scratch.Root, "tracker-inbox", "merge.log"), FixedLine(1, "00:30:01") + "2026-12-07 00:31:00 FIXED Count 2 in pl");
        string line = await mirror.RunAsync(SheetMode.On, CancellationToken.None);

        Assert.Equal([3, 2], grid.Rewritten.Select(r => r.SheetRow));
        Assert.EndsWith("REWROTE 1 fixed (Counts 1), B to G read back cell for cell", line, StringComparison.Ordinal);
        Assert.Equal(Encoding.UTF8.GetByteCount(Merged + FixedLine(2) + FixedLine(1, "00:30:01")).ToString(CultureInfo.InvariantCulture), Kept(scratch));
    }

    [Fact]
    public async Task The_first_pass_with_no_offset_starts_at_the_log_s_end_and_replays_no_older_fix()
    {
        using var scratch = new Scratch();
        scratch.Master(Csv(Row(1), Row(2, notes: "fixed before the mirror read the log")));
        scratch.Write(MergePaths.Log, Merged + FixedLine(2));
        var grid = new RecordingGrid(Grid(Row(1), Row(2)));
        string line = await new SheetMirror(scratch.Store, grid, new FixedTime(Pass)).RunAsync(SheetMode.On, CancellationToken.None);

        Assert.Empty(grid.Rewritten);
        Assert.Equal("ON sheet 2 master 2 add 0", line);
        Assert.Equal(Encoding.UTF8.GetByteCount(Merged + FixedLine(2)).ToString(CultureInfo.InvariantCulture), Kept(scratch));
    }

    [Fact]
    public async Task A_log_shorter_than_the_offset_was_started_again_and_is_read_from_its_start()
    {
        using var scratch = new Scratch();
        scratch.Master(Csv(Row(1), Row(2, notes: "fixed after the log rolled")));
        scratch.Write(MergePaths.Log, FixedLine(2));
        scratch.Write(SheetFixLog.Cursor, "31511024");
        var grid = new RecordingGrid(Grid(Row(1), Row(2)));
        string line = await new SheetMirror(scratch.Store, grid, new FixedTime(Pass)).RunAsync(SheetMode.On, CancellationToken.None);

        Assert.Equal([3], grid.Rewritten.Select(r => r.SheetRow));
        Assert.EndsWith("REWROTE 1 fixed (Counts 2), B to G read back cell for cell", line, StringComparison.Ordinal);
        Assert.Equal(Encoding.UTF8.GetByteCount(FixedLine(2)).ToString(CultureInfo.InvariantCulture), Kept(scratch));
    }

    [Fact]
    public async Task A_pass_with_no_new_lines_reads_no_log_and_writes_no_offset()
    {
        using var scratch = Share([Row(1), Row(2)], Merged + FixedLine(2), "");
        var before = File.GetLastWriteTimeUtc(Path.Combine(scratch.Root, "sheet-mirror", "fixes-read.txt"));
        var read = await new SheetFixLog(scratch.Store).ReadAsync(CancellationToken.None);
        await new SheetFixLog(scratch.Store).KeepAsync(read, CancellationToken.None);

        Assert.Empty(read.Counts);
        Assert.Equal(read.Kept, read.Next);
        Assert.Equal(1, scratch.Store.Reads); // the offset file; merge.log is only asked for its length
        Assert.Equal(before, File.GetLastWriteTimeUtc(Path.Combine(scratch.Root, "sheet-mirror", "fixes-read.txt")));
    }

    [Fact]
    public async Task Shadow_names_the_rewrite_and_writes_nothing()
    {
        using var scratch = Share([Row(1), Row(2, notes: "fixed")], Merged, FixedLine(2));
        var grid = new RecordingGrid(Grid(Row(1), Row(2)));
        string line = await new SheetMirror(scratch.Store, grid, new FixedTime(Pass)).RunAsync(SheetMode.Shadow, CancellationToken.None);

        Assert.Empty(grid.Rewritten);
        Assert.Equal("SHADOW sheet 2 master 2 add 0 | would rewrite 1 fixed (Counts 2)", line);
    }

    [Fact]
    public async Task A_rewrite_that_fails_is_logged_and_the_next_pass_reads_the_same_fixes_again()
    {
        using var scratch = Share([Row(1), Row(2, notes: "fixed")], Merged, FixedLine(2));
        var grid = new RecordingGrid(Grid(Row(1), Row(2))) { FailOnce = true };
        var mirror = new SheetMirror(scratch.Store, grid, new FixedTime(Pass));

        await Assert.ThrowsAsync<HttpRequestException>(() => mirror.RunAsync(SheetMode.On, CancellationToken.None));
        Assert.Contains("FAILED rewriting fixed rows", File.ReadAllText(Path.Combine(scratch.Root, "sheet-mirror", "mirror.log")), StringComparison.Ordinal);
        Assert.Equal(Encoding.UTF8.GetByteCount(Merged).ToString(CultureInfo.InvariantCulture), Kept(scratch));

        string line = await mirror.RunAsync(SheetMode.On, CancellationToken.None);
        Assert.EndsWith("REWROTE 1 fixed (Counts 2), B to G read back cell for cell", line, StringComparison.Ordinal);
        Assert.Equal("fixed", grid.Rows[2][6]);
    }

    [Fact]
    public async Task A_rewrite_that_reads_back_differently_is_a_mismatch()
    {
        using var scratch = Share([Row(1), Row(2, notes: "fixed")], Merged, FixedLine(2));
        var grid = new RecordingGrid(Grid(Row(1), Row(2))) { Mangle = true };
        string line = await new SheetMirror(scratch.Store, grid, new FixedTime(Pass)).RunAsync(SheetMode.On, CancellationToken.None);

        Assert.EndsWith("MISMATCH: fixed Count 2 column G at Sheet row 3 reads back differently", line, StringComparison.Ordinal);
    }

    [Fact]
    public void A_fixed_row_the_sheet_has_not_reached_or_one_that_already_reads_as_the_master_needs_no_rewrite()
    {
        var master = new List<string[]> { Row(1), Row(2), Row(3, notes: "fixed") };
        var plan = SheetFixes.Plan(["1", "3", "9"], master, Grid(Row(1), Row(2)));
        Assert.Empty(plan.Rewrites);
        Assert.Empty(plan.Mismatches);
        Assert.Null(plan.Held);
    }

    [Fact]
    public void A_blank_row_inside_the_sheet_is_counted_so_the_rewrite_lands_on_its_own_row()
    {
        var grid = Grid(Row(1), Row(2));
        grid.Insert(2, []);
        var plan = SheetFixes.Plan(["2"], [Row(1), Row(2, notes: "fixed")], grid);
        Assert.Equal([4], plan.Rewrites.Select(r => r.SheetRow));
    }

    [Fact]
    public void The_fixed_lines_are_read_by_count_each_once_and_nothing_else_is()
    {
        string log = Merged + FixedLine(4302) + FixedLine(4303) + "2026-12-07 00:09:00 REJECTED fix-4304-x.csv: Count 4304 not in master\r\n" + FixedLine(4302, "00:10:00")
            + "2026-12-07 00:11:00 FIX FAILED (locked): fix-4305-x.csv; left for the next pass\r\n";
        Assert.Equal(["4302", "4303"], SheetFixes.FixedCounts(log));
    }

    [Fact]
    public async Task The_rewrite_request_is_one_row_s_b_to_g_as_raw_text()
    {
        const string notes = "Line one, with a comma\nLine \"two\" [FIX:fix-7-x]";
        var http = new CapturingHttp();
        var grid = new GoogleSheetGrid(http, new GoogleSheetSettings(new GoogleCredentials("id", "secret", "refresh"), "sheet-id"));
        await grid.RewriteAsync(9, ["Ann Example", "Acme", "Email", "12/7/2026", "ann@acme.example", notes], CancellationToken.None);

        Assert.Equal(HttpMethod.Put, http.Method);
        Assert.Equal("https://sheets.googleapis.com/v4/spreadsheets/sheet-id/values/Sheet1%21B9%3AG9?valueInputOption=RAW", http.Uri);
        using var body = JsonDocument.Parse(http.Body!);
        Assert.Equal("Sheet1!B9:G9", body.RootElement.GetProperty("range").GetString());
        Assert.Equal(notes, body.RootElement.GetProperty("values")[0][5].GetString());
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => grid.RewriteAsync(1, ["a", "b", "c", "d", "e", "f"], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => grid.RewriteAsync(9, ["9", "a", "b", "c", "d", "e", "f"], CancellationToken.None));
    }

    [Fact]
    public async Task A_store_with_no_ranged_read_cuts_the_whole_file_at_the_offset()
    {
        using var scratch = new Scratch();
        scratch.Write("tracker-inbox/x.log", "abcdef");
        IShareReader store = scratch.Store;
        Assert.Equal("def", Encoding.UTF8.GetString(await store.ReadFromAsync("tracker-inbox/x.log", 3, CancellationToken.None)));
        Assert.Empty(await store.ReadFromAsync("tracker-inbox/x.log", 6, CancellationToken.None));
    }

    /// <summary>A Sheet1 in memory that keeps every rewrite, and can fail the first one or garble its read-back.</summary>
    private sealed class RecordingGrid(List<IReadOnlyList<string>> rows) : ISheetGrid
    {
        public List<IReadOnlyList<string>> Rows { get; } = rows;

        public List<(int SheetRow, IReadOnlyList<string> Cells)> Rewritten { get; } = [];

        public bool FailOnce { get; set; }

        public bool Mangle { get; init; }

        public Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<IReadOnlyList<string>>>([.. Rows]);

        public Task AppendAsync(IReadOnlyList<IReadOnlyList<string>> added, CancellationToken ct)
        {
            Rows.AddRange(added);
            return Task.CompletedTask;
        }

        public Task RewriteAsync(int sheetRow, IReadOnlyList<string> cells, CancellationToken ct)
        {
            if (FailOnce)
            {
                FailOnce = false;
                throw new HttpRequestException("503 Service Unavailable");
            }
            Rewritten.Add((sheetRow, cells));
            Rows[sheetRow - 1] = [Rows[sheetRow - 1][0], .. cells.Take(5), Mangle ? "garbled" : cells[5]];
            return Task.CompletedTask;
        }
    }

    /// <summary>Answers Google's token trade and keeps the one request it is sent; nothing leaves the test.</summary>
    private sealed class CapturingHttp : HttpMessageHandler, IHttpClientFactory
    {
        public HttpMethod? Method { get; private set; }

        public string? Uri { get; private set; }

        public string? Body { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Host == "oauth2.googleapis.com")
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"access_token\":\"t\"}", Encoding.UTF8, "application/json") };
            }
            Method = request.Method;
            Uri = request.RequestUri.AbsoluteUri;
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
