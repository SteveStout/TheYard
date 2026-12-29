namespace JobHunt.Server.Tests;

/// <summary>
/// The campaign's sequence on the 06:00 program (RULE 25 as amended 12/5), mocks only (RULE 79): a person the Function's
/// campaign/sequence-&lt;day&gt;.tsv says is due on LinkedIn gets the Day 7 follow-up, Steve's line built by code with no link;
/// a person in the file gets no other message (the accept follow-up, the opens question) and is listed "in a campaign
/// sequence"; the invites leave out a person whose sequence is closed or at three touches; with no file nothing changes.
/// Robin Okafor's rows are FirstFollowUpTests' (an invite and an accept at Northwind Traders).
/// </summary>
public sealed class SequenceFileTests
{
    private static readonly DateOnly Day = new(2026, 12, 1);
    private const string Queue = "nightly/2026-12-01/0400-reply-opus-5-5/linkedin-queue.md";
    private const string RobinDraft = "nightly/2026-12-01/0400-reply-opus-5-5/drafts/li-followup-northwind.txt";
    private const string Header = "PersonKey\tName\tCompany\tRoleTitle\tTouchCount\tLastTouchAt\tState\tDue\tThreadUrl\tReason\tFollowUpText\n";

    // The Function's whole text (COLDFOLLOWUP), its line breaks written as backslash n in the file.
    private const string Cold = "Robin,\\n\\nFollowing up on the Staff Software Engineer, Platform role. Have you already filled it?\\n\\nTheYard shows how I build: https://theyard.stevenstout.biz/?view=review&r=abc123\\n\\nThanks,\\nSteve";

    private const string RobinRows = """
        4200,Robin Okafor,Northwind Traders,LinkedIn,11/22/2026,,"CONNECTION REQUEST SENT by Claude (server6am, the 6 AM timer, WickedAwsome Chrome) 06:40 Central. Verified on the sent page (name and Pending). Page https://www.linkedin.com/in/robin-okafor/."
        4201,Robin Okafor,Northwind Traders,LinkedIn,11/23/2026,NA,"INVITE ACCEPTED 9:46 AM CST 11/23 (Gmail notice 1a22aaaa00000000, INBOX), the invite with note the 6 AM program sent (Count 4200)."

        """;

    private const string RobinB = "- **Robin Okafor** | Northwind Traders | Count 4200 | draft: " + RobinDraft + "\n";

    private const string Draft = """
        Robin,

        Thank you for connecting. I appreciate it.

        What is the biggest problem your team is stuck on right now?

        Site: https://theyard.stevenstout.biz/?r=pq7lee

        Steve
        """;

    private static string Robin(string state, string due, int touches = 2, string text = Cold) =>
        $"northwindtraders.com/robin okafor\tRobin Okafor\tNorthwind Traders\tStaff Software Engineer, Platform\t{touches}\t2026-11-22\t{state}\t{due}\t\t\t{text}\n";

    private static async Task<Worklist> MessagesAsync(string? file, string extraRows = "", string fileDay = "2026-12-01")
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"), Fixture.Read("tracker.csv") + RobinRows + extraRows);
        morning.Share.Files[Queue] = "<!-- reply-queue: 2 -->\n\n## B. Accepted invitations (SAMPLE 73 follow-up, the 10/22 standing permission)\n" + RobinB;
        morning.Share.Files[RobinDraft] = Draft;
        if (file is not null)
        {
            morning.Share.Files[$"campaign/sequence-{fileDay}.tsv"] = Header + file;
        }
        morning.Config.DryRows = 20;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        return await builder.MessagesAsync(await new DayReader(morning.Share).ReadAsync(Day, default), 26, dry: true, default);
    }

    [Fact]
    public void The_follow_up_is_Steve_s_line_byte_for_byte_with_no_link()
    {
        string text = SequenceFile.FollowUp("Dana Reyes", "Staff Software Engineer, Platform");

        Assert.Equal("Dana, following up on the Staff Software Engineer, Platform role. Have you already filled it?\n\nSteve", text);
        Assert.Empty(TextCheck.SequenceProblems(text));
        Assert.Empty(TextCheck.SequenceProblems(SequenceFile.FollowUp("Sam Lee", "Senior ASP.NET Engineer")));
        Assert.Empty(TextCheck.SequenceProblems(Cold.Replace("\\n", "\n", StringComparison.Ordinal)));
        Assert.Contains("1 links, the follow-up carries at most one, tagged", TextCheck.SequenceProblems(text + "\nlinkedin.com/in/stevenwstout"));
        Assert.Contains("2 links, the follow-up carries at most one, tagged", TextCheck.SequenceProblems(text + "\nhttps://theyard.stevenstout.biz/?r=abc123 https://theyard.stevenstout.biz/?r=abc124"));
    }

    [Fact]
    public void The_file_is_read_by_its_header_and_a_file_without_one_reads_as_nobody()
    {
        string reordered = "Due\tState\tName\tCompany\tRoleTitle\tTouchCount\tExtra\nlinkedin\topen\tRobin Okafor\tNorthwind Traders\tStaff Engineer\t2\tx\n";

        SequencePerson person = Assert.Single(SequenceFile.Parse(reordered));

        Assert.Equal(new SequencePerson("Robin Okafor", "Northwind Traders", "Staff Engineer", 2, "open", "linkedin", string.Empty), person);
        Assert.Empty(SequenceFile.Parse("Robin Okafor\topen\n"));
        Assert.Empty(SequenceFile.Parse(string.Empty));
    }

    [Fact]
    public async Task A_person_due_on_LinkedIn_gets_the_Day_7_row_with_no_code_minted_and_the_sequence_mark()
    {
        Worklist list = await MessagesAsync(Robin("open", "linkedin"));

        WorkRow row = Assert.Single(list.Rows, row => row.Person == "Robin Okafor");
        Assert.Equal(Cold.Replace("\\n", "\n", StringComparison.Ordinal), list.Texts[row.Row]);
        Assert.Equal("abc123", row.Code);
        Assert.Equal(SequenceFile.Mark, row.Pair);
        Assert.Equal("https://www.linkedin.com/in/robin-okafor", row.Url);
        Assert.Equal("campaign/sequence-2026-12-01.tsv, day 7", row.Source);
    }

    [Theory]
    [InlineData("open", "email")]
    [InlineData("open", "none")]
    [InlineData("closed", "none")]
    public async Task A_person_in_the_file_not_due_on_LinkedIn_gets_no_row_and_no_accept_follow_up(string state, string due)
    {
        Worklist list = await MessagesAsync(Robin(state, due));

        Assert.DoesNotContain(list.Rows, row => row.Person == "Robin Okafor");
        Assert.Equal(SequenceFile.MessageReason, Assert.Single(list.Dropped, d => d.What.StartsWith("Robin Okafor", StringComparison.Ordinal)).Reason);
    }

    [Fact]
    public async Task With_no_file_the_accept_follow_up_goes_as_before()
    {
        Worklist list = await MessagesAsync(null);

        WorkRow row = Assert.Single(list.Rows, row => row.Person == "Robin Okafor");
        Assert.Contains("Thank you for connecting", list.Texts[row.Row], StringComparison.Ordinal);
        Assert.DoesNotContain(list.Dropped, d => d.Reason.Contains("campaign sequence", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Yesterday_s_file_is_read_when_today_s_is_missing()
    {
        Worklist list = await MessagesAsync(Robin("open", "linkedin"), fileDay: "2026-11-30");

        Assert.Equal("campaign/sequence-2026-11-30.tsv, day 7", Assert.Single(list.Rows, row => row.Person == "Robin Okafor").Source);
    }

    [Fact]
    public async Task The_Day_7_follow_up_already_on_the_tracker_or_a_reply_from_the_person_holds_the_row()
    {
        const string Sent = "4300,Robin Okafor,Northwind Traders,LinkedIn,11/29/2026,,\"FOLLOW-UP MESSAGE SENT by Claude (server6am) 06:41 Central. Verified. | SEQUENCE: day 7\"\n";
        const string Inbound = "4300,Robin Okafor,Northwind Traders,LinkedIn,11/29/2026,,\"INBOUND LinkedIn message 4:20 PM CST: thanks, we filled it\"\n";

        // The accept follow-up beside it is left out by its own gates; the Day 7 row's reason is the one read here.
        static string Why(Worklist list) => list.Dropped.First(d => d.What.StartsWith("Robin Okafor", StringComparison.Ordinal) && (d.Reason.StartsWith("the Day 7", StringComparison.Ordinal) || d.Reason.StartsWith("they wrote in", StringComparison.Ordinal))).Reason;

        Worklist sent = await MessagesAsync(Robin("open", "linkedin"), Sent);
        Worklist wrote = await MessagesAsync(Robin("open", "linkedin"), Inbound);

        Assert.DoesNotContain(sent.Rows, row => row.Person == "Robin Okafor");
        Assert.Equal("the Day 7 follow-up already went (Count 4300)", Why(sent));
        Assert.DoesNotContain(wrote.Rows, row => row.Person == "Robin Okafor");
        Assert.StartsWith("they wrote in (Count 4300)", Why(wrote), StringComparison.Ordinal);
    }

    [Fact]
    public void A_person_at_three_touches_or_with_no_role_is_not_due_on_LinkedIn()
    {
        var people = SequenceFile.Parse(Header + Robin("open", "linkedin", touches: 3) + "x\tSam Lee\tAcme\t\t1\t2026-11-30\topen\tlinkedin\t\t\t\n"
            + Robin("open", "linkedin", text: string.Empty).Replace("Robin Okafor", "Kim Park", StringComparison.Ordinal));

        Assert.Empty(SequenceFile.DueOnLinkedIn(people));
    }

    [Theory]
    [InlineData("closed", "none", 2, true)]
    [InlineData("open", "none", 3, true)]
    [InlineData("open", "linkedin", 2, false)]
    public void The_invites_leave_out_a_person_whose_sequence_is_closed_or_at_three_touches(string state, string due, int touches, bool left)
    {
        var people = SequenceFile.Parse(Header + Robin(state, due, touches));

        Assert.Equal(left ? SequenceFile.InviteReason : null, SequenceFile.Invite(people, "Robin  Okafor", "Northwind Traders"));
        Assert.Null(SequenceFile.Invite(people, "Robin Okafor", "Contoso"));
    }

    [Fact]
    public async Task The_invite_worklist_leaves_out_a_closed_sequence_person_and_keeps_the_rest()
    {
        (Morning morning, DayReads reads) = await PairTouchTests.DayAsync();
        reads = reads with { Queues = [.. reads.Queues, new QueueBlock(9, "Nancy Wang", "1Password", WorkAction.Invite, "Nancy,\n\nHi.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nSteve\n", "QUEUE-hotmgr-2026-12-02.md:90", "E", "https://www.linkedin.com/in/nancy-wang/")] };
        morning.Config.DryRows = 20;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        Worklist before = await builder.InvitesAsync(reads, 14, dry: true, default);
        morning.Share.Files[SequenceFile.For(reads.Day)] = Header + "1password.com/nancy wang\tNancy Wang\t1Password\tCTO\t1\t2026-11-01\tclosed\tnone\t\t30 days quiet\n";

        Worklist after = await builder.InvitesAsync(reads, 14, dry: true, default);

        Assert.Contains(before.Rows, row => row.Person == "Nancy Wang");
        Assert.DoesNotContain(after.Rows, row => row.Person == "Nancy Wang");
        Assert.Equal(SequenceFile.InviteReason, Assert.Single(after.Dropped, d => d.What.StartsWith("Nancy Wang", StringComparison.Ordinal)).Reason);
        Assert.Equal(before.Rows.Count - 1, after.Rows.Count);
    }
}
