namespace JobHunt.Server.Tests;

/// <summary>The feed lane, the hot ranking and the queue's profile line: the morning's first lane writes what the next two read.</summary>
public sealed class FeedTests
{
    private const string Note = "[First name],\n\nYour platform work caught my eye. I cut release cycle time 50% on one .NET platform.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve";
    private const string FeedFolder = "nightly/2026-11-03/0600-feed-opus-5-5";
    private static readonly DateOnly Today = new(2026, 11, 3);

    private static IReadOnlyList<string[]> Rows() => [.. TrackerCsvText.Parse(Fixture.Read("tracker.csv")).Skip(1)];

    private static PersonGate Gate() =>
        new(new GateSources(Rows(), Fixture.Read("limits.md"), Fixture.Read("rules.md"), Fixture.Read("responders.md"), []), Today);

    private static FeedCandidate Candidate(string person, string company, string hot = "B", string action = "invite", string text = Note, string url = "https://www.linkedin.com/in/someone") =>
        new(person, company, "VP Engineering", url, hot, "Tier 1, posted 11/1", "Mizzou", "LinkedIn education", "$190K-$230K posted, Greenhouse 11/1", text.Replace("[First name]", person.Split(' ')[0], StringComparison.Ordinal), action);

    private static QueueBlock Block(string company, string hot, int number) => new(number, string.Empty, company, WorkAction.Invite, Note, $"QUEUE-x.md:{number}", hot);

    [Fact]
    public void The_feed_runs_first_reads_LinkedIn_and_closes_nothing()
    {
        Assert.Equal(Lane.Feed, RunSlot.Order[0]);
        Assert.Equal("feed", RunSlot.Word(Lane.Feed));
        Assert.Equal("FEED-LANE.md", RunSlot.Doc(Lane.Feed));
        Assert.False(RunSlot.OnLinkedIn(Lane.Feed));
        Assert.Equal(Lane.Feed, RunSlot.Parse("feed"));
    }

    [Fact]
    public void A_queue_block_carries_its_bucket_and_profile_and_no_line_reads_E()
    {
        string queue = "### 1. Pat Lee, Acme (VP Engineering). Code [code].\n- Seat: VP Engineering\n- Profile: https://www.linkedin.com/in/pat-lee\n- Hot: a\n\n```\nx\n```\n\n### 2. Acme (Director). Code [code].\n\n```\ny\n```\n";
        var blocks = QueueBlocks.Open("QUEUE-hotmgr-2026-11-03.md", queue, []);
        Assert.Equal(("A", "https://www.linkedin.com/in/pat-lee"), (blocks[0].Hot, blocks[0].Url));
        Assert.Equal(("E", string.Empty), (blocks[1].Hot, blocks[1].Url));
    }

    [Fact]
    public void Hot_rank_orders_by_bucket_and_keeps_the_queue_s_order_as_the_tie()
    {
        var ordered = HotRank.Order([Block("Nowhere", "E", 1), Block("Second", "B", 2), Block("First", "A", 3), Block("Third", "B", 4), Block("Fourth", "D", 5)], Rows(), Today);
        Assert.Equal(["First", "Second", "Third", "Fourth", "Nowhere"], ordered.Select(block => block.Company));
    }

    [Fact]
    public void An_application_in_the_last_21_days_lifts_a_cold_block_to_C()
    {
        Assert.Equal('C', HotRank.Bucket(Block("AHEAD", "E", 1), Rows(), Today));
        Assert.Equal('C', HotRank.Bucket(Block("ServiceTitan", "D", 1), Rows(), Today));
        Assert.Equal('A', HotRank.Bucket(Block("AHEAD", "A", 1), Rows(), Today));
        Assert.Equal('E', HotRank.Bucket(Block("Nowhere", "Z", 1), Rows(), Today));
        Assert.Equal('E', HotRank.Bucket(Block("ServiceTitan", "E", 1), Rows(), Today.AddDays(10)));
    }

    [Fact]
    public void The_feed_keeps_what_passes_hottest_first_and_drops_the_rest_with_reasons()
    {
        FeedCandidate[] candidates =
        [
            Candidate("Lou Fine", "Gamma", "C"),
            Candidate("Kim Hot", "Delta", "A"),
            Candidate("Rae Role", "Epsilon", "A", text: Note.Replace("Your platform work", "Your platform role", StringComparison.Ordinal)),
            Candidate("Kim Hot", "Delta Two", "B"),
            Candidate("Max Code", "Zeta", text: Note.Replace("[code]", "abc123", StringComparison.Ordinal)),
            Candidate("Mo Msg", "Eta", action: "message", url: string.Empty),
            Candidate("Held Lead", "Theta"),
            Candidate("Ola Queued", "Iota"),
        ];
        FeedCut cut = FeedQueue.Cut(candidates, Gate(), [new QueueBlock(4, "Ola Queued", "Iota", WorkAction.Invite, Note, "QUEUE-old.md:9")], FeedHold.Read("- Held Lead, Theta\n"));
        Assert.Equal(["Kim Hot", "Lou Fine"], cut.Kept.Select(kept => kept.Person));
        string Why(string who) => Assert.Single(cut.Dropped, dropped => dropped.What.StartsWith(who, StringComparison.Ordinal)).Reason;
        Assert.Contains("applying", Why("Rae Role"), StringComparison.Ordinal);
        Assert.Equal("already on this feed", Why("Kim Hot"));
        Assert.Contains("?r=[code]", Why("Max Code"), StringComparison.Ordinal);
        Assert.Contains("profile address", Why("Mo Msg"), StringComparison.Ordinal);
        Assert.Contains("held for Steve", Why("Held Lead"), StringComparison.Ordinal);
        Assert.Contains("QUEUE-old.md:9", Why("Ola Queued"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Your platform roles caught my eye.")]
    [InlineData("Your open positions caught my eye.")]
    [InlineData("Happy to work around your scheduling.")]
    public void A_plural_or_another_form_of_a_held_word_is_held_too(string line)
    {
        FeedCut cut = FeedQueue.Cut([Candidate("Lou Fine", "Gamma", text: Note.Replace("Your platform work caught my eye.", line, StringComparison.Ordinal))], Gate(), [], FeedHolds.None);
        Assert.Empty(cut.Kept);
    }

    [Fact]
    public void A_person_on_any_tracker_row_at_the_company_is_never_queued_again()
    {
        FeedCut cut = FeedQueue.Cut([Candidate("Ann Example", "AccuLynx", action: "message")], Gate(), [], FeedHolds.None);
        Assert.Contains("Rule 25", Assert.Single(cut.Dropped).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void An_application_word_is_held_even_where_the_application_is_open()
    {
        FeedCut cut = FeedQueue.Cut([Candidate("Lou Fine", "AHEAD", text: Note.Replace("Your platform work caught my eye.", "I applied for the Software Engineering Manager - Foundry role.", StringComparison.Ordinal))], Gate(), [], FeedHolds.None);
        Assert.Contains("seat, hire or posting", Assert.Single(cut.Dropped).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void A_person_the_tracker_has_anywhere_is_one_touch_even_at_a_new_company()
    {
        FeedCut cut = FeedQueue.Cut([Candidate("Ann Example", "Brand New Co")], Gate(), [], FeedHolds.None);
        Assert.Contains("Rule 25", Assert.Single(cut.Dropped).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_sent_block_s_source_does_not_close_a_block_whose_line_it_begins_with()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        string block = "### {0}. Cy New{0}, Kappa{0} (VP): MESSAGE\n- Profile: https://www.linkedin.com/in/cy-new{0}\n\n```\nCy,\n\nMy work: theyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to compare notes?\n\nThanks,\nSteve\n```\n\n";
        morning.Share.Files["linkedin-proof/QUEUE-hotmgr-2026-11-03.md"] = string.Format(System.Globalization.CultureInfo.InvariantCulture, block, 1) + string.Format(System.Globalization.CultureInfo.InvariantCulture, block, 2);
        DayReads reads = await new DayReader(morning.Share).ReadAsync(Today, default);
        string late = Assert.Single(reads.Queues, queued => queued.Person == "Cy New2").Source;
        string early = Assert.Single(reads.Queues, queued => queued.Person == "Cy New1").Source;
        Assert.StartsWith(early, late, StringComparison.Ordinal);
        morning.Share.Files["inbox/tracker-inbox/20261102-120000Z-server6am-cy-new2.csv"] = $"Cy New2,Kappa2,LinkedIn,11/2/2026,,\"LINKEDIN MESSAGE SENT. Source {late}.\"\n";
        reads = await new DayReader(morning.Share).ReadAsync(Today, default);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        Worklist list = await builder.MessagesAsync(reads, 10, dry: true, default);
        Assert.Contains(list.Rows, row => row.Person == "Cy New1");
    }

    [Fact]
    public async Task A_block_written_before_its_hold_is_not_sent()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        morning.Share.Files["linkedin-proof/QUEUE-hotmgr-2026-11-03.md"] =
            "### 1. Kim Hot, Delta (VP). Code [code].\n\n```\nKim,\n\nMy work: theyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve\n```\n";
        morning.Share.Files[FeedLane.HoldFile] = "- Kim Hot, Delta, held after the block was written\n";
        DayReads reads = await new DayReader(morning.Share).ReadAsync(Today, default);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        Worklist list = await builder.InvitesAsync(reads, 10, dry: true, default);
        Assert.DoesNotContain(list.Rows, row => row.Person == "Kim Hot");
        Assert.Contains(list.Dropped, dropped => dropped.What.StartsWith("Kim Hot", StringComparison.Ordinal) && dropped.Reason.Contains("held for Steve", StringComparison.Ordinal));
    }

    [Fact]
    public void Apply_in_any_form_is_held()
    {
        Assert.True(ClosedReqs.Mentions("Would it be a bad idea to connect before I apply?"));
        Assert.True(ClosedReqs.Mentions("Every applicant gets one."));
        Assert.False(ClosedReqs.Mentions("Your platform work caught my eye."));
    }

    [Fact]
    public void An_unnamed_row_is_one_a_company()
    {
        FeedCut cut = FeedQueue.Cut([Candidate(string.Empty, "Gamma"), Candidate(string.Empty, "Gamma Inc")], Gate(), [], FeedHolds.None);
        Assert.Single(cut.Kept);
        Assert.Equal("already on this feed", Assert.Single(cut.Dropped).Reason);
    }

    [Fact]
    public void The_rendered_queue_reads_back_whole()
    {
        var kept = new[] { Candidate("Kim Hot", "Delta, Inc.", "A"), Candidate("Mo Msg", "Eta", "B", "message"), Candidate(string.Empty, "Gamma", "C") };
        FeedCut cut = FeedQueue.Cut(kept, Gate(), [], FeedHolds.None);
        string queue = FeedQueue.Render(Today, new DateTime(2026, 11, 3, 6, 4, 0), FeedFolder, cut.Kept);
        var blocks = QueueBlocks.Open("QUEUE-hotmgr-2026-11-03.md", queue, []);
        Assert.Equal(["Kim Hot", "Mo Msg", string.Empty], blocks.Select(block => block.Person));
        Assert.Equal(["Delta Inc.", "Eta", "Gamma"], blocks.Select(block => block.Company));
        Assert.Equal([WorkAction.Invite, WorkAction.Message, WorkAction.Invite], blocks.Select(block => block.Action));
        Assert.Equal(["A", "B", "C"], blocks.Select(block => block.Hot));
        Assert.Equal(cut.Kept.Select(candidate => candidate.Text), blocks.Select(block => block.Text));
        Assert.StartsWith("> RULES FIRST", queue, StringComparison.Ordinal);
        Assert.Contains("# QUEUE-hotmgr-2026-11-03", queue, StringComparison.Ordinal);
    }

    [Fact]
    public void The_hold_file_names_its_people()
    {
        FeedHolds holds = FeedHold.Read("# held\n- Jeff Loveless, Phreesia, decision 3\n- Eric Sugden, Elite Technology\n- Company: SHI International, his skip\n");
        Assert.Equal(["Jeff Loveless", "Eric Sugden"], holds.People);
        Assert.Equal(["SHI International"], holds.Companies);
    }

    [Fact]
    public void A_held_company_holds_every_row_there_and_a_suffix_does_not_slip_a_name_past_the_hold()
    {
        FeedHolds holds = FeedHold.Read("- Nish Modi, EarnIn, decision 3\n- Company: SHI International, his 9/28 skip\n");
        FeedCut cut = FeedQueue.Cut(
            [Candidate(string.Empty, "SHI International"), Candidate("Ann Other", "SHI"), Candidate("Nish Modi (He/Him)", "EarnIn"), Candidate("Lou Fine, PhD", "Gamma")],
            Gate(),
            [],
            holds);
        Assert.Equal(["Lou Fine"], cut.Kept.Select(kept => kept.Person));
        Assert.All(cut.Dropped, dropped => Assert.Contains("held for Steve", dropped.Reason, StringComparison.Ordinal));
    }

    [Fact]
    public void A_profile_address_with_a_query_keeps_its_profile()
    {
        FeedCut cut = FeedQueue.Cut([Candidate("Mo Msg", "Eta", action: "message", url: "https://www.linkedin.com/in/mo-msg/?miniProfileUrn=urn%3Ali%3Afs#x")], Gate(), [], FeedHolds.None);
        Assert.Equal("https://www.linkedin.com/in/mo-msg/", Assert.Single(cut.Kept).ProfileUrl);
    }

    [Fact]
    public async Task A_checkpoint_the_feed_meets_closes_LinkedIn_for_the_day()
    {
        var morning = new Morning(request => request.Arguments[1].Contains("FEED-LANE.md", StringComparison.Ordinal)
            ? new ClaudeRun(0, false, ResultLine.With("""{"rows":[],"live_invite_count":null,"stop_condition":"checkpoint","stop_detail":"Let's do a quick security check","stop_screenshot":null}"""))
            : new ClaudeRun(0, false, ResultLine.Empty));
        morning.Config.Lanes["feed"].Enabled = true;
        (_, string output) = await morning.Lanes().ExecuteAsync(new RunOptions(false, null), default);
        Assert.True(morning.Share.Files.ContainsKey(RunSlot.LinkedInClosed(Today)));
        Assert.Contains("invites: held", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("linkedin-proof/QUEUE-hotmgr-2026-11-10.md", true)]
    [InlineData("linkedin-proof/QUEUE-linuxreach-2026-11-10.md", false)]
    [InlineData("linkedin-proof/QUEUE-hotmgr-2026-11-10.md.bak", false)]
    [InlineData("linkedin-proof/FEED-HOLD.md", false)]
    public void The_feed_may_write_its_one_queue_in_linkedin_proof_and_nothing_else_there(string path, bool allowed)
    {
        Assert.Equal(allowed, WritePolicy.Allowed(path));
    }

    [Fact]
    public void The_feed_gets_no_form_tool_and_scrolls_only_when_live()
    {
        var live = ClaudeArguments.For(new LaneConfig(), Lane.Feed, "/mnt/j", "/mnt/j/run", dry: false);
        var dry = ClaudeArguments.For(new LaneConfig(), Lane.Feed, "/mnt/j", "/mnt/j/run", dry: true);
        Assert.DoesNotContain(live, tool => tool.EndsWith("__form_input", StringComparison.Ordinal) || tool.EndsWith("__file_upload", StringComparison.Ordinal));
        Assert.Contains(live, tool => tool.EndsWith("__computer", StringComparison.Ordinal));
        Assert.DoesNotContain(dry, tool => tool.EndsWith("__computer", StringComparison.Ordinal));
        Assert.Contains("Read(//mnt/j/PRIORITY-BOARD.md)", live);
        Assert.Contains("candidates.json", live[1], StringComparison.Ordinal);
        Assert.Contains("Glob", live);
        Assert.Contains("Grep", live);
    }

    [Fact]
    public void The_recount_may_read_the_rules_and_scroll_eighty_turns()
    {
        var recount = ClaudeArguments.Recount(new LaneConfig(), "/mnt/j", "/mnt/j/run", dry: false).ToList();
        Assert.Contains("Read(//mnt/j/systemRules.md)", recount);
        Assert.Equal("80", recount[recount.IndexOf("--max-turns") + 1]);
    }

    [Fact]
    public async Task A_live_feed_writes_the_day_s_queue_and_the_invites_lane_reads_it_the_same_run()
    {
        Morning morning = null!;
        morning = new Morning(request =>
        {
            if (request.Arguments[1].Contains("FEED-LANE.md", StringComparison.Ordinal))
            {
                morning.Share.Files[$"{FeedFolder}/candidates.json"] = """{"candidates":[{"person":"Kim Hot","company":"Delta","seat":"VP Engineering","profile_url":"https://www.linkedin.com/in/kimhot","hot":"A","why":"Tier 1","common_point":"Mizzou","common_source":"LinkedIn","band":"$200K","text":"Kim,\n\nYour platform work caught my eye.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve","action":"invite"}]}""";
            }
            return new ClaudeRun(0, false, ResultLine.Empty);
        });
        morning.Config.Lanes["feed"].Enabled = true;
        (_, string output) = await morning.Lanes().ExecuteAsync(new RunOptions(false, null), default);

        string queue = morning.Share.Files["linkedin-proof/QUEUE-hotmgr-2026-11-03.md"];
        Assert.Contains("### 1. Kim Hot, Delta (VP Engineering). Code [code].", queue, StringComparison.Ordinal);
        string worklist = morning.Share.Files["nightly/2026-11-03/0600-invites-sonnet-5-5/worklist.tsv"];
        Assert.Contains("Kim Hot\tDelta", worklist, StringComparison.Ordinal);
        Assert.Contains("https://www.linkedin.com/in/kimhot", worklist.Split('\n')[1], StringComparison.Ordinal);
        Assert.Contains("feed: 1 queued, 0 left out by the gates", output, StringComparison.Ordinal);
        Assert.Contains("Queue written and read back", morning.Share.Files[$"{FeedFolder}/DONE.md"], StringComparison.Ordinal);
        Assert.Equal(1, morning.Claude.Requests.Count(request => request.Arguments[1].Contains("FEED-LANE.md", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task A_feed_run_again_the_same_day_adds_only_new_people_after_the_queue_s_last_block()
    {
        // The day's first run met browser_down; a run after the browser came back found people the file did not hold.
        const string Kim = """{"person":"Kim Hot","company":"Delta","seat":"VP Engineering","profile_url":"https://www.linkedin.com/in/kimhot","hot":"A","why":"Tier 1","common_point":"Mizzou","common_source":"LinkedIn","band":"$200K","text":"Kim,\n\nYour platform work caught my eye.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve","action":"invite"}""";
        string lee = Kim.Replace("Kim Hot", "Lee New", StringComparison.Ordinal).Replace("kimhot", "leenew", StringComparison.Ordinal).Replace("Kim,", "Lee,", StringComparison.Ordinal).Replace("Delta", "Northwind", StringComparison.Ordinal);
        Morning morning = null!;
        morning = new Morning(request =>
        {
            if (request.Arguments[1].Contains("FEED-LANE.md", StringComparison.Ordinal))
            {
                morning.Share.Files[$"{FeedFolder}/candidates.json"] = $$"""{"candidates":[{{Kim}},{{lee}}]}""";
            }
            return new ClaudeRun(0, false, ResultLine.Empty);
        });
        morning.Config.Lanes["feed"].Enabled = true;
        const string Path = "linkedin-proof/QUEUE-hotmgr-2026-11-03.md";
        string earlier = FeedQueue.Render(Today, new DateTime(2026, 11, 3, 6, 9, 0), FeedFolder, [Candidate("Kim Hot", "Delta", "A"), Candidate("Ann Old", "Contoso", "B")]);
        morning.Share.Files[Path] = earlier;
        await morning.Lanes().ExecuteAsync(new RunOptions(false, Lane.Feed), default);

        string queue = morning.Share.Files[Path];
        Assert.StartsWith(earlier, queue, StringComparison.Ordinal);
        Assert.Contains("### 3. Lee New, Northwind (VP Engineering). Code [code].", queue, StringComparison.Ordinal);
        Assert.Single(QueueBlocks.All("QUEUE-hotmgr-2026-11-03.md", queue), block => block.Person == "Kim Hot");
        Assert.Contains("Queue added to and read back: linkedin-proof/QUEUE-hotmgr-2026-11-03.md, 1 new blocks after the 2 it held.", morning.Share.Files[$"{FeedFolder}/DONE.md"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_dry_feed_writes_its_queue_into_its_run_folder_only()
    {
        Morning morning = null!;
        morning = new Morning(request =>
        {
            morning.Share.Files[$"{FeedFolder}-dry/candidates.json"] = """[{"person":"Kim Hot","company":"Delta","seat":"VP Engineering","profile_url":"","hot":"B","why":"Tier 1","common_point":"","common_source":"","band":"","text":"Kim,\n\nYour platform work caught my eye.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve","action":"invite"}]""";
            return new ClaudeRun(0, false, ResultLine.Empty);
        });
        morning.Config.Lanes["feed"].Enabled = true;
        var before = morning.Share.Files.Keys.Where(path => path.StartsWith("linkedin-proof/", StringComparison.Ordinal)).ToList();
        await morning.Lanes().ExecuteAsync(new RunOptions(true, Lane.Feed), default);

        Assert.Equal(before, morning.Share.Files.Keys.Where(path => path.StartsWith("linkedin-proof/", StringComparison.Ordinal)).ToList());
        Assert.Contains("- Common point: none found", morning.Share.Files[$"{FeedFolder}-dry/QUEUE-hotmgr-2026-11-03.md"], StringComparison.Ordinal);
        Assert.Empty(morning.TrackerRows());
        Assert.Empty(morning.Minter.Asked);
    }

    [Fact]
    public async Task A_second_dry_feed_the_same_day_replaces_its_run_folder_s_queue()
    {
        // A dry run's folder has one name a Central day, so the second dry run of the day finds the first one's queue there.
        Morning morning = null!;
        morning = new Morning(request =>
        {
            morning.Share.Files[$"{FeedFolder}-dry/candidates.json"] = """[{"person":"Kim Hot","company":"Delta","seat":"VP Engineering","profile_url":"","hot":"B","why":"Tier 1","common_point":"","common_source":"","band":"","text":"Kim,\n\nYour platform work caught my eye.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve","action":"invite"}]""";
            return new ClaudeRun(0, false, ResultLine.Empty);
        });
        morning.Config.Lanes["feed"].Enabled = true;
        const string Path = $"{FeedFolder}-dry/QUEUE-hotmgr-2026-11-03.md";
        morning.Share.Files[Path] = FeedQueue.Render(Today, new DateTime(2026, 11, 3, 10, 29, 0), $"{FeedFolder}-dry", [Candidate("Ann Old", "Contoso", "B")]);
        (_, string output) = await morning.Lanes().ExecuteAsync(new RunOptions(true, Lane.Feed), default);

        Assert.DoesNotContain("DEFECT", output, StringComparison.Ordinal);
        string queue = morning.Share.Files[Path];
        Assert.Contains("### 1. Kim Hot, Delta (VP Engineering). Code [code].", queue, StringComparison.Ordinal);
        Assert.DoesNotContain("Ann Old", queue, StringComparison.Ordinal);
        Assert.Contains($"Queue written and read back: {Path}, 1 blocks.", morning.Share.Files[$"{FeedFolder}-dry/DONE.md"], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_live_feed_never_replaces_linkedin_proof_s_queue_whole(bool queued)
    {
        Morning morning = null!;
        morning = new Morning(request =>
        {
            if (request.Arguments[1].Contains("FEED-LANE.md", StringComparison.Ordinal))
            {
                morning.Share.Files[$"{FeedFolder}/candidates.json"] = """{"candidates":[{"person":"Kim Hot","company":"Delta","seat":"VP Engineering","profile_url":"https://www.linkedin.com/in/kimhot","hot":"A","why":"Tier 1","common_point":"Mizzou","common_source":"LinkedIn","band":"$200K","text":"Kim,\n\nYour platform work caught my eye.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve","action":"invite"}]}""";
            }
            return new ClaudeRun(0, false, ResultLine.Empty);
        });
        morning.Config.Lanes["feed"].Enabled = true;
        const string Path = "linkedin-proof/QUEUE-hotmgr-2026-11-03.md";
        if (queued)
        {
            morning.Share.Files[Path] = FeedQueue.Render(Today, new DateTime(2026, 11, 3, 6, 9, 0), FeedFolder, [Candidate("Ann Old", "Contoso", "B")]);
        }
        await morning.Lanes().ExecuteAsync(new RunOptions(false, Lane.Feed), default);

        Assert.Contains("Kim Hot", morning.Share.Files[Path], StringComparison.Ordinal);
        Assert.Equal(queued, morning.Share.Files[Path].Contains("Ann Old", StringComparison.Ordinal));
        Assert.DoesNotContain(Path, morning.Share.Written);
    }

    [Fact]
    public async Task A_message_takes_the_tracker_s_profile_first_and_the_block_s_when_the_tracker_has_none()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        morning.Share.Files["linkedin-proof/QUEUE-hotmgr-2026-11-03.md"] =
            "### 1. Bo Example, Aledade (VP). MESSAGE\n- Profile: https://www.linkedin.com/in/from-block\n\n```\nBo,\n\nMy work: theyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to compare notes?\n\nThanks,\nSteve\n```\n"
            + "\n### 2. Cy New, Kappa (VP): MESSAGE\n- Profile: https://www.linkedin.com/in/cy-new\n\n```\nCy,\n\nMy work: theyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to compare notes?\n\nThanks,\nSteve\n```\n";
        DayReads reads = await new DayReader(morning.Share).ReadAsync(Today, default);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        Worklist list = await builder.MessagesAsync(reads, 10, dry: true, default);
        Assert.Equal("https://www.linkedin.com/in/cy-new", Assert.Single(list.Rows, row => row.Person == "Cy New").Url);
        Assert.Equal("https://www.linkedin.com/in/bo-example", Assert.Single(list.Rows, row => row.Person == "Bo Example").Url);
        Assert.Contains(reads.Queues, block => block.Person == "Bo Example" && block.Url == "https://www.linkedin.com/in/from-block");
    }

    [Fact]
    public void The_found_by_rung_is_optional_cleaned_and_written_to_the_queue_block()
    {
        var read = FeedQueue.Parse("""[{"person":"A B","company":"Acme","seat":"VP","action":"invite","text":"x","found_by":" C "},{"person":"C D","company":"Beta","seat":"VP","action":"invite","text":"x","found_by":"somewhere"},{"person":"E F","company":"Gamma","seat":"VP","action":"invite","text":"x"}]""");
        FeedCut cut = FeedQueue.Cut([Candidate("Quinn Fakename", "Zorbex") with { FoundBy = read[0].FoundBy }, Candidate("Rhea Notreal", "Quillon") with { FoundBy = read[1].FoundBy }, Candidate("Stan Madeup", "Nuvola") with { FoundBy = read[2].FoundBy }], Gate(), [], FeedHolds.None);

        Assert.True(cut.Kept.Count == 3, string.Join("; ", cut.Dropped.Select(d => d.What + ": " + d.Reason)));
        Assert.Equal([null, null, "c"], cut.Kept.OrderBy(candidate => candidate.Company, StringComparer.Ordinal).Select(candidate => candidate.FoundBy));
        string queue = FeedQueue.Render(Today, new DateTime(2026, 12, 2, 6, 5, 0), "nightly/2026-12-02/0600-feed-opus-5-5", [cut.Kept.First(candidate => candidate.FoundBy == "c")]);
        Assert.Contains("- Found by: c", queue, StringComparison.Ordinal);
        Assert.Equal(Pairing.RungC, Assert.Single(QueueBlocks.Open("QUEUE-hotmgr-2026-12-02.md", queue, [])).FoundBy);
    }
}
