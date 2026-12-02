namespace JobHunt.Server.Tests;

/// <summary>
/// The first follow-up after an accepted noted invite reaches the 6 AM messages worklist (RULE 25 AMENDED 2026-12-01).
/// The 12/1 06:00 run sent 0 with both drafted follow-ups in section B: Ivan Batanov was left out by "code yjbbs9 already
/// on a tracker row" (his accept row, Count 3975, carries the draft's code), Zach Schumacher by the same and by section C's
/// pointer line, and Patrick Carpenter's paused role read as a second touch. The queue lines, the two drafts and the
/// tracker rows are cut from the real 12/1 queue, the 11/30 drafts and Job_Hunt_Tracker.csv; the share is in memory (RULE 79).
/// </summary>
public sealed class FirstFollowUpTests
{
    private const string Queue = "nightly/2026-12-01/0400-reply-opus-5-5/linkedin-queue.md";
    private const string IvanDraft = "nightly/2026-11-30/0400-reply-opus-5-5/drafts/li-followup-meridianlink.txt";
    private const string ZachDraft = "nightly/2026-11-30/0400-reply-opus-5-5/drafts/li-followup-moxfive.txt";
    private const string RobinDraft = "nightly/2026-12-01/0400-reply-opus-5-5/drafts/li-followup-northwind.txt";
    private const string MichaelDraft = "nightly/2026-12-01/0400-reply-opus-5-5/drafts/li-followup-hungerrush.txt";

    private const string Lines = """
        <!-- reply-queue: 2 -->

        ## B. Accepted invitations (SAMPLE 73 follow-up, the 10/22 standing permission)
        - **Ivan Batanov** | MeridianLink (Vice President of Engineering) | Count 3960 | draft: nightly/2026-11-30/0400-reply-opus-5-5/drafts/li-followup-meridianlink.txt
        - **Zach Schumacher** | MOXFIVE (Staff Engineer, St. Louis) | Count 3590 | draft: nightly/2026-11-30/0400-reply-opus-5-5/drafts/li-followup-moxfive.txt
        - **Patrick Carpenter** | HungerRush | Count 3381 | held: the Remote Engineering Manager role is paused (Pablo Garcia 11/6, per Count 3538), and a follow-up after Steve's connect note is a second touch (RULE 25)

        ## C. RULE 58 follow-up windows (each only to an accepted invitee)
        - **Zach Schumacher** | MOXFIVE | Count 3556 | held: the accepted invitee's follow-up is section B's item (nightly/2026-11-27/0400-reply-opus-5-5/drafts/li-followup-moxfive.txt), one message and not two; Zach accepted 3:46 PM CST 11/26 (gmail 1a219d2e5456e1b2); Steve emailed Ben Harel 11/11 (Count 3582); the other invites (Ben Harel, Count 3573, Erin W., Count 3574, Mike Wager, Count 3589) have no accept notice
        """;

    // A Version A follow-up in the reply lane's 11/30 shape: no application there, so the problem question in place of the ask.
    private const string VersionA = """
        Channel: LinkedIn, a message in the new connection's thread

        Robin,

        Thank you for connecting. I appreciate it.

        I am a Lead / Staff .NET Engineer. I consolidated four applications onto one .NET 10 platform on Azure and cut release cycle time 50%.

        What is the biggest problem your team is stuck on right now that nobody has been hired to fix yet?

        I highly encourage you to check out my portfolio. It shows I can hit the ground running, and it gives you something concrete to put in front of a hiring manager.

        My links:
        Resume: https://theyard.stevenstout.biz/?view=review&r=pq7lee
        Site: https://theyard.stevenstout.biz/?r=pq7lee
        GitHub: https://theyard.stevenstout.biz/api/go/github?r=pq7lee
        LinkedIn: https://theyard.stevenstout.biz/api/go/linkedin?r=pq7lee
        About: https://theyard.stevenstout.biz/?doc=author&r=pq7lee
        Blog: https://theyard.stevenstout.biz/?view=blog&r=pq7lee
        Recommendations: https://theyard.stevenstout.biz/api/go/linkedin-recs?r=pq7lee

        Thanks,
        Steve
        """;

    // Robin Okafor's invite and accept, in the shapes of Counts 3960 and 3975, at a company with no application on file.
    private const string RobinRows = """
        4200,Robin Okafor,Northwind Traders,LinkedIn,11/29/2026,,"CONNECTION REQUEST SENT by Claude (server6am, the 6 AM timer, WickedAwsome Chrome) 06:40 Central."
        4201,Robin Okafor,Northwind Traders,LinkedIn,11/30/2026,NA,"INVITE ACCEPTED 9:46 AM CST 11/30 (Gmail notice 1a22aaaa00000000, INBOX), the invite with note the 6 AM program sent 6:40 AM CST 11/29 (Count 4200). SAMPLE 73 Version A follow-up drafted (link code pq7lee), section B of the 12/1 queue."

        """;

    private static async Task<Worklist> BuildAsync(string extraRows = "", string extraLines = "", IReadOnlyDictionary<string, string>? drafts = null)
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"), Fixture.Read("tracker.csv") + Fixture.Read("tracker-rule25fu1201.csv") + extraRows);
        morning.Share.Files[Queue] = Lines + "\n" + extraLines;
        morning.Share.Files[IvanDraft] = Fixture.Read("li-followup-meridianlink-1130.txt");
        morning.Share.Files[ZachDraft] = Fixture.Read("li-followup-moxfive-1130.txt");
        foreach (var (path, text) in drafts ?? new Dictionary<string, string>())
        {
            morning.Share.Files[path] = text;
        }
        morning.Config.DryRows = 10;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        return await builder.MessagesAsync(await new DayReader(morning.Share).ReadAsync(new DateOnly(2026, 12, 1), default), 10, dry: true, default);
    }

    private static string Why(Worklist list, string person) => Assert.Single(list.Dropped, d => d.What.StartsWith(person, StringComparison.Ordinal)).Reason;

    [Fact]
    public async Task An_accepted_invitee_with_a_live_application_gets_a_row_carrying_the_Version_B_draft()
    {
        Worklist list = await BuildAsync();

        WorkRow row = Assert.Single(list.Rows, row => row.Person == "Ivan Batanov");
        string text = list.Texts[row.Row];
        Assert.Equal(ReplyQueue.Body(Fixture.Read("li-followup-meridianlink-1130.txt")), text);
        Assert.Contains("I recently applied for the Remote Director, Software Engineering - Consumer Portal role at MeridianLink.", text, StringComparison.Ordinal);
        Assert.Equal(7, text.Split('\n').Count(line => line.Contains("r=yjbbs9", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task An_accepted_invitee_with_no_application_gets_a_row_carrying_the_Version_A_draft()
    {
        Worklist list = await BuildAsync(RobinRows, $"- **Robin Okafor** | Northwind Traders | Count 4200 | draft: {RobinDraft}\n", new Dictionary<string, string> { [RobinDraft] = VersionA });

        WorkRow row = Assert.Single(list.Rows, row => row.Person == "Robin Okafor");
        Assert.Equal("pq7lee", row.Code);
        Assert.Contains("What is the biggest problem your team is stuck on", list.Texts[row.Row], StringComparison.Ordinal);
        Assert.DoesNotContain("applied", list.Texts[row.Row], StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_draft_s_link_code_on_the_accept_row_does_not_stop_the_send()
    {
        // Count 3975's shape: the reply lane wrote "(link code yjbbs9)" on Ivan's INVITE ACCEPTED row.
        string[] accept = Assert.Single(TrackerCsvText.Parse(Fixture.Read("tracker-rule25fu1201.csv")), row => row[0] == "3975");
        Assert.Contains("yjbbs9", accept[6], StringComparison.Ordinal);
        Assert.False(TrackerKinds.Sent(accept));

        Worklist list = await BuildAsync();

        Assert.Equal("yjbbs9", Assert.Single(list.Rows, row => row.Person == "Ivan Batanov").Code);
        Assert.Equal("caw2jq", Assert.Single(list.Rows, row => row.Person == "Zach Schumacher").Code);
        Assert.DoesNotContain(list.Dropped, d => d.Reason.Contains("already on a tracker row", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("FOLLOW-UP SENT after accepted invite (SAMPLE 73 Version B) by Claude (chat1201). Links tagged, code yjbbs9.", "LinkedIn", true)]
    [InlineData("INVITE ACCEPTED 1:46 PM CST 11/29, follow-up drafted (link code yjbbs9)", "LinkedIn", false)]
    [InlineData("CONNECTION REQUEST SENT by Claude (server6am). Code yjbbs9.", "LinkedIn", false)]
    [InlineData("FOLLOW-UP DRAFTED, NOT SENT (bg1021-grind2 11:3x), code yjbbs9", "LinkedIn", false)]
    [InlineData("NOT SENT: the box browser was down; code yjbbs9", "LinkedIn", false)]
    [InlineData("DRAFT IN GMAIL, NOT SENT (chat1111), links r=yjbbs9", "Email", false)]
    [InlineData("CAMPAIGN EMAIL SENT by the Function, links r=yjbbs9", "Email", true)]
    public void A_code_stops_a_message_only_from_a_row_that_records_a_send(string notes, string channel, bool sent)
    {
        string[] row = ["1", "Ivan Batanov", "MeridianLink", channel, "12/1/2026", "", notes];
        Assert.Equal(sent, TrackerKinds.Sent(row));
    }

    [Fact]
    public async Task Section_C_s_pointer_at_section_B_does_not_hold_the_person_section_B_carries()
    {
        Worklist list = await BuildAsync();

        Assert.Single(list.Rows, row => row.Person == "Zach Schumacher");
        Assert.DoesNotContain(list.Dropped, d => d.What == "Zach Schumacher" && d.Reason.StartsWith("held by the reply lane", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_follow_up_already_sent_holds_the_next_one_as_a_second_touch()
    {
        // Counts 4100 and 4101: both follow-ups were sent by hand 12/1, so the next message to either is a second touch.
        Worklist list = await BuildAsync(Fixture.Read("tracker-4100.csv"));

        Assert.DoesNotContain(list.Rows, row => row.Person is "Ivan Batanov" or "Zach Schumacher");
        Assert.Equal("Rule 25: already messaged", Why(list, "Ivan Batanov"));
        Assert.Equal("Rule 25: already messaged", Why(list, "Zach Schumacher, MOXFIVE"));
    }

    [Fact]
    public async Task A_person_who_wrote_in_is_held_for_the_reply_lane()
    {
        // Michael Reinhardt wrote in 11/10 (Count 3538): a SAMPLE 73 follow-up is not the answer to his thread.
        string draft = VersionA.Replace("Robin,", "Michael,", StringComparison.Ordinal);
        string held = "- **Michael Reinhardt** | HungerRush | Count 3632 | held: Steve already answered his 11/10 message (Count 3538) and the Remote Engineering Manager role is paused (Pablo Garcia 11/6); a further note is a second touch and waits on Steve's word\n";
        Worklist list = await BuildAsync(extraLines: $"- **Michael Reinhardt** | HungerRush | Count 3380 | draft: {MichaelDraft}\n" + held, drafts: new Dictionary<string, string> { [MichaelDraft] = draft });

        Assert.DoesNotContain(list.Rows, row => row.Person == "Michael Reinhardt");
        Assert.Contains(list.Dropped, d => d.What.StartsWith("Michael Reinhardt", StringComparison.Ordinal) && d.Reason == "they wrote in (Count 3538): the reply lane answers their thread");
        Assert.Contains(list.Dropped, d => d.What == "Michael Reinhardt" && d.Reason.Contains("a further note is a second touch", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_paused_role_still_holds_and_the_reason_names_the_pause_and_not_Rule_25()
    {
        Worklist list = await BuildAsync();

        Assert.DoesNotContain(list.Rows, row => row.Person == "Patrick Carpenter");
        Assert.Equal("held by the reply lane: the Remote Engineering Manager role is paused (Pablo Garcia 11/6, per Count 3538)", Why(list, "Patrick Carpenter"));
        Assert.DoesNotContain(list.Dropped, d => d.Reason.Contains("RULE 25", StringComparison.OrdinalIgnoreCase) && d.What.StartsWith("Patrick", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("the role is paused (Pablo Garcia 11/6, per Count 3538), and a follow-up after Steve's connect note is a second touch (RULE 25)", "the role is paused (Pablo Garcia 11/6, per Count 3538)")]
    [InlineData("a follow-up after Steve's connect note is a second touch (RULE 25)", "held as a second touch, but the invite note is the only earlier outbound, so the first follow-up is owed and has no draft yet")]
    [InlineData("closed process, Steve closed WellSky 3:44 PM CST 11/4 (Count 3412)", "closed process, Steve closed WellSky 3:44 PM CST 11/4 (Count 3412)")]
    public void A_reason_for_a_person_with_only_the_invite_never_cites_Rule_25(string held, string reads) =>
        Assert.Equal(reads, LeftOut.FirstFollowUp(held));

    [Fact]
    public void The_follow_up_shape_passes_its_own_check_and_SAMPLE_73_s_literal_text_does_not()
    {
        Assert.Empty(TextCheck.FollowUpProblems(ReplyQueue.Body(Fixture.Read("li-followup-meridianlink-1130.txt"))));
        Assert.Empty(TextCheck.FollowUpProblems(ReplyQueue.Body(Fixture.Read("li-followup-moxfive-1130.txt"))));
        Assert.Empty(TextCheck.FollowUpProblems(ReplyQueue.Body(VersionA)));
        const string Literal = "Robin,\n\nThanks for connecting; I appreciate it.\n\nPortfolio and Resume:\nSite: theyard.stevenstout.biz\nLinkedIn: linkedin.com/in/stevenwstout\nGitHub: github.com/SteveStout/TheYard\nResume: ATTACHED\n\nThanks,\nSteve";
        IReadOnlyList<string> problems = TextCheck.FollowUpProblems(Literal);
        Assert.Contains("says a file is attached", problems);
        Assert.Contains(problems, problem => problem.StartsWith("links: 0 codes, 3 links off the code, no Site link", StringComparison.Ordinal));
    }
}
