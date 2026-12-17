using JobHunt.Domain.Features.Card;
using JobHunt.Domain.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The 07:30 card's two lines: the day's floors beside SENT YESTERDAY ("TODAY BY 16:00",
/// read from the line J:\dispatch\dark_lanes.py writes into DARK-COUNTS.md) and the one unblock list (J:\UNBLOCK-LIST.md:
/// its count and its top three only). A file or line that is not there prints nothing new, and neither passes a road
/// W14 counts. The files are made up in the shapes their writers use.
/// </summary>
public sealed class TodayFloorAndUnblockTests
{
    private const string Counts = "> RULES FIRST: read systemRules.md before acting on this file.\n\n"
        + "# DARK COUNTS, written by dark_lanes.py 2026-12-18T13:10:15Z (Fri 12/18 07:10 CST)\n\n"
        + "invites: yesterday 14/14 | zero days in a row 0 | last send 2026-12-17 06:20\n"
        + "messages: yesterday 1/1 | zero days in a row 0 | last send 2026-12-17 06:30\n"
        + "apply: yesterday 2/? | zero days in a row 0 | last send 2026-12-17 06:33\n"
        + "campaign: yesterday 10/10 | zero days in a row 0 | last send 2026-12-17 08:01\n"
        + "TODAY BY 16:00: invites 14 | email 10 | messages 2 due | paired 3 READY\n";

    private const string List = "UNBLOCK: 5 applications need you\n\nRanked by band top, then MatchScore. Read by the 07:30 card.\n\n"
        + "1. Acme, Staff Engineer, band top $240,000, match 9: create the account at the Workday form https://acme.wd1.myworkdayjobs.com/x (waiting 2 days)\n"
        + "2. Beta, Engineering Manager, band top $220,000, match 8: sign in to Greenhouse https://job-boards.greenhouse.io/beta/jobs/1 (waiting 1 day)\n"
        + "3. Gamma, Lead Engineer, band top $210,000, match 8: tick the arbitration box https://jobs.lever.co/gamma/2 (waiting 1 day)\n"
        + "4. Delta, Staff Engineer, band top $200,000, match 7: the CAPTCHA https://jobs.ashbyhq.com/delta/3 (waiting 3 days)\n"
        + "5. Echo, Principal, band top $190,000, match 7: Proposed: queue it later https://x.example (waiting 0 days)\n";

    private static readonly DateTimeOffset Card = new(2026, 12, 18, 13, 30, 0, TimeSpan.Zero);

    [Fact]
    public void The_count_line_carries_today_s_floors_beside_sent_yesterday()
    {
        Assert.Equal("SENT YESTERDAY: messages 1/1 | invites 14/14 | applications 2/? | emails 10/10 | interviews booked this week 1/2"
            + " || TODAY BY 16:00: invites 14 | email 10 | messages 2 due | paired 3 READY", DarkCounts.Line(Counts, Card, 1));
    }

    [Fact]
    public void A_file_with_no_floor_line_or_a_stale_one_prints_no_floors()
    {
        string none = Counts.Replace("TODAY BY 16:00: invites 14 | email 10 | messages 2 due | paired 3 READY\n", string.Empty, StringComparison.Ordinal);
        Assert.EndsWith("interviews booked this week 1/2", DarkCounts.Line(none, Card, 1), StringComparison.Ordinal);
        Assert.DoesNotContain("TODAY BY", DarkCounts.Line(Counts, Card.AddHours(27), 1), StringComparison.Ordinal);
    }

    [Fact]
    public void The_unblock_list_prints_its_count_and_top_three_only()
    {
        string section = TodayUnblock.FromList(List)!;
        Assert.StartsWith(TodayUnblock.Heading + "\n\nUNBLOCK: 5 applications need you (J:\\UNBLOCK-LIST.md)\n\n", section, StringComparison.Ordinal);
        Assert.Contains("- 1. Acme, Staff Engineer", section, StringComparison.Ordinal);
        Assert.Contains("- 3. Gamma, Lead Engineer", section, StringComparison.Ordinal);
        Assert.DoesNotContain("Delta", section, StringComparison.Ordinal);
        Assert.DoesNotContain("Echo", section, StringComparison.Ordinal);
        Assert.EndsWith("(waiting 1 day)\n\n", section, StringComparison.Ordinal);
        Assert.Null(TodayUnblock.FromList(string.Empty));
        Assert.Null(TodayUnblock.FromList("UNBLOCK: 0 applications need you\n"));
        Assert.Null(TodayUnblock.FromList("some other file\n1. x\n"));
    }

    [Fact]
    public void The_count_is_the_first_line_that_starts_with_UNBLOCK_after_the_rules_line_and_the_items_come_after_it()
    {
        string file = "> RULES FIRST: read J:\\mentor\\systemRules.md before you act on this file.\n\n# Unblock list\n\n"
            + "1. an old numbered note above the count\n" + List;
        string section = TodayUnblock.FromList(file)!;
        Assert.StartsWith(TodayUnblock.Heading + "\n\nUNBLOCK: 5 applications need you (J:\\UNBLOCK-LIST.md)\n\n- 1. Acme", section, StringComparison.Ordinal);
        Assert.DoesNotContain("old numbered note", section, StringComparison.Ordinal);
        Assert.Contains("- 3. Gamma, Lead Engineer", section, StringComparison.Ordinal);
        Assert.Null(TodayUnblock.FromList("> RULES FIRST: read the rules.\n\n1. x\n"));
        Assert.Null(TodayUnblock.FromList(null));
    }

    [Fact]
    public void A_ranked_line_that_reads_as_a_road_never_prints()
    {
        string road = "UNBLOCK: 3 applications need you\n\n1. Echo, Principal: Proposed: x\n2. Fox, Staff: queue it now\n";
        Assert.Equal(TodayUnblock.Heading + "\n\nUNBLOCK: 3 applications need you (J:\\UNBLOCK-LIST.md)\n\n", TodayUnblock.FromList(road));
        Assert.Contains("- 3. Golf", TodayUnblock.FromList(road + "3. Golf, Lead: sign in https://x.example\n"), StringComparison.Ordinal);
        Assert.True(WatchJudge.Reached(TodayUnblock.FromList(List) + TodayUnblock.FromList(road)).Pass);
    }
}
