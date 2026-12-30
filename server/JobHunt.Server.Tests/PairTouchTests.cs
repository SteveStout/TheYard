using JobHunt.Domain.Shared.Applications;
using Xunit.Abstractions;

namespace JobHunt.Server.Tests;

/// <summary>
/// RULE 87: a same-day, role-named touch for every application, more outreach for a better match, all of it automated.
/// The fixture day is the second of December as it ran: OpenGov, Pomelo Care and VidMob applied at 06:52,
/// Amit Dhodapkar (OpenGov) and Hank Zill (VidMob) already invited that morning before the applications, Kevin Hobson
/// (Pomelo Care) not. The MATCH scores are this lane's fixture scores read off that night's JOBS file's Notes the way
/// LEADS-LANE step 4 scores a lead. Mocks only: a MemoryShare, no browser, nothing sent (RULE 79).
/// </summary>
public sealed class PairTouchTests(ITestOutputHelper output)
{
    private static readonly DateOnly Day = new(2026, 12, 2);

    private const string OpenGov = "https://jobs.ashbyhq.com/opengov/b36c4068-3ef4-4271-95c8-4a6f9ea631ba";
    private const string Pomelo = "https://jobs.ashbyhq.com/pomelo-care/2943fd54-30fc-4953-9ea2-bcb580521942";
    private const string VidMob = "https://jobs.ashbyhq.com/Vidmob/6fb31fb1-9fb4-4352-86f0-a63ebc5fee6e";

    private static readonly Dictionary<string, (int Match, string Why, string Title)> Scores = new(StringComparer.Ordinal)
    {
        ["OpenGov"] = (5, "onsite Boston, offshore-heavy team, sensor data new to him", "Staff Software Engineer"),
        ["Pomelo Care"] = (7, "remote, C# named, manager seat; security depth and manager years thin", "Staff Engineering Manager, Security"),
        ["VidMob"] = (8, "remote, leads engineers applying AI to delivery; managing years short", "Senior Director, Engineering"),
    };

    private const string Tracker = "\"\"\"Count\"\"\",Person,Company,Communication,Date,Phone/Email,Notes\r\n"
        + "4138,Amit Dhodapkar,OpenGov,LinkedIn,12/2/2026,,\"CONNECTION REQUEST SENT by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 06:39 Central. Verified. Page https://www.linkedin.com/in/amitdhodapkar/.\"\r\n"
        + "4145,Hank Zill,VidMob,LinkedIn,12/2/2026,,\"CONNECTION REQUEST SENT by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 06:40 Central. Verified on the sent page (name and Pending). Page https://www.linkedin.com/in/hank-zill-70a05559/.\"\r\n"
        + "4160,NA,OpenGov,Ashby,12/2/2026,,\"APPLICATION SUBMITTED by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 06:52 Central. Verified. Title as read: Staff Software Engineer. Page " + OpenGov + ". | MATCH:5 T3\"\r\n"
        + "4161,NA,Pomelo Care,Ashby,12/2/2026,,\"APPLICATION SUBMITTED by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 06:52 Central. Verified. Title as read: Staff Engineering Manager, Security. Page " + Pomelo + ". | MATCH:7 T2\"\r\n"
        + "4162,NA,VidMob,Ashby,12/2/2026,,\"APPLICATION SUBMITTED by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 06:52 Central. Verified. Title as read: Senior Director, Engineering. Page " + VidMob + ". | MATCH:8 T1\"\r\n";

    private static string Block(int number, string person, string company, string seat, string slot, string posting, string hook) =>
        $"### {number}. {person}, {company} ({seat}). Code [code].\n- Seat: {seat}\n- Hot: A\n"
        + $"- Profile: https://www.linkedin.com/in/{person.ToLowerInvariant().Replace(' ', '-')}/\n"
        + (slot.Length > 0 ? $"- Slot: {slot}\n- Posting: {posting}\n- Match: {(Scores.TryGetValue(company, out var score) ? $"{score.Match} {score.Why}" : string.Empty)}\n- Company key: {company.ToLowerInvariant().Replace(" ", string.Empty)}.com\n" : string.Empty)
        + $"\n```\n{person.Split(' ')[0]},\n\n{hook} I moved four apps onto one .NET platform on Azure and cut release cycle time 50%.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n```\n";

    internal static async Task<(Morning Morning, DayReads Reads)> DayAsync()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty), Tracker);
        foreach (string queue in morning.Share.Files.Keys.Where(key => key.StartsWith("linkedin-proof/", StringComparison.Ordinal)).ToList())
        {
            morning.Share.Files.Remove(queue);
        }
        morning.Share.Files["linkedin-proof/QUEUE-hotmgr-2026-12-02.md"] = "# QUEUE-hotmgr-2026-12-02\n\n"
            + Block(1, "Dana Cold", "Ripple", "VP Engineering", string.Empty, string.Empty, "Ripple's payments team ships on a steady cadence.")
            + Block(2, "Amit Dhodapkar", "OpenGov", "SVP and Head of Engineering", Pairing.Poster, OpenGov, "OpenGov is building a new Community Intelligence team.")
            + Block(3, "Hank Zill", "VidMob", "VP of Engineering", Pairing.Poster, VidMob, "VidMob is putting AI agents into creative work.")
            + Block(4, "Kevin Hobson", "Pomelo Care", "VP Engineering", Pairing.Poster, Pomelo, "Pomelo Care puts AI to work on security for a care platform.");
        return (morning, await new DayReader(morning.Share).ReadAsync(Day, default));
    }

    [Fact]
    public async Task A_paired_block_for_a_posting_the_jobs_lane_rejected_gets_no_invite_until_a_later_READY_row_lists_it()
    {
        (Morning morning, DayReads reads) = await DayAsync();
        morning.Share.Files[RejectedPostings.Path] = $"{RejectedPostings.Header}\n{Pomelo}\t2026-12-01\tPomelo Care\tStaff Engineering Manager, Security\trole: not the seat\n";
        morning.Config.DryRows = 20;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);

        Worklist held = await builder.InvitesAsync(reads, 14, dry: true, default);
        morning.Share.Files["JOBS-2026-12-02.md"] = "## READY TO APPLY\n| # | Company | Role | Link | Board | Band | Posted | Notes |\n|---|---|---|---|---|---|---|---|\n"
            + $"| 1 | Pomelo Care | Staff Engineering Manager, Security | {Pomelo} | ashby | RANGE Q FIRST | 2026-11-24 | Remote US. MATCH:7 fits SRC:ashby-feed |\n";
        morning.Share.Changed["JOBS-2026-12-02.md"] = new DateTimeOffset(2026, 12, 2, 8, 16, 0, TimeSpan.Zero);
        Worklist listed = await new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config).InvitesAsync(reads, 14, dry: true, default);

        Assert.DoesNotContain(held.Rows, row => row.Person == "Kevin Hobson");
        Assert.Contains(held.Dropped, d => d.What.Contains("Kevin Hobson", StringComparison.Ordinal) && d.Reason.StartsWith("the jobs lane rejected the posting on 2026-12-01", StringComparison.Ordinal));
        Assert.Contains(listed.Rows, row => row.Person == "Kevin Hobson");
    }

    [Fact]
    public void The_invites_lane_runs_after_the_apply_lane_morning_and_pounce()
    {
        Assert.True(RunSlot.Order.ToList().IndexOf(Lane.Apply) < RunSlot.Order.ToList().IndexOf(Lane.Invites));
        Assert.Equal([Lane.Feed, Lane.Apply, Lane.Invites], RunSlot.RoleOrder);
    }

    [Fact]
    public async Task The_12_2_fixture_plans_a_paired_touch_or_writes_the_reason_for_each_application()
    {
        (Morning morning, DayReads reads) = await DayAsync();
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        morning.Config.DryRows = 20;
        Worklist list = await new JobLinks(new Titles(), new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 14, dry: true, default), default);

        var report = new List<string>();
        var remote = new Dictionary<string, bool>(StringComparer.Ordinal) { ["OpenGov"] = false, ["Pomelo Care"] = true, ["VidMob"] = true };
        foreach (SentApplication application in Pairing.Applications(reads.Rows, Day).OrderBy(a => a.Company, StringComparer.Ordinal))
        {
            var applied = new WorkRow(1, string.Empty, application.Company, WorkAction.Apply, string.Empty, string.Empty, "https://" + application.Posting, "fixture", Role: Scores[application.Company].Title, Pair: Pairing.ApplicationMark(application.Match), Remote: remote[application.Company]);
            EmailLegStep email = EmailLeg.Plan([(applied, true)], reads.Queues, Day)[0];
            string leg = email.Contact is { } to
                ? $"Email leg: {to.Person} ({to.Title}) at {to.CompanyKey}, hunter_find.py then leaders.py add --paired, Lane {to.Lane} (Template A v2); leaders.py's RULE 25 tracker check decides."
                : $"Email leg: no row, {email.Reason}.";
            var (match, why, title) = Scores[application.Company];
            string tier = $"T{Pairing.Tier(application.Match)} (MATCH {match}: {why})";
            WorkRow? row = list.Rows.FirstOrDefault(r => ApplicationCap.Same(r.Company, application.Company));
            Dropped? left = list.Dropped.FirstOrDefault(d => d.What.Contains(application.Company, StringComparison.Ordinal));
            report.Add(row is not null
                ? $"{application.Company}, {title}: {row.Person}, LinkedIn invite with a note, {tier}, row {row.Row}, marker \"{row.Pair.Trim()}\". {leg} Note:\n{list.Texts[row.Row]}"
                : $"{application.Company}, {title}: no invite, {tier}. Reason: {left?.What}: {left?.Reason}. {leg}");
        }
        output.WriteLine(string.Join("\n\n", report));

        WorkRow kevin = Assert.Single(list.Rows, r => r.Person == "Kevin Hobson");
        Assert.Equal(1, kevin.Row);
        // Kevin's hook and the reason do not both fit: the hook stays (rung 4).
        Assert.Contains($"I saw your Staff Engineering Manager, Security posting.\n\n{JobLinkNote.CheckLine} ", list.Texts[1], StringComparison.Ordinal);
        // The invite note carries one link: the review link, never the posting.
        Assert.DoesNotContain("jobs.ashbyhq.com/pomelo-care", list.Texts[1], StringComparison.Ordinal);
        Assert.Equal(" | PAIRED:jobs.ashbyhq.com/pomelo-care/2943fd54-30fc-4953-9ea2-bcb580521942 | MATCH:7 T2", kevin.Pair);
        Assert.Equal("Staff Engineering Manager, Security", kevin.Role);
        Assert.Contains(list.Dropped, d => d.What == "Amit Dhodapkar, OpenGov" && d.Reason.Contains("already invited", StringComparison.Ordinal));
        Assert.Contains(list.Dropped, d => d.What == "Hank Zill, VidMob" && d.Reason.Contains("already invited", StringComparison.Ordinal));
        Assert.Equal("Dana Cold", list.Rows.Single(r => r.Row == 2).Person);
        Assert.Empty(list.Rows[1].Pair);
        Assert.All(list.Texts.Values, text => Assert.False(JobLinkNote.SaysApplied(text, "Staff Engineering Manager, Security")));
        Assert.All(list.Rows, row => Assert.InRange(row.Expected, 1, 299));
    }

    [Fact]
    public async Task A_poster_block_whose_application_has_not_gone_in_names_its_role_the_day_it_is_ready_and_never_says_applied()
    {
        // RULE 87 item 1 as Steve amended it 12/17 13:23: the touch goes the day the role is READY, whether or not the
        // application is in, so a role blocked on him still gets its manager note.
        (Morning morning, DayReads reads) = await DayAsync();
        reads = reads with { Rows = [.. reads.Rows.Where(row => !row[6].Contains("pomelo-care", StringComparison.Ordinal))] };
        reads = reads with { Rows = [.. reads.Rows, ["4099", "NA", "Pomelo Care", "Ashby", "11/20/2026", "", "APPLICATION SUBMITTED by Claude. Page https://jobs.ashbyhq.com/pomelo-care/older-role."]] };
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        morning.Config.DryRows = 20;
        Worklist list = await new JobLinks(new Titles(), new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 14, dry: true, default), default);

        WorkRow kevin = Assert.Single(list.Rows, r => r.Person == "Kevin Hobson");
        string note = list.Texts[kevin.Row];
        Assert.Contains("I saw your Staff Engineering Manager, Security posting", note, StringComparison.Ordinal);
        Assert.DoesNotContain("older-role", note, StringComparison.Ordinal);
        Assert.False(JobLinkNote.SaysApplied(note, "Staff Engineering Manager, Security"));
        Assert.Contains(JobLinkNote.CheckLine + " theyard.stevenstout.biz/?view=review&r=", note, StringComparison.Ordinal);
        Assert.Equal("Staff Engineering Manager, Security", kevin.Role);
        Assert.Equal(JobLinkNote.Expected(note), kevin.Expected);
        Assert.Empty(kevin.Pair);
    }

    [Fact]
    public async Task A_poster_block_whose_posting_the_board_no_longer_lists_goes_out_naming_no_role()
    {
        (Morning morning, DayReads reads) = await DayAsync();
        reads = reads with { Rows = [.. reads.Rows.Where(row => !row[6].Contains("pomelo-care", StringComparison.Ordinal))] };
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        morning.Config.DryRows = 20;
        Worklist list = await new JobLinks(new Gone(), new FakeProse()).ApplyAsync(reads, builder.InvitesAsync(reads, 14, dry: true, default), default);

        WorkRow kevin = Assert.Single(list.Rows, r => r.Person == "Kevin Hobson");
        Assert.DoesNotContain("I saw your", list.Texts[kevin.Row], StringComparison.Ordinal);
        Assert.Contains(JobLinkNote.CheckLine + " theyard.stevenstout.biz/?view=review&r=", list.Texts[kevin.Row], StringComparison.Ordinal);
        Assert.Empty(kevin.Role);
    }

    [Fact]
    public void Today_s_poster_rows_rank_first_by_match_then_leaders_then_the_week_then_cold()
    {
        string[][] rows =
        [
            ["1", "NA", "Alpha", "Ashby", "12/2/2026", "", "APPLICATION SUBMITTED by Claude. Page https://jobs.ashbyhq.com/alpha/1. | MATCH:6 T2"],
            ["2", "NA", "Beta", "Ashby", "12/2/2026", "", "APPLICATION SUBMITTED by Claude. Page https://jobs.ashbyhq.com/beta/2. | MATCH:9 T1"],
            ["3", "NA", "Gamma", "Lever", "11/29/2026", "", "APPLICATION SUBMITTED by Claude. Page https://jobs.lever.co/gamma/3. | MATCH:8 T1"],
            ["4", "NA", "Delta", "Lever", "11/20/2026", "", "APPLICATION SUBMITTED by Claude. Page https://jobs.lever.co/delta/4."],
        ];
        QueueBlock[] blocks =
        [
            new(1, "Cold One", "Ripple", WorkAction.Invite, "x", "q:1"),
            new(2, "Lead Beta", "Beta", WorkAction.Invite, "x", "q:2", Slot: Pairing.Leader, Match: 9),
            new(3, "Week Gamma", "Gamma", WorkAction.Invite, "x", "q:3"),
            new(4, "Post Alpha", "Alpha", WorkAction.Invite, "x", "q:4", Slot: Pairing.Poster, Match: 6),
            new(5, "Post Beta", "Beta", WorkAction.Invite, "x", "q:5", Slot: Pairing.Poster, Match: 9),
            new(6, "Old Delta", "Delta", WorkAction.Invite, "x", "q:6"),
        ];

        var ranked = Pairing.Rank(blocks, Pairing.Applications(rows, Day), Day);

        Assert.Equal(["Post Beta", "Post Alpha", "Lead Beta", "Week Gamma", "Cold One", "Old Delta"], ranked.Select(b => b.Person));
    }

    [Fact]
    public void A_week_old_application_already_paired_is_not_worked_again_as_late()
    {
        string[][] rows =
        [
            ["1", "NA", "Gamma", "Lever", "11/29/2026", "", "APPLICATION SUBMITTED by Claude. Page https://jobs.lever.co/gamma/3. | MATCH:8 T1"],
            ["2", "Pat Poster", "Gamma", "LinkedIn", "11/29/2026", "", "CONNECTION REQUEST SENT by Claude 06:55 Central. Verified on the sent page (name and Pending). | PAIRED:jobs.lever.co/gamma/3 | MATCH:8 T1"],
        ];
        Assert.True(Assert.Single(Pairing.Applications(rows, Day)).Paired);
        Assert.Null(Pairing.For(Pairing.Applications(rows, Day), "Gamma", string.Empty, Day));
    }

    [Theory]
    [InlineData("APPLICATION SUBMITTED by Claude (server6am) 06:52 Central. Verified.", true)]
    [InlineData("Applied via Ashby 12/2, confirmation page read.", true)]
    [InlineData("CONNECTION REQUEST SENT by Claude. I applied for the role.", false)]
    [InlineData("NOT APPLIED, BLOCKER: account wall", false)]
    [InlineData("INMAIL SENT 6:42 AM CST 12/2, after he applied", false)]
    public void Submitted_reads_a_row_as_the_Function_s_Track_A_feed_does(string notes, bool submitted) =>
        Assert.Equal(submitted, Pairing.Submitted(["1", "NA", "Acme", "Ashby", "12/2/2026", "", notes]));

    [Theory]
    [InlineData(10, 1)]
    [InlineData(8, 1)]
    [InlineData(7, 2)]
    [InlineData(6, 2)]
    [InlineData(5, 3)]
    [InlineData(null, 3)]
    public void The_tier_comes_from_the_match(int? match, int tier) => Assert.Equal(tier, Pairing.Tier(match));

    [Fact]
    public void The_markers_close_the_row_and_never_sit_in_the_opening_the_counts_read()
    {
        var row = new WorkRow(1, "Kevin Hobson", "Pomelo Care", WorkAction.Invite, "texts/01.txt", "abc123", "https://www.linkedin.com/in/kh/", "QUEUE-hotmgr-2026-12-02.md:7", Pair: Pairing.PairMark("jobs.ashbyhq.com/pomelo-care/2943", 7));
        var record = new SendRecord(row, new RowResult(1, "sent", null, "Kevin Hobson", "VP", row.Url, null), "Kevin,\n\nHi.", [], "claude-sonnet-5-5", string.Empty) { OnSentPage = true };
        string[] cells = TrackerKinds.Seven(TrackerCsvText.Parse(TrackerRowFile.Line(record, new DateTimeOffset(2026, 12, 2, 13, 0, 0, TimeSpan.Zero)))[0]);

        Assert.EndsWith(" | PAIRED:jobs.ashbyhq.com/pomelo-care/2943 | MATCH:7 T2", cells[6], StringComparison.Ordinal);
        Assert.True(cells[6].IndexOf("| PAIRED:", StringComparison.Ordinal) > TrackerRows.OpeningLength);
        Assert.True(TrackerKinds.IsInvite(cells));
        Assert.False(Pairing.Submitted(cells));

        var apply = new WorkRow(1, string.Empty, "Pomelo Care", WorkAction.Apply, string.Empty, string.Empty, "https://jobs.ashbyhq.com/pomelo-care/2943", "JOBS-2026-12-02.md:13", Role: "Staff Engineering Manager, Security", Pair: Pairing.ApplicationMark(null));
        var applied = new SendRecord(apply, new RowResult(1, "sent", null, null, "Staff Engineering Manager, Security", apply.Url, null), string.Empty, [], "claude-sonnet-5-5", string.Empty);
        string[] application = TrackerKinds.Seven(TrackerCsvText.Parse(TrackerRowFile.Line(applied, new DateTimeOffset(2026, 12, 2, 12, 52, 0, TimeSpan.Zero)))[0]);
        Assert.EndsWith(" | MATCH:none T3", application[6], StringComparison.Ordinal);
        Assert.True(Pairing.Submitted(application));
    }

    [Fact]
    public void A_ready_row_s_notes_with_MATCH_read_unchanged_and_give_the_score()
    {
        const string Jobs = "## READY TO APPLY\n| # | Company | Role | Link | Board | Band | Posted | Notes |\n|---|---|---|---|---|---|---|---|\n"
            + "| 4 | Pomelo Care | Staff Engineering Manager, Security | " + Pomelo + " | ashby | $220,000 | 2026-11-24 (8 days) | Remote, continental US. Reports to the VP of Engineering (unnamed). SCREEN GREEN. MATCH:7 remote, C# named, manager seat; security depth thin SRC:wellfound |\n"
            + "| 5 | VidMob | Senior Director, Engineering | " + VidMob + " | ashby | n/a | 2026-11-24 (8 days) | Remote. SCREEN YELLOW. SRC:wellfound |\n";
        var postings = ApplyBoards.Confirmed("JOBS-2026-12-02.md", Jobs);

        Assert.Equal(("Pomelo Care", "Staff Engineering Manager, Security", Pomelo, "ashby", "JOBS-2026-12-02.md:4", "2026-11-24 (8 days)"), (postings[0].Company, postings[0].Role, postings[0].Link, postings[0].Board, postings[0].Source, postings[0].Posted));
        Assert.Equal(7, postings[0].Match);
        Assert.Equal("Reports to the VP of Engineering (unnamed)", postings[0].Manager);
        Assert.Null(postings[1].Match);
        Assert.True(postings[0].Remote);
    }

    [Theory]
    [InlineData("Remote, continental US. Reports to the VP of Engineering (unnamed).", true)]
    [InlineData("United States, remote. Java and React.", true)]
    [InlineData("HOT. Onsite, Boston office; remote ask in the first human reply (RULE 76).", false)]
    [InlineData("Hybrid, Roseville CA headquarters; remote ask in the first human reply.", false)]
    [InlineData("Java and React.", false)]
    public void A_ready_row_is_remote_only_when_its_notes_say_so_and_never_hybrid_or_onsite(string notes, bool remote) => Assert.Equal(remote, ApplyBoards.IsRemote(notes));

    [Fact]
    public void The_hiring_manager_sentence_keeps_its_page()
    {
        const string Jobs = "## READY TO APPLY\n| # | Company | Role | Link | Board | Band | Posted | Notes |\n|---|---|---|---|---|---|---|---|\n"
            + "| 5 | Pair Team | Principal Engineering Manager, AI Care | https://job-boards.greenhouse.io/pairteam/jobs/8950478002 | greenhouse | n/a | 2026-11-18 | Fully remote. Ghost 1/5. Hiring manager: Aaron Tyler, Head of Engineering (https://www.pairteam.com/about, read 02:09 CST); connection request already sent. SRC:wellfound |\n";

        Assert.Equal("Hiring manager: Aaron Tyler, Head of Engineering (https://www.pairteam.com/about, read 02:09 CST)", ApplyBoards.Confirmed("JOBS.md", Jobs)[0].Manager);
    }

    [Fact]
    public void The_feed_s_new_fields_are_optional_and_a_bad_match_never_stops_the_file()
    {
        var old = FeedQueue.Parse("""[{"person":"A B","company":"Acme","seat":"VP","action":"invite","text":"x"}]""");
        Assert.Null(Assert.Single(old).Slot);
        var fresh = FeedQueue.Parse("""[{"person":"A B","company":"Acme","seat":"VP","action":"invite","text":"x","slot":"poster","posting":"https://jobs.lever.co/acme/1","match":"8","match_why":"remote .NET","company_key":"acme.com"},{"person":"C D","company":"Beta","match":"high"}]""");
        Assert.Equal(2, fresh.Count);
        Assert.Equal(8, fresh[0].Score);
        Assert.Null(fresh[1].Score);

        string queue = FeedQueue.Render(Day, new DateTime(2026, 12, 2, 6, 5, 0), "nightly/2026-12-02/0600-feed-opus-5-5", [fresh[0] with { Text = "Ann,\n\nHi.", ProfileUrl = string.Empty }]);
        QueueBlock block = Assert.Single(QueueBlocks.Open("QUEUE-hotmgr-2026-12-02.md", queue, []));
        Assert.Equal((Pairing.Poster, "https://jobs.lever.co/acme/1", 8), (block.Slot, block.Posting, block.Match));
        Assert.Contains("- Company key: acme.com", queue, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_apply_list_is_the_apply_worklist_s_own_roles_and_the_feed_writes_it_first()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        DayReads reads = await new DayReader(morning.Share).ReadAsync(DateOnly.FromDateTime(Morning.At.UtcDateTime), default);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);

        var list = await builder.ApplyListAsync(reads, null, dry: false, default);
        Worklist worklist = await builder.ApplyAsync(reads, null, dry: false, default);
        Assert.NotEmpty(list);
        Assert.Equal(worklist.Rows.Select(row => row.Url), list.Select(row => row.Link));

        morning.Config.Lanes["feed"].Enabled = true;
        await morning.Lanes().ExecuteAsync(new RunOptions(false, Lane.Feed), default);
        string tsv = morning.Share.Files.Single(file => file.Key.EndsWith("-feed-opus-5-5/apply-list.tsv", StringComparison.Ordinal)).Value;
        Assert.StartsWith(WorklistBuilder.ApplyListHeader + "\n", tsv, StringComparison.Ordinal);
        Assert.Equal(list.Count + 1, tsv.TrimEnd().Split('\n').Length);
    }

    /// <summary>A board that lists none of the postings any more.</summary>
    internal sealed class Gone : IPostingCheck
    {
        public Task<string?> LiveTitleAsync(string url, CancellationToken ct) => Task.FromResult<string?>(null);
    }

    internal sealed class Titles : IPostingCheck
    {
        public Task<string?> LiveTitleAsync(string url, CancellationToken ct) =>
            Task.FromResult<string?>(Scores.Values.FirstOrDefault(score => url.Contains(score.Title.Contains("Security", StringComparison.Ordinal) ? "pomelo" : score.Title.Contains("Director", StringComparison.Ordinal) ? "Vidmob" : "opengov", StringComparison.Ordinal)).Title);
    }
}
