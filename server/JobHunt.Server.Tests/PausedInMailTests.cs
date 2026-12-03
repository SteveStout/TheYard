namespace JobHunt.Server.Tests;

/// <summary>
/// RULE 87's paused-room, rung c and late-touch cases (answers A3, A12 and A15), mocks only: while the week's invite count holds the
/// invite room at 0 under the pause, a tier 1 paired row goes as an InMail inside the day's message and action room and every
/// other row stays queued; a poster the feed found by rung c (RULE 73's leader) is written with Lane leaders-, which picks
/// Template A v3; and a late touch's DONE-note line says when its application was sent.
/// </summary>
public sealed class PausedInMailTests
{
    private static readonly DateOnly Day = new(2026, 12, 2);

    private static readonly Ceilings Limits = new(14, 26, 40, 98, 90);

    private static async Task<(WorklistBuilder Builder, DayReads Reads)> DayAsync()
    {
        (Morning morning, _) = await PairTouchTests.DayAsync();
        morning.Config.DryRows = 20;
        // Hank Zill was invited before the application on the real morning; here VidMob's tier 1 poster is open.
        morning.Share.Files["Job_Hunt_Tracker.csv"] = string.Join("\r\n", morning.Share.Files["Job_Hunt_Tracker.csv"].Split("\r\n").Where(line => !line.StartsWith("4145,", StringComparison.Ordinal)));
        DayReads reads = await new DayReader(morning.Share).ReadAsync(Day, default);
        return (new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config), reads);
    }

    private static Task<Worklist> InvitesAsync(WorklistBuilder builder, DayReads reads, OutreachCounts before, int room) =>
        PausedInMail.InvitesAsync(builder, new JobLinks(new PairTouchTests.Titles(), new FakeProse()), reads, Limits, before, room, dry: true, default);

    [Fact]
    public async Task While_the_pause_holds_the_invite_room_at_0_only_a_tier_1_paired_row_goes_and_as_an_InMail()
    {
        (WorklistBuilder builder, DayReads reads) = await DayAsync();
        var before = new OutreachCounts(95, 2, 3, 5);
        Assert.Equal(0, before.InviteRoom(Limits));

        Worklist list = await InvitesAsync(builder, reads, before, before.InviteRoom(Limits));

        WorkRow hank = Assert.Single(list.Rows);
        Assert.Equal(("Hank Zill", WorkAction.Invite, true, "Senior Director, Engineering"), (hank.Person, hank.Action, hank.InMailOnly, hank.Role));
        Assert.Contains("T1", hank.Pair, StringComparison.Ordinal);
        Assert.Contains("invite room paused at 90", hank.Note, StringComparison.Ordinal);
        Assert.Equal(["row", "inmail"], new[] { "row", WorklistTsv.Render(list.Rows).Split('\n')[1].Split('\t')[3] });
        Assert.Contains(list.Dropped, d => d.What.Contains("Kevin Hobson", StringComparison.Ordinal) && d.Reason.Contains("the invite room is paused", StringComparison.Ordinal));
        Assert.Contains(list.Dropped, d => d.What.Contains("Dana Cold", StringComparison.Ordinal) && d.Reason.Contains("only a tier 1 paired row goes", StringComparison.Ordinal));
        Assert.DoesNotContain(list.Rows, row => row.Person == "Kevin Hobson");
    }

    [Fact]
    public async Task With_invite_room_left_the_list_is_the_invite_list_and_no_row_is_an_InMail()
    {
        (WorklistBuilder builder, DayReads reads) = await DayAsync();
        var before = new OutreachCounts(40, 0, 0, 0);

        Worklist list = await InvitesAsync(builder, reads, before, before.InviteRoom(Limits));

        Assert.Contains(list.Rows, row => row.Person == "Kevin Hobson");
        Assert.All(list.Rows, row => Assert.False(row.InMailOnly));
        Assert.DoesNotContain("inmail", WorklistTsv.Render(list.Rows), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_day_with_no_message_room_left_sends_no_InMail_either()
    {
        (WorklistBuilder builder, DayReads reads) = await DayAsync();
        var before = new OutreachCounts(95, 0, 26, 26);

        Worklist list = await InvitesAsync(builder, reads, before, before.InviteRoom(Limits));

        Assert.Empty(list.Rows);
    }

    [Theory]
    [InlineData(89, 0, true)]
    [InlineData(95, 3, true)]
    [InlineData(88, 0, false)]
    public void The_pause_is_the_week_s_count_and_not_the_day_s_invite_ceiling(int week, int today, bool paused) =>
        Assert.Equal(paused, PausedInMail.Paused(new OutreachCounts(week, today, 0, today), Limits));

    [Fact]
    public void A_row_that_was_asked_to_be_an_InMail_and_went_as_anything_else_is_a_claim_that_fails()
    {
        var invite = new RowResult(1, "sent", null, "Hank Zill", "VP", "https://www.linkedin.com/in/hank/", new RowEvidence(true, "Invitation sent", "Hank,\n\nHi.", null, "shots/row-01.jpg"));
        var inMail = invite with { Evidence = new RowEvidence(null, null, "Hank,\n\nHi.", InMail.Mark + " Senior Director, Engineering", "shots/row-01.jpg") };

        Assert.Equal(["an inmail row was not sent as an InMail"], EvidenceCheck.Missing(WorkAction.Invite, "Hank,\n\nHi.", invite, inMailOnly: true));
        Assert.Empty(EvidenceCheck.Missing(WorkAction.Invite, "Hank,\n\nHi.", inMail, inMailOnly: true));
        Assert.Empty(EvidenceCheck.Missing(WorkAction.Invite, "Hank,\n\nHi.", invite));
    }

    [Fact]
    public void A_poster_found_by_rung_c_is_written_with_the_leaders_lane_and_the_others_keep_paired()
    {
        WorkRow apply = new(1, string.Empty, "Pomelo Care", WorkAction.Apply, string.Empty, string.Empty, "https://jobs.ashbyhq.com/pomelo-care/2943fd54", "JOBS-2026-12-02.md:13", Role: "Staff Engineering Manager", Pair: Pairing.ApplicationMark(7), Remote: true);
        QueueBlock Poster(string foundBy) => new(4, "Kevin Hobson", "Pomelo Care", WorkAction.Invite, "x", "QUEUE-hotmgr-2026-12-02.md:40", "A", "https://www.linkedin.com/in/kevinhobson/", Slot: Pairing.Poster, Posting: "https://jobs.ashbyhq.com/pomelo-care/2943fd54", Match: 7, Seat: "VP Engineering", CompanyKey: "pomelocare.com", FoundBy: foundBy);

        string Lane(string foundBy) => EmailLeg.Plan([(apply, true)], [Poster(foundBy)], Day)[0].Contact!.Lane;

        Assert.Equal(["leaders-20261202", "paired-20261202", "paired-20261202", "paired-20261202"], [Lane(Pairing.RungC), Lane(Pairing.RungA), Lane(Pairing.RungB), Lane(string.Empty)]);
    }

    [Fact]
    public async Task A_late_touch_says_when_its_application_was_sent_and_a_same_day_touch_says_nothing()
    {
        (WorklistBuilder builder, DayReads reads) = await DayAsync();
        string[] week = [.. reads.Rows.First(row => row[0] == "4161")];
        week[0] = "4099";
        week[4] = "11/30/2026";
        reads = reads with { Rows = [.. reads.Rows.Where(row => row[0] != "4161"), week] };

        Worklist list = await InvitesAsync(builder, reads, new OutreachCounts(40, 0, 0, 0), 14);

        Assert.Contains("late touch: the application at Pomelo Care was sent Mon 11/30, 2 days before today", Assert.Single(list.Rows, row => row.Person == "Kevin Hobson").Note, StringComparison.Ordinal);
        Assert.Empty(Assert.Single(list.Rows, row => row.Person == "Hank Zill").Note);
        Assert.Equal(string.Empty, Pairing.LateNote(null, Day));
    }

    [Fact]
    public void The_done_note_shows_the_row_s_reason_line_beside_the_result()
    {
        var row = new WorkRow(1, "Kevin Hobson", "Pomelo Care", WorkAction.Invite, "texts/01.txt", "abc123", "https://www.linkedin.com/in/kh/", "q:1", Note: "late touch: the application at Pomelo Care was sent Mon 11/30, 2 days before today");
        var at = new DateTimeOffset(2026, 12, 2, 12, 5, 0, TimeSpan.Zero);
        var report = new LaneReport(Lane.Invites, "claude-sonnet-5-5", false, at, at.AddMinutes(9), new OutreachCounts(19, 2, 0, 2), [row], [], null, [], ["read the files"], null);

        string note = DoneNote.Render(report);

        Assert.Contains("[late touch: the application at Pomelo Care was sent Mon 11/30, 2 days before today]", note, StringComparison.Ordinal);
    }
}
