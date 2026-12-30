namespace JobHunt.Server.Tests;

/// <summary>
/// The jobs lane's rejected postings and the apply order's setting, mocks only: the list's newest rejection holds a
/// posting off every path until a later night's READY row lists it, the email leg writes no row for one, a paired invite
/// names none, the ARR: tokens read as their groups, and a floor of 0 leaves the groups' own order.
/// </summary>
public sealed class RejectedPostingsTests
{
    private const string Url = "https://jobs.ashbyhq.com/example1230/8a2b5d8a";

    private static string List(params (string Url, string Day)[] rows) =>
        RejectedPostings.Header + "\n" + string.Concat(rows.Select(r => $"{r.Url}\t{r.Day}\tExample Co\tStaff Solutions Architect\trole: ERP consulting\n"));

    private static Posting Ready(string day) => new("Example Co", "Staff Solutions Architect", Url + "/application", "ashby", $"JOBS-{day}.md:12");

    [Fact]
    public void The_newest_rejection_holds_until_a_later_night_lists_the_posting_READY()
    {
        Assert.NotNull(RejectedPostings.Parse(List((Url, "2026-12-30")), []).Holds(Url + "?src=x"));
        Assert.NotNull(RejectedPostings.Parse(List((Url, "2026-12-30")), [Ready("2026-12-30")]).Holds(Url));
        Assert.NotNull(RejectedPostings.Parse(List((Url, "2026-12-28"), (Url, "2026-12-30")), [Ready("2026-12-29")]).Holds(Url));
        Assert.Null(RejectedPostings.Parse(List((Url, "2026-12-30")), [Ready("2026-12-31")]).Holds(Url));
        Assert.NotNull(RejectedPostings.Parse(List((Url, "2026-12-30")), [Ready("2026-12-31") with { Source = "nightly/jobs-candidates-2026-12-31.tsv:4" }]).Holds(Url));
        Assert.Null(RejectedPostings.Parse(List((Url, "2026-12-30")), []).Holds("https://jobs.lever.co/other/1"));
        Assert.Equal(0, RejectedPostings.Parse("url\tdate\n# a comment\nnot a row\n", []).Count);
    }

    [Fact]
    public void A_Greenhouse_embed_form_is_its_own_posting_so_one_rejected_or_closed_embed_row_holds_no_other()
    {
        const string First = "https://job-boards.greenhouse.io/embed/job_app?for=exampleone&token=8469066";
        const string Other = "https://job-boards.greenhouse.io/embed/job_app?for=exampletwo&token=8236399003";

        Assert.NotEqual(ApplySkips.Key(First), ApplySkips.Key(Other));
        Assert.Equal(ApplySkips.Key(First), ApplySkips.Key("https://job-boards.greenhouse.io/embed/job_app?token=8469066&for=ExampleOne#apply"));
        Assert.Null(RejectedPostings.Parse(List((First, "2026-12-30")), []).Holds(Other));
        Assert.NotNull(RejectedPostings.Parse(List((First, "2026-12-30")), []).Holds(First));
        Assert.Equal([ApplySkips.Key(First)], ApplySkips.Closed($"{First}\t2026-12-26\tclosed: the posting redirected to the board\n", new DateOnly(2026, 12, 30)));
    }

    [Fact]
    public void A_Greenhouse_rejection_holds_the_posting_on_every_form_of_its_address()
    {
        const string Embed = "https://job-boards.greenhouse.io/embed/job_app?for=exampleco&token=7432100";
        var rejected = RejectedPostings.Parse(List((Embed, "2026-12-30")), []);
        Assert.NotNull(rejected.Holds("https://job-boards.greenhouse.io/exampleco/jobs/7432100"));
        Assert.NotNull(rejected.Holds("https://boards.greenhouse.io/exampleco/jobs/7432100?gh_src=x"));
        Assert.NotNull(rejected.Holds("https://boards.greenhouse.io/embed/job_app?for=exampleco&token=7432100"));
        Assert.Null(rejected.Holds("https://job-boards.greenhouse.io/exampleco/jobs/7432101"));
        Assert.Null(rejected.Holds("https://job-boards.greenhouse.io/embed/job_app?for=otherco&token=7432100"));
        Assert.Null(RejectedPostings.Parse(List((Embed, "2026-12-30")), [Ready("2026-12-31") with { Link = "https://boards.greenhouse.io/exampleco/jobs/7432100" }]).Holds(Embed));
    }

    [Fact]
    public void The_email_leg_writes_no_row_for_a_rejected_posting()
    {
        var row = new WorkRow(1, string.Empty, "Example Co", WorkAction.Apply, string.Empty, string.Empty, Url, "nightly/jobs-candidates-2026-12-30.tsv:45", Role: "Staff Solutions Architect", Pair: Pairing.ApplicationMark(8), Remote: true);
        var poster = new QueueBlock(1, "Pat Example", "Example Co", WorkAction.Invite, "x", "QUEUE-hotmgr-2026-12-31.md:4", "A", "https://www.linkedin.com/in/patexample/", Slot: Pairing.Poster, Posting: Url, Match: 8, Seat: "VP Engineering", CompanyKey: "example.com");

        EmailLegStep step = Assert.Single(EmailLeg.Plan([(row, true)], [poster], new DateOnly(2026, 12, 31), RejectedPostings.Parse(List((Url, "2026-12-30")), [])));

        Assert.Null(step.Contact);
        Assert.StartsWith("the jobs lane rejected the posting on 2026-12-30: role: ERP consulting", step.Reason, StringComparison.Ordinal);
        Assert.NotNull(EmailLeg.Plan([(row, true)], [poster], new DateOnly(2026, 12, 31))[0].Contact);
    }

    [Theory]
    [InlineData("Remote, office optional. ARR:remote MATCH:7", WorkArrangement.Remote)]
    [InlineData("Clayton MO hybrid, days unknown. ARR:stl", WorkArrangement.StLouis)]
    [InlineData("Austin onsite. arr:OTHER", WorkArrangement.Other)]
    [InlineData("Remote US.", null)]
    public void Each_token_reads_as_its_group(string notes, int? group) => Assert.Equal(group, PostingArrangement.Token(notes));

    [Theory]
    [InlineData("St. Louis hybrid, days unknown (posting).", WorkArrangement.StLouis)]
    [InlineData("St. Louis hybrid, one day a week in office.", WorkArrangement.StLouis)]
    [InlineData("St. Louis hybrid, 3 days a week in office.", WorkArrangement.Other)]
    [InlineData("Clayton MO hybrid, days unknown.", WorkArrangement.StLouis)]
    [InlineData("Hybrid in Chesterfield, two days a week.", WorkArrangement.Other)]
    [InlineData("New York hybrid, days unknown.", WorkArrangement.Other)]
    public void The_notes_read_St_Louis_area_hybrid_at_one_day_or_less_as_the_second_group(string notes, int group) => Assert.Equal(group, ApplyBoards.NotesArrangement(notes));

    [Theory]
    [InlineData("remote", 0)]
    [InlineData("St. Louis hybrid, 1 day", 1)]
    [InlineData("hybrid, days unknown", 1)]
    [InlineData("hybrid: Chicago, IL", 2)]
    [InlineData("not remote: Arlington, VA", 2)]
    public void The_picker_and_the_apply_list_read_one_rule(string remote, int group)
    {
        Assert.Equal(group, WorkArrangement.Group(remote));
        Assert.Equal(group, Assert.Single(FreshPostings.Arrangements(ApplyOrderTests.Picker(("Example", "Staff Engineer", "2026-10-01", remote)))).Value);
    }

    [Fact]
    public async Task A_floor_of_0_keeps_the_groups_own_order()
    {
        Morning morning = ApplyOrderTests.Quiet();
        morning.Config.HybridOnsiteSlots = 0;
        morning.Share.Files["JOBS-2026-11-02.md"] = ApplyOrderTests.Ready(
            [("Onsite01", "Staff Engineer", "Austin TX onsite. ARR:other"), .. Enumerable.Range(1, 12).Select(n => ($"Remote{n:00}", "Staff Engineer", "Remote US. ARR:remote"))]);

        Assert.Equal([.. Enumerable.Range(1, 12).Select(n => $"Remote{n:00}")], await ApplyOrderTests.ListAsync(morning));
    }

    [Fact]
    public void The_floor_moves_the_third_group_s_first_rows_to_the_room_s_last_places_and_drops_nothing()
    {
        string[] rows = ["r1", "r2", "r3", "o1", "o2", "o3"];
        int? Group(string row) => row[0] == 'r' ? WorkArrangement.Remote : null;

        Assert.Equal(["r1", "o1", "o2", "r2", "r3", "o3"], ApplyOrder.Order(rows, Group, _ => false, 3, 2));
        Assert.Equal(["r1", "r2", "r3", "o1", "o2", "o3"], ApplyOrder.Order(rows, Group, _ => false, 3, 0));
        Assert.Equal(["r1", "r2", "r3", "o1", "o2", "o3"], ApplyOrder.Order(rows, Group, _ => false, 1, 2));
        Assert.Equal(["r1", "o1", "r2", "r3", "o2", "o3"], ApplyOrder.Order(rows, Group, _ => false, 2, 2));
        Assert.Equal(["r1", "r2", "o1", "o2", "r3", "o3"], ApplyOrder.Order(rows, Group, _ => false, 4, 2));
        Assert.Equal(["r1", "r2", "r3", "o1", "o2", "o3"], ApplyOrder.Order(rows, Group, _ => false, 5, 2));
    }
}
