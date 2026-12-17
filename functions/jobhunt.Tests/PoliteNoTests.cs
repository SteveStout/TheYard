using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// POLITENO-v1 and the LinkedIn half of the decided nos, on a throwaway folder and fakes (RULE 79): the two 12/10 models
/// classify (a pitch as P, an InMail about a role he passed on by email as R) and render word for word, "3 days onsite" is
/// H, each new class's check refuses what it must, and through ReplyDeclines a LinkedIn no is queued for the box with no
/// mail sent, while an interview on the tracker, a blacklisted sender, a referral, the sixth no of a Central day across
/// both channels and a second no to one person are held. The card's tally counts both channels, and a connection's
/// message notice becomes a decline-only item. People, companies and addresses are invented.
/// </summary>
public sealed class PoliteNoTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 16, 0, 0, TimeSpan.Zero);

    private static readonly DateOnly Day = new(2026, 12, 10);

    private const string Tracker = "4100,Omar Reyes,Brightpath Staffing,Email,12/8/2026,omar@brightpath.test,\"DECLINE SENT 12/8: three days onsite in Nashville or Tampa will not work for me, so I will pass. If the hiring manager approves fully remote, glad to pick it back up.\"\r\n"
        + "4101,Kai Ford,Ledgerline,LinkedIn,12/3/2026,,\"INBOUND, interview booked 12/12\"\r\n"
        + "4102,Vic Example,Quarry Hire,LinkedIn,11/28/2026,,INBOUND\r\n"
        + "4103,Ann Old,Oldfield,Email,9/1/2026,ann@oldfield.test,\"DECLINE SENT 9/1: I will pass.\"\r\n"
        + "4104,Lee Quiet,Quietfirm,Email,12/1/2026,lee@quietfirm.test,INBOUND role note\r\n";

    private const string List = "| Added | Person | Address | Company | Steve's words | Why |\n|---|---|---|---|---|---|\n| 2026-09-29 15:11 CDT | Vic Example | vic@quarryhire.test | Quarry Hire | \"x\" | y |\n";

    private const string PitchThread = "Dale Penner: Thanks for connecting, Steve! I would love to offer you a free financial plan review this month.";

    private const string RepeatThread = "Omar Reyes: Hi Steve, following up on the Application Architect role. It is hybrid, 3 days onsite in Nashville or Tampa.";

    private const string InPersonThread = "Kim Lowe: We have a Staff .NET Engineer role. This role is hybrid, 3 days onsite in Denver.";

    private const string DaleText = "Dale,\n\nThanks for connecting and for reaching out. I am not looking for a financial advisor right now, so I will pass.\n\nHave a wonderful week,\nSteve";

    private const string OmarText = "Omar,\n\nThank you for reaching out here as well. We have been talking about this role by email.\n\nThree days a week on site in Nashville or Tampa will not work for me, so I will pass on it as it stands. If the hiring manager approves fully remote, I am glad to pick it back up by email.\n\nHave a wonderful week,\nSteve";

    private const string KimText = "Kim,\n\nThank you for reaching out. Three days a week on site in Denver will not work for me, so I will pass on it as it stands. If it can be fully remote, I am glad to talk.\n\nHave a wonderful week,\nSteve";

    private static DeclineRequest Pitch(string first = "Dale") =>
        new(DeclineClass.Pitch, "", first, "I would love to offer you a free financial plan review this month.") { Offer = "a financial advisor" };

    private static DeclineRequest Repeat() =>
        new(DeclineClass.Repeat, "", "Omar", "It is hybrid, 3 days onsite in Nashville or Tampa.")
        {
            Channel = "email", Reason = "Three days a week on site in Nashville or Tampa will not work for me", Condition = "the hiring manager approves fully remote", Earlier = "4100",
        };

    private static DeclineRequest InPerson(int days = 3) =>
        new(DeclineClass.InPerson, "", "Kim", "This role is hybrid, 3 days onsite in Denver.") { Days = days, Place = "Denver" };

    private static IReadOnlyList<string[]> Rows() => TrackerCsvText.Parse("Count,Person,Company,Communication,Date,Phone/Email,Notes\r\n" + Tracker);

    [Fact]
    public void The_pitch_model_classifies_as_P_and_renders_the_approved_words()
    {
        Assert.Null(PoliteNoRules.Pitch(Pitch(), PitchThread));
        Assert.Equal(DaleText, PoliteNo.LinkedIn(Pitch()));
        Assert.Empty(PoliteNo.Check(DaleText, Pitch(), ""));
        Assert.DoesNotContain('\u2014', DaleText);
        Assert.Equal("P", DeclineTemplate.Letter(DeclineClass.Pitch));
    }

    [Fact]
    public void The_InMail_model_about_a_role_he_passed_on_by_email_classifies_as_R_and_renders_the_approved_words()
    {
        Assert.Null(PoliteNoRules.Repeat(Repeat(), RepeatThread, "Omar Reyes", [], Rows(), Day));
        Assert.Equal(OmarText, PoliteNo.LinkedIn(Repeat()));
        Assert.Empty(PoliteNo.Check(OmarText, Repeat(), ""));
        Assert.DoesNotContain('\u2014', OmarText);
        Assert.Equal("Omar,\n\nThank you for reaching out here as well. We have been talking about this role by email.\n\nThree days a week on site in Nashville or Tampa will not work for me, so I will pass on it as it stands.\n\nHave a wonderful week,\nSteve",
            PoliteNo.LinkedIn(Repeat() with { Condition = "" }));
    }

    [Fact]
    public void Three_days_onsite_is_H_and_renders_the_template_with_the_door_open_for_fully_remote()
    {
        Assert.Null(PoliteNoRules.InPerson(InPerson(), InPersonThread));
        Assert.Equal(KimText, PoliteNo.LinkedIn(InPerson()));
        Assert.Empty(PoliteNo.Check(KimText, InPerson(), ""));
        Assert.Contains("Thank you for reaching out. An onsite role in Denver will not work for me", PoliteNo.LinkedIn(InPerson(0)), StringComparison.Ordinal);
        Assert.Equal("One day a week on site in Austin", PoliteNo.OnSite(1, "Austin"));
    }

    [Fact]
    public void Rate_goes_out_in_LOWBALL_on_both_channels_and_an_email_no_keeps_the_one_portfolio_link()
    {
        Assert.False(PoliteNo.Covers(DeclineClass.Rate, linkedIn: true));
        Assert.False(PoliteNo.Covers(DeclineClass.Rate, linkedIn: false));
        Assert.Equal((Lowball.Version, Lowball.EmailVersion), (ReplyDeclines.VersionOf("B", true), ReplyDeclines.VersionOf("B", false)));
        var mail = PoliteNo.Email(Pitch(), "Your plan", "abc123");
        Assert.Equal("Dale,\n\nThanks for connecting and for reaching out. I am not looking for a financial advisor right now, so I will pass.\n\nPortfolio\nhttps://theyard.stevenstout.biz/?view=review&r=abc123\n\nHave a wonderful week,\nSteve", mail.Text);
        Assert.Equal("Re: Your plan", mail.Subject);
        Assert.Empty(PoliteNo.Check(mail.Text, Pitch(), "abc123"));
        Assert.DoesNotContain(">http", mail.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void The_check_refuses_a_link_on_LinkedIn_a_number_a_question_a_dash_and_a_blank()
    {
        Assert.Contains("links", PoliteNo.Check(DaleText.Replace("pass.", "pass. https://x.test", StringComparison.Ordinal), Pitch(), ""));
        Assert.Contains("number", PoliteNo.LinkedIn(InPerson() with { Place = "Denver 80202" }) is var t ? PoliteNo.Check(t, InPerson() with { Place = "Denver 80202" }, "") : []);
        Assert.Contains("question", PoliteNo.Check(DaleText.Replace("pass.", "pass?", StringComparison.Ordinal), Pitch(), ""));
        Assert.Contains("dash", PoliteNo.Check(DaleText.Replace("right now,", "right now \u2014", StringComparison.Ordinal), Pitch(), ""));
        Assert.Contains("blank", PoliteNo.Check(PoliteNo.LinkedIn(Pitch() with { Offer = "" }), Pitch() with { Offer = "" }, ""));
        Assert.Contains("links", PoliteNo.Check(PoliteNo.Email(Pitch(), "x", "abc123").Text, Pitch(), "zzz999"));
    }

    [Fact]
    public void Each_class_check_refuses_what_is_not_its_class()
    {
        Assert.Equal("class P: the quote is not in the message", PoliteNoRules.Pitch(Pitch(), "Hello Steve."));
        Assert.Equal("class P: the quote names a role", PoliteNoRules.Pitch(Pitch() with { Quote = "We are hiring a Rust engineer for a contract." }, "We are hiring a Rust engineer for a contract."));
        Assert.Equal("class R: no tracker row has that Count", PoliteNoRules.Repeat(Repeat() with { Earlier = "9999" }, RepeatThread, "Omar Reyes", [], Rows(), Day));
        Assert.Equal("class R: his pass is not within 60 days", PoliteNoRules.Repeat(Repeat() with { Earlier = "4103" }, RepeatThread, "Ann Old", [], Rows(), Day));
        Assert.Equal("class R: the row holds no pass of his", PoliteNoRules.Repeat(Repeat() with { Earlier = "4104" }, RepeatThread, "Lee Quiet", [], Rows(), Day));
        Assert.Equal("class R: the row is another person and another company", PoliteNoRules.Repeat(Repeat(), RepeatThread, "Zed Other", ["Elsewhere"], Rows(), Day));
        Assert.Equal("class H: the quote states no days on site", PoliteNoRules.InPerson(InPerson() with { Quote = "We have a Staff .NET Engineer role." }, InPersonThread));
        Assert.Equal("class H: the quote does not hold the days", PoliteNoRules.InPerson(InPerson(4), InPersonThread));
        Assert.Equal("class H: the place is not in the message", PoliteNoRules.InPerson(InPerson() with { Place = "Boston" }, InPersonThread));
    }

    [Theory]
    [InlineData("Gives the review link, asks him to hold any formal submittal to the client until fully remote is confirmed.", false)]
    [InlineData("No call was booked; she asked for a call next week.", false)]
    [InlineData("Declined before any interview.", false)]
    [InlineData("INBOUND, phone screen booked 12/3", true)]
    [InlineData("INBOUND, interview booked 12/12", true)]
    [InlineData("Resume submitted to the client 12/2.", true)]
    [InlineData("CALL HELD 11/20 with the hiring manager", true)]
    [InlineData("InMail 'Talent Partner - Schedule a phone call', unnamed client, intake call ask.", false)]
    [InlineData("SENT: 'Is Tuesday at 10:00 AM Central a bad time for a call?' No calendar event yet.", false)]
    [InlineData("INBOUND: a call may take a week to schedule; offered nine intake questions instead.", false)]
    [InlineData("Call proposed for 12/1, never booked.", false)]
    [InlineData("A reply is Steve's call.", false)]
    [InlineData("Asks the client and who makes the hiring call.", false)]
    [InlineData("Asked the company, the approved range, and the interview process.", false)]
    [InlineData("REJECTION, no row from a named person there (a reply, a screen, a call or an interview).", false)]
    [InlineData("INBOUND: ID.me verification and two references asked for.", false)]
    [InlineData("He accepted the call offered for Tuesday 12/22 10:00 AM.", true)]
    [InlineData("Quick call booked for Thursday 12/17 2:00 PM.", true)]
    [InlineData("Had a quick call yesterday.", true)]
    [InlineData("Thanked her for the scheduling flexibility and the call we had.", true)]
    [InlineData("Invited me to a call and we spoke for 20 minutes.", true)]
    [InlineData("Confirmed the 9/9 2:00 PM phone screening happened and went well.", true)]
    [InlineData("Interview rounds booked for Tuesday.", true)]
    [InlineData("Interview process completed 12/4.", true)]
    [InlineData("Rejection after the interview process: they chose other candidates.", true)]
    [InlineData("Thanks him for his time across the interview process.", true)]
    [InlineData("Asks whether it is right to connect outside the interview process.", false)]
    [InlineData("Open to a quick call next week?", false)]
    [InlineData("Intro call held 12/10, 20 minutes.", true)]
    [InlineData("What feedback has come back on my submittal?", true)]
    [InlineData("PHONE CALL 12/2/2026 between 11:53 AM and 1:06 PM CST", true)]
    [InlineData("Teams call Thu 12/10 12:00 to 12:30 PM Central on Google Calendar", true)]
    public void A_call_interview_or_submittal_counts_only_when_the_notes_do_not_say_there_is_none(string notes, bool engaged)
    {
        Assert.Equal(engaged, PoliteNoRules.Engaged(notes));
        var rows = TrackerCsvText.Parse($"Count,Person,Company,Communication,Date,Phone/Email,Notes\r\n4200,Omar Reyes,Brightpath Staffing,Email,12/8/2026,omar@brightpath.test,\"{notes}\"\r\n");
        Assert.Equal(engaged, DeclineRules.History("hit-reply@linkedin.com", "Omar Reyes", rows));
        Assert.Equal(engaged, PoliteNoRules.LiveProcess(["Brightpath Staffing"], rows, Day));
    }

    [Theory]
    [InlineData("Calder, Wes", "wes calder")]
    [InlineData("Jamie Vance, PRC", "jamie vance")]
    [InlineData("Dale Penner via LinkedIn", "dale penner")]
    [InlineData("Vance, MBA", "vance")]
    public void A_name_written_last_first_is_the_same_person(string name, string person) => Assert.Equal(person, PoliteNoRules.Person(name));

    [Fact]
    public void The_thread_a_no_answers_never_counts_as_the_process_and_another_role_at_the_agency_still_holds()
    {
        const string Header = "Count,Person,Company,Communication,Date,Phone/Email,Notes\r\n";
        const string Own = "4300,Nia Vance,Larkspur Staffing,Email,12/8/2026,nia@larkspur.test,\"INBOUND (Gmail m7, thread t-own): phone screen offered and booked for the same role\"\r\n";
        const string Other = "4301,Cole Reed,Larkspur Staffing,Email,12/7/2026,cole@larkspur.test,\"Resume submitted to the client for a Staff .NET role (thread t-other)\"\r\n";
        Assert.False(PoliteNoRules.LiveProcess(["Larkspur Staffing"], TrackerCsvText.Parse(Header + Own), Day, "t-own"));
        Assert.True(PoliteNoRules.LiveProcess(["Larkspur Staffing"], TrackerCsvText.Parse(Header + Own), Day, "t-next"));
        Assert.True(PoliteNoRules.LiveProcess(["Larkspur Staffing"], TrackerCsvText.Parse(Header + Own + Other), Day, "t-own"));
        Assert.True(PoliteNoRules.LiveProcess(["Larkspur Staffing"], TrackerCsvText.Parse(Header + Own), Day));
    }

    [Fact]
    public void The_decline_file_reads_each_new_class_with_its_own_fields()
    {
        var p = DeclineRequest.Read("{\"class\":\"P\",\"first_name\":\"Dale\",\"quote\":\"A free review.\",\"offer\":\"a financial advisor\",\"thread_url\":\"https://www.linkedin.com/messaging/thread/x/\"}");
        Assert.Equal((DeclineClass.Pitch, "a financial advisor", "https://www.linkedin.com/messaging/thread/x/"), (p!.Class, p.Offer, p.ThreadUrl));
        var h = DeclineRequest.Read("{\"class\":\"H\",\"first_name\":\"Kim\",\"quote\":\"3 days onsite.\",\"days\":3,\"place\":\"Denver\"}");
        Assert.Equal((DeclineClass.InPerson, 3, "Denver"), (h!.Class, h.Days, h.Place));
        Assert.Equal("4100", DeclineRequest.Read("{\"class\":\"R\",\"first_name\":\"Omar\",\"quote\":\"q\",\"channel\":\"email\",\"reason\":\"r\",\"earlier\":\"4100\"}")!.Earlier);
        Assert.Null(DeclineRequest.Read("{\"class\":\"P\",\"first_name\":\"Dale\",\"quote\":\"A free review.\"}"));
        Assert.Null(DeclineRequest.Read("{\"class\":\"R\",\"first_name\":\"Omar\",\"quote\":\"q\",\"channel\":\"email\",\"reason\":\"r\"}"));
    }

    private static Scratch Folder()
    {
        var scratch = new Scratch();
        scratch.Master(Tracker);
        scratch.Write(Blacklist.File, List);
        scratch.Write(DeclineInputs.Targeting, "Targets: .NET, C#, Azure, SQL Server, Architect, Engineering Manager, Director, VP and AI roles.");
        scratch.Write(DeclineInputs.Answers, "- Contract floor and the $100/hr W2 rate are unchanged.");
        scratch.Write(PoliteNoRules.Responders, "## Owed\n- Rae Friend, my old teammate, intro to her firm.\n");
        return scratch;
    }

    private static DeclineTarget LinkedIn(string id, string name, string text, DeclineRequest request) =>
        new(id, new ThreadReply($"t-{id}", "hit-reply@linkedin.com", "Re: Message", "", ""), name, text, request);

    [Fact]
    public async Task A_LinkedIn_no_is_queued_for_the_box_with_its_text_and_no_mail_is_sent()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var declines = new ReplyDeclines(scratch.Store, new Inbox(), on: true) { LinkedInOn = true, Mail = sender, SentBox = sender };
        var result = await declines.TryAsync(LinkedIn("m1", "Dale Penner, AAMS", PitchThread, Pitch()), Now, CancellationToken.None);

        Assert.Equal(DeclineOutcome.Queued, result.Outcome);
        Assert.Empty(sender.Sent);
        var line = Assert.Single(DeclineLedger.Read(scratch.Text(DeclineLedger.SentPath(Day))));
        Assert.Equal(("linkedin:dale penner", "P", DeclineLedger.Queued, ""), (line.Address, line.Class, line.Status, line.Code));
        Assert.Equal(DaleText + "\n", scratch.Text(DeclineLedger.LinkedInText(Day, "m1", on: true)));
        Assert.Equal(1, declines.Count);
        Assert.Equal(DeclineOutcome.Already, (await declines.TryAsync(LinkedIn("m1", "Dale Penner", PitchThread, Pitch()), Now, CancellationToken.None)).Outcome);
    }

    [Fact]
    public async Task In_shadow_a_LinkedIn_no_is_only_written_as_a_would_send()
    {
        using var scratch = Folder();
        var declines = new ReplyDeclines(scratch.Store, new Inbox(), on: true) { LinkedInOn = false };
        var result = await declines.TryAsync(LinkedIn("m1", "Omar Reyes", RepeatThread, Repeat()), Now, CancellationToken.None);

        Assert.Equal(DeclineOutcome.Would, result.Outcome);
        Assert.False(scratch.Has(DeclineLedger.SentPath(Day)));
        Assert.Equal(DeclineLedger.Would, Assert.Single(DeclineLedger.Read(scratch.Text(DeclineLedger.WouldPath(Day)))).Status);
        Assert.Equal(OmarText + "\n", scratch.Text(DeclineLedger.LinkedInText(Day, "m1", on: false)));
    }

    public static TheoryData<string, string, string> HeldCases => new()
    {
        { "an interview on the tracker", "Kai Ford", "a call, interview or submittal on the tracker" },
        { "a blacklisted sender", "Vic Example", "blacklisted" },
        { "a named referral or friend", "Rae Friend", "a named referral or a friend" },
    };

    [Theory]
    [MemberData(nameof(HeldCases))]
    public async Task Each_gate_holds_a_LinkedIn_no_with_its_reason_and_queues_nothing(string why, string name, string reason)
    {
        using var scratch = Folder();
        var declines = new ReplyDeclines(scratch.Store, new Inbox(), on: true) { LinkedInOn = true };
        string first = name.Split(' ')[0];
        var result = await declines.TryAsync(LinkedIn("m1", name, PitchThread, Pitch(first)), Now, CancellationToken.None);

        Assert.True(result.Outcome == DeclineOutcome.Held, why);
        Assert.Equal(reason, result.Reason);
        Assert.False(scratch.Has(DeclineLedger.SentPath(Day)));
    }

    [Fact]
    public async Task An_email_with_an_interview_on_the_tracker_is_held_too()
    {
        using var scratch = Folder();
        scratch.Master(Tracker + "4105,Pat Lane,Gridwise,Email,12/2/2026,pat@gridwise.test,\"phone screen held 12/4\"\r\n");
        var sender = new Sender();
        var request = Pitch("Pat") with { Quote = "We sell a cloud cost review for small teams." };
        var target = new DeclineTarget("m1", new ThreadReply("t1", "pat@gridwise.test", "Re: Cost review", "", ""), "Pat Lane", request.Quote, request);
        var result = await new ReplyDeclines(scratch.Store, new Inbox(), on: true) { Mail = sender, SentBox = sender }.TryAsync(target, Now, CancellationToken.None);

        Assert.Equal("a call, interview or submittal on the tracker", result.Reason);
        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task The_sixth_no_of_a_Central_day_across_email_and_LinkedIn_is_held_and_a_person_gets_one_no_ever()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var declines = new ReplyDeclines(scratch.Store, new Inbox(), on: true) { LinkedInOn = true, Mail = sender, SentBox = sender };
        for (int n = 1; n <= 5; n++)
        {
            string text = $"We sell cloud cost reviews, offer number {n}.";
            var request = Pitch("Pat") with { Quote = text, Offer = "a cloud cost review" };
            var sent = await declines.TryAsync(new DeclineTarget($"e{n}", new ThreadReply($"t{n}", $"pat{n}@firm{n}.test", "Re: Review", "", ""), "Pat Lane", text, request), Now, CancellationToken.None);
            Assert.Equal(DeclineOutcome.Sent, sent.Outcome);
        }
        var sixth = await declines.TryAsync(LinkedIn("m6", "Dale Penner", PitchThread, Pitch()), Now, CancellationToken.None);
        var nextDay = await declines.TryAsync(LinkedIn("m7", "Dale Penner", PitchThread, Pitch()), Now.AddDays(1), CancellationToken.None);
        var again = await declines.TryAsync(LinkedIn("m8", "Dale Penner", PitchThread, Pitch()), Now.AddDays(2), CancellationToken.None);

        Assert.Equal("the day's 5 are gone", sixth.Reason);
        Assert.Equal(DeclineOutcome.Queued, nextDay.Outcome);
        Assert.Equal("a decline went to this address before", again.Reason);
        Assert.Equal(5, sender.Sent.Count);
        Assert.StartsWith("Pat,\n\nThanks for connecting and for reaching out. I am not looking for a cloud cost review right now", sender.Sent[0].Text, StringComparison.Ordinal);
        string row = File.ReadAllText(Directory.GetFiles(Path.Combine(scratch.Root, "inbox", "tracker-inbox"))[0]);
        Assert.Contains("POLITENO-v1 (P, PITCH)", row, StringComparison.Ordinal);
    }

    [Fact]
    public void The_card_s_tally_counts_the_box_s_LinkedIn_sends_beside_the_email_ones()
    {
        string ledger = "2026-12-10T15:00:00.0000000+00:00\te1\tt1\tpat@gridwise.test\tPat Lane\tGridwise\tA\tsent\tg1\tabc123\n"
            + "2026-12-10T15:10:00.0000000+00:00\tm1\tt-m1\tlinkedin:dale penner\tDale Penner\tWealthco\tP\tqueued\t\t\n"
            + "2026-12-10T15:20:00.0000000+00:00\tm1\tt-m1\tlinkedin:dale penner\tDale Penner\tWealthco\tP\tsent\tlinkedin\t\n";
        Assert.Equal("Polite nos sent (2): Pat Lane, Gridwise; Dale Penner, Wealthco", TodayDeclines.Line(ledger));
    }

    [Fact]
    public async Task A_connection_s_message_notice_becomes_a_decline_only_LinkedIn_item_and_is_queued_once_its_file_checks()
    {
        using var scratch = Folder();
        var notice = new Mail("m9", "t9", "\"Dale Penner, AAMS via LinkedIn\" <messaging-digest-noreply@linkedin.com>", "Dale just messaged you", Now.AddMinutes(-4), "1 new message awaits your response");
        var declines = new ReplyDeclines(scratch.Store, new Inbox(notice), on: true) { LinkedInOn = true };
        var pass = new ReplyDrafts(scratch.Store, new Inbox(notice), new Drafts(), new Fixed(Now)) { Declines = declines };
        var first = await pass.RunAsync(CancellationToken.None);

        Assert.Equal(1, first.Queued);
        string item = scratch.Text(ReplyDraft.ReadyPath("m9"));
        Assert.Contains("Holds: chrome, linkedin", item, StringComparison.Ordinal);
        Assert.Contains(ReplyDraft.DeclineStep, item, StringComparison.Ordinal);
        Assert.Contains("no reply: not a decided no", item, StringComparison.Ordinal);
        Assert.Contains("thread_url", item, StringComparison.Ordinal);
        Assert.DoesNotContain("Class A, OFF-TARGET", item, StringComparison.Ordinal);
        Assert.DoesNotContain("check_draft.py", item, StringComparison.Ordinal);
        Assert.Contains("name=Dale Penner, AAMS\n", scratch.Text(ReplyDraft.Marker("m9")), StringComparison.Ordinal);

        scratch.Write($"{ReplyDraft.ThreadTexts}/t9.txt", PitchThread);
        scratch.Write(DeclineRequest.Path("m9"), "{\"class\":\"P\",\"first_name\":\"Dale\",\"quote\":\"I would love to offer you a free financial plan review this month.\",\"offer\":\"a financial advisor\",\"thread_url\":\"https://www.linkedin.com/messaging/thread/x/\"}");
        await new ReplyDrafts(scratch.Store, new Inbox(notice), new Drafts(), new Fixed(Now.AddMinutes(5))) { Declines = new ReplyDeclines(scratch.Store, new Inbox(notice), on: true) { LinkedInOn = true } }.RunAsync(CancellationToken.None);

        Assert.StartsWith("declined POLITENO-v1 (P) queued for LinkedIn", scratch.Text(ReplyDraft.PlacedPath("m9")), StringComparison.Ordinal);
        Assert.Equal(DaleText + "\n", scratch.Text(DeclineLedger.LinkedInText(Day, "m9", on: true)));
    }

    [Fact]
    public async Task A_notice_is_decline_only_even_when_a_tracker_row_holds_the_notice_address()
    {
        using var scratch = Folder();
        scratch.Master(Tracker + "4106,Eve Notice,Elsewhere,LinkedIn,11/16/2026,messaging-digest-noreply@linkedin.com notice,INBOUND\r\n");
        var notice = new Mail("m9", "t9", "\"Dale Penner via LinkedIn\" <messaging-digest-noreply@linkedin.com>", "Dale just messaged you", Now.AddMinutes(-4), "1 new message");
        await new ReplyDrafts(scratch.Store, new Inbox(notice), new Drafts(), new Fixed(Now)) { Declines = new ReplyDeclines(scratch.Store, new Inbox(notice), on: true) { LinkedInOn = true } }.RunAsync(CancellationToken.None);

        string item = scratch.Text(ReplyDraft.ReadyPath("m9"));
        Assert.Contains("no reply: not a decided no", item, StringComparison.Ordinal);
        Assert.DoesNotContain("check_draft.py", item, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_the_decided_nos_a_notice_is_dropped_as_before()
    {
        using var scratch = Folder();
        var notice = new Mail("m9", "t9", "\"Dale Penner via LinkedIn\" <messaging-digest-noreply@linkedin.com>", "Dale just messaged you", Now.AddMinutes(-4), "1 new message");
        var pass = await new ReplyDrafts(scratch.Store, new Inbox(notice), new Drafts(), new Fixed(Now)).RunAsync(CancellationToken.None);

        Assert.Equal(0, pass.Queued);
        Assert.Null(ReplyDraft.NoticeName("hit-reply@linkedin.com", "Dale Penner"));
        Assert.Equal("Dale Penner", ReplyDraft.NoticeName("messaging-digest-noreply@linkedin.com", "Dale Penner via LinkedIn"));
    }

    [Fact]
    public void The_health_route_lists_LINKEDIN_DECLINE_shadow_until_it_says_on()
    {
        string? before = Environment.GetEnvironmentVariable(DeclineLedger.LinkedInSetting);
        try
        {
            Environment.SetEnvironmentVariable(DeclineLedger.LinkedInSetting, null);
            Assert.Equal("shadow", MergerWatch.Switches()["LINKEDIN_DECLINE"]);
            Environment.SetEnvironmentVariable(DeclineLedger.LinkedInSetting, "on");
            Assert.Equal("on", MergerWatch.Switches()["LINKEDIN_DECLINE"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DeclineLedger.LinkedInSetting, before);
        }
    }

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed record Mail(string Id, string Thread, string From, string Subject, DateTimeOffset At, string Text);

    private sealed class Sender : IMailSender, ISentReader
    {
        public List<OutgoingMail> Sent { get; } = [];

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            Sent.Add(mail);
            return Task.FromResult(new SentMail($"g{Sent.Count}", mail.ThreadId ?? "", null));
        }

        public string? HeldReason(OutgoingMail mail) => null;

        public Task<bool> InSentAsync(string messageId, CancellationToken ct) => Task.FromResult(true);
    }

    private sealed class Inbox(params Mail[] mails) : IInboxReader
    {
        public Task<IReadOnlyList<string>> FindAsync(MailSearch search, int max, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([.. mails.Select(m => m.Id)]);

        public Task<IReadOnlyList<(string Id, string? ThreadId)>> FindInThreadsAsync(MailSearch search, int max, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<(string Id, string? ThreadId)>>([.. mails.Select(m => (m.Id, (string?)m.Thread))]);

        public Task<InboxMessage> ReadAsync(string id, CancellationToken ct)
        {
            var mail = mails.Single(m => m.Id == id);
            return Task.FromResult(new InboxMessage(mail.Id, mail.Thread, mail.From, mail.Subject, mail.At, mail.Text));
        }

        public Task<IReadOnlyList<string>> ThreadSendersAsync(string threadId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([.. mails.Where(m => m.Thread == threadId).Select(m => m.From)]);
    }

    private sealed class Drafts : IReplyDraftWriter
    {
        public List<string> Made { get; } = [];

        public Task<string> CreateDraftAsync(ThreadReply reply, ReplyMail mail, CancellationToken ct)
        {
            Made.Add(reply.Thread);
            return Task.FromResult($"r-{Made.Count}");
        }
    }
}
