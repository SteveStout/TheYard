using JobHunt.Domain.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The night's board scan reads on past its 8-minute budget: in the carry hours, 2 to 5 AM Central, the scan reads only
/// the boards not read since 1 AM, least recently read first, and writes a "scan carry:" line. Once the 8 AM pass has
/// written, a night that read under 80% of its boards is one DARK line on NOT-WORKING.md and the card.
/// </summary>
public sealed class BoardScanCarryTests
{
    // 03:20 Central on 12/18 (UTC-6); the night's scan began at 01:00 Central, 07:00 UTC.
    private static readonly DateTimeOffset Carry = new(2026, 12, 18, 9, 20, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset OneAm = new(2026, 12, 18, 7, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Day = new(2026, 12, 18);

    [Fact]
    public async Task A_carry_scan_reads_only_the_boards_not_read_since_1_AM()
    {
        var companies = new Companies(
            new BoardCompany(1, "ashby", "read") { ScannedAt = OneAm.AddMinutes(3) },
            new BoardCompany(2, "lever", "old") { ScannedAt = OneAm.AddDays(-1) },
            new BoardCompany(3, "greenhouse", "never"));
        var boards = new Boards { ["read"] = [Job("Lead .NET Engineer")], ["old"] = [Job("Staff Engineer")], ["never"] = [Job("Senior C# Engineer")] };

        string line = await new BoardScan(companies, boards, new Fixed(Carry)) { Since = CentralClock.ScanStart(Carry) }.RunAsync(CancellationToken.None);

        Assert.Equal("2 of 3 boards unread tonight, 2 answered, 2 postings, 1 .NET", line);
        Assert.Equal([2, 3], companies.Scanned);
        Assert.Equal("0 of 1 boards unread tonight, 0 answered, 0 postings, 0 .NET",
            await new BoardScan(new Companies(new BoardCompany(1, "ashby", "read") { ScannedAt = OneAm.AddMinutes(3) }), boards, new Fixed(Carry)) { Since = OneAm }.RunAsync(CancellationToken.None));
    }

    [Fact]
    public void The_carry_hours_are_2_to_5_AM_Central_and_the_night_began_at_1_AM()
    {
        Assert.True(CentralClock.IsCarryHour(Carry));
        Assert.True(CentralClock.IsCarryHour(OneAm.AddHours(1)));
        Assert.True(CentralClock.IsCarryHour(OneAm.AddHours(4).AddMinutes(59)));
        Assert.False(CentralClock.IsCarryHour(OneAm));
        Assert.False(CentralClock.IsCarryHour(OneAm.AddHours(5)));
        Assert.Equal(OneAm, CentralClock.ScanStart(Carry));
        Assert.Equal(OneAm, CentralClock.ScanStart(OneAm.AddHours(1)));
        // 14 March 2027: 1 AM was standard time (07:00 UTC) and 3 AM is daylight time (08:00 UTC).
        Assert.Equal(new DateTimeOffset(2027, 3, 14, 7, 0, 0, TimeSpan.Zero), CentralClock.ScanStart(new DateTimeOffset(2027, 3, 14, 8, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public void A_night_that_read_under_80_percent_is_one_DARK_line_from_6_AM_in_time_for_the_7_30_card()
    {
        const string night = "2026-12-17 01:08:00 scan: 200 boards, 199 answered, 900 postings, 40 .NET\r\n"
            + "2026-12-18 01:08:12 scan: 200 boards, 120 answered, 900 postings, 40 .NET, 80 left at the 8-minute budget | boards: none | seeded | pages\r\n"
            + "2026-12-18 02:08:01 scan carry: 80 of 200 boards unread tonight, 30 answered, 100 postings, 4 .NET\r\n";
        const string eight = "2026-12-18 08:01:10 campaign: 3 eligible, 3 sent of 10\r\n";

        Assert.Null(ScanCover.Line(night, Day, 5));
        Assert.Equal(ScanCover.Line(night, Day, 6), ScanCover.Line(night + eight, Day, 5));
        string line = ScanCover.Line(night, Day, 7)!;
        Assert.Equal(DarkLanes.Prefix + "The night's board scan read 150 of 200 boards (75%), under 80%. Why: 50 boards were left at the 8-minute budget or did not answer. "
            + "Fix: the unread boards are read first at the next 1 AM scan, and its carry hours, 2 to 5 AM, read on past the budget.", line);
        Assert.Null(ScanCover.Line(night + "2026-12-18 03:08:01 scan carry: 50 of 200 boards unread tonight, 10 answered, 9 postings, 0 .NET\r\n" + eight, Day));
        Assert.Null(ScanCover.Line(eight, Day));
        Assert.Null(ScanCover.Line(night + eight, Day.AddDays(1)));
    }

    [Fact]
    public void A_night_whose_1_AM_scan_wrote_no_line_is_judged_from_its_carry_lines()
    {
        // The 1 AM run died with no line; the newest run, a 2 AM carry, passed W12. The carries read 120 of 200 boards.
        const string carries = "2026-12-18 02:08:01 scan carry: 200 of 200 boards unread tonight, 90 answered, 300 postings, 9 .NET\r\n"
            + "2026-12-18 03:08:01 scan carry: 110 of 200 boards unread tonight, 30 answered, 40 postings, 1 .NET\r\n";

        Assert.Equal(DarkLanes.Prefix + "The night's board scan read 120 of 200 boards (60%), under 80%. Why: the 1 AM scan wrote no line, "
            + "so only the carry hours, 2 to 5 AM, read, and 80 boards were left unread. "
            + "Fix: the unread boards are read first at the next 1 AM scan, and its carry hours, 2 to 5 AM, read on past the budget.", ScanCover.Line(carries, Day, 7));
        // Carries that read enough are a whole night; no carry and no 1 AM line is still W12's.
        Assert.Null(ScanCover.Line("2026-12-18 02:08:01 scan carry: 200 of 200 boards unread tonight, 190 answered, 300 postings, 9 .NET\r\n", Day, 7));
        Assert.Null(ScanCover.Line("2026-12-18 08:01:10 campaign: 3 eligible, 3 sent of 10\r\n", Day, 7));
    }

    [Fact]
    public void A_board_the_1_AM_scan_read_but_could_not_mark_is_counted_once()
    {
        // 150 answered at 1 AM, but 20 of their marks failed, so the 2 AM carry found 70 unread (50 unanswered and those 20)
        // and read 25 of them again: 20 already counted, 5 new. The night read 155 boards, not 175.
        const string night = "2026-12-18 01:08:12 scan: 200 boards, 150 answered, 900 postings, 12 .NET, 50 left at the 8-minute budget\r\n"
            + "2026-12-18 02:08:01 scan carry: 70 of 200 boards unread tonight, 25 answered, 30 postings, 0 .NET\r\n";

        Assert.StartsWith(DarkLanes.Prefix + "The night's board scan read 155 of 200 boards (77%), under 80%.", ScanCover.Line(night, Day, 7), StringComparison.Ordinal);
    }

    [Fact]
    public void The_dark_lines_carry_the_scan_s_line()
    {
        string log = "2026-12-18 01:08:12 scan: 100 boards, 50 answered, 9 postings, 1 .NET, 50 left at the 8-minute budget\r\n";
        var reads = new DarkReads(string.Empty, new Dictionary<string, string>(), [], string.Empty, string.Empty, log, new HashSet<string>(), new HashSet<string>()) { Hour = 7 };

        Assert.Contains(DarkLanes.Lines(reads, Day), l => l.StartsWith(DarkLanes.Prefix + "The night's board scan read 50 of 100 boards (50%)", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("3 of 9 boards unread tonight, 3 answered, 2 postings, 0 .NET, postings blocked: no_postings", "blocked")]
    [InlineData("FAILED: every board skipped, 3 of 9 boards unread tonight, 3 answered", "failed")]
    [InlineData("3 of 9 boards unread tonight, 3 answered, 2 postings, 0 .NET, postings_seen 2", "success")]
    public void A_carry_line_comes_to_the_same_outcome_the_1_AM_line_would(string scan, string outcome) => Assert.Equal(outcome, BoardScanTimer.Outcome(scan));

    private static BoardPosting Job(string title) => new(title, "text", new DateOnly(2026, 12, 1)) { Id = title, Url = "https://x/" + title, Location = "Remote" };

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Boards : Dictionary<string, IReadOnlyList<BoardPosting>>, IBoardReader
    {
        public Task<IReadOnlyList<BoardPosting>?> PostingsAsync(string kind, string token, CancellationToken ct) =>
            Task.FromResult(TryGetValue(token, out var postings) ? postings : null);
    }

    private sealed class Companies(params BoardCompany[] boards) : ICompanyBook
    {
        public List<int> Scanned { get; } = [];

        public Task<CompanyRecord?> FindAsync(string key, CancellationToken ct) => Task.FromResult<CompanyRecord?>(null);

        public Task MarkDoNotEmailAsync(int companyId, DateTimeOffset at, CancellationToken ct) => Task.CompletedTask;

        public Task<int> SaveAsync(SpoolCompany company, string run, DateTimeOffset at, CancellationToken ct) => Task.FromResult(0);

        public Task<IReadOnlyList<BoardCompany>> BoardsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<BoardCompany>>(boards);

        public Task MarkScannedAsync(int companyId, DateOnly? lastDotNetPostingAt, string? lastDotNetPostingTitle, DateTimeOffset at, CancellationToken ct)
        {
            Scanned.Add(companyId);
            return Task.CompletedTask;
        }
    }
}
