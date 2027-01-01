namespace JobHunt.Server.Tests;

/// <summary>
/// An apply morning sent nothing, and one of its rows was a Greenhouse embed form (embed/job_app?for=&lt;company&gt;) the lane
/// skipped on the same required question it had skipped that company's forms on for a fortnight. The posting's own skip
/// was older than standard-answers.md's last change, so <see cref="ApplySkips.Answered"/> put it back, and the company's
/// two later skips (other postings, the same question, both after the change) did not hold it, because
/// <see cref="ApplySkips.Board"/> read no company from an embed address although its for= names one. An embed form now
/// sits on its company's board, and a company skip on that board after the change keeps the board's other postings off
/// as the posting's own skip would. The company is made up and the share is in memory (RULE 79).
/// </summary>
public sealed class ApplyEmbedBoardTests
{
    private const string Blueprint = "https://job-boards.greenhouse.io/embed/job_app?for=example0101&token=8400001";

    private const string Security = "https://job-boards.greenhouse.io/embed/job_app?for=example0101&token=8400002";

    private const string Principal = "https://job-boards.greenhouse.io/embed/job_app?for=example0101&token=8400003";

    private const string Other = "https://job-boards.greenhouse.io/exampleother/jobs/4500000009";

    // The morning's READY TO APPLY rows cut short: the embed form, and a board nothing holds.
    private const string Jobs = $"""
        ## READY TO APPLY
        | # | Company | Role | Link | Board | Band | Posted | Notes |
        |---|---|---|---|---|---|---|---|
        | 7 | Example Embed Co | Principal Integration Engineer | {Blueprint} | greenhouse | $224,000-$308,000, published band, PASS | 2026-11-01 (2 days) | |
        | 2 | Example Other Co | Senior Manager, Engineering | {Other} | greenhouse | $170,000-$220,000, printed in the Greenhouse posting text, PASS | 2026-11-02 (1 days) | |
        """;

    // The week the morning read, moved to the test's days: the posting's own skip six days back, the bank's change three
    // days back, and the company's two other forms skipped on the same question on each of the two days after it.
    private const string Week = $"""
        {Blueprint}	2026-10-28	no banked answer: required question on outside business activities he would continue if hired
        {Security}	2026-11-01	no banked answer: required question on outside business activity he would continue if hired
        {Principal}	2026-11-02	no banked answer: two required screening questions have no company-specific banked answer.

        """;

    private static string Table => Week.Replace("\r", string.Empty, StringComparison.Ordinal);

    private static async Task<Worklist> BuildAsync(string table)
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"));
        morning.Share.Files.Remove("APPLY-SWEEP-2026-10-28-ainative.md");
        morning.Share.Files["leads/scored.tsv"] = string.Empty;
        morning.Share.Files["JOBS-2026-11-03.md"] = Jobs;
        morning.Share.Files[WritePolicy.SkipsTable] = table;
        morning.Share.Files["standard-answers.md"] = "bank";
        morning.Share.Changed["standard-answers.md"] = new DateTimeOffset(2026, 10, 31, 15, 48, 0, TimeSpan.Zero);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        var reads = await new DayReader(morning.Share).ReadAsync(new DateOnly(2026, 11, 3), default);
        return await builder.ApplyAsync(reads, null, false, default);
    }

    [Theory]
    [InlineData("https://job-boards.greenhouse.io/embed/job_app?for=example0101&token=8400001", "greenhouse/example0101")]
    [InlineData("https://boards.greenhouse.io/embed/job_app?token=1&for=ExampleMap", "greenhouse/examplemap")]
    [InlineData("https://job-boards.greenhouse.io/embed/job_app/confirmation?for=example0101&token=8400001", "greenhouse/example0101")]
    [InlineData("https://boards.greenhouse.io/embed/job_app?token=1", null)]
    public void An_embed_form_sits_on_the_board_its_for_names(string link, string? board) => Assert.Equal(board, ApplySkips.Board(link));

    [Fact]
    public void The_week_holds_the_embed_company_s_board_and_does_not_put_the_form_back()
    {
        Assert.Contains("greenhouse/example0101", ApplySkips.Boards(Table, new DateOnly(2026, 11, 3)));
        Assert.Empty(ApplySkips.Answered(Table, new DateOnly(2026, 11, 3), new DateOnly(2026, 10, 31)));
    }

    [Fact]
    public async Task The_morning_takes_no_row_of_the_held_embed_company_and_keeps_the_board_nothing_holds()
    {
        Worklist list = await BuildAsync(Table);
        Assert.DoesNotContain(list.Rows, row => row.Company == "Example Embed Co");
        Assert.Contains(list.Rows, row => row.Company == "Example Other Co");
    }

    [Fact]
    public async Task With_no_company_skip_after_the_change_the_embed_form_still_comes_back_once()
    {
        string before = $"{Blueprint}\t2026-10-28\tno banked answer: required question on outside business activities\n";
        Assert.Equal([ApplySkips.Key(Blueprint)], ApplySkips.Answered(before, new DateOnly(2026, 11, 3), new DateOnly(2026, 10, 31)));
        Worklist list = await BuildAsync(before);
        Assert.Contains(list.Rows, row => row.Company == "Example Embed Co");
    }
}
