using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The Sheet mirror's bug hunt before SHEET_MIRROR went on: one writer of new rows, a pass that
/// fails part way never appends a row twice, the Sheet and the master stay lined up row for row when the merger moves
/// a row out or fixes one in place, and a Notes cell with newlines, quotes and commas lands as the master holds it.
/// Every row here is made up; the grids are in memory and the share is a throwaway folder (RULE 79).
/// </summary>
public sealed class SheetMirrorAlignmentTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 1, 19, 7, 0, TimeSpan.Zero);

    private static string[] Row(int count, string person = "Ann Example", string company = "Acme", string comm = "Email", string date = "12/1/2026", string notes = "Application submitted") =>
        [count.ToString(CultureInfo.InvariantCulture), person, company, comm, date, "ann@acme.example", notes];

    /// <summary>Sheet1 as the master's rows would put it there: a header, then display numbers 1..N and columns B to G.</summary>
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

    // a. One writer.

    [Fact]
    public void The_mirror_s_grid_is_the_only_code_in_the_function_that_appends_to_a_sheet()
    {
        string root = TemplateRoot();
        var appenders = Directory.EnumerateFiles(Path.Combine(root, "functions"), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}jobhunt.Tests{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(file => File.ReadAllText(file).Contains(":append", StringComparison.Ordinal))
            .Select(file => Path.GetFileName(file))
            .ToList();
        Assert.Equal(["GoogleSheetGrid.cs"], appenders);
    }

    // b. A pass that fails part way.

    [Fact]
    public async Task A_pass_whose_append_fails_part_way_logs_it_and_the_next_pass_adds_only_what_is_missing()
    {
        using var scratch = new Scratch();
        scratch.Master(Csv(Row(1), Row(2, "Bo Example"), Row(3, "Cy Example"), Row(4, "Di Example"), Row(5, "Ed Example")));
        var grid = new FlakyGrid(Grid(Row(1))) { LandThenFail = 2 };
        var mirror = new SheetMirror(scratch.Store, grid, new FixedTime(Noon));

        await Assert.ThrowsAsync<HttpRequestException>(() => mirror.RunAsync(SheetMode.On, CancellationToken.None));
        Assert.Equal(3, grid.DataRows.Count);
        string log = scratch.Text(SheetMirror.Log);
        Assert.Contains("ON sheet 1 master 5 add 4 (Counts 2 to 5) | FAILED", log, StringComparison.Ordinal);
        Assert.Contains("the next pass reads the Sheet again before it adds anything", log, StringComparison.Ordinal);

        string second = await mirror.RunAsync(SheetMode.On, CancellationToken.None);
        Assert.StartsWith("ON sheet 3 master 5 add 2 (Counts 4 to 5) | VERIFIED 5 rows", second, StringComparison.Ordinal);
        Assert.Equal(["Ann Example", "Bo Example", "Cy Example", "Di Example", "Ed Example"], grid.DataRows.Select(row => row[1]));
        Assert.Equal(["1", "2", "3", "4", "5"], grid.DataRows.Select(row => row[0]));
        Assert.StartsWith("ON sheet 5 master 5 add 0", await mirror.RunAsync(SheetMode.On, CancellationToken.None), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_append_that_landed_but_answered_an_error_is_not_sent_a_second_time()
    {
        using var scratch = new Scratch();
        scratch.Master(Csv(Row(1), Row(2, "Bo Example"), Row(3, "Cy Example")));
        var grid = new FlakyGrid(Grid(Row(1))) { LandThenFail = int.MaxValue };
        var mirror = new SheetMirror(scratch.Store, grid, new FixedTime(Noon));

        await Assert.ThrowsAsync<HttpRequestException>(() => mirror.RunAsync(SheetMode.On, CancellationToken.None));
        string next = await mirror.RunAsync(SheetMode.On, CancellationToken.None);
        Assert.StartsWith("ON sheet 3 master 3 add 0", next, StringComparison.Ordinal);
        Assert.Equal(1, grid.Appends);
        Assert.Equal(3, grid.DataRows.Count);
    }

    // c. Alignment: the merger moves a row out, or fixes one in place.

    [Fact]
    public void A_move_out_that_leaves_the_master_shorter_than_the_sheet_stops_the_pass_and_adds_nothing()
    {
        var plan = SheetPlan.Plan([Row(1), Row(3, "Cy Example")], Grid(Row(1), Row(2, "Bo Example"), Row(3, "Cy Example")));
        Assert.Empty(plan.Appends);
        Assert.Contains("ahead of the master", plan.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void A_move_out_above_a_tail_of_look_alike_rows_stops_the_pass_instead_of_appending_one_row_off()
    {
        // Six follow-ups to one person at the tail read alike in Person, Company and Communication. Count 2 is moved
        // out and Counts 11 and 12 arrive: every Sheet row from display 2 down now sits one master row off.
        var placed = new List<string[]> { Row(1), Row(2, "Bo Example") };
        placed.AddRange(Enumerable.Range(3, 8).Select(count => Row(count, "Cy Example")));
        var master = placed.Where(row => row[0] != "2").Append(Row(11, "Cy Example")).Append(Row(12, "Di Example")).ToList();
        var plan = SheetPlan.Plan(master, Grid([.. placed]));
        Assert.Empty(plan.Appends);
        Assert.Contains("Sheet display 2 ", plan.Reason, StringComparison.Ordinal);
        Assert.Contains("drifted", plan.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void A_last_row_moved_out_and_written_again_on_a_later_day_stops_the_pass()
    {
        // The Sheet's last row is a record the merger moved out; its replacement names the same person, company and
        // channel on a later date. Planning from position alone would skip the replacement and append the row after it.
        var placed = new[] { Row(1), Row(2, "Bo Example", date: "11/30/2026") };
        var plan = SheetPlan.Plan([Row(1), Row(3, "Bo Example", date: "12/1/2026"), Row(4, "Cy Example")], Grid(placed));
        Assert.Empty(plan.Appends);
        Assert.Contains("Sheet display 2 ", plan.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void A_person_fixed_in_place_far_above_the_tail_stops_the_pass()
    {
        var placed = Enumerable.Range(1, 12).Select(count => Row(count, $"Person {count}")).ToArray();
        var master = placed.Select(row => row[0] == "3" ? Row(3, "Person Three") : row).Append(Row(13, "Person 13")).ToList();
        var plan = SheetPlan.Plan(master, Grid(placed));
        Assert.Empty(plan.Appends);
        Assert.Contains("Sheet display 3 ", plan.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void A_row_fixed_in_place_in_its_notes_or_written_with_the_other_date_format_keeps_the_append_at_its_place()
    {
        var placed = new[] { Row(1), Row(2, "Bo Example", notes: "UNVERIFIED, read the page"), Row(3, "Cy Example") };
        var grid = Grid(placed);
        grid[1] = ["1", "Ann Example", "Acme", "Email", "2026-12-01", "ann@acme.example", "Application submitted"];
        var master = new List<string[]> { Row(1), Row(2, "Bo Example", notes: "VERIFIED by receipt"), Row(3, "Cy Example"), Row(4, "Di Example") };
        var plan = SheetPlan.Plan(master, grid);
        Assert.Null(plan.Reason);
        Assert.Equal(["4"], plan.Counts);
        Assert.Equal("4", plan.Appends[0][0]);
        Assert.Equal("Di Example", plan.Appends[0][1]);
    }

    // d. Content.

    [Fact]
    public async Task Notes_with_newlines_quotes_and_commas_reach_the_sheet_exactly_as_the_master_holds_them()
    {
        const string notes = "LinkedIn invite sent 08:3x CST. Text sent: John,\nBuild reliability lives or dies on \"clear\" owners, not tools.\n\nSteve, \"quoted\", twice";
        using var scratch = new Scratch();
        scratch.Write(MergePaths.Master, Scratch.Header + "\r\n" + Csv(Row(1)) + "2,John Example,\"Acme, Inc.\",LinkedIn,12/1/2026,linkedin.com/in/john-example,\""
            + notes.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"\r\n");
        var grid = new FlakyGrid(Grid(Row(1)));
        string line = await new SheetMirror(scratch.Store, grid, new FixedTime(Noon)).RunAsync(SheetMode.On, CancellationToken.None);
        Assert.EndsWith("VERIFIED 2 rows, 1..2, the 1 added read back cell for cell", line, StringComparison.Ordinal);
        Assert.Equal(["2", "John Example", "Acme, Inc.", "LinkedIn", "12/1/2026", "linkedin.com/in/john-example", notes], grid.DataRows[1]);
    }

    [Fact]
    public void The_exact_reader_keeps_every_character_of_a_quoted_field_as_csv_reader_does()
    {
        var rows = TrackerCsvText.ParseExact("1,\"a,\n\nb \"\"q\"\"\r\nc  \",x\r\n\r\n2,,\"\"\n3,last");
        Assert.Equal(3, rows.Count);
        Assert.Equal(["1", "a,\n\nb \"q\"\r\nc  ", "x"], rows[0]);
        Assert.Equal(["2", "", ""], rows[1]);
        Assert.Equal(["3", "last"], rows[2]);
    }

    [Fact]
    public async Task The_append_request_carries_each_cell_as_raw_text_with_its_newlines_and_quotes()
    {
        const string notes = "Line one, with a comma\nLine \"two\"";
        var http = new CapturingHttp();
        var grid = new GoogleSheetGrid(http, new GoogleSheetSettings(new GoogleCredentials("id", "secret", "refresh"), "sheet-id"));
        await grid.AppendAsync([["7", "Ann Example", "Acme", "Email", "12/1/2026", "ann@acme.example", notes]], CancellationToken.None);
        Assert.Contains("valueInputOption=RAW&insertDataOption=INSERT_ROWS", http.AppendUri, StringComparison.Ordinal);
        using var body = JsonDocument.Parse(http.AppendBody!);
        Assert.Equal(notes, body.RootElement.GetProperty("values")[0][6].GetString());
    }

    private static string TemplateRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "infra", "jobhunt.bicep")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("infra/jobhunt.bicep not found above " + AppContext.BaseDirectory);
    }

    /// <summary>
    /// A Sheet1 in memory whose append can fail the way Google's can: LandThenFail rows of the first append land, then
    /// the call throws, as a timeout or a 503 after a partial write would. Later appends land whole.
    /// </summary>
    private sealed class FlakyGrid(List<IReadOnlyList<string>> rows) : ISheetGrid
    {
        public int LandThenFail { get; init; } = -1;

        public int Appends { get; private set; }

        public List<IReadOnlyList<string>> DataRows => [.. rows.Skip(1)];

        public Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<IReadOnlyList<string>>>([.. rows]);

        public Task RewriteAsync(int sheetRow, IReadOnlyList<string> cells, CancellationToken ct) =>
            throw new InvalidOperationException("this test rewrites no row");

        public Task AppendAsync(IReadOnlyList<IReadOnlyList<string>> added, CancellationToken ct)
        {
            Appends++;
            if (Appends == 1 && LandThenFail >= 0)
            {
                rows.AddRange(added.Take(LandThenFail));
                throw new HttpRequestException("503 Service Unavailable after a partial write");
            }
            rows.AddRange(added);
            return Task.CompletedTask;
        }
    }

    /// <summary>Answers Google's token trade and keeps the append request it is sent; nothing leaves the test.</summary>
    private sealed class CapturingHttp : HttpMessageHandler, IHttpClientFactory
    {
        public string? AppendUri { get; private set; }

        public string? AppendBody { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Host == "oauth2.googleapis.com")
            {
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"access_token\":\"t\"}", Encoding.UTF8, "application/json") };
            }
            AppendUri = request.RequestUri.ToString();
            AppendBody = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
