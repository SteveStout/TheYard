namespace JobHunt.Server.Tests;

/// <summary>
/// A follow-up row tells the lane, from the tracker, that Steve's invite note is the only message from this side. The
/// 12/11 06:00 run sent 0 of 3: Matt Francis (Lantern) and Rod Ratajczak (Avalara) came back "skipped, thread not empty",
/// and each thread held only the invite note, which LinkedIn shows as a message from this side dated the accept day
/// ("You: Rod, You rebuilt Avalara's tax return...", the 11/12 note). The lane doc already said a note-only thread is
/// empty; the row now says which message that note is. The queue lines, drafts and tracker rows are cut from the real
/// 12/11 queue, its drafts and Job_Hunt_Tracker.csv; the share is in memory (RULE 79).
/// </summary>
public sealed class InviteNoteThreadTests
{
    private const string Queue = "nightly/2026-12-11/0400-reply-opus-5-5/linkedin-queue.md";
    private const string MattDraft = "nightly/2026-12-11/0400-reply-opus-5-5/drafts/li-followup-lantern.txt";
    private const string RodDraft = "nightly/2026-12-11/0400-reply-opus-5-5/drafts/li-followup-avalara.txt";

    private const string Lines = """
        <!-- reply-queue: 2 -->

        ## B. Accepted invitations (SAMPLE 73 follow-up, the 10/22 standing permission)
        - **Matt Francis** | Lantern (Director of Engineering) | Count 4447 | draft: nightly/2026-12-11/0400-reply-opus-5-5/drafts/li-followup-lantern.txt
        - **Rod Ratajczak** | Avalara (Senior Software Engineering Leader) | Count 4457 | draft: nightly/2026-12-11/0400-reply-opus-5-5/drafts/li-followup-avalara.txt
        """;

    private const string Rows = """
        3612,Rod Ratajczak,Avalara,LinkedIn,11/12/2026,https://www.linkedin.com/in/rodratajczak/,"INVITE WITH NOTE SENT by Claude (chat1112) 8:50-9:00 AM CST 11/12 on Steve's 8:47 'the rest of these send automatically', from the Laptop's Chrome; LinkedIn toast 'Invitation sent' and read back in the invitation manager sent list with note text. Link code r0826e; no job link (no live application)."
        4444,Matt Francis,Lantern,LinkedIn,12/10/2026,,"CONNECTION REQUEST SENT by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 08:52 Central. Verified on the sent page (the lane's card read and Pending). Text sent: Matt,
        Your team hires remote engineers for Azure work; same stack I build on.
        Built with AI, gated so quality never slides. Check my work in two minutes: theyard.stevenstout.biz/?view=review&r=rbyaq1
        Is it a bad idea to connect?
        Steve
         Code rbyaq1."
        4447,Matt Francis,Lantern,LinkedIn,12/10/2026,,"INVITE ACCEPTED, read off LinkedIn's connections list (My Network, sorted Recently added: ""Connected on December 10, 2026"") by the accepts lane 12/10 on WickedAwsome Chrome (msgsupply1210). The invite: Count 4444 (12/10/2026). Nothing sent by this read; section B of the next 04:00 queue drafts the follow-up (nightly/linkedin-accepts.tsv)."
        4457,Rod Ratajczak,Avalara,LinkedIn,12/10/2026,,"INVITE ACCEPTED, read off LinkedIn's connections list (My Network, sorted Recently added: ""Connected on December 10, 2026"") by the accepts lane 12/11 on WickedAwsome Chrome (msgsupply1210). The invite: Count 3612 (11/12/2026). Nothing sent by this read; section B of the next 04:00 queue drafts the follow-up (nightly/linkedin-accepts.tsv)."

        """;

    private const string Draft = """
        OBJECTIVE: the first follow-up after an accepted invite, opening a door at {1}, a company on the research list of companies hiring remote .NET engineers
        NO-RESUME: the review link's first screen holds the resume; no file is attached.
        Channel: LinkedIn, a message in the new connection's thread

        {0},

        Thanks for connecting; I appreciate it.

        I build with AI and gate it so quality never slides. You can check my work in two minutes:

        https://theyard.stevenstout.biz/?view=review&r={2}

        I am a Lead / Staff .NET Engineer; I consolidated four apps onto one .NET platform on Azure and cut release cycle time 50%.

        What is the biggest problem your team is stuck on right now that nobody has been hired to fix yet?

        Thanks,
        Steve
        """;

    private static async Task<Worklist> BuildAsync(string extraRows = "")
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"), Fixture.Read("tracker.csv") + Rows + extraRows);
        morning.Share.Files[Queue] = Lines;
        morning.Share.Files[MattDraft] = string.Format(System.Globalization.CultureInfo.InvariantCulture, Draft, "Matt", "Lantern", "dexisp");
        morning.Share.Files[RodDraft] = string.Format(System.Globalization.CultureInfo.InvariantCulture, Draft, "Rod", "Avalara", "io4tm1");
        morning.Config.DryRows = 10;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        return await builder.MessagesAsync(await new DayReader(morning.Share).ReadAsync(new DateOnly(2026, 12, 11), default), 10, dry: true, default);
    }

    [Fact]
    public async Task Each_follow_up_row_says_the_invite_note_is_the_only_message_from_this_side()
    {
        Worklist list = await BuildAsync();

        WorkRow matt = Assert.Single(list.Rows, row => row.Person == "Matt Francis");
        WorkRow rod = Assert.Single(list.Rows, row => row.Person == "Rod Ratajczak");
        Assert.StartsWith("only the invite note (Count 4444, sent 12/10/2026) is from this side", matt.Thread, StringComparison.Ordinal);
        Assert.StartsWith("only the invite note (Count 3612, sent 11/12/2026) is from this side", rod.Thread, StringComparison.Ordinal);
        Assert.Contains("is empty: send", rod.Thread, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_note_the_tracker_kept_is_quoted_by_its_first_line_after_the_greeting()
    {
        Worklist list = await BuildAsync();

        Assert.Contains("the note begins \"Your team hires remote engineers for Azure work; same stack I build on.\"", Assert.Single(list.Rows, row => row.Person == "Matt Francis").Thread, StringComparison.Ordinal);
        Assert.DoesNotContain("the note begins", Assert.Single(list.Rows, row => row.Person == "Rod Ratajczak").Thread, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_worklist_file_carries_the_thread_cell_last()
    {
        Worklist list = await BuildAsync();

        string[] lines = WorklistTsv.Render(list.Rows).Split('\n');
        Assert.EndsWith("\texpected\tthread", lines[0], StringComparison.Ordinal);
        string rod = Assert.Single(lines, line => line.Contains("Rod Ratajczak", StringComparison.Ordinal));
        Assert.StartsWith("only the invite note (Count 3612", rod.Split('\t')[^1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_person_with_a_message_on_the_tracker_or_no_invite_gets_no_thread_line()
    {
        const string Sent = "4460,Rod Ratajczak,Avalara,LinkedIn,12/11/2026,,\"FOLLOW-UP SENT after accepted invite (SAMPLE 73 Version A) by Claude (chat1211). Code io4tm1.\"\n";
        var rows = TrackerCsvText.Parse(Rows + Sent);
        var gate = new PersonGate(new GateSources(rows, Fixture.Read("limits.md"), Fixture.Read("rules.md"), Fixture.Read("responders.md"), []), new DateOnly(2026, 12, 11));

        Assert.Equal(string.Empty, gate.InviteThread("Rod Ratajczak"));
        Assert.Equal(string.Empty, gate.InviteThread("Brent Miller"));
        Assert.StartsWith("only the invite note (Count 4444", gate.InviteThread("Matt Francis"), StringComparison.Ordinal);
    }
}
