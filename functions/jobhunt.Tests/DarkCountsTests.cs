using JobHunt.Domain.Features.Card;
using JobHunt.Infrastructure.Features.Card;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The card's first line (RULE 86 item 5): SENT YESTERDAY, read from the count file dark_lanes.py writes, every lane
/// against its cap, a lane at 0 written **DARK**, the week's booked calls against two, and UNKNOWN in bold when the file is
/// missing or older than 26 hours. Strings and a throwaway folder only, never the share (RULE 79).
/// </summary>
public sealed class DarkCountsTests
{
    private const string File = "> RULES FIRST: read systemRules.md before acting on this file.\n\n"
        + "# DARK COUNTS, written by dark_lanes.py 2026-12-01T13:10:15Z (Tue 12/01 07:10 CST)\n\n"
        + "Read: the 6 AM lanes from their Tue 12/01 06:00 run.\n\n"
        + "invites: yesterday 14/14 | zero days in a row 0 | last send 2026-12-01 06:20\n"
        + "messages: yesterday 0/26 | zero days in a row 22 | last send none in 30 days\n"
        + "apply: yesterday 0/? | zero days in a row 3 | last send 2026-11-28 06:33\n"
        + "campaign: yesterday 10/10 | zero days in a row 0 | last send 2026-11-30 08:01\n\n"
        + "DARK: messages sent 0 in 30 days (22 zero days in a row; 12/01: ran, 0 sent)\n";

    private static readonly DateTimeOffset Card = new(2026, 12, 1, 13, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Every_lane_prints_against_its_cap_and_a_lane_at_zero_is_DARK_in_bold()
    {
        Assert.Equal("SENT YESTERDAY: messages **DARK** 0/26 | invites 14/14 | applications **DARK** 0/? | emails 10/10 | interviews booked this week 1/2",
            DarkCounts.Line(File, Card, 1));
    }

    [Fact]
    public void A_missing_file_and_a_stale_one_are_UNKNOWN_in_bold_never_fine()
    {
        Assert.Equal("**SENT YESTERDAY: UNKNOWN, counts not written since never: dispatch/DARK-COUNTS.md is missing**", DarkCounts.Line(null, Card, 0));
        Assert.Equal("**SENT YESTERDAY: UNKNOWN, counts not written since Tue 12/1 07:10 CST**", DarkCounts.Line(File, Card.AddHours(26).AddMinutes(1), 0));
        Assert.StartsWith("SENT YESTERDAY: messages", DarkCounts.Line(File, Card.AddHours(25), 0), StringComparison.Ordinal);
        Assert.Equal("**SENT YESTERDAY: UNKNOWN, counts not written since never: dispatch/DARK-COUNTS.md has no written time**", DarkCounts.Line("invites: yesterday 3/14 |\n", Card, 0));
    }

    [Fact]
    public void A_lane_the_file_does_not_name_is_UNKNOWN_not_a_zero_or_a_pass()
    {
        string line = DarkCounts.Line(File.Replace("campaign: yesterday 10/10", "campaign: soon", StringComparison.Ordinal), Card, 0);
        Assert.Contains("| emails **UNKNOWN** |", line, StringComparison.Ordinal);
    }

    [Fact]
    public void The_line_is_the_card_s_first_under_its_title_ahead_of_the_DARK_and_NOT_WORKING_lines()
    {
        var inputs = new TodayInputs(new DateTime(2026, 12, 1, 7, 30, 0), null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(),
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, [])
        {
            SentYesterday = DarkCounts.Line(File, Card, 0),
            Dark = ["DARK: LinkedIn messages (6 AM): 0 sent in 22 days. Why: x. Fix: y."],
            NotWorking = ["NOT WORKING: W2 pounce since 11/20 08:00. Tried: nothing. Needs you: nothing."],
        };
        string[] card = TodayCard.Render(inputs).Split('\n');
        Assert.Equal("# TODAY, Tuesday 12/1", card[2]);
        Assert.StartsWith("SENT YESTERDAY: messages **DARK** 0/26", card[4], StringComparison.Ordinal);
        Assert.StartsWith("DARK: LinkedIn messages", card[6], StringComparison.Ordinal);
        Assert.StartsWith("**SENT YESTERDAY: UNKNOWN", TodayCard.Render(inputs with { SentYesterday = DarkCounts.Missing }).Split('\n')[4], StringComparison.Ordinal);
    }

    [Fact]
    public void An_input_never_read_is_UNKNOWN()
    {
        var inputs = new TodayInputs(new DateTime(2026, 12, 1, 7, 30, 0), null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(),
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, []);
        Assert.Equal(DarkCounts.Missing, inputs.SentYesterday);
    }

    [Fact]
    public async Task The_source_reads_the_count_file_and_the_week_s_booked_calls_from_the_funnel_log()
    {
        using var scratch = new Scratch();
        scratch.Write(DarkCounts.Path, File);
        scratch.Write(FunnelWeek.Log,
            "2026-11-30 07:30:05 timer: process:Funnel outcome=success took_ms=1 started=x detail=2026-11-29 applied=0 booked=3 campaign=10\n"
            + "2026-12-01 07:30:05 timer: process:Funnel outcome=success took_ms=1 started=x detail=2026-11-30 applied=0 booked=1 campaign=10\n");
        var source = new TodayCardSource(scratch.Store, new NoHttp(), new NetworkFakes.FixedTime(Card));

        var inputs = await source.ReadAsync(CancellationToken.None);

        Assert.Equal("SENT YESTERDAY: messages **DARK** 0/26 | invites 14/14 | applications **DARK** 0/? | emails 10/10 | interviews booked this week 1/2", inputs.SentYesterday);
    }

    [Fact]
    public void Booked_sums_the_week_from_Monday_and_leaves_the_week_before_out()
    {
        const string Log = "2026-11-24 07:30:05 timer: process:Funnel outcome=success took_ms=1 detail=2026-11-23 booked=2\n"
            + "2026-11-29 07:30:05 timer: process:Funnel outcome=success took_ms=1 detail=2026-11-29 booked=4\n"
            + "2026-12-01 07:30:05 timer: process:Funnel outcome=success took_ms=1 detail=2026-11-30 booked=1\n"
            + "2026-12-02 07:30:05 timer: process:Funnel outcome=success took_ms=1 detail=2026-12-01 booked=2\n";
        Assert.Equal(3, FunnelWeek.Booked(Log, new DateOnly(2026, 12, 1)));
        Assert.Equal(6, FunnelWeek.Booked(Log, new DateOnly(2026, 11, 29)));
    }

    private sealed class NoHttp : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("no network in this test");
    }

    [Theory]
    [InlineData("paired: yesterday 1/3 | **SHORT**", "applications 3/? | paired **SHORT** 1/3 | emails")]
    [InlineData("paired: yesterday 0/3 | **SHORT**", "applications 3/? | paired **DARK** 0/3 | emails")]
    [InlineData("paired: yesterday 3/3 | every application paired", "applications 3/? | paired 3/3 | emails")]
    [InlineData("paired: yesterday 0/0 | no applications", "applications 3/? | paired 0/0 | emails")]
    public void The_paired_count_follows_the_applications_short_or_dark(string pairedLine, string expected)
    {
        var now = new DateTimeOffset(2026, 12, 3, 13, 30, 0, TimeSpan.Zero);
        string text = "# DARK COUNTS, written by dark_lanes.py 2026-12-03T13:10:29Z (Thu 12/03 07:10 CST)\n\ninvites: yesterday 12/14 | zero days in a row 0 | last send x\n"
            + "messages: yesterday 2/26 | zero days in a row 0 | last send x\napply: yesterday 3/? | zero days in a row 0 | last send x\ncampaign: yesterday 10/10 | zero days in a row 0 | last send x\n"
            + pairedLine + "\n";

        Assert.Contains(expected, DarkCounts.Line(text, now, 0), StringComparison.Ordinal);
    }

    [Fact]
    public void The_reconnect_report_line_sits_under_the_count_line_on_its_day_only()
    {
        const string Report = "Reconnect: 9 sent, 2 replies, 1 calls booked since 12/11; 31 left";
        string file = File + Report + "\n";
        Assert.Equal(Report, DarkCounts.Report(file, Card));
        Assert.Null(DarkCounts.Report(File, Card));
        Assert.Null(DarkCounts.Report(null, Card));
        Assert.Null(DarkCounts.Report(file, Card.AddHours(27)));
        var inputs = new TodayInputs(new DateTime(2026, 12, 1, 7, 30, 0), null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(),
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, [])
        {
            SentYesterday = DarkCounts.Head(file, Card, 0),
        };
        string[] card = TodayCard.Render(inputs).Split('\n');
        Assert.StartsWith("SENT YESTERDAY: messages", card[4], StringComparison.Ordinal);
        Assert.Equal(Report, card[6]);
        Assert.DoesNotContain(TodayCard.Render(inputs with { SentYesterday = DarkCounts.Head(File, Card, 0) }).Split('\n'), line => line.StartsWith("Reconnect:", StringComparison.Ordinal));
        Assert.Equal(DarkCounts.Line(File, Card, 0), DarkCounts.Head(File, Card, 0));
    }

    [Theory]
    [InlineData("decision-makers: yesterday 3/10 | zero days in a row 0\nDARK: decision-makers 3/10\n", "emails 10/10 | decision makers **DARK** 3/10 | interviews booked")]
    [InlineData("decision-makers: yesterday 3/10\n", "emails 10/10 | decision makers **SHORT** 3/10 | interviews booked")]
    [InlineData("decision-makers: yesterday 0/10 | zero days in a row 2\n", "emails 10/10 | decision makers **DARK** 0/10 | interviews booked")]
    [InlineData("decision-makers: yesterday 10/10 | zero days in a row 0\n", "emails 10/10 | decision makers 10/10 | interviews booked")]
    public void The_decision_makers_count_follows_the_emails_short_or_dark_as_the_file_says(string line, string expected)
    {
        Assert.Contains(expected, DarkCounts.Line(File + line, Card, 0), StringComparison.Ordinal);
    }

    [Fact]
    public void A_hyphenated_lane_is_counted_and_a_file_without_decision_makers_leaves_the_line_as_it_was()
    {
        Assert.Equal((3L, "10"), DarkCounts.Counts(File + "decision-makers: yesterday 3/10 | zero days in a row 0\n")["decision-makers"]);
        Assert.DoesNotContain("decision makers", DarkCounts.Line(File, Card, 0), StringComparison.Ordinal);
        Assert.Equal("feed down", DarkCounts.Supply("SUPPLY 0: decision-makers (feed down)\n")["decision-makers"]);
    }
}
