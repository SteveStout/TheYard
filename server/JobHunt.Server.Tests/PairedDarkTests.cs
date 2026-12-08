namespace JobHunt.Server.Tests;

/// <summary>
/// RULE 87's paired touch as the third of December ran it (J:\dispatch\heal-fixtures\30-heal-paired-dark-20261203.txt):
/// the apply lane sent Path Robotics' Engineering Manager, Application Services at 06:15 and its row named the posting on
/// job-boards.greenhouse.io; the feed's poster block for Andy Conley named the same posting on boards.greenhouse.io, the
/// link Greenhouse also serves it on. The job link step read the two hosts as two postings, so the invite went out at
/// 06:40 as the cold note, no role and no PAIRED marker, and the day counted paired 0 of 2. And a paired invite whose
/// evidence was whole was never read on the sent page, so its row said "Verified." and not "Verified on the sent page",
/// which is what the Function's OutreachArms and dark_lanes.py hold an invite to. Mocks only (RULE 79).
/// </summary>
public sealed class PairedDarkTests
{
    private static readonly DateOnly Day = new(2026, 12, 3);

    private const string Title = "Engineering Manager, Application Services";

    private const string Tracker = "\"\"\"Count\"\"\",Person,Company,Communication,Date,Phone/Email,Notes\r\n"
        + "4196,NA,Path Robotics,Greenhouse,12/3/2026,,\"APPLICATION SUBMITTED by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 06:15 Central. Verified. Title as read: Engineering Manager, Application Services. Page https://job-boards.greenhouse.io/pathrobotics/jobs/8937704002?gh_jid=8937704002. Source JOBS-2026-12-03.md:11, Engineering Manager, Application Services, posted 2026-12-02. | MATCH:6 T2\"\r\n";

    /// <summary>J:\linkedin-proof\QUEUE-hotmgr-2026-12-03.md block 3, as the feed wrote it.</summary>
    private const string Queue = "# QUEUE-hotmgr-2026-12-03\n\n"
        + "### 3. Andy Conley, Path Robotics (Director of Application Engineering). Code [code].\n"
        + "- Seat: Director of Application Engineering\n- Profile: https://www.linkedin.com/in/andyconley/\n- Hot: A\n"
        + "- Why: paired: Engineering Manager, Application Services, MATCH 6\n- Slot: poster\n"
        + "- Posting: https://boards.greenhouse.io/pathrobotics/jobs/8937704002?gh_jid=8937704002\n"
        + "- Company key: path-robotics.com\n- Found by: c\n\n"
        + "```\nAndy,\n\nWe both build on C# and .NET for modern API work. I moved four apps onto one .NET platform on Azure and cut release cycle time 50%.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n```\n";

    [Fact]
    public async Task The_12_3_poster_block_on_the_other_greenhouse_host_pairs_with_its_application()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty), Tracker);
        foreach (string queue in morning.Share.Files.Keys.Where(key => key.StartsWith("linkedin-proof/", StringComparison.Ordinal)).ToList())
        {
            morning.Share.Files.Remove(queue);
        }
        morning.Share.Files["linkedin-proof/QUEUE-hotmgr-2026-12-03.md"] = Queue;
        DayReads reads = await new DayReader(morning.Share).ReadAsync(Day, default);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        morning.Config.DryRows = 20;

        Worklist list = await new JobLinks(new OneTitle(), new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 14, dry: true, default), default);

        WorkRow andy = Assert.Single(list.Rows, row => row.Person == "Andy Conley");
        // Andy's hook and the reason do not both fit: the hook stays (rung 4).
        Assert.Contains($"I saw your {Title} posting.\n\n{JobLinkNote.CheckLine} ", list.Texts[andy.Row], StringComparison.Ordinal);
        Assert.DoesNotContain("greenhouse.io", list.Texts[andy.Row], StringComparison.Ordinal);
        Assert.Equal(" | PAIRED:job-boards.greenhouse.io/pathrobotics/jobs/8937704002 | MATCH:6 T2", andy.Pair);
        Assert.Equal(Title, andy.Role);
    }

    [Fact]
    public void The_two_greenhouse_hosts_name_one_posting_and_other_boards_do_not_fold()
    {
        Assert.True(Pairing.SamePosting("https://boards.greenhouse.io/pathrobotics/jobs/8937704002?gh_jid=8937704002", "job-boards.greenhouse.io/pathrobotics/jobs/8937704002"));
        Assert.True(Pairing.SamePosting("job-boards.greenhouse.io/pathrobotics/jobs/8937704002", "job-boards.greenhouse.io/pathrobotics/jobs/8937704002"));
        Assert.False(Pairing.SamePosting("boards.greenhouse.io/pathrobotics/jobs/8937704002", "job-boards.greenhouse.io/pathrobotics/jobs/1111111111"));
        Assert.False(Pairing.SamePosting("jobs.lever.co/gamma/3", "jobs.ashbyhq.com/gamma/3"));
        Assert.False(Pairing.SamePosting(string.Empty, "jobs.lever.co/gamma/3"));
    }

    [Fact]
    public async Task A_paired_invite_with_whole_evidence_is_read_on_the_sent_page()
    {
        var (row, sent) = await RunAsync(paired: true, page: ["Andy Conley", "Loren Reis"]);
        Assert.Equal(1, sent.Reads);
        Assert.Empty(row.Missing);
        Assert.True(row.OnSentPage);
    }

    [Fact]
    public async Task A_paired_invite_not_yet_on_the_sent_page_stays_verified_by_its_own_evidence()
    {
        var (row, sent) = await RunAsync(paired: true, page: ["Loren Reis"]);
        Assert.Equal(1, sent.Reads);
        Assert.Empty(row.Missing);
        Assert.False(row.OnSentPage);
    }

    [Fact]
    public async Task A_cold_invite_with_whole_evidence_costs_no_sent_page_read()
    {
        var (row, sent) = await RunAsync(paired: false, page: ["Andy Conley"]);
        Assert.Equal(0, sent.Reads);
        Assert.Empty(row.Missing);
        Assert.False(row.OnSentPage);
    }

    [Fact]
    public async Task An_invite_the_lane_verified_by_Pending_and_its_card_reads_verified_on_the_sent_page()
    {
        // The lane reads every card of its run on the sent page before it reports (LINKEDIN-INVITES-LANE.md step 7), so whole
        // evidence with Pending is the sent page's proof; a row that said only "Verified." was never counted.
        var (row, _) = await RunAsync(paired: false, page: []);
        string line = TrackerRowFile.Line(row, new DateTimeOffset(2026, 12, 3, 12, 40, 0, TimeSpan.Zero));
        Assert.Contains("06:40 Central. Verified on the sent page (the lane's card read and Pending).", line, StringComparison.Ordinal);

        var (paired, _) = await RunAsync(paired: true, page: ["Andy Conley"]);
        Assert.Contains("Verified on the sent page (name and Pending).", TrackerRowFile.Line(paired, DateTimeOffset.UnixEpoch), StringComparison.Ordinal);

        SendRecord inMail = row with { Reported = row.Reported with { Evidence = new RowEvidence(null, null, Note, "INMAIL: Staff Engineer", null) } };
        Assert.Contains(". Verified. ", TrackerRowFile.Line(inMail, DateTimeOffset.UnixEpoch), StringComparison.Ordinal);
    }

    private const string Note = "Andy,\n\nWe both build on C# and .NET for modern API work.\n\nThanks,\nSteve";

    private static async Task<(SendRecord Row, FakeSentInvites Sent)> RunAsync(bool paired, IReadOnlyList<string> page)
    {
        string evidence = $$"""{"pending":true,"toast":"Invitation sent to Andy.","read_back":"{{Note.Replace("\n", "\\n", StringComparison.Ordinal)}}","confirmation":null,"screenshot":null}""";
        string result = $$"""{"rows":[{"row":1,"outcome":"sent","reason":null,"person":"Andy Conley","title":"Director of Application Engineering","profile_url":"https://www.linkedin.com/in/andyconley/","evidence":{{evidence}}}],"live_invite_count":52,"stop_condition":"none","stop_detail":null,"stop_screenshot":null}""";
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.With(result)));
        morning.Config.Lanes["invites"] = new LaneConfig { Model = "claude-sonnet-5-5", Effort = "low", MaxTurns = 200, TimeoutMinutes = 40, TargetModel = "claude-haiku-5-5" };
        var sent = new FakeSentInvites(page);
        var runner = new LaneRunner(morning.Share, morning.Claude, morning.Usage, morning.Config, morning.Time) { Sent = sent };
        var list = new Worklist(
            [new WorkRow(1, "Andy Conley", "Path Robotics", WorkAction.Invite, "texts/01.txt", "fbl49r", "https://www.linkedin.com/in/andyconley/", "QUEUE-hotmgr-2026-12-03.md:57", Pair: paired ? Pairing.PairMark("job-boards.greenhouse.io/pathrobotics/jobs/8937704002", 6) : string.Empty)],
            new Dictionary<int, string> { [1] = Note },
            [],
            []);
        LaneReport report = await runner.RunAsync(new LaneStart(Lane.Invites, Day, false, null, [], 4), list, default);
        return (Assert.Single(report.Sends), sent);
    }

    private sealed class OneTitle : IPostingCheck
    {
        public Task<string?> LiveTitleAsync(string url, CancellationToken ct) =>
            Task.FromResult<string?>(url.Contains("pathrobotics/jobs/8937704002", StringComparison.Ordinal) ? Title : null);
    }
}
