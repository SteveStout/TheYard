namespace JobHunt.Server.Tests;

/// <summary>
/// Two reasons the apply lane read dark in the week to 11/30. The morning card held six lines and a morning has a header
/// and six lanes, so apply, the last lane, was cut from every card: 11/28's card ends at network although apply placed
/// Twin Health and Fanatics that morning. And Greenhouse's EU host, job-boards.eu.greenhouse.io, takes the same
/// no-account form as its US hosts, yet NICE and ASM postings there went to the blockers list as an account wall.
/// </summary>
public sealed class ApplyDarkTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private static LaneReport Lane(Lane lane) =>
        new(lane, "claude-sonnet-5-5", false, At, At.AddMinutes(9), new OutreachCounts(3, 0, 0, 0), [], [], new LaneResult([], null, "none", null, null), [], [], null);

    [Fact]
    public void A_morning_of_six_lanes_keeps_the_apply_line_inside_six_lines()
    {
        string card = RunCard.Render(new DateOnly(2026, 11, 28), false, [.. RunSlot.Order.Select(Lane)], []);
        string[] lines = card.TrimEnd().Split('\n');
        Assert.True(lines.Length <= RunCard.MostLines, card);
        Assert.Contains("apply:", card, StringComparison.Ordinal);
        Assert.Contains("network:", lines[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void Extra_lines_past_a_full_card_are_folded_into_the_last_line_not_dropped()
    {
        string card = RunCard.Render(new DateOnly(2026, 11, 28), false, [.. RunSlot.Order.Select(Lane)], ["TRACKER ROW NOT WRITTEN for row 2"]);
        Assert.True(card.TrimEnd().Split('\n').Length <= RunCard.MostLines, card);
        Assert.Contains("TRACKER ROW NOT WRITTEN for row 2", card, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://job-boards.eu.greenhouse.io/nice/jobs/5043854101")]
    [InlineData("https://job-boards.eu.greenhouse.io/asm/jobs/5019851101")]
    public void A_greenhouse_eu_form_is_reachable_with_no_account(string link)
    {
        Assert.True(ApplyBoards.Reachable(new Posting("NICE", "Lead Software Engineer", link, "greenhouse", "JOBS-2026-11-26.md:29")));
        Assert.Equal($"greenhouse/{link.Split('/')[3]}", ApplySkips.Board(link));
    }
}
