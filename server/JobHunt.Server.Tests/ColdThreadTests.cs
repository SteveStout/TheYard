namespace JobHunt.Server.Tests;

/// <summary>
/// A cold follow-up row (RULE 89 item 9, the Function's COLDFOLLOWUP text in the sequence file's FollowUpText) tells the
/// lane, from the tracker, which message of ours its thread already holds. The 12/29 06:00 run sent 0 of 1: Steven Reiter
/// (ASM) came back "skipped, thread not empty" because his thread held the 12/19 first message ("I am a Lead / Staff .NET
/// Engineer; I consolidated four apps..."), the very message the cold follow-up follows, and the row's thread cell was
/// empty, so the lane doc's step 4 read it as a second touch. The tracker rows and the sequence line are cut from the
/// real Job_Hunt_Tracker.csv (Counts 4524, 4720, 4746) and campaign/sequence-2026-12-29.tsv; the share is in memory (RULE 79).
/// </summary>
public sealed class ColdThreadTests
{
    private static readonly DateOnly Day = new(2026, 12, 29);
    private const string Header = "PersonKey\tName\tCompany\tRoleTitle\tTouchCount\tLastTouchAt\tState\tDue\tThreadUrl\tReason\tFollowUpText\n";

    private const string Line = "linkedin/steven reiter\tSteven Reiter\tASM\t\t2\t2026-12-19\topen\tlinkedin\thttps://www.linkedin.com/in/steven-reiter-62b20475/\t\t"
        + "Steven,\\n\\nFollowing up on my note from last week. Is it a bad idea to stay in contact?\\n\\nTheYard shows how I build: https://theyard.stevenstout.biz/?view=review&r=zxeo44\\n\\nThanks,\\nSteve\n";

    private const string Invite = """
        4524,Steven Reiter,ASM,LinkedIn,12/13/2026,,"CONNECTION REQUEST SENT by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 06:43 Central. Verified on the sent page (the lane's card read and Pending). Title as read: Corporate Vice President at ASM. Page https://www.linkedin.com/in/steven-reiter-62b20475/. Toast: Invitation sent to Steven.. Code 3sz2od."
        4720,Steven Reiter,ASM,LinkedIn,12/18/2026,,"INVITE ACCEPTED, read off LinkedIn's connections list (My Network, sorted Recently added: ""Connected on December 18, 2026"") by the accepts lane 12/19 on WickedAwsome Chrome (msgsupply1210). The invite: Count 4524 (12/13/2026). Nothing sent by this read."

        """;

    private const string First = """
        4746,Steven Reiter,ASM (Corporate Vice President),LinkedIn,12/19/2026,,"FOLLOW-UP MESSAGE SENT by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 12:11 Central. Verified. Page https://www.linkedin.com/in/steven-reiter-62b20475/. Before the send, the thread showed one message from this side, the invite note.. Text sent: Steven,
        Thanks for connecting; I appreciate it.
        I am a Lead / Staff .NET Engineer; I consolidated four apps onto one .NET platform on Azure and cut release cycle time 50%.
        Thanks,
        Steve Code 57e81c."

        """;

    private static async Task<Worklist> MessagesAsync(string rows)
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"), Fixture.Read("tracker.csv") + rows);
        morning.Share.Files["campaign/sequence-2026-12-29.tsv"] = Header + Line;
        morning.Config.DryRows = 20;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        return await builder.MessagesAsync(await new DayReader(morning.Share).ReadAsync(Day, default), 26, dry: true, default);
    }

    private static PersonGate Gate(string rows) =>
        new(new GateSources(TrackerCsvText.Parse(rows), Fixture.Read("limits.md"), Fixture.Read("rules.md"), Fixture.Read("responders.md"), []), Day);

    [Fact]
    public async Task The_cold_follow_up_row_names_the_first_message_its_thread_already_holds()
    {
        Worklist list = await MessagesAsync(Invite + First);

        WorkRow row = Assert.Single(list.Rows, row => row.Person == "Steven Reiter");
        Assert.Equal("campaign/sequence-2026-12-29.tsv, day 7", row.Source);
        Assert.StartsWith("cold follow-up: the first message (Count 4746, sent 12/19/2026) is the one message from this side", row.Thread, StringComparison.Ordinal);
        Assert.Contains("the invite note (Count 4524, sent 12/13/2026)", row.Thread, StringComparison.Ordinal);
        Assert.Contains("it begins \"Thanks for connecting; I appreciate it.\"", row.Thread, StringComparison.Ordinal);
        Assert.Contains("send", row.Thread, StringComparison.Ordinal);
    }

    [Fact]
    public void A_second_message_of_ours_or_one_from_them_leaves_the_cold_line_empty()
    {
        const string Second = "4800,Steven Reiter,ASM,LinkedIn,12/27/2026,,\"FOLLOW-UP MESSAGE SENT by Claude (chat1227). Verified. Code aaaaaa.\"\n";
        const string Wrote = "4801,Steven Reiter,ASM,LinkedIn,12/27/2026,,\"INBOUND LinkedIn message from Steven Reiter 9:00 AM CST 12/27.\"\n";

        Assert.StartsWith("cold follow-up:", Gate(Invite + First).ColdThread("Steven Reiter"), StringComparison.Ordinal);
        Assert.Equal(string.Empty, Gate(Invite + First + Second).ColdThread("Steven Reiter"));
        Assert.Equal(string.Empty, Gate(Invite + First + Wrote).ColdThread("Steven Reiter"));
        Assert.Equal(string.Empty, Gate(Invite).ColdThread("Steven Reiter"));
    }

    [Fact]
    public async Task A_day_7_row_after_the_invite_alone_still_gets_the_invite_note_line()
    {
        Worklist list = await MessagesAsync(Invite);

        Assert.StartsWith("only the invite note (Count 4524, sent 12/13/2026) is from this side", Assert.Single(list.Rows, row => row.Person == "Steven Reiter").Thread, StringComparison.Ordinal);
    }
}
