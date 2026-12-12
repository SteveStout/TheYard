namespace JobHunt.Server.Tests;

/// <summary>
/// The 6 AM apply list lays the senior third (SeniorMix) over the order its files give: a Senior READY row whose Band
/// cell tops at $180,000 or more takes about one place in three, a Senior under that line keeps its own place among
/// the rest, and nothing is dropped to make the mix.
/// </summary>
public sealed class SeniorThirdApplyTests
{
    private static string Ready(params (string Company, string Role, string Band)[] rows) =>
        "## READY TO APPLY\n| # | Company | Role | Link | Board | Band | Posted | Notes |\n|---|---|---|---|---|---|---|---|\n"
        + string.Concat(rows.Select((r, i) => $"| {i + 1} | {r.Company} | {r.Role} | https://jobs.lever.co/{r.Company.ToLowerInvariant()}/1 | lever | {r.Band} | 2026-11-02 | MATCH:7 fits |\n"));

    private static async Task<List<string>> ListAsync(string jobs)
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"));
        morning.Share.Files["leads/scored.tsv"] = string.Empty;
        morning.Share.Files["JOBS-2026-11-02.md"] = jobs;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        var reads = await new DayReader(morning.Share).ReadAsync(DateOnly.FromDateTime(Morning.At.UtcDateTime), default);
        return [.. (await builder.ApplyListAsync(reads, null, false, default)).Select(row => row.Company).Where(company => jobs.Contains($"| {company} |", StringComparison.Ordinal))];
    }

    [Fact]
    public async Task A_Senior_role_that_pays_reaches_the_first_three_places_and_the_170K_Senior_keeps_its_own_place()
    {
        var list = await ListAsync(Ready(
            ("Lowtop", "Senior Software Engineer", "$150,000-$170,000, posting text, PASS"),
            ("Alpha", "Staff Software Engineer", "$200,000-$240,000"),
            ("Bravo", "Staff Software Engineer", "RANGE Q FIRST"),
            ("Charlie", "Staff .NET Engineer", "$210,000-$250,000"),
            ("Delta", "Staff Platform Engineer", "$205,000-$230,000"),
            ("Echo", "Staff Backend Engineer", "$215,000-$260,000"),
            ("Foxtrot", "Senior Software Engineer", "$160,000-$195,000, Lever salary field"),
            ("Golf", "Sr. Software Engineer II", "$185K - $240K"),
            ("Hotel", "Senior .NET Engineer", "LCA 2026, $193,400")));

        Assert.Equal(["Lowtop", "Alpha", "Foxtrot", "Bravo", "Charlie", "Golf", "Delta", "Echo", "Hotel"], list);
    }

    [Fact]
    public async Task A_day_with_no_Senior_role_that_pays_keeps_its_files_order()
    {
        var list = await ListAsync(Ready(
            ("Alpha", "Staff Software Engineer", "$200,000-$240,000"),
            ("Bravo", "Senior Engineering Manager", "$220,000-$260,000"),
            ("Charlie", "Senior Software Engineer", "RANGE Q FIRST"),
            ("Delta", "Principal Engineer", "$250,000-$300,000")));

        Assert.Equal(["Alpha", "Bravo", "Charlie", "Delta"], list);
    }

    [Fact]
    public void A_READY_row_s_band_cell_and_a_picker_row_s_band_are_read_as_their_tops()
    {
        var ready = ApplyBoards.Confirmed("JOBS-2026-11-02.md", Ready(("Alpha", "Senior Software Engineer", "$160,000-$195,000"), ("Bravo", "Staff Engineer", "RANGE Q FIRST")));
        Assert.Equal([195_000, null], ready.Select(p => p.BandTop));
        string picker = "# supply\nSource\tCompany\tTitle\tLevel\tUrl\tBoardKind\tPosted\tDaysOld\tBand\tBandFlag\tRemote\tConfirmed\tStack\tTrackerNote\tWhyPassed\tHold\tForm\n"
            + "feed:ashby\tNorthwind\tSenior Software Engineer\tSenior\thttps://jobs.ashbyhq.com/northwind/1\tashby\t2026-11-18\t1\t$170,000-$205,000\tPASS\tremote\tfeed\tdotnet\tnone\tremote\t\t\n";
        Assert.Equal(205_000, Assert.Single(FreshPostings.Read("nightly/jobs-candidates-2026-11-19.tsv", picker, new DateOnly(2026, 11, 19))).BandTop);
    }
}
