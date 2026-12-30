namespace JobHunt.Server.Tests;

/// <summary>
/// The reconnect source: Steve's existing connections at a company he applied to, or one on a list, get
/// SAMPLE 73 with "Good to reconnect." as its opener, up to three a day, every day of the week, one a company, after the accept follow-ups, only
/// while SWITCHES.md says "reconnect: on". Made-up people on the Morning's fake share (RULE 79).
/// </summary>
public sealed class ReconnectTests
{
    private static readonly DateOnly Friday = new(2026, 12, 11);
    private const string Drafts = "nightly/2026-12-11/0400-reply-opus-5-5/drafts";
    private const string On = "# SWITCHES\n\n## Box switches\n\nreconnect: on\n";

    private const string Candidates = "Person\tProfile\tTitle\tCompany\tWhy\tSource\tFirstSeen\tStatus\tOutWhy\tRole\tRank\tSearched\n"
        + "Ann Apple\thttps://www.linkedin.com/in/ann-apple/\tDirector of Engineering\tContoso\tapplied 12/01 (Count 9200)\tapplied\t2026-12-10\teligible\t\tStaff Software Engineer\t1\t2026-12-10\n"
        + "Ben Berry\thttps://www.linkedin.com/in/ben-berry/\tStaff Engineer\tContoso\tapplied 12/01 (Count 9200)\tapplied\t2026-12-10\teligible\t\tStaff Software Engineer\t4\t2026-12-10\n"
        + "Cal Cherry\thttps://www.linkedin.com/in/cal-cherry/\tEngineering Manager\tFabrikam\tapplied 12/02 (Count 9202)\tapplied\t2026-12-10\teligible\t\t\t1\t2026-12-10\n"
        + "Bo Example\thttps://www.linkedin.com/in/bo-example/\tVP Engineering\tAledade\tapplied 12/02 (Count 9203)\tapplied\t2026-12-10\teligible\t\t\t2\t2026-12-10\n"
        + "Dee Date\thttps://www.linkedin.com/in/dee-date/\tVP of Engineering\tAlder Health\ton the research list\tresearch\t2026-12-10\teligible\t\t\t2\t2026-12-10\n"
        + "Eve Elder\thttps://www.linkedin.com/in/eve-elder/\tHead of Platform\tWoodgrove\ton nightly/hiring-signal.tsv\tsignal\t2026-12-10\teligible\t\t\t2\t2026-12-10\n"
        + "Fay Fig\thttps://www.linkedin.com/in/fay-fig/\tEngineering Manager\tLitware\ton the research list\tresearch\t2026-12-10\teligible\t\t\t1\t2026-12-10\n"
        + "Gus Gone\thttps://www.linkedin.com/in/gus-gone/\tEngineering Manager\tAdatum\ton the research list\tresearch\t2026-12-10\tout\ton the tracker (Count 1)\t\t1\t2026-12-10\n";

    private static string Tracker() => Fixture.Read("tracker.csv")
        + "9200,NA,Contoso,Greenhouse,12/1/2026,,\"APPLICATION SUBMITTED by Claude (server6am) 06:10 Central. Verified. Title as read: Staff Software Engineer. Remote US.\"\n"
        + "9301,Old Pal,Fabrikam,LinkedIn,12/5/2026,,\"LINKEDIN MESSAGE SENT by Claude (server6am) 06:50 Central. Verified on a fresh load. | RECONNECT\"\n"
        + "9100,Lea Leader,Northwind,LinkedIn,12/10/2026,,\"INVITE ACCEPTED (LinkedIn notice 12/10). Connection request sent 12/9 with a note.\"\n";

    private static async Task<Worklist> BuildAsync(Morning morning, DateOnly day)
    {
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        var reads = await new DayReader(morning.Share).ReadAsync(day, default);
        return await builder.MessagesAsync(reads, 26, false, default);
    }

    private static Morning Seeded(string? switches)
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"), Tracker());
        morning.Share.Files[ReconnectFile.Path] = Candidates;
        if (switches is not null)
        {
            morning.Share.Files[ReconnectFile.SwitchPath] = switches;
        }
        morning.Share.Files[$"{Drafts}/li-followup-northwind.txt"] = "Lea,\n\nThanks for connecting; I appreciate it.\n\nI build with AI and gate it so quality never slides. You can check my work in two minutes:\n\ntheyard.stevenstout.biz/?view=review&r=[code]\n\nWhat is the biggest problem your team is stuck on right now that nobody has been hired to fix yet?\n\nThanks,\nSteve\n";
        morning.Share.Files["nightly/2026-12-11/0400-reply-opus-5-5/linkedin-queue.md"] = "<!-- reply-queue: 2 -->\n\n## B. Accepted invitations (SAMPLE 73 follow-up, the 10/22 standing permission)\n"
            + $"- **Lea Leader** | Northwind | Count 9100 | draft: {Drafts}/li-followup-northwind.txt\n";
        return morning;
    }

    [Fact]
    public async Task Three_reconnects_go_after_the_accept_follow_up_one_a_company_applied_first_and_the_tracker_or_a_recent_reconnect_passes_a_person_over()
    {
        Worklist list = await BuildAsync(Seeded(On), Friday);

        WorkRow followUp = Assert.Single(list.Rows, row => row.Person == "Lea Leader");
        var reconnects = list.Rows.Where(row => row.Pair == ReconnectFile.Mark).ToList();
        Assert.Equal(["Ann Apple", "Eve Elder", "Fay Fig"], reconnects.Select(row => row.Person));
        Assert.All(reconnects, row => Assert.True(row.Row > followUp.Row));
        Assert.All(list.Rows.Where(row => row.Pair != ReconnectFile.Mark), row => Assert.True(row.Row < reconnects[0].Row));
        Assert.Equal("https://www.linkedin.com/in/ann-apple/", reconnects[0].Url);
        Assert.StartsWith("nightly/reconnect-candidates.tsv, reconnect B: Director of Engineering at Contoso", reconnects[0].Source, StringComparison.Ordinal);
        Assert.Matches(@"^Ann,\n\nGood to reconnect\. I recently applied for the Remote Staff Software Engineer role on your team\. I wanted to put a person behind the application\.\n\nI was Lead Software Engineer at Storee\.\n\nBuilt with AI, gated so quality never slides\. Check my work in two minutes:\n\nhttps://theyard\.stevenstout\.biz/\?view=review&r=[a-z0-9]{6}\n\n",
            list.Texts[reconnects[0].Row]);
        Assert.Matches(@"^Fay,\n\nGood to reconnect\.\n\nI build with AI and gate it so quality never slides\. You can check my work in two minutes:\n\nhttps://theyard\.stevenstout\.biz/\?view=review&r=[a-z0-9]{6}\n\nI am a Lead / Staff \.NET Engineer;", list.Texts[reconnects[2].Row]);
        Assert.DoesNotContain(list.Rows, row => row.Person is "Ben Berry" or "Cal Cherry" or "Bo Example" or "Dee Date" or "Gus Gone");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("# SWITCHES\n\nreconnect: off\n")]
    [InlineData("# SWITCHES\n\nnothing about it\n")]
    public async Task One_line_in_SWITCHES_md_turns_the_source_off(string? switches)
    {
        Worklist list = await BuildAsync(Seeded(switches), Friday);

        Assert.DoesNotContain(list.Rows, row => row.Pair == ReconnectFile.Mark);
        Assert.Single(list.Rows, row => row.Person == "Lea Leader");
    }

    [Theory]
    [InlineData(2026, 12, 12)]
    [InlineData(2026, 12, 13)]
    public async Task A_weekend_day_sends_the_same_three_as_a_weekday_under_the_same_gates(int year, int month, int day)
    {
        Worklist list = await BuildAsync(Seeded(On), new DateOnly(year, month, day));

        var reconnects = list.Rows.Where(row => row.Pair == ReconnectFile.Mark).ToList();
        Assert.Equal(["Ann Apple", "Eve Elder", "Fay Fig"], reconnects.Select(row => row.Person));
        Assert.DoesNotContain(list.Rows, row => row.Person is "Ben Berry" or "Cal Cherry" or "Bo Example" or "Dee Date" or "Gus Gone");
    }

    [Fact]
    public void Both_versions_pass_the_follow_up_checks_and_never_thank_for_connecting()
    {
        var applied = new ReconnectPerson("Ann Apple", "https://www.linkedin.com/in/ann-apple/", "Director of Engineering", "Contoso", "applied", "applied", "Staff Software Engineer", 1);
        var listed = applied with { Source = "research", Role = string.Empty };
        var noRole = applied with { Role = string.Empty };

        Assert.Empty(TextCheck.FollowUpProblems(ReconnectFile.Text(applied)));
        Assert.Empty(TextCheck.FollowUpProblems(ReconnectFile.Text(listed)));
        Assert.DoesNotContain("Thanks for connecting", ReconnectFile.Text(applied), StringComparison.Ordinal);
        Assert.Contains("What is the biggest problem", ReconnectFile.Text(noRole), StringComparison.Ordinal);
        Assert.Equal("I was Lead Software Engineer at Storee.", ReconnectFile.Fit("Staff Software Engineer"));
        Assert.Equal(("Remote Staff Software Engineer", "Remote Software Engineer, US"), (ReconnectFile.Titled("Staff Software Engineer"), ReconnectFile.Titled("Remote Software Engineer, US")));
        Assert.Equal("At Storee, I led a four-person team.", ReconnectFile.Fit("Senior Engineering Manager"));
    }

    private const string NetworkOn = "# SWITCHES\n\n## Box switches\n\nreconnect: on\n\nreconnect-network: on\n";

    private const string NetworkPool = "Person\tProfile\tTitle\tCompany\tWhy\tSource\tFirstSeen\tStatus\tOutWhy\tRole\tRank\tSearched\tVia\n"
        + "Nia North\thttps://www.linkedin.com/in/nia-north/\tVP Engineering\tNorthwind Traders\t1st-degree VP Engineering (network search: vp engineering)\tnetwork\t2026-12-26\teligible\t\t\t2\t2026-12-26\tnetwork\n"
        + "Cy Quill\thttps://www.linkedin.com/in/cy-quill/\tCTO\tQuill\t1st-degree CTO (network search: cto)\tnetwork\t2026-12-26\teligible\t\t\t3\t2026-12-26\tnetwork\n"
        + "Em Quill\thttps://www.linkedin.com/in/em-quill/\tEngineering Manager\tQuill\t1st-degree Engineering Manager (network search: engineering manager)\tnetwork\t2026-12-26\teligible\t\t\t1\t2026-12-26\tnetwork\n"
        + "Sal Staff\thttps://www.linkedin.com/in/sal-staff/\tStaff Engineer\tTailspin\tx\tnetwork\t2026-12-26\teligible\t\t\t4\t2026-12-26\tnetwork\n"
        + "Dee Date\thttps://www.linkedin.com/in/dee-date/\tVP of Engineering\tAlder Health\ton the research list\tresearch\t2026-12-10\teligible\t\t\t2\t2026-12-10\tcompany\n"
        + "Raj Ref\thttps://www.linkedin.com/in/raj-ref/\tDirector of Engineering\tFabrikam\t1st-degree (network search: director of engineering)\tnetwork\t2026-12-26\teligible\t\t\t1\t2026-12-26\tnetwork\n";

    private static Morning Network(string? switches)
    {
        Morning morning = Seeded(switches);
        morning.Share.Files[ReconnectFile.Path] = NetworkPool;
        return morning;
    }

    [Fact]
    public async Task Network_leaders_fill_the_shared_three_after_the_list_sources_one_a_company_rank_first_and_a_recent_company_waits()
    {
        Worklist list = await BuildAsync(Network(NetworkOn), Friday);

        var reconnects = list.Rows.Where(row => row.Pair == ReconnectFile.Mark).ToList();
        Assert.Equal(["Dee Date", "Em Quill", "Nia North"], reconnects.Select(row => row.Person));
        Assert.StartsWith("nightly/reconnect-candidates.tsv, reconnect network: Engineering Manager at Quill", reconnects[1].Source, StringComparison.Ordinal);
        Assert.DoesNotContain(list.Rows, row => row.Person is "Cy Quill" or "Sal Staff" or "Raj Ref");
    }

    [Theory]
    [InlineData(On)]
    [InlineData("# SWITCHES\n\nreconnect: on\n\nreconnect-network: off\n")]
    public async Task Without_reconnect_network_on_the_network_rows_stay_home_and_the_rest_still_go(string switches)
    {
        Worklist list = await BuildAsync(Network(switches), Friday);

        Assert.Equal(["Dee Date"], list.Rows.Where(row => row.Pair == ReconnectFile.Mark).Select(row => row.Person));
    }

    [Fact]
    public async Task Reconnect_off_stops_the_network_rows_too()
    {
        Worklist list = await BuildAsync(Network("# SWITCHES\n\nreconnect: off\n\nreconnect-network: on\n"), Friday);

        Assert.DoesNotContain(list.Rows, row => row.Pair == ReconnectFile.Mark);
    }

    [Fact]
    public async Task The_network_note_is_the_approved_text_word_for_word()
    {
        Worklist list = await BuildAsync(Network(NetworkOn), Friday);
        WorkRow nia = Assert.Single(list.Rows, row => row.Person == "Nia North");
        string code = nia.Code;

        Assert.Equal("Nia,\n\nGood to reconnect.\n\nI build with AI and gate it so quality never slides. You can check my work in two minutes:\n\n"
            + $"https://theyard.stevenstout.biz/?view=review&r={code}\n\n"
            + "I am a Lead / Staff .NET Engineer; I consolidated four apps onto one .NET platform on Azure and cut release cycle time 50%.\n\n"
            + "What is the biggest problem your team is stuck on right now that nobody has been hired to fix yet?\n\nThanks,\nSteve\n", list.Texts[nia.Row]);
        Assert.True(ReconnectFile.NetworkOn(NetworkOn));
        Assert.False(ReconnectFile.NetworkOn(On));
        Assert.DoesNotContain(ReconnectFile.Parse(NetworkPool), person => person.Person == "Sal Staff");
    }

    // The peers: staff engineers and architects among his connections get the same note, after the engineering leaders,
    // inside the same three, one a company, while SWITCHES.md also says "reconnect-peers: on".
    private const string PeersOn = NetworkOn + "\nreconnect-peers: on\n";

    private const string PeerPool = NetworkPool
        + "Pat Quill\thttps://www.linkedin.com/in/pat-quill/\tStaff Software Engineer\tQuill\t1st-degree Staff Software Engineer (network search: staff software engineer)\tnetwork\t2026-12-31\teligible\t\t\t4\t2026-12-31\tnetwork\n"
        + "Ari Arch\thttps://www.linkedin.com/in/ari-arch/\tSolutions Architect\tAlpine\t1st-degree Solutions Architect (network search: solutions architect)\tnetwork\t2026-12-31\teligible\t\t\t4\t2026-12-31\tnetwork\n";

    private static Morning Peers(string? switches, string pool = PeerPool, string extraTracker = "")
    {
        Morning morning = Seeded(switches);
        morning.Share.Files["Job_Hunt_Tracker.csv"] += extraTracker;
        morning.Share.Files[ReconnectFile.Path] = pool;
        return morning;
    }

    [Fact]
    public async Task Peers_go_after_the_network_leaders_inside_the_shared_three_and_one_a_company()
    {
        Worklist list = await BuildAsync(Peers(PeersOn, PeerPool.Replace("Dee Date\t", "Dee Gone\t", StringComparison.Ordinal).Replace("\teligible\t\t\t2\t2026-12-10\tcompany", "\tout\tx\t\t2\t2026-12-10\tcompany", StringComparison.Ordinal)), Friday);

        var reconnects = list.Rows.Where(row => row.Pair == ReconnectFile.Mark).ToList();
        Assert.Equal(["Em Quill", "Nia North", "Ari Arch"], reconnects.Select(row => row.Person));
        Assert.StartsWith("nightly/reconnect-candidates.tsv, reconnect network: Solutions Architect at Alpine", reconnects[2].Source, StringComparison.Ordinal);
        Assert.DoesNotContain(list.Rows, row => row.Person is "Pat Quill" or "Sal Staff" or "Cy Quill");
    }

    [Fact]
    public async Task A_peer_fills_the_room_the_leaders_leave_and_the_list_sources_still_go_first()
    {
        Worklist list = await BuildAsync(Peers(PeersOn), Friday);

        Assert.Equal(["Dee Date", "Em Quill", "Nia North"], list.Rows.Where(row => row.Pair == ReconnectFile.Mark).Select(row => row.Person));
        string leadersGone = PeerPool.Replace("\tVP Engineering\tNorthwind Traders", "\tVP Engineering\tFabrikam", StringComparison.Ordinal);
        Worklist fewer = await BuildAsync(Peers(PeersOn, leadersGone), Friday);
        Assert.Equal(["Dee Date", "Em Quill", "Ari Arch"], fewer.Rows.Where(row => row.Pair == ReconnectFile.Mark).Select(row => row.Person));
    }

    [Theory]
    [InlineData(NetworkOn)]
    [InlineData(NetworkOn + "\nreconnect-peers: off\n")]
    public async Task Without_reconnect_peers_on_the_peers_stay_home_and_the_leaders_still_go(string switches)
    {
        string leadersGone = PeerPool.Replace("\tVP Engineering\tNorthwind Traders", "\tVP Engineering\tFabrikam", StringComparison.Ordinal);
        Worklist list = await BuildAsync(Peers(switches, leadersGone), Friday);

        Assert.Equal(["Dee Date", "Em Quill"], list.Rows.Where(row => row.Pair == ReconnectFile.Mark).Select(row => row.Person));
        Assert.False(ReconnectFile.PeersOn(switches));
        Assert.True(ReconnectFile.PeersOn(PeersOn));
    }

    [Theory]
    [InlineData("# SWITCHES\n\nreconnect: on\n\nreconnect-network: off\n\nreconnect-peers: on\n")]
    [InlineData("# SWITCHES\n\nreconnect: off\n\nreconnect-network: on\n\nreconnect-peers: on\n")]
    public async Task Reconnect_network_off_or_reconnect_off_stops_the_peers_too(string switches)
    {
        Worklist list = await BuildAsync(Peers(switches), Friday);

        Assert.DoesNotContain(list.Rows, row => row.Person is "Sal Staff" or "Pat Quill" or "Ari Arch");
        Assert.False(ReconnectFile.PeersOn(switches));
        Assert.Contains(await BuildAsync(Peers(PeersOn), Friday) is { } on ? on.Rows : [], row => row.Person == "Dee Date");
        Assert.True(ReconnectFile.PeersOn(PeersOn), "the same pool with every switch on reads the peers");
    }

    [Fact]
    public async Task The_peer_note_is_the_approved_text_word_for_word()
    {
        string only = NetworkPool.Split('\n')[0] + "\n" + string.Join(string.Empty, PeerPool.Split('\n').Where(line => line.StartsWith("Ari Arch\t", StringComparison.Ordinal)).Select(line => line + "\n"));
        Worklist list = await BuildAsync(Peers(PeersOn, only), Friday);
        WorkRow ari = Assert.Single(list.Rows, row => row.Pair == ReconnectFile.Mark);

        Assert.Equal("Ari Arch", ari.Person);
        Assert.Equal("Ari,\n\nGood to reconnect.\n\nI build with AI and gate it so quality never slides. You can check my work in two minutes:\n\n"
            + $"https://theyard.stevenstout.biz/?view=review&r={ari.Code}\n\n"
            + "I am a Lead / Staff .NET Engineer; I consolidated four apps onto one .NET platform on Azure and cut release cycle time 50%.\n\n"
            + "What is the biggest problem your team is stuck on right now that nobody has been hired to fix yet?\n\nThanks,\nSteve\n", list.Texts[ari.Row]);
        Assert.Contains(ReconnectFile.Parse(PeerPool, peers: true), person => person.Person == "Ari Arch");
        Assert.DoesNotContain(ReconnectFile.Parse(PeerPool), person => person.Person == "Ari Arch");
    }

    private const string FormerPool = "Person\tProfile\tTitle\tCompany\tWhy\tSource\tFirstSeen\tStatus\tOutWhy\tRole\tRank\tSearched\tVia\n"
        + "Andy Gauge\thttps://www.linkedin.com/in/andy-gauge/\tSenior Engineering Manager\tHunter Engineering\t1st-degree Senior Engineering Manager (network search: research1229 connections)\tnetwork\t2026-12-29\teligible\t\t\t1\t2026-12-29\tnetwork\n"
        + "Stu Store\thttps://www.linkedin.com/in/stu-store/\tDirector of Engineering\tStoree Construction\tx\tnetwork\t2026-12-29\teligible\t\t\t1\t2026-12-29\tnetwork\n"
        + "Liv Live\thttps://www.linkedin.com/in/liv-live/\tStaff Software Engineer\tLiveco\tx\tnetwork\t2026-12-31\teligible\t\t\t4\t2026-12-31\tnetwork\n";

    [Fact]
    public async Task A_Hunter_Engineering_connection_reaches_the_list_and_Storee_and_a_live_process_are_still_passed_over_by_name()
    {
        // 12/30: the only eligible person, at Hunter Engineering, read eligible and the 06:00 run said "Nothing on the worklist": the messages gate
        // refused him as a former employer, and the reconnect source passed him over without a word. THE ANSWERS 3 allows Hunter Engineering.
        Worklist list = await BuildAsync(Peers(PeersOn, FormerPool, "9400,Ira Interviewer,Liveco,Interview,12/8/2026,,\"Video interview, round 1.\"\n"), Friday);

        WorkRow andy = Assert.Single(list.Rows, row => row.Pair == ReconnectFile.Mark);
        Assert.Equal(("Andy Gauge", "Hunter Engineering"), (andy.Person, andy.Company));
        Assert.Contains(list.Dropped, d => d.What == "Stu Store, Storee Construction" && d.Reason == "reconnect passed over: former employer: Storee Construction");
        Assert.Contains(list.Dropped, d => d.What == "Liv Live, Liveco" && d.Reason == "reconnect passed over: live process at the company");
    }

    [Fact]
    public void Only_eligible_rows_with_a_profile_are_read()
    {
        var people = ReconnectFile.Parse(Candidates + "Hal Nolink\t\tCTO\tTailspin\twhy\tresearch\t2026-12-10\teligible\t\t\t3\t2026-12-10\n");

        Assert.Equal(7, people.Count);
        Assert.DoesNotContain(people, person => person.Person is "Gus Gone" or "Hal Nolink");
        Assert.Empty(ReconnectFile.Parse("not a header\n"));
    }
}
