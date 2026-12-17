using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// LOWBALL-v1, the below-range reply (class B) on a throwaway folder and fakes (RULE 79): stated pay whose top is under his
/// ask goes out by itself on both channels, door open, in a thread he has written in too; a top at or above the ask never
/// does; an interview at the company in 60 days holds it for his send; the same figure in the same thread gets nothing and
/// a new, higher one under the ask gets one more; the ninth of a Central day is held; every text passes its check (no
/// dash, no number of his, no "pass", one question, the portfolio line and the link). People, companies and addresses are
/// invented.
/// </summary>
public sealed class LowballTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 16, 21, 0, 0, TimeSpan.Zero);

    private static readonly DateOnly Day = new(2026, 12, 16);

    private const string Numbers = "| Name | Value |\n|---|---|\n| ASK | 180000 | Said out loud. |\n| FLOOR | 170000 | Never said. |\n| ASK_HOURLY | 100 | A contract reply states $100 an hour. |\n";

    private const string Tracker = "5100,Jo Brightwater,Northgate Talent,LinkedIn,12/16/2026,,\"Steve asked the range 7:30 AM\"\r\n"
        + "5101,Ravi Moss,Corvane Group,Email,12/15/2026,ravi.moss@corvane.test,INBOUND Senior Software Engineer\r\n"
        + "5102,Tess Quill,Harborline,Email,11/26/2026,tess@harborline.test,\"INBOUND, interview booked 11/30 with the hiring manager\"\r\n";

    private static string Bold => Lowball.Bold(Lowball.Heading);

    private static Scratch Folder()
    {
        var scratch = new Scratch();
        scratch.Master(Tracker);
        scratch.Write(Blacklist.File, "| Added | Person | Address | Company | Steve's words | Why |\n|---|---|---|---|---|---|\n");
        scratch.Write(DeclineInputs.Targeting, "Targets: .NET, C#, Azure, SQL Server, Architect, Engineering Manager, Director, VP and AI roles.");
        scratch.Write(DeclineInputs.Answers, "- Contract floor and the $100/hr W2 rate are unchanged.");
        scratch.Write(PayAsk.File, Numbers);
        scratch.Write(PoliteNoRules.Responders, "## Owed\n- Rae Friend, my old teammate.\n");
        return scratch;
    }

    private static DeclineRequest Jo() =>
        new(DeclineClass.Rate, "Software Engineer", "Jo", "The contract pays $60/hour, with two days a month on site in Millbrook.")
        {
            Figure = "$60/hour", Onsite = "The contract pays $60/hour, with two days a month on site in Millbrook.", SteveWrote = true,
            ThreadUrl = "https://www.linkedin.com/messaging/thread/x/",
        };

    private static DeclineRequest Ravi(string figure = "$130K-$160K", string quote = "The client has budgeted $130K-$160K for this one.") =>
        new(DeclineClass.Rate, "Senior Software Engineer", "Ravi", quote) { Figure = figure };

    private static DeclineTarget LinkedIn(string id, string name, string text, DeclineRequest request) =>
        new(id, new ThreadReply($"t-{id}", "hit-reply@linkedin.com", "Re: Message", "", ""), name, text, request);

    private static DeclineTarget Email(string id, string thread, string address, string name, string text, DeclineRequest request) =>
        new(id, new ThreadReply(thread, address, "Re: Senior Software Engineer", "<m@x>", "<m@x>"), name, text, request);

    private static ReplyDeclines Declines(Scratch scratch, Sender sender, Inbox inbox) =>
        new(scratch.Store, inbox, on: true) { LinkedInOn = true, LowballOn = true, Mail = sender, SentBox = sender };

    [Fact]
    public async Task Jamies_case_a_LinkedIn_rate_with_days_on_site_after_Steve_wrote_is_queued_with_the_flexibility_line()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var result = await Declines(scratch, sender, new Inbox()).TryAsync(LinkedIn("m1", "Jo Brightwater", Jo().Quote, Jo()), Now, CancellationToken.None);

        Assert.Equal(DeclineOutcome.Queued, result.Outcome);
        var line = Assert.Single(DeclineLedger.Read(scratch.Text(DeclineLedger.SentPath(Day))));
        Assert.Equal(("B", DeclineLedger.Queued, "$60/hour", 6), (line.Class, line.Status, line.Figure, line.Code.Length));
        string text = scratch.Text(DeclineLedger.LinkedInText(Day, "m1", on: true));
        Assert.Equal($"Jo,\n\nThank you for getting the details so quickly.\n\nThe $60/hour sits below my range.\nHow much flexibility is there to make this one fully remote?\n\nI am targeting remote Staff and Lead roles, and I am also open to engineering management.\n\n{Bold}\nhttps://theyard.stevenstout.biz/?view=review&r={line.Code}\n\nHave a wonderful week,\nSteve\n", text);
        Assert.DoesNotContain(Lowball.KeepInMind, text, StringComparison.Ordinal);
        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task Akkodis_case_an_email_range_after_Steve_asked_is_sent_and_read_back()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var steve = new Mail("s1", "t1", HumanMail.Steve, "Re: Senior Software Engineer", Now.AddHours(-5), "What is the range?");
        var result = await Declines(scratch, sender, new Inbox(steve)).TryAsync(Email("e1", "t1", "ravi.moss@corvane.test", "Ravi Moss", Ravi().Quote, Ravi()), Now, CancellationToken.None);

        Assert.Equal(DeclineOutcome.Sent, result.Outcome);
        var mail = Assert.Single(sender.Sent);
        string code = DeclineLedger.Read(scratch.Text(DeclineLedger.SentPath(Day)))[^1].Code;
        Assert.Equal($"Ravi,\n\nGood afternoon!\n\nThank you for getting the range and for being straight with me. $130K-$160K sits below my range.\n\n{Lowball.KeepWorking} {Lowball.RemoteTargets}\n\n{Lowball.NextOne}\n\nMy portfolio and resume are here.\nhttps://theyard.stevenstout.biz/?view=review&r={code}\n\nHave a wonderful week,\nSteve", mail.Text);
        Assert.Contains("<div><b>My portfolio and resume are here.</b></div>", mail.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("google.com/url", mail.Html, StringComparison.Ordinal);
        Assert.Equal("t1", mail.ThreadId);
        string row = File.ReadAllText(Directory.GetFiles(Path.Combine(scratch.Root, "inbox", "tracker-inbox"))[0]);
        Assert.Contains("below-range reply LOWBALL-v2", row, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_first_touch_at_170K_is_below_range_and_thanks_them_for_the_role()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var request = Ravi("$170K", "This Senior Software Engineer role pays $170K base.");
        Assert.Null(LowballRules.Below(request, request.Quote, PayAsk.Read(Numbers)));
        var result = await Declines(scratch, sender, new Inbox()).TryAsync(Email("e1", "t1", "ravi.moss@corvane.test", "Ravi Moss", request.Quote, request), Now, CancellationToken.None);

        Assert.Equal(DeclineOutcome.Sent, result.Outcome);
        Assert.StartsWith("Ravi,\n\nGood afternoon!\n\nThank you for thinking of me for the Senior Software Engineer role. $170K sits below my range.", sender.Sent[0].Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("The hiring manager is firm on 180K plus a 5% bonus.", "180K")]
    [InlineData("Base is $185,000 a year.", "$185,000")]
    [InlineData("The contract pays $100/hr on W2.", "$100/hr")]
    public void A_stated_top_at_or_above_the_ask_is_never_a_below_range_reply(string quote, string figure)
    {
        var request = Ravi(figure, quote);
        Assert.Equal("class B: the stated pay is not under the ask", LowballRules.Below(request, quote, PayAsk.Read(Numbers)));
        Assert.False(LowballRules.BelowAsk(quote, PayAsk.Read(Numbers)));
    }

    [Fact]
    public async Task Kegans_case_reaches_his_card_as_a_held_no_and_nothing_is_sent()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var request = Ravi("180K", "The hiring manager is firm on 180K plus a 5% bonus.");
        var result = await Declines(scratch, sender, new Inbox()).TryAsync(Email("e1", "t1", "ravi.moss@corvane.test", "Ravi Moss", request.Quote, request), Now, CancellationToken.None);

        Assert.Equal(DeclineOutcome.Held, result.Outcome);
        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task An_interview_at_the_company_twenty_days_ago_holds_it_for_his_send()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var request = new DeclineRequest(DeclineClass.Rate, "Staff Engineer", "Tess", "It pays $150K base.") { Figure = "$150K" };
        var result = await Declines(scratch, sender, new Inbox()).TryAsync(Email("e1", "t1", "tess.other@harborline.test", "Tess Other", request.Quote, request), Now, CancellationToken.None);

        Assert.Equal((DeclineOutcome.Held, "a live process at the company in 60 days"), (result.Outcome, result.Reason));
        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task The_same_figure_again_in_the_same_thread_or_to_the_same_person_on_LinkedIn_gets_nothing_and_a_higher_one_gets_one_more()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var declines = Declines(scratch, sender, new Inbox());
        Assert.Equal(DeclineOutcome.Sent, (await declines.TryAsync(Email("e1", "t1", "ravi.moss@corvane.test", "Ravi Moss", Ravi().Quote, Ravi()), Now, CancellationToken.None)).Outcome);
        var again = await declines.TryAsync(Email("e2", "t1", "ravi.moss@corvane.test", "Ravi Moss", Ravi().Quote, Ravi()), Now.AddHours(1), CancellationToken.None);
        var higher = Ravi("$165K", "We could stretch to $165K.");
        var more = await declines.TryAsync(Email("e3", "t1", "ravi.moss@corvane.test", "Ravi Moss", higher.Quote, higher), Now.AddHours(2), CancellationToken.None);

        var inMail = await declines.TryAsync(LinkedIn("m4", "Ravi Moss", Ravi().Quote, Ravi()), Now.AddHours(3), CancellationToken.None);

        Assert.Equal((DeclineOutcome.Quiet, DeclineGates.SameFigure), (again.Outcome, again.Reason));
        Assert.Equal(DeclineOutcome.Sent, more.Outcome);
        Assert.Equal((DeclineOutcome.Quiet, DeclineGates.SameFigure), (inMail.Outcome, inMail.Reason));
        Assert.Equal(2, sender.Sent.Count);
    }

    [Fact]
    public async Task The_ninth_below_range_reply_of_a_Central_day_is_held()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var declines = Declines(scratch, sender, new Inbox());
        for (int n = 1; n <= 9; n++)
        {
            var request = Ravi("$140K", "The role pays $140K.");
            var result = await declines.TryAsync(Email($"e{n}", $"t{n}", $"ravi{n}@firm{n}.test", $"Ravi Moss {n}", request.Quote, request), Now, CancellationToken.None);
            Assert.Equal(n <= 8 ? "read back in Sent" : "the day's 8 below-range replies are gone", result.Reason);
        }
    }

    public static TheoryData<DeclineRequest, bool> Texts => new()
    {
        { Jo(), true },
        { Jo() with { Onsite = "", SteveWrote = false }, false },
        { Ravi(), true },
        { Ravi("$60 to $62/hr", "It is an 8 month contract at $60 to $62/hr."), false },
    };

    [Theory]
    [MemberData(nameof(Texts))]
    public void Every_rendered_text_has_no_dash_no_number_of_his_no_pass_one_question_and_the_portfolio_link(DeclineRequest request, bool steve)
    {
        foreach (string text in new[] { Lowball.LinkedIn(request, steve, "abc123"), Lowball.Email(request, steve, "Hi", "abc123", Now).Text })
        {
            Assert.Empty(Lowball.Check(text, request, "abc123"));
            Assert.DoesNotContain('\u2014', text);
            Assert.DoesNotContain("pass", text, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(1, text.Replace("https://theyard.stevenstout.biz/?view=review&r=abc123", "", StringComparison.Ordinal).Count(c => c == '?'));
            Assert.Contains("https://theyard.stevenstout.biz/?view=review&r=abc123", text, StringComparison.Ordinal);
            Assert.True(text.Contains(Bold, StringComparison.Ordinal) || text.Contains(Lowball.Heading, StringComparison.Ordinal));
            Assert.DoesNotContain("180", text, StringComparison.Ordinal);
            Assert.DoesNotContain("$100", text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_check_refuses_a_number_of_his_a_pass_a_second_question_and_a_missing_link()
    {
        string good = Lowball.LinkedIn(Ravi(), false, "abc123");
        Assert.Contains("number", Lowball.Check(good.Replace("my range.", "my range of $180,000.", StringComparison.Ordinal), Ravi(), "abc123"));
        Assert.Contains("pass", Lowball.Check(good.Replace("my range.", "my range, so I will pass.", StringComparison.Ordinal), Ravi(), "abc123"));
        Assert.Contains("question", Lowball.Check(good.Replace("my range.", "my range?", StringComparison.Ordinal), Ravi(), "abc123"));
        Assert.Contains("links", Lowball.Check(good, Ravi(), "zzz999"));
        Assert.Contains("dash", Lowball.Check(good.Replace("Staff and Lead", "Staff \u2014 Lead", StringComparison.Ordinal), Ravi(), "abc123"));
    }

    [Fact]
    public void The_figure_is_parsed_by_code_in_the_shapes_senders_write()
    {
        Assert.Equal((60, true), LowballRules.Top("$60/hour"));
        Assert.Equal((62, true), LowballRules.Top("$60 to $62", "an 8 month contract at $60 to $62 per hour"));
        Assert.Equal((160_000, false), LowballRules.Top("$130K-$160K"));
        Assert.Equal((165_000, false), LowballRules.Top("165K"));
        Assert.Equal((160_000, false), LowballRules.Top("$130,000 to $160,000"));
        Assert.Null(LowballRules.Top("two days a month"));
        Assert.Equal("class B: the figure is not in the quote as written", LowballRules.Below(Ravi("$130,000 to $160,000"), Ravi().Quote, PayAsk.Read(Numbers)));
        Assert.True(LowballRules.BelowAsk("Dot Net Developer, 8 month remote contract, $60 to $62/hr.", PayAsk.Read(Numbers)));
        Assert.False(LowballRules.BelowAsk("Lunch on 12/18 at 2?", PayAsk.Read(Numbers)));
    }

    [Fact]
    public void The_ask_is_read_from_FIT_NUMBERS_with_its_hourly_row()
    {
        Assert.Equal(new PayAsk(180_000, 100), PayAsk.Read(Numbers));
        Assert.Equal(new PayAsk(180_000, 95), PayAsk.Read("ASK_HOURLY: 95\n| ASK | 180000 |"));
        Assert.Equal(new PayAsk(Domain.Shared.Pay.PayFloor.Pass, 90), PayAsk.Read("", 90));
    }

    [Fact]
    public void The_decline_file_reads_the_figure_the_onsite_sentence_and_steve_wrote()
    {
        var r = DeclineRequest.Read("{\"class\":\"B\",\"role\":\"Software Engineer\",\"first_name\":\"Jo\",\"quote\":\"q $60/hour\",\"figure\":\"$60/hour\",\"onsite\":\"two days a month on site\",\"steve_wrote\":true}");
        Assert.Equal(("$60/hour", "two days a month on site", true), (r!.Figure, r.Onsite, r.SteveWrote));
        Assert.Null(DeclineRequest.Read("{\"class\":\"B\",\"role\":\"Software Engineer\",\"first_name\":\"Jo\",\"quote\":\"q $60/hour\"}"));
    }

    [Fact]
    public void The_card_s_tally_names_below_range_replies_on_their_own_line()
    {
        string ledger = "2026-12-16T15:00:00.0000000+00:00\te1\tt1\travi@corvane.test\tRavi Moss\tCorvane Group\tB\tsent\tg1\tabc123\t$130K-$160K\n"
            + "2026-12-16T15:10:00.0000000+00:00\tm1\tt-m1\tlinkedin:dale penner\tDale Penner\tWealthco\tP\tsent\tlinkedin\t\n";
        Assert.Equal("Below-range replies sent (1): Ravi Moss, Corvane Group\nPolite nos sent (1): Dale Penner, Wealthco", TodayDeclines.Line(ledger));
    }

    [Fact]
    public void A_closed_item_is_not_open_to_a_second_message()
    {
        var names = new HashSet<string>(StringComparer.Ordinal) { "1a00000000000001.md", "20261216-173200Z-1a00000000000001-DONE.md" };
        Assert.True(OpenReplies.Closed("1a00000000000001", names));
        names.Add("1a00000000000001.decline.held");
        Assert.False(OpenReplies.Closed("1a00000000000001", names));
        Assert.False(OpenReplies.Closed("1a00000000000002", names));
    }

    [Fact]
    public async Task A_second_LinkedIn_message_after_the_first_item_closed_gets_its_own_item()
    {
        using var scratch = Folder();
        var first = new Mail("1a00000000000001", "t1", "\"Jo Brightwater via LinkedIn\" <messaging-digest-noreply@linkedin.com>", "Jo just messaged you", Now.AddHours(-4), "1 new message");
        var declines = Declines(scratch, new Sender(), new Inbox(first));
        await new ReplyDrafts(scratch.Store, new Inbox(first), new Drafts(), new Fixed(Now.AddHours(-4))) { Declines = declines }.RunAsync(CancellationToken.None);
        scratch.Write($"{ReplyDraft.Folder}/20261216-173200Z-1a00000000000001-DONE.md", "no reply: not a decided no");

        var second = new Mail("1a00000000000002", "t2", "\"Jo Brightwater via LinkedIn\" <messaging-digest-noreply@linkedin.com>", "Jo just messaged you", Now.AddMinutes(-3), "1 new message");
        var pass = await new ReplyDrafts(scratch.Store, new Inbox(first, second), new Drafts(), new Fixed(Now)) { Declines = Declines(scratch, new Sender(), new Inbox(first, second)) }.RunAsync(CancellationToken.None);

        Assert.Equal(1, pass.Queued);
        Assert.True(scratch.Has(ReplyDraft.ReadyPath("1a00000000000002")));
    }

    [Fact]
    public async Task An_unknown_sender_s_mail_stating_pay_under_the_ask_becomes_a_decline_only_item()
    {
        using var scratch = Folder();
        var mail = new Mail("1a00000000000003", "t3", "\"Sam Ortiz\" <sam@pinefield.test>", "Dot Net Developer, 8 month contract, Remote", Now.AddMinutes(-3), "Hi Steve, a Dot Net Developer contract, remote, $60 to $62/hr. Interested?");
        var pass = await new ReplyDrafts(scratch.Store, new Inbox(mail), new Drafts(), new Fixed(Now)) { Declines = Declines(scratch, new Sender(), new Inbox(mail)) }.RunAsync(CancellationToken.None);

        Assert.Equal(1, pass.Queued);
        string item = scratch.Text(ReplyDraft.ReadyPath("1a00000000000003"));
        Assert.Contains("no reply: not a decided no", item, StringComparison.Ordinal);
        Assert.Contains("class B does not", item, StringComparison.Ordinal);
        Assert.Contains(ReplyDraft.LowballFirst, item, StringComparison.Ordinal);
        Assert.Contains("$180,000 base (ASK) or $100 an hour", item, StringComparison.Ordinal);
        Assert.DoesNotContain("check_draft.py", item, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unknown_sender_s_mail_with_no_pay_is_still_skipped()
    {
        using var scratch = Folder();
        var mail = new Mail("1a00000000000004", "t4", "\"Sam Ortiz\" <sam@pinefield.test>", "Lunch", Now.AddMinutes(-3), "Lunch on 12/18?");
        var pass = await new ReplyDrafts(scratch.Store, new Inbox(mail), new Drafts(), new Fixed(Now)) { Declines = Declines(scratch, new Sender(), new Inbox(mail)) }.RunAsync(CancellationToken.None);

        Assert.Equal(0, pass.Queued);
    }

    [Fact]
    public async Task In_shadow_a_below_range_reply_is_only_written_as_a_would_send()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var declines = new ReplyDeclines(scratch.Store, new Inbox(), on: true) { LinkedInOn = true, LowballOn = false, Mail = sender, SentBox = sender };
        var result = await declines.TryAsync(Email("e1", "t1", "ravi.moss@corvane.test", "Ravi Moss", Ravi().Quote, Ravi()), Now, CancellationToken.None);

        Assert.Equal(DeclineOutcome.Would, result.Outcome);
        Assert.Empty(sender.Sent);
        Assert.Equal("$130K-$160K", Assert.Single(DeclineLedger.Read(scratch.Text(DeclineLedger.WouldPath(Day)))).Figure);
    }

    [Fact]
    public void The_health_route_lists_LOWBALL_REPLY_shadow_until_it_says_on()
    {
        string? before = Environment.GetEnvironmentVariable(ReplyDeclines.LowballSetting);
        try
        {
            Environment.SetEnvironmentVariable(ReplyDeclines.LowballSetting, null);
            Assert.Equal("shadow", MergerWatch.Switches()["LOWBALL_REPLY"]);
            Environment.SetEnvironmentVariable(ReplyDeclines.LowballSetting, "on");
            Assert.Equal("on", MergerWatch.Switches()["LOWBALL_REPLY"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(ReplyDeclines.LowballSetting, before);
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
