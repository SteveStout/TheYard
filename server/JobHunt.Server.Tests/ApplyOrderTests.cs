namespace JobHunt.Server.Tests;

/// <summary>
/// RULE 76 check 2 on the 6 AM apply list, mocks only: the RULE 76 note on an onsite row never reads as remote; a READY
/// row's arrangement is its ARR: token, then the picker's Remote column, then its Notes; the list runs fully remote, St.
/// Louis hybrid, then the rest, with the senior third inside each group and two of the room's twelve places kept for the
/// third group; and a posting the jobs lane rejected reaches no list unless a later night's READY row lists it.
/// </summary>
public sealed class ApplyOrderTests
{
    private static readonly DateOnly Day = new(2026, 11, 3);

    internal static string Link(string company) => $"https://jobs.lever.co/{company.ToLowerInvariant()}/1";

    internal static string Ready(params (string Company, string Role, string Notes)[] rows) =>
        "## READY TO APPLY\n| # | Company | Role | Link | Board | Band | Posted | Notes |\n|---|---|---|---|---|---|---|---|\n"
        + string.Concat(rows.Select((r, i) => $"| {i + 1} | {r.Company} | {r.Role} | {Link(r.Company)} | lever | RANGE Q FIRST | 2026-11-02 | {r.Notes} MATCH:7 fits SRC:lever-feed |\n"));

    internal static string Picker(params (string Company, string Title, string Posted, string Remote)[] rows) =>
        "# scanned\nSource\tCompany\tTitle\tLevel\tUrl\tBoardKind\tPosted\tDaysOld\tBand\tBandFlag\tRemote\tConfirmed\tStack\tTrackerNote\tWhyPassed\tHold\tForm\n"
        + string.Concat(rows.Select(r => $"feed:lever\t{r.Company}\t{r.Title}\tStaff\t{Link(r.Company)}\tlever\t{r.Posted}\t1\t\tNONE\t{r.Remote}\tfeed\tdotnet\tnone\tok\t\t\n"))
        + "# FAILED\n";

    internal static Morning Quiet()
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"));
        morning.Share.Files["leads/scored.tsv"] = string.Empty;
        morning.Share.Files.Remove("APPLY-SWEEP-2026-10-28-ainative.md");
        return morning;
    }

    internal static async Task<List<string>> ListAsync(Morning morning)
    {
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        var reads = await new DayReader(morning.Share).ReadAsync(Day, default);
        return [.. (await builder.ApplyListAsync(reads, null, false, default)).Select(row => row.Company)];
    }

    private static string Remote(int n) => $"Remote{n:00}";

    [Theory]
    [InlineData("San Francisco, office days not stated; remote ask in the first human reply (RULE 76). Gap: none.", false)]
    [InlineData("Arlington VA, office days not stated; the remote ask goes in the first human reply.", false)]
    [InlineData("Onsite cybersecurity seat, Los Angeles, remote not considered (posting).", false)]
    [InlineData("Remote, with the headquarters office optional (posting).", true)]
    [InlineData("New York hybrid on the board tag, posting says office optional. ARR:remote", true)]
    [InlineData("Remote US on the tag. ARR:other", false)]
    public void The_RULE_76_note_and_a_denied_remote_never_read_as_remote_and_a_token_decides(string notes, bool remote) =>
        Assert.Equal(remote, ApplyBoards.IsRemote(notes));

    [Fact]
    public async Task A_READY_row_takes_its_token_then_the_picker_s_Remote_column_then_its_notes()
    {
        Morning morning = Quiet();
        morning.Share.Files["JOBS-2026-11-02.md"] = Ready(
            ("Tokenco", "Staff Engineer", "Lehi UT headquarters, office optional (posting). ARR:remote"),
            ("Columnco", "Staff Engineer", "Remote US."),
            ("Noteco", "Staff Engineer", "Bellevue or Chicago, office days not stated; remote ask in the first human reply (RULE 76)."));
        morning.Share.Files["nightly/jobs-candidates-2026-11-03.tsv"] = Picker(
            ("Tokenco", "Staff Engineer", "2026-10-01", "not remote: Headquarters (Lehi, UT)"),
            ("Columnco", "Staff Engineer", "2026-10-01", "onsite: Austin, TX"));

        var postings = (await ApplyPostings.ReadAsync(morning.Share, Day, [], default)).Where(p => p.Source.StartsWith("JOBS-", StringComparison.Ordinal)).ToDictionary(p => p.Company, p => p.Remote);

        Assert.True(postings["Tokenco"]);
        Assert.False(postings["Columnco"]);
        Assert.False(postings["Noteco"]);
    }

    [Fact]
    public async Task The_list_runs_remote_then_St_Louis_then_the_rest_with_two_of_twelve_places_kept_for_the_rest()
    {
        Morning morning = Quiet();
        var rows = new List<(string, string, string)> { ("Onsite01", "Staff Engineer", "Austin TX onsite. ARR:other") };
        rows.AddRange(Enumerable.Range(1, 5).Select(n => (Remote(n), "Staff Engineer", "Remote US. ARR:remote")));
        rows.Add(("Stlco", "Staff Engineer", "St. Louis hybrid, one day. ARR:stl"));
        rows.AddRange(Enumerable.Range(6, 6).Select(n => (Remote(n), "Staff Engineer", "Remote US. ARR:remote")));
        rows.Add(("Onsite02", "Staff Engineer", "Chicago hybrid three days. ARR:other"));
        morning.Share.Files["JOBS-2026-11-02.md"] = Ready([.. rows]);

        var list = await ListAsync(morning);

        Assert.Equal([.. Enumerable.Range(1, 10).Select(Remote), "Onsite01", "Onsite02"], list);
    }

    [Fact]
    public async Task With_one_hybrid_or_onsite_row_the_others_fill_the_room()
    {
        Morning morning = Quiet();
        var rows = new List<(string, string, string)> { ("Onsite01", "Staff Engineer", "Austin TX onsite. ARR:other") };
        rows.AddRange(Enumerable.Range(1, 12).Select(n => (Remote(n), "Staff Engineer", "Remote US. ARR:remote")));
        morning.Share.Files["JOBS-2026-11-02.md"] = Ready([.. rows]);

        var list = await ListAsync(morning);

        Assert.Equal([.. Enumerable.Range(1, 11).Select(Remote), "Onsite01"], list);
    }

    [Fact]
    public async Task The_senior_third_works_inside_each_group_and_never_lifts_an_onsite_Senior_over_remote_rows()
    {
        const string Band = "$190,000-$230,000";
        Morning morning = Quiet();
        morning.Share.Files["JOBS-2026-11-02.md"] = "## READY TO APPLY\n| # | Company | Role | Link | Board | Band | Posted | Notes |\n|---|---|---|---|---|---|---|---|\n"
            + $"| 1 | Onsitesr | Senior Software Engineer | {Link("Onsitesr")} | lever | {Band} | 2026-11-02 | Austin TX onsite. ARR:other MATCH:7 fits SRC:lever-feed |\n"
            + string.Concat(Enumerable.Range(1, 3).Select(n => $"| {n + 1} | {Remote(n)} | Staff Software Engineer | {Link(Remote(n))} | lever | {Band} | 2026-11-02 | Remote US. ARR:remote MATCH:7 fits SRC:lever-feed |\n"))
            + $"| 5 | Remotesr | Senior Software Engineer | {Link("Remotesr")} | lever | {Band} | 2026-11-02 | Remote US. ARR:remote MATCH:7 fits SRC:lever-feed |\n";

        var list = await ListAsync(morning);

        Assert.Equal(["Remote01", "Remote02", "Remotesr", "Remote03", "Onsitesr"], list);
    }

    [Fact]
    public async Task A_rejected_posting_reaches_no_list_and_a_later_READY_row_wins_over_its_rejection()
    {
        Morning morning = Quiet();
        morning.Share.Files["nightly/jobs-candidates-2026-11-03.tsv"] = Picker(
            ("Turneddown", "Staff Solutions Architect", "2026-11-02", "onsite: Chicago, IL"),
            ("Freshco", "Staff Engineer", "2026-11-02", "remote"));
        morning.Share.Files["JOBS-2026-11-01.md"] = Ready(("Olderready", "Staff Engineer", "Remote US. ARR:remote"));
        morning.Share.Files["JOBS-2026-11-02.md"] = Ready(("Changedmind", "Staff Engineer", "Remote US. ARR:remote"));
        morning.Share.Files["nightly/rejected-postings.tsv"] = "url\tdate\tcompany\ttitle\treason\n"
            + $"{Link("Turneddown")}\t2026-11-02\tTurneddown\tStaff Solutions Architect\trole: ERP consulting\n"
            + $"{Link("Olderready")}/application\t2026-11-02\tOlderready\tStaff Engineer\tstack: Rails\n"
            + $"{Link("Changedmind")}\t2026-11-01\tChangedmind\tStaff Engineer\tposting age\n";

        var list = await ListAsync(morning);

        Assert.Contains("Changedmind", list);
        Assert.Contains("Freshco", list);
        Assert.DoesNotContain("Turneddown", list);
        Assert.DoesNotContain("Olderready", list);
    }
}
