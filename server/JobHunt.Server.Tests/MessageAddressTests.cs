namespace JobHunt.Server.Tests;

/// <summary>
/// A follow-up row finds its person by the Count the queue line cites, and its profile address in the tracker or in
/// nightly/accept-employers.tsv. The 06:00 messages lane skipped two ready drafts as "no profile url": Mo Elshenawy on
/// four mornings (12/20 to 12/23), because the queue says "Mo" where every tracker row says "Mohamed", so the join by
/// name found no row, no address and no thread line; and John Stamatakos on five (12/18 to 12/23), whose rows hold no
/// address at all. Both were sent by hand 12/23 11:35 CST (Counts 4836, 4837). The queue lines, drafts and tracker rows
/// are cut from the real 12/23 queue (lines 545 and 552), its drafts and Job_Hunt_Tracker.csv; the share is in memory
/// (RULE 79).
/// </summary>
public sealed class MessageAddressTests
{
    private const string Queue = "nightly/2026-12-23/0400-reply-opus-5-5/linkedin-queue.md";
    private const string MoDraft = "nightly/2026-12-19/0400-reply-opus-5-5/drafts/li-followup-hims.txt";
    private const string JohnDraft = "nightly/2026-12-18/0400-reply-opus-5-5/drafts/li-followup-zocdoc.txt";

    private const string Lines = """
        <!-- reply-queue: 2 -->

        ## B. Accepted invitations (SAMPLE 73 follow-up, the 10/22 standing permission)
        - **Mo Elshenawy** | hims & hers (CTO) | Count 4404 | draft: nightly/2026-12-19/0400-reply-opus-5-5/drafts/li-followup-hims.txt
        - **John Stamatakos** | Zocdoc (Director, Software Engineering, Practice Solutions) | Count 4353 | draft: nightly/2026-12-18/0400-reply-opus-5-5/drafts/li-followup-zocdoc.txt
        """;

    private const string Rows = """
        4331,NA,Zocdoc,Greenhouse,12/8/2026,,"APPLICATION SUBMITTED by Claude (unblock1208b, Steve at the Laptop, his Chrome, claude-opus-5-5) 08:02 Central on Steve's 08:02 'close out what you can'. CONFIRMED ON THE PAGE. Senior Staff Software Engineer, Practice Solutions, https://job-boards.greenhouse.io/zocdoc/jobs/8417021, band $236,000-$340,000. Confirmation: /confirmation, 'Thank you for applying! Your application is now safely in human hands.' Zocdoc 2 of 3 in 60 days (with Count 4319). [TID:20261208-140430Z-unblock1208b-zocdoc-seniorstaff]"
        4353,John Stamatakos,Zocdoc,LinkedIn,12/8/2026,,"CONNECTION REQUEST SENT by Claude (outreach1208, cloud chat, Steve's Laptop Chrome, by hand at his 09:13 CST ask: the 6 AM invites lane sent 0 of 10, claude-opus-5-5) 09:24 Central with a note naming the role (RULE 87 paired touch for Count 4331). Verified on the sent page: 'Sent' today with the full note. Title as read: Director, Software Engineering, Practice Solutions business unit. LinkedIn's counter read 237/300, equal to the expected count. Toast 'Invitation sent to John.' Text sent: John,
        I saw your Senior Staff Software Engineer, Practice Solutions posting.
        Built with AI, gated so quality never slides. Check my work in two minutes: theyard.stevenstout.biz/?view=review&r=e0pmoy
        Is it a bad idea to connect?
        Steve Code e0pmoy. | PAIRED:job-boards.greenhouse.io/zocdoc/jobs/8417021 | MATCH:7 T2 [TID:20261208-153454Z-outreach1208-john-stamatakos]"
        4404,Mohamed Elshenawy,hims & hers,LinkedIn,12/9/2026,,"CONNECTION REQUEST SENT by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 10:11 Central. Verified on the sent page (name and Pending). Title as read: CTO at hims & hers. Page https://www.linkedin.com/in/mohamedelshenawy/. Confirmation: Counter 255/300 equalled expected 255 before Send. Profile Pending not read; sent page lists the invite with the note, Sent 1 minute ago.. Text sent: Mo,
        I saw your Staff Software Engineer, Frontend posting.
        Built with AI, gated so quality never slides. Check my work in two minutes: theyard.stevenstout.biz/?view=review&r=m64586
        Dale Musser is a mutual connection.
        Is it a bad idea to connect?
        Steve
         Code m64586. Source QUEUE-hotmgr-2026-12-09.md:81. [TID:20261209-161148Z-server6am-mohamed-elshenawy]"
        4671,John Stamatakos,Zocdoc,LinkedIn,12/17/2026,,"INVITE ACCEPTED, LinkedIn's accept digest 8:18 AM CST 12/17 (Gmail 1a2845e9cfde7dcd, 'You have 8 new connections', in Trash); the 12/8 invite with a note naming the role (Count 4353), the application of Count 4331 (Senior Staff Software Engineer, Practice Solutions). SAMPLE 73 Version B follow-up drafted for the 6 AM program (queue section B, li-followup-zocdoc.txt, code 26n74h). Read by reply1218-0400. [TID:20261218-101231Z-reply1218-0400-inbound]"
        4719,Mohamed Elshenawy,hims & hers,LinkedIn,12/17/2026,,"INVITE ACCEPTED, read off LinkedIn's connections list (My Network, sorted Recently added: ""Connected on December 17, 2026"") by the accepts lane 12/19 on WickedAwsome Chrome (msgsupply1210); LinkedIn sent no notice the reply lane had read. The invite: Count 4404 (12/9/2026). Nothing sent by this read; section B of the next 04:00 queue drafts the follow-up (nightly/linkedin-accepts.tsv). [TID:20261219-092730Z-accepts-mohamed-elshenawy]"

        """;

    /// <summary>Count 4837 as the tracker holds it, cut of its text and code, so only Rule 25 can see the send.</summary>
    private const string MoSent = """
        4837,Mohamed Elshenawy,hims & hers,LinkedIn,12/23/2026,,"FOLLOW-UP MESSAGE SENT by Claude (cloud chat, Steve's Windows PC Chrome, claude-sonnet-5-5) 11:35 Central, on Steve's ""Send"" 12/23 11:33 CST after he saw the two messages. First follow-up after the accepted noted invite (Count 4404, accept Count 4719). Thread read first: only the invite note. Verified after a page reload: the message shows once. Sent by hand because the 12/23 6 AM messages worklist row had no profile url. [TID:20261223-173647Z-cloudchat-mohamed-elshenawy]"

        """;

    /// <summary>Count 4574: another person at the same company, whom a wrong Count on Mo's line would name.</summary>
    private const string Evan = """
        4574,Evan Cottrell,Hims & Hers,LinkedIn,12/15/2026,,"FOLLOW-UP MESSAGE SENT by Claude (server6am, the 6 AM timer, WickedAwsome Chrome, claude-sonnet-5-5) 06:14 Central. Title as read: Staff Forward Deployed Engineer at hims & hers. Page https://www.linkedin.com/in/evancottrell/. Code i0yqng. | RECONNECT [TID:20261215-121432Z-server6am-evan-cottrell]"

        """;

    private const string MoText = """
        OBJECTIVE: the first follow-up after an accepted invite, opening a door at hims & hers, a company on nightly/hiring-signal.tsv
        FILES READ: Job_Hunt_Tracker.csv Counts 4404, 4719 and 2853; nightly/linkedin-accepts.tsv (Mohamed (Mo) Elshenawy, new, InviteCount 4404); writing-samples.md SAMPLE 73 AMENDED Version A
        NO-RESUME: the review link's first screen holds the resume; no file is attached.
        Channel: LinkedIn, a message in the new connection's thread

        Mo,

        Thanks for connecting; I appreciate it.

        I build with AI and gate it so quality never slides. You can check my work in two minutes:

        https://theyard.stevenstout.biz/?view=review&r=kp8410

        I am a Lead / Staff .NET Engineer; I consolidated four apps onto one .NET platform on Azure and cut release cycle time 50%.

        What is the biggest problem your team is stuck on right now that nobody has been hired to fix yet?

        Thanks,
        Steve
        """;

    private const string JohnText = """
        OBJECTIVE: the first follow-up after an accepted invite, on the Zocdoc application
        FILES READ: Job_Hunt_Tracker.csv Counts 4331 and 4353; writing-samples.md SAMPLE 73 AMENDED 2026-12-08 and 2026-12-09 Version B
        NO-RESUME: the review link's first screen holds the resume; no file is attached.
        Channel: LinkedIn, a message in the new connection's thread

        John,

        Thanks for connecting; I appreciate it. I recently applied for the Senior Staff Software Engineer, Practice Solutions role on your team. I wanted to put a person behind the application.

        You're asking for architecture and mentoring, and I did both at Storee, leading a four-person team.

        Built with AI, gated so quality never slides. Check my work in two minutes:

        https://theyard.stevenstout.biz/?view=review&r=26n74h

        I am a Lead / Staff .NET Engineer; I consolidated four apps onto one .NET platform on Azure and cut release cycle time 50%.

        I would value any advice, assistance or connections you may be able to share.

        Thanks,
        Steve
        """;

    private static async Task<Worklist> BuildAsync(string extraRows = "", string lines = Lines, string? employers = null)
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"), Fixture.Read("tracker.csv") + Rows + extraRows);
        morning.Share.Files[Queue] = lines;
        morning.Share.Files[MoDraft] = MoText;
        morning.Share.Files[JohnDraft] = JohnText;
        if (employers is not null)
        {
            morning.Share.Files[EmployerReads.Path] = employers;
        }
        morning.Config.DryRows = 10;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        return await builder.MessagesAsync(await new DayReader(morning.Share).ReadAsync(new DateOnly(2026, 12, 23), default), 10, dry: true, default);
    }

    [Fact]
    public async Task A_nickname_in_the_queue_finds_the_tracker_person_by_the_invite_Count()
    {
        Worklist list = await BuildAsync();

        WorkRow mo = Assert.Single(list.Rows, row => row.Code == "kp8410");
        Assert.Equal("https://www.linkedin.com/in/mohamedelshenawy", mo.Url);
        Assert.StartsWith("only the invite note (Count 4404", mo.Thread, StringComparison.Ordinal);
        Assert.Equal("Mohamed Elshenawy", mo.Person);
    }

    [Fact]
    public async Task A_message_under_the_tracker_name_leaves_the_nickname_out_by_Rule_25()
    {
        Worklist list = await BuildAsync(MoSent);

        Assert.DoesNotContain(list.Rows, row => row.Code == "kp8410");
        Dropped mo = Assert.Single(list.Dropped, dropped => dropped.What.Contains("Elshenawy", StringComparison.Ordinal));
        Assert.Equal("Rule 25: already messaged", mo.Reason);
    }

    [Fact]
    public async Task A_Count_that_names_another_family_name_keeps_the_queue_name()
    {
        string lines = Lines.Replace("| Count 4404 |", "| Count 4574 |", StringComparison.Ordinal);

        Worklist list = await BuildAsync(Evan, lines);

        WorkRow mo = Assert.Single(list.Rows, row => row.Code == "kp8410");
        Assert.Equal("Mo Elshenawy", mo.Person);
    }

    [Fact]
    public async Task A_person_with_no_address_on_file_stays_on_the_worklist_with_the_invite_note()
    {
        Worklist list = await BuildAsync();

        WorkRow john = Assert.Single(list.Rows, row => row.Person == "John Stamatakos");
        Assert.Equal(string.Empty, john.Url);
        Assert.Contains("I saw your Senior Staff Software Engineer, Practice Solutions posting.", john.Thread, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_employer_read_fills_an_address_the_tracker_does_not_hold()
    {
        const string Employers = "Person\tProfile\tEmployer\tTitle\tReadDate\tVerdict\tWhy\tPurpose\n"
            + "John Stamatakos\thttps://www.linkedin.com/in/john-stamatakos-example/\tZocdoc\tDirector, Software Engineering\t2026-12-22\ttarget\tDirector at Zocdoc; an application in 60 days\tapplied\n";

        Worklist list = await BuildAsync(employers: Employers);

        Assert.Equal("https://www.linkedin.com/in/john-stamatakos-example", Assert.Single(list.Rows, row => row.Person == "John Stamatakos").Url);
    }
}
