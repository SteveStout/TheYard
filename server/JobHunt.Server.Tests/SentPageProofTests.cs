namespace JobHunt.Server.Tests;

/// <summary>
/// A claimed invite is proven on LinkedIn's sent-invitations page: the person's name on a card there is the invitation
/// waiting as Pending, whatever the Connect button and the note box read back. On 11/29 the invites run met 200 turns on
/// row 9 of 14, gave no structured result, and the program read progress.tsv instead, so all eight sends stood UNVERIFIED
/// with "no screenshot; button not read as Pending; note read back differs from the worklist text", the tracker carried
/// eight UNVERIFIED rows and the day's LinkedIn closed; yet LinkedIn Messaging showed the note to Ivan Batanov sent on
/// Nov 29. The fixture is that run's progress.tsv and result line, on the Morning's fake share and a fake sent page
/// (RULE 79).
/// </summary>
public sealed class SentPageProofTests
{
    private static readonly DateOnly Day = new(2026, 11, 29);

    /// <summary>J:\nightly\2026-11-29\0600-invites-sonnet-5-5\progress.tsv, as the run left it.</summary>
    private const string Progress = "1\tsent\tSathya Prasad\n2\tsent\tRyan Burch\n3\tsent\tAlek Hartzog\n4\tsent\tIvan Batanov\n5\tsent\tRon West\n6\tsent\tManoj A.\n7\tsent\tKristine Huang\n8\tsent\tShailesh Pai\n";

    /// <summary>The 11/29 stream's result line, as the CLI wrote it when the turns ran out.</summary>
    private const string OutOfTurns = """{"type":"result","subtype":"error_max_turns","is_error":true,"num_turns":201,"duration_ms":1213226,"total_cost_usd":2.25,"terminal_reason":"max_turns","errors":["Reached maximum number of turns (200)"],"usage":{"input_tokens":402,"cache_creation_input_tokens":120442,"cache_read_input_tokens":14887951,"output_tokens":28084}}""";

    private static readonly string[] People =
    [
        "Sathya Prasad", "Ryan Burch", "Alek Hartzog", "Ivan Batanov", "Ron West", "Manoj A.", "Kristine Huang",
        "Shailesh Pai", "Nikki Pechet", "Anna Salonga", "John Waters", "John Sherwood", "Anuradha Purushothaman", "Ruby Agarwal",
    ];

    /// <summary>A sent page holding seven of the eight, Ron West missing, and older cards for other people.</summary>
    private static readonly string[] Page =
    [
        "Shailesh Pai", "Kristine Huang", "Manoj A.", "Ivan Batanov", "Alek Hartzog", "Ryan Burch", "Sathya Prasad",
        "Farshad Delavarpour", "Mike Fritz", "Ganesh Mayya",
    ];

    private static Worklist List() => new(
        [.. People.Select((person, index) => new WorkRow(index + 1, person, "Acme", WorkAction.Invite, $"texts/{index + 1:00}.txt", "abc123", $"https://www.linkedin.com/in/row{index + 1}/", "QUEUE-hotmgr-2026-11-29.md:7"))],
        People.Select((person, index) => (index + 1, $"{person.Split(' ')[0]},\n\nA note.\n\nThanks,\nSteve")).ToDictionary(pair => pair.Item1, pair => pair.Item2),
        [],
        []);

    private static async Task<(Morning Morning, LaneReport Report, FakeSentInvites Sent)> RunAsync(IReadOnlyList<string>? page, bool dry = false, bool withPort = true)
    {
        Morning? held = null;
        string folder = RunSlot.RunFolder(Day, Lane.Invites, "claude-sonnet-5-5", dry, RunSlot.Hour);
        var morning = new Morning(_ =>
        {
            held!.Share.Files[$"{folder}/progress.tsv"] = Progress;
            return new ClaudeRun(1, false, OutOfTurns);
        });
        held = morning;
        morning.Config.Lanes["invites"] = new LaneConfig { Model = "claude-sonnet-5-5", Effort = "low", MaxTurns = 200, TimeoutMinutes = 40, TargetModel = "claude-haiku-5-5" };
        var sent = new FakeSentInvites(page);
        var runner = new LaneRunner(morning.Share, morning.Claude, morning.Usage, morning.Config, morning.Time) { Sent = withPort ? sent : null };
        LaneReport report = await runner.RunAsync(new LaneStart(Lane.Invites, Day, dry, null, [], 4), List(), default);
        return (morning, report, sent);
    }

    [Fact]
    public async Task The_11_29_sends_on_the_sent_page_stand_verified_and_the_one_missing_stays_unverified()
    {
        var (morning, report, sent) = await RunAsync(Page);
        Assert.Equal(1, sent.Reads);
        Assert.Equal(8, report.Sends.Count);
        Assert.All(report.Sends.Where(send => send.Reported.Person != "Ron West"), send =>
        {
            Assert.Empty(send.Missing);
            Assert.True(send.OnSentPage);
        });
        SendRecord ron = report.Sends.Single(send => send.Reported.Person == "Ron West");
        Assert.False(ron.OnSentPage);
        Assert.Contains(SentPageProof.NotOnPage, ron.Missing);
        string done = morning.Share.Files[$"{RunSlot.RunFolder(Day, Lane.Invites, "claude-sonnet-5-5", false, RunSlot.Hour)}/DONE.md"];
        Assert.Contains("| 4 | Ivan Batanov | Acme | sent | verified on the sent page (name and Pending) |", done, StringComparison.Ordinal);
        Assert.Contains("| 5 | Ron West | Acme | sent UNVERIFIED |", done, StringComparison.Ordinal);
        string ivan = morning.Share.Files.Single(file => file.Key.StartsWith("inbox/tracker-inbox/", StringComparison.Ordinal) && file.Key.EndsWith("-ivan-batanov.csv", StringComparison.Ordinal)).Value;
        Assert.Contains("Verified on the sent page", ivan, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_sent_page_that_was_not_read_leaves_the_evidence_check_as_it_was()
    {
        var (_, report, sent) = await RunAsync(null);
        Assert.Equal(1, sent.Reads);
        Assert.All(report.Sends, send =>
        {
            Assert.Equal(["no screenshot", "button not read as Pending", "note read back differs from the worklist text"], send.Missing);
            Assert.False(send.OnSentPage);
        });
    }

    [Fact]
    public async Task Without_the_port_the_run_records_as_before()
    {
        var (_, report, sent) = await RunAsync(Page, withPort: false);
        Assert.Equal(0, sent.Reads);
        Assert.Equal(8, report.Sends.Count(send => send.Missing.Count == 3));
    }

    [Fact]
    public void A_name_is_matched_as_the_person_gate_reads_names()
    {
        IReadOnlyList<string> thin = ["no screenshot", "button not read as Pending"];
        Assert.Empty(SentPageProof.Settle(thin, "Manoj A.", ["Manoj A"]));
        Assert.Empty(SentPageProof.Settle(thin, "Ivan Batanov", ["Ivan Batanov (He/Him)"]));
        Assert.Equal([.. thin, SentPageProof.NotOnPage], SentPageProof.Settle(thin, "Ron West", ["Ron Weston"]));
        Assert.Equal([.. thin, SentPageProof.NotOnPage], SentPageProof.Settle(thin, null, ["Ron West"]));
        Assert.Same(thin, SentPageProof.Settle(thin, "Ron West", null));
        IReadOnlyList<string> none = [];
        Assert.Same(none, SentPageProof.Settle(none, "Ron West", []));
    }

    [Fact]
    public async Task A_dry_run_never_reads_the_sent_page()
    {
        var (_, _, sent) = await RunAsync(Page, dry: true);
        Assert.Equal(0, sent.Reads);
    }

    /// <summary>
    /// The page shows its newest 10 cards and loads the rest only as it scrolls; it has no Load more button. Every read
    /// from 12/20 to 12/31 tried to scroll, was refused (`computer` was not on its list), and returned 10 cards, so a
    /// morning of 13 sends never reached its first three, the paired touches the lane works first, and they stood UNVERIFIED.
    /// </summary>
    [Fact]
    public void The_sent_page_read_may_scroll_past_the_first_ten_cards_and_still_fill_nothing()
    {
        IReadOnlyList<string> arguments = ClaudeArguments.SentPage(new LaneConfig(), "/mnt/j");
        IEnumerable<string> allowed = arguments.Take(arguments.ToList().IndexOf("--disallowedTools"));

        Assert.Contains("mcp__claude-in-chrome__computer", allowed);
        Assert.DoesNotContain("mcp__claude-in-chrome__form_input", allowed);
        Assert.Contains("scroll down to load more cards", arguments[1], StringComparison.Ordinal);
        Assert.Contains("type nothing and send nothing", arguments[1], StringComparison.Ordinal);
    }
}
