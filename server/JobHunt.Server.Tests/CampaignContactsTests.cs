namespace JobHunt.Server.Tests;

/// <summary>
/// The decision-maker campaign, mocks only: the decision makers the leaders
/// lane found take the invite room right after the paired rows; a sent invite's live profile read goes back through
/// leaders.py confirm as the seat's proof, and a moved person is dropped; when the browser is down, today's posted contacts
/// with an address are written again as email-first. Nothing runs leaders.py or touches the share (RULE 79).
/// </summary>
public sealed class CampaignContactsTests
{
    private static readonly DateOnly Day = new(2026, 12, 2);

    private static string Posted(string name, string company, string email, string touch) =>
        $"{company}\t{company.ToLowerInvariant()}.com\tStaff Engineer\thttps://jobs.lever.co/{company.ToLowerInvariant()}/1\t{name.Split(' ')[0]}\t{name}\tVP Engineering\thttps://{company.ToLowerInvariant()}.com/team\t{email}\t{(email.Length > 0 ? "https://hunter.io" : string.Empty)}\tabc123\tr\ts\tg\tl\ta\tplatform\tleaders-20261202\t2026-12-02\t{touch}\n";

    [Fact]
    public void The_campaign_s_people_come_from_the_feed_blocks_the_leaders_track_a_rows_and_the_posted_contacts()
    {
        const string Feed = "# OUTREACH-DRAFTS.md\n\n## 1Password - Nancy Wang, Chief Technology Officer\n- Profile: not read\n\n## Truckstop - Sam  Peterson, CTO\n";
        string trackA = string.Join('\t', CampaignContacts.Columns.Take(17)) + "\tLane\n"
            + "Pomelo Care\tpomelocare.com\tStaff EM\thttps://x\tKevin\tKevin Hobson\tVP\thttps://p\t\t\tabc\tr\ts\tg\tl\ta\t\tleaders-20261202\n"
            + "Paired Co\tpaired.com\tStaff EM\thttps://x\tPat\tPat Poster\tEM\thttps://p\t\t\tabc\tr\ts\tg\tl\ta\t\tpaired-20261202\n";

        var people = CampaignContacts.People([Feed], [trackA], [CampaignContacts.Header + "\n" + Posted("Joseph Galarneau", "VidMob", string.Empty, "linkedin")]);

        Assert.Equal(["joseph galarneau", "kevin hobson", "nancy wang", "sam peterson"], people.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_campaign_person_s_posting_comes_from_the_contact_row_first_then_the_feed_block_s_role_line()
    {
        // The leaders lane's feed block as it writes it (staging/apply-<day>-leaders/OUTREACH-DRAFTS.md).
        const string Feed = "## 1Password - Nancy Wang, Chief Technology Officer\n- Profile: not read\n- Seat: read 2026-12-05 at https://1password.com/about\n"
            + "- Role: Staff Developer, Authentication Enablement, posting not read; applications Counts 3994\n\n"
            + "## VidMob - Joseph Galarneau, Chief Product & Technology Officer\n- Role: Senior Director, Engineering, https://jobs.ashbyhq.com/Vidmob/6fb3; applications Counts 4137\n";
        string posted = CampaignContacts.Header + "\n" + Posted("Joseph Galarneau", "VidMob", string.Empty, "linkedin");

        var roles = CampaignContacts.Roles([Feed], [], [posted]);

        Assert.Equal(new CampaignRole("1Password", "Staff Developer, Authentication Enablement"), roles["nancy wang"]);
        Assert.Equal(new CampaignRole("VidMob", "Staff Engineer", "https://jobs.lever.co/vidmob/1"), roles["joseph galarneau"]);
        // The feed block's "- Role:" line carries the posting link too, read without the "; applications" after it.
        Assert.Equal(new CampaignRole("VidMob", "Senior Director, Engineering", "https://jobs.ashbyhq.com/Vidmob/6fb3"), CampaignContacts.Roles([Feed], [], [])["joseph galarneau"]);
    }

    // A campaign card names the posting by the title its board gives today when the row's link
    // is Greenhouse, Ashby or Lever; when the board gives none, or the link is another site's, the row's cell. Never a guess.
    [Theory]
    [InlineData("https://jobs.lever.co/ripple/1", "Staff Software Engineer II, Platform (Payments) - US", "Staff Software Engineer II, Platform (Payments) - US", true)]
    [InlineData("https://jobs.lever.co/ripple/1", null, "Staff Software Engineer, Platform", true)]
    [InlineData("https://careers.ripple.com/jobs/1", "Board Title Never Read", "Staff Software Engineer, Platform", false)]
    public async Task A_campaign_card_names_the_board_s_live_title_and_the_row_s_cell_when_the_board_gives_none(string link, string? live, string named, bool asked)
    {
        (Morning morning, DayReads reads) = await PairTouchTests.DayAsync();
        morning.Share.Files[CampaignContacts.PostedFile(Day)] = CampaignContacts.Header + "\n" + Posted("Dana Cold", "Ripple", string.Empty, "linkedin")
            .Replace("\tStaff Engineer\t", "\tStaff Software Engineer, Platform\t", StringComparison.Ordinal)
            .Replace("https://jobs.lever.co/ripple/1", link, StringComparison.Ordinal);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        morning.Config.DryRows = 20;
        var board = new Board(url => url.Contains("ripple", StringComparison.Ordinal) ? live : null);

        Worklist list = await new JobLinks(board, new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 14, dry: true, default), await builder.CampaignRolesAsync(Day, default), default);

        WorkRow dana = Assert.Single(list.Rows, row => row.Person == "Dana Cold");
        string note = list.Texts[dana.Row];
        Assert.StartsWith($"Dana,\n\nI saw your {named} posting", note, StringComparison.Ordinal);
        Assert.Equal(asked, board.Asked.Contains("jobs.lever.co/ripple/1"));
        Assert.DoesNotContain(board.Asked, url => url.Contains("careers.ripple.com", StringComparison.Ordinal));
        Assert.Equal((string.Empty, string.Empty, JobLinkNote.Expected(note)), (dana.Role, dana.Pair, dana.Expected));
        Assert.False(JobLinkNote.SaysApplied(note, named));
    }

    private sealed class Board(Func<string, string?> title) : IPostingCheck
    {
        public List<string> Asked { get; } = [];

        public Task<string?> LiveTitleAsync(string url, CancellationToken ct)
        {
            Asked.Add(url);
            return Task.FromResult(title(url));
        }
    }

    [Fact]
    public async Task A_campaign_invite_no_application_pairs_names_the_posting_in_the_day_0_card()
    {
        // The 6 December campaign invites carried the feed's common-ground line: the "I saw" line was built for a paired row only.
        (Morning morning, DayReads reads) = await PairTouchTests.DayAsync();
        morning.Share.Files[CampaignContacts.PostedFile(Day)] = CampaignContacts.Header + "\n" + Posted("Dana Cold", "Ripple", string.Empty, "linkedin")
            .Replace("\tStaff Engineer\t", "\tStaff Software Engineer, Platform\t", StringComparison.Ordinal);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        morning.Config.DryRows = 20;
        Worklist list = await new JobLinks(new PairTouchTests.Titles(), new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 14, dry: true, default), await builder.CampaignRolesAsync(Day, default), default);

        WorkRow dana = Assert.Single(list.Rows, row => row.Person == "Dana Cold");
        string note = list.Texts[dana.Row];
        Assert.Equal($"Dana,\n\nI saw your Staff Software Engineer, Platform posting and wanted to put a person behind the resume.\n\n{JobLinkNote.CheckLine} theyard.stevenstout.biz/?view=review&r=dryrun\n\nIs it a bad idea to connect?\n\nThanks,\nSteve\n", note);
        Assert.Equal((string.Empty, string.Empty, JobLinkNote.Expected(note)), (dana.Role, dana.Pair, dana.Expected));
        Assert.Contains("I saw your Staff Engineering Manager, Security posting.", list.Texts[Assert.Single(list.Rows, row => row.Person == "Kevin Hobson").Row], StringComparison.Ordinal);

        Worklist plain = await new JobLinks(new PairTouchTests.Titles(), new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 14, dry: true, default), default);
        Assert.DoesNotContain("I saw your", plain.Texts[Assert.Single(plain.Rows, row => row.Person == "Dana Cold").Row], StringComparison.Ordinal);
    }

    [Fact]
    public void The_campaign_s_rows_go_right_after_the_paired_rows_and_ahead_of_every_other_cold_invite()
    {
        string[][] rows = [["1", "NA", "Beta", "Ashby", "12/2/2026", "", "APPLICATION SUBMITTED by Claude. Page https://jobs.ashbyhq.com/beta/2. | MATCH:9 T1"]];
        QueueBlock[] blocks =
        [
            new(1, "Cold One", "Ripple", WorkAction.Invite, "x", "q:1"),
            new(2, "Nancy Wang", "1Password", WorkAction.Invite, "x", "q:2"),
            new(3, "Post Beta", "Beta", WorkAction.Invite, "x", "q:3", Slot: Pairing.Poster, Match: 9),
            new(4, "Cold Two", "Acme", WorkAction.Invite, "x", "q:4"),
            new(5, "Sam Peterson", "Truckstop", WorkAction.Invite, "x", "q:5"),
        ];
        var applications = Pairing.Applications(rows, Day);

        var ordered = CampaignContacts.Order(Pairing.Rank(blocks, applications, Day), applications, new HashSet<string>(["nancy wang", "sam peterson"], StringComparer.Ordinal), Day);

        Assert.Equal(["Post Beta", "Nancy Wang", "Sam Peterson", "Cold One", "Cold Two"], ordered.Select(block => block.Person));
    }

    [Fact]
    public async Task The_invite_worklist_reads_the_leaders_feed_file_and_puts_its_person_ahead_of_a_cold_row()
    {
        (Morning morning, DayReads reads) = await PairTouchTests.DayAsync();
        reads = reads with { Queues = [.. reads.Queues, new QueueBlock(9, "Nancy Wang", "1Password", WorkAction.Invite, "Nancy,\n\nHi.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nSteve\n", "QUEUE-hotmgr-2026-12-02.md:90", "E", "https://www.linkedin.com/in/nancy-wang/")] };
        morning.Share.Files[CampaignContacts.FeedFile(Day.AddDays(-1))] = "## 1Password - Nancy Wang, Chief Technology Officer\n";
        morning.Config.DryRows = 20;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);

        Worklist list = await builder.InvitesAsync(reads, 14, dry: true, default);

        var people = list.Rows.Select(row => row.Person).ToList();
        Assert.True(people.IndexOf("Nancy Wang") >= 0 && people.IndexOf("Nancy Wang") < people.IndexOf("Dana Cold"), string.Join(", ", people));
    }

    [Fact]
    public void A_browser_down_morning_writes_today_s_posted_rows_with_an_address_again_as_email_first_once()
    {
        string today = CampaignContacts.Header + "\n" + Posted("Nancy Wang", "1Password", "nancy@1password.com", "linkedin")
            + Posted("Sam Peterson", "Truckstop", string.Empty, "linkedin") + Posted("Kevin Hobson", "Pomelo", "kevin@pomelo.com", "email");

        var lines = CampaignContacts.EmailFirst(today);

        string line = Assert.Single(lines);
        Assert.StartsWith("1Password\t", line, StringComparison.Ordinal);
        Assert.EndsWith("\t2026-12-02\temail", line, StringComparison.Ordinal);
        Assert.Equal(CampaignContacts.Columns.Count, line.Split('\t').Length);
        Assert.Empty(CampaignContacts.EmailFirst(today + line + "\n"));
    }

    // The fit line's two phrases sit after the seat read (the Function's TrackAContacts.AskForCell): an email-first copy keeps them.
    [Fact]
    public void An_email_first_copy_keeps_the_seat_read_and_the_two_phrases()
    {
        string row = Posted("Nancy Wang", "1Password", "nancy@1password.com", "linkedin").TrimEnd('\n') + "\thttps://www.linkedin.com/in/nancy-wang/\t2026-12-02\t.NET\tAzure\n";

        string line = Assert.Single(CampaignContacts.EmailFirst(CampaignContacts.Header + "\n" + row));

        string[] cells = line.Split('\t');
        Assert.Equal("email", cells[19]);
        Assert.Equal((".NET", "Azure"), (cells[22], cells[23]));
    }

    [Fact]
    public async Task A_verified_send_s_profile_is_written_back_as_the_seat_proof_and_a_moved_person_is_dropped()
    {
        var share = new MemoryShare();
        var seats = new Seats();
        WorkRow nancy = new(1, "Nancy Wang", "1Password", WorkAction.Invite, "texts/01.txt", "abc123", "https://www.linkedin.com/in/nancy-wang/", "q:1");
        WorkRow ramesh = new(2, "Ramesh Thummalapenta", "Inovalon", WorkAction.Invite, "texts/02.txt", "abc124", string.Empty, "q:2");
        WorkRow unverified = new(3, "Una Verified", "Acme", WorkAction.Invite, "texts/03.txt", "abc125", string.Empty, "q:3");
        var list = new Worklist([nancy, ramesh, unverified], new Dictionary<int, string>(), [], []);
        var result = new LaneResult(
            [
                new RowResult(1, "sent", null, "Nancy Wang", "CTO", "https://www.linkedin.com/in/nancy-wang/", null),
                new RowResult(2, "skipped", "Person moved: profile now reads Senior Director at ELLKAY", null, null, "https://www.linkedin.com/in/ramesh/", null),
                new RowResult(3, "sent", null, "Una Verified", "VP", "https://www.linkedin.com/in/una/", null),
            ], 61, "none", null, null);
        SendRecord[] sends =
        [
            new(nancy, result.Rows[0], "note", [], "claude-sonnet-5-5", string.Empty),
            new(unverified, result.Rows[2], "note", ["pending"], "claude-sonnet-5-5", string.Empty),
        ];
        var lines = new List<string>();
        var start = new LaneStart(Lane.Invites, Day, false, null, []);

        await InviteAfterword.WriteAsync(share, seats, start, list, result, sends, lines, default);
        await InviteAfterword.WriteAsync(share, seats, start with { Dry = true }, list, result, sends, lines, default);

        Assert.Equal(2, seats.Asked.Count);
        Assert.Equal(new SeatRead("https://www.linkedin.com/in/nancy-wang/", Day, "Nancy Wang", "1Password", false), seats.Asked[0]);
        Assert.True(seats.Asked[1].Moved);
        Assert.Equal("SEAT READ: Nancy Wang, 1Password: seat_read=https://www.linkedin.com/in/nancy-wang/|2026-12-02; CONFIRMED Nancy Wang.", lines[0]);
        Assert.Equal("SEAT READ: Ramesh Thummalapenta, Inovalon: moved; MOVED Ramesh Thummalapenta.", lines[1]);
        Assert.Equal(2, lines.Count);
        Assert.Empty(share.Files);
    }

    [Fact]
    public async Task A_browser_down_end_queues_the_unsent_rows_and_writes_the_email_first_rows()
    {
        var share = new MemoryShare();
        string path = CampaignContacts.PostedFile(Day);
        share.Files[path] = CampaignContacts.Header + "\n" + Posted("Nancy Wang", "1Password", "nancy@1password.com", "linkedin");
        WorkRow nancy = new(1, "Nancy Wang", "1Password", WorkAction.Invite, "texts/01.txt", "abc123", string.Empty, "q:1");
        var list = new Worklist([nancy], new Dictionary<int, string>(), [], []);
        var lines = new List<string>();

        await InviteAfterword.WriteAsync(share, null, new LaneStart(Lane.Invites, Day, false, null, []), list, new LaneResult([], null, "browser_down", "no tab", null), [], lines, default);

        Assert.Equal("linkedin=queued: Nancy Wang, 1Password; the browser was down.", lines[0]);
        Assert.Equal($"linkedin=queued: Nancy Wang, 1Password; first_touch=email written to {path}, so the 08:00 pass sends the Day 2 email.", lines[1]);
        Assert.EndsWith("\temail\n", share.Files[path], StringComparison.Ordinal);
        Assert.True(WritePolicy.Allowed(path));
        Assert.False(WritePolicy.Allowed("nightly/track-a-contacts-2026-12-02.tsv"));
    }

    [Theory]
    [InlineData("Chrome would not start on the desktop session", true)]
    [InlineData("invites lane froze and the browser probe after it failed: no tab", true)]
    [InlineData("the feed lane met captcha: a human check", false)]
    public void Only_a_browser_that_is_down_queues_the_campaign(string held, bool down) => Assert.Equal(down, InviteAfterword.BrowserDown(held));

    private sealed class Seats : ISeatProof
    {
        public List<SeatRead> Asked { get; } = [];

        public Task<string> ConfirmAsync(SeatRead read, CancellationToken ct)
        {
            Asked.Add(read);
            return Task.FromResult($"{(read.Moved ? "MOVED" : "CONFIRMED")} {read.Person}\n");
        }
    }
}
