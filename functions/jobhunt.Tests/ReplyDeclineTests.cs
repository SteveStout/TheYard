using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The decided nos inside the reply pass, on a throwaway folder, a fake inbox and a fake sender (RULE 79): each class in
/// shadow yields one would-decline and the draft as today, and never reaches the mail port; on sends A and B into the
/// thread, reads them back and records them, and a held one becomes a draft item; RED comes from the screen; each
/// never-case is held and drafted; the retry, the cap and the card line. People, companies and addresses are invented.
/// </summary>
public sealed class ReplyDeclineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 16, 0, 0, TimeSpan.Zero);

    private const string Steve = "Steve Stout <stevenstout11@gmail.com>";

    private const string Tracker = "3701,Pat Lane,Gridwise,Email,12/1/2026,pat@gridwise.test,INBOUND\r\n"
        + "3702,Kai Ford,Ledgerline,Email,12/1/2026,kai@ledgerline.test,\"INBOUND, phone screen booked 12/3\"\r\n"
        + "3703,Rae Blast,Hurdle Works,Email,11/15/2026,rae@hurdleworks.test,\"INBOUND. RED FLAG: RED, 6 flags\"\r\n"
        + "3704,Vic Example,Quarry Hire,Email,11/28/2026,vic@quarryhire.test,INBOUND\r\n"
        + "3705,Lou Park,Northgate,Email,12/1/2026,lou@northgate.test,INBOUND\r\n";

    private const string List = "| Added | Person | Address | Company | Steve's words | Why |\n|---|---|---|---|---|---|\n| 2026-09-29 15:11 CDT | Vic Example | vic@quarryhire.test | Quarry Hire LLC | \"x\" | y |\n";

    private const string RustText = "Hi Pat here.\nWe have a 6 month contract for a Senior Rust Engineer to build GPU kernels.\nAre you open to it?";

    private const string RateText = "Hello,\nThe Java Developer contract pays $65 an hour c2c.\nLet me know.";

    private static Mail Rust => new("m1", "t1", "Pat Lane <pat@gridwise.test>", "Rust contract", Now.AddMinutes(-4), RustText);

    private static Mail Rate => new("m2", "t2", "Lou Park <lou@northgate.test>", "Java Developer contract", Now.AddMinutes(-4), RateText);

    private const string ADecline = "{\"class\":\"A\",\"role\":\"Senior Rust Engineer\",\"first_name\":\"Pat\",\"quote\":\"We have a 6 month contract for a Senior Rust Engineer to build GPU kernels.\"}";

    private const string BDecline = "{\"class\":\"B\",\"role\":\"Java Developer\",\"first_name\":\"Lou\",\"quote\":\"The Java Developer contract pays $65 an hour c2c.\",\"figure\":\"$65 an hour\"}";

    private const string Draft = "OBJECTIVE: a reply\nPat,\n\nThank you for reaching out.\n\nThanks,\nSteve\n";

    private static Scratch Folder()
    {
        var scratch = new Scratch();
        scratch.Master(Tracker);
        scratch.Write(Blacklist.File, List);
        scratch.Write(DeclineInputs.Targeting, "Targets: .NET, C#, Azure, SQL Server, Architect, Engineering Manager, Director, VP and AI roles.");
        scratch.Write(DeclineInputs.Answers, "- Contract floor and the $100/hr W2 rate are unchanged.");
        return scratch;
    }

    private static ReplyDrafts Pass(Scratch scratch, Mail[] mails, bool on, Sender sender, bool screenOn = false, DateTimeOffset? at = null, Drafts? drafts = null) =>
        new(scratch.Store, new Inbox(mails), drafts ?? new Drafts(), new Fixed(at ?? Now))
        {
            ScreenOn = screenOn,
            Archive = new Archive(),
            Declines = new ReplyDeclines(scratch.Store, new Inbox(mails), on) { Mail = sender, SentBox = sender },
        };

    /// <summary>The first pass queues the item; the item's work is written by hand; the second pass places or sends.</summary>
    private static async Task<(ReplyDraftPass First, ReplyDraftPass Second)> TwoPassesAsync(Scratch scratch, Mail mail, string decline, bool on, Sender sender, Drafts drafts, bool draft = true)
    {
        var first = await Pass(scratch, [mail], on, sender, drafts: drafts).RunAsync(CancellationToken.None);
        scratch.Write(DeclineRequest.Path(mail.Id), decline);
        if (draft)
        {
            scratch.Write(ReplyDraft.DraftPath(mail.Id), Draft);
        }
        var second = await Pass(scratch, [mail], on, sender, at: Now.AddMinutes(5), drafts: drafts).RunAsync(CancellationToken.None);
        return (first, second);
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    public async Task In_shadow_a_decided_no_yields_one_would_decline_and_the_draft_and_never_reaches_the_mail_port(string kind)
    {
        using var scratch = Folder();
        var sender = new Sender();
        var drafts = new Drafts();
        var mail = kind == "A" ? Rust : Rate;
        var (first, second) = await TwoPassesAsync(scratch, mail, kind == "A" ? ADecline : BDecline, on: false, sender, drafts);

        Assert.Equal(1, first.Queued);
        Assert.Contains(ReplyDraft.DeclineStep, scratch.Text(ReplyDraft.ReadyPath(mail.Id)), StringComparison.Ordinal);
        Assert.Contains("REPLY_DECLINE is shadow", scratch.Text(ReplyDraft.ReadyPath(mail.Id)), StringComparison.Ordinal);
        string html = scratch.Text(DeclineLedger.WouldHtml(new DateOnly(2026, 12, 8), mail.Id));
        Assert.Contains(kind == "A" ? DeclineTemplate.OffTargetLine : Lowball.FigureLine("$65 an hour"), html, StringComparison.Ordinal);
        Assert.Single(DeclineLedger.Read(scratch.Text(DeclineLedger.WouldPath(new DateOnly(2026, 12, 8)))));
        Assert.Single(drafts.Made);
        Assert.Equal(1, second.Declined);
        Assert.Empty(sender.Sent);
        Assert.False(scratch.Has(DeclineLedger.SentPath(new DateOnly(2026, 12, 8))));
    }

    [Fact]
    public async Task In_shadow_a_RED_sender_the_screen_holds_yields_one_would_decline_with_no_question_and_no_send()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var red = new Mail("m3", "t3", "Rae Blast <rae@hurdleworks.test>", "Senior Java Developer", Now.AddMinutes(-4), "We are hiring.");
        var pass = await Pass(scratch, [red], on: false, sender, screenOn: true).RunAsync(CancellationToken.None);

        string html = scratch.Text(DeclineLedger.WouldHtml(new DateOnly(2026, 12, 8), "m3"));
        Assert.Contains(DeclineTemplate.RedLine, html, StringComparison.Ordinal);
        Assert.DoesNotContain("?</div>", html, StringComparison.Ordinal);
        Assert.DoesNotContain(DeclineTemplate.IntroAsk, html, StringComparison.Ordinal);
        Assert.Equal((0, 1, 1), (pass.Queued, pass.Screened, pass.Declined));
        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task A_blacklisted_sender_is_never_a_RED_decline()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var black = new Mail("m4", "t4", "Vic Example <vic@quarryhire.test>", "Senior Java Developer", Now.AddMinutes(-4), "Call me");
        var pass = await Pass(scratch, [black], on: true, sender, screenOn: true).RunAsync(CancellationToken.None);

        Assert.Equal((1, 0), (pass.Screened, pass.Declined));
        Assert.Empty(sender.Sent);
        Assert.False(scratch.Has(DeclineRequest.Path("m4")));
    }

    [Fact]
    public async Task On_a_class_A_no_goes_into_its_thread_reads_back_and_is_recorded_with_no_draft()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var drafts = new Drafts();
        var (_, second) = await TwoPassesAsync(scratch, Rust, ADecline, on: true, sender, drafts, draft: false);

        var sent = Assert.Single(sender.Sent);
        Assert.Equal(("pat@gridwise.test", "t1", "Re: Rust contract"), (sent.To, sent.ThreadId, sent.Subject));
        Assert.StartsWith("Pat,\n\nThank you for thinking of me for the Senior Rust Engineer role.\n\n" + DeclineTemplate.OffTargetLine, sent.Text, StringComparison.Ordinal);
        Assert.Empty(drafts.Made);
        Assert.Equal(1, second.Declined);
        Assert.StartsWith("declined DECLINE-v2 (A)", scratch.Text(ReplyDraft.PlacedPath("m1")), StringComparison.Ordinal);
        var lines = DeclineLedger.Read(scratch.Text(DeclineLedger.SentPath(new DateOnly(2026, 12, 8))));
        Assert.Equal([DeclineLedger.Pending, DeclineLedger.Pending, DeclineLedger.Sent], lines.Select(l => l.Status));
        string row = File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(scratch.Root, "inbox", "tracker-inbox"))));
        Assert.Contains("SENT by ReplyDecline", row, StringComparison.Ordinal);
        Assert.Contains("DECLINE-v2 (A, OFF-TARGET)", row, StringComparison.Ordinal);
        Assert.Contains("read back in Sent", row, StringComparison.Ordinal);
        Assert.Contains($"\r\n{lines[^1].Code},Pat Lane,Gridwise,Email,", File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(scratch.Root, "inbox", "link-tokens")))), StringComparison.Ordinal);
        Assert.Equal("Polite nos sent (1): Pat Lane, Gridwise", TodayDeclines.Line(scratch.Text(DeclineLedger.SentPath(new DateOnly(2026, 12, 8)))));
        Assert.Contains("decided no: class <A, B, P, R or H>", scratch.Text(ReplyDraft.ReadyPath("m1")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task On_a_held_no_becomes_a_draft_item_once_and_nothing_is_sent()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var steve = Rust with { Id = "m0", From = Steve, At = Now.AddDays(-1) };
        await Pass(scratch, [steve, Rust], on: true, sender).RunAsync(CancellationToken.None);
        scratch.Write(ReplyDraft.Marker("m1"), ReplyDraft.MarkerText(new WaitingReply("m1", "t1", "pat@gridwise.test", "Pat Lane", "Rust contract", Rust.At, RustText), Now));
        scratch.Write(DeclineRequest.Path("m1"), ADecline);
        await Pass(scratch, [steve, Rust], on: true, sender, at: Now.AddMinutes(5)).RunAsync(CancellationToken.None);

        Assert.Empty(sender.Sent);
        Assert.Contains("Steve has written in the thread", scratch.Text(DeclineRequest.HeldPath("m1")), StringComparison.Ordinal);
        string item = scratch.Text(ReplyDraft.HeldReadyPath("m1"));
        Assert.Contains("## Decline held", item, StringComparison.Ordinal);
        Assert.DoesNotContain(ReplyDraft.DeclineStep, item, StringComparison.Ordinal);
        Assert.Contains("Lane: replydraft-m1-draft", item, StringComparison.Ordinal);
    }

    public static TheoryData<string, string, string, string, string> NeverCases => new()
    {
        { "Steve wrote in the thread", "A", "Pat Lane <pat@gridwise.test>", "We have a 6 month contract for a Senior Rust Engineer to build GPU kernels.", "Steve has written in the thread" },
        { "a call on the tracker", "A", "Kai Ford <kai@ledgerline.test>", "We have a 6 month contract for a Senior Rust Engineer to build GPU kernels.", "a call, interview or submittal on the tracker" },
        { "an on-target title", "A.NET", "Pat Lane <pat@gridwise.test>", "We have a 6 month contract for a Senior Rust Engineer to build GPU kernels.", "class A: the title holds a target word" },
        { "on target at the floor", "B", "Lou Park <lou@northgate.test>", "The base is $185,000 a year.", "class B: the stated pay is not under the ask" },
        { "a blacklisted sender", "A", "Vic Example <vic@quarryhire.test>", "We have a 6 month contract for a Senior Rust Engineer to build GPU kernels.", "blacklisted" },
        { "a machine sender", "A", "Jobs <noreply@gridwise.test>", "We have a 6 month contract for a Senior Rust Engineer to build GPU kernels.", "not a person" },
        { "a quote not in the message", "A", "Pat Lane <pat@gridwise.test>", "We want Rust.", "class A: the quote is not in the message" },
    };

    [Theory]
    [MemberData(nameof(NeverCases))]
    public async Task Each_never_case_is_held_with_its_reason_and_never_sent(string why, string kind, string from, string quote, string reason)
    {
        using var scratch = Folder();
        var sender = new Sender();
        string thread = why == "Steve wrote in the thread" ? "t-steve" : "t9";
        var mails = new[] { new Mail("m0", "t-steve", Steve, "Rust contract", Now.AddDays(-1), "Hi"), new Mail("m9", thread, from, "Contract", Now, RustText + "\nThe base is $185,000 a year.") };
        var declines = new ReplyDeclines(scratch.Store, new Inbox(mails), on: true) { Mail = sender, SentBox = sender };
        string role = kind == "A.NET" ? "Senior .NET Engineer" : "Senior Rust Engineer";
        var request = new DeclineRequest(kind == "B" ? DeclineClass.Rate : DeclineClass.OffTarget, role, "Pat", quote) { Figure = kind == "B" ? "$185,000" : "" };
        var to = new ThreadReply(thread, Mail1Address(from), "Re: Contract", "", "");
        var result = await declines.TryAsync(new DeclineTarget("m9", to, from.Split(" <")[0], mails[1].Text, request), Now, CancellationToken.None);

        Assert.Equal(DeclineOutcome.Held, result.Outcome);
        Assert.StartsWith(reason, result.Reason, StringComparison.Ordinal);
        Assert.Empty(sender.Sent);
    }

    [Fact]
    public async Task A_send_not_seen_is_sent_once_more_the_next_pass_and_a_second_miss_is_missed()
    {
        using var scratch = Folder();
        var sender = new Sender { Seen = false };
        var mails = new[] { Rust };
        var request = DeclineRequest.Read(ADecline)!;
        var target = new DeclineTarget("m1", new ThreadReply("t1", "pat@gridwise.test", "Re: Rust contract", "", ""), "Pat Lane", RustText, request);
        Task<DeclineTarget?> Again(string id, string letter, CancellationToken ct) => Task.FromResult<DeclineTarget?>(target);

        var first = await new ReplyDeclines(scratch.Store, new Inbox(mails), true) { Mail = sender, SentBox = sender }.TryAsync(target, Now, CancellationToken.None);
        var retry = await new ReplyDeclines(scratch.Store, new Inbox(mails), true) { Mail = sender, SentBox = sender }.SettleAsync(Again, Now.AddMinutes(5), CancellationToken.None);
        var missed = await new ReplyDeclines(scratch.Store, new Inbox(mails), true) { Mail = sender, SentBox = sender }.SettleAsync(Again, Now.AddMinutes(10), CancellationToken.None);

        Assert.Equal(DeclineOutcome.Pending, first.Outcome);
        Assert.Equal(DeclineOutcome.Pending, Assert.Single(retry).Result.Outcome);
        Assert.Equal(DeclineOutcome.Missed, Assert.Single(missed).Result.Outcome);
        Assert.Equal(2, sender.Sent.Count);
        Assert.Equal(DeclineLedger.Missed, DeclineLedger.Latest(DeclineLedger.Read(scratch.Text(DeclineLedger.SentPath(new DateOnly(2026, 12, 8)))))["m1"].Status);
    }

    [Fact]
    public async Task A_send_seen_a_pass_later_is_stamped_without_a_second_send()
    {
        using var scratch = Folder();
        var sender = new Sender { Seen = false };
        var request = DeclineRequest.Read(ADecline)!;
        var target = new DeclineTarget("m1", new ThreadReply("t1", "pat@gridwise.test", "Re: Rust contract", "", ""), "Pat Lane", RustText, request);
        await new ReplyDeclines(scratch.Store, new Inbox(Rust), true) { Mail = sender, SentBox = sender }.TryAsync(target, Now, CancellationToken.None);
        sender.Seen = true;
        var settled = await new ReplyDeclines(scratch.Store, new Inbox(Rust), true) { Mail = sender, SentBox = sender }
            .SettleAsync((_, _, _) => Task.FromResult<DeclineTarget?>(target), Now.AddMinutes(5), CancellationToken.None);

        Assert.Equal(DeclineOutcome.Sent, Assert.Single(settled).Result.Outcome);
        Assert.Single(sender.Sent);
    }

    [Fact]
    public async Task The_sixth_no_of_a_Central_day_is_held_and_a_company_gets_one_in_30_days()
    {
        using var scratch = Folder();
        var sender = new Sender();
        var declines = new ReplyDeclines(scratch.Store, new Inbox(), true) { Mail = sender, SentBox = sender };
        var results = new List<DeclineResult>();
        for (int n = 1; n <= 6; n++)
        {
            string text = $"We need a Rust Engineer number {n} for GPU kernels.";
            var request = new DeclineRequest(DeclineClass.OffTarget, "Rust Engineer", "Pat", text);
            results.Add(await declines.TryAsync(new DeclineTarget($"m{n}", new ThreadReply($"t{n}", $"pat{n}@firm{n}.test", "Re: Rust", "", ""), "Pat", text, request), Now, CancellationToken.None));
        }
        var again = new DeclineRequest(DeclineClass.OffTarget, "Rust Engineer", "Sam", "We need a Rust Engineer for GPU kernels.");
        var company = await declines.TryAsync(new DeclineTarget("m7", new ThreadReply("t7", "sam@firm1.test", "Re: Rust", "", ""), "Sam", again.Quote, again), Now.AddDays(1), CancellationToken.None);

        Assert.Equal(5, results.Count(r => r.Outcome == DeclineOutcome.Sent));
        Assert.Equal("the day's 5 are gone", results[^1].Reason);
        Assert.Equal("a decline went to this company in 30 days", company.Reason);
        Assert.Equal(5, sender.Sent.Count);
    }

    [Fact]
    public async Task A_no_email_day_holds_the_send_before_anything_is_written()
    {
        using var scratch = Folder();
        var sender = new Sender { Held = "no_email_day" };
        var request = DeclineRequest.Read(ADecline)!;
        var result = await new ReplyDeclines(scratch.Store, new Inbox(Rust), true) { Mail = sender, SentBox = sender }
            .TryAsync(new DeclineTarget("m1", new ThreadReply("t1", "pat@gridwise.test", "Re: Rust contract", "", ""), "Pat Lane", RustText, request), Now, CancellationToken.None);

        Assert.Equal(("no_email_day", DeclineOutcome.Held), (result.Reason, result.Outcome));
        Assert.Empty(sender.Sent);
        Assert.False(scratch.Has(DeclineLedger.SentPath(new DateOnly(2026, 12, 8))));
    }

    [Fact]
    public void The_card_ends_with_the_polite_nos_tally_and_reads_the_ledger_s_own_path()
    {
        var inputs = new TodayInputs(new DateTime(2026, 12, 9, 7, 30, 0), null, "", new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(), "", "", "", "", "", null, "", "", [])
        {
            Declines = "2026-12-08T16:00:00.0000000+00:00\tm1\tt1\tpat@gridwise.test\tPat Lane\tGridwise\tA\tpending\t\tabc123\n"
                + "2026-12-08T16:00:01.0000000+00:00\tm1\tt1\tpat@gridwise.test\tPat Lane\tGridwise\tA\tsent\tg1\tabc123\n",
        };
        Assert.EndsWith("\nPolite nos sent (1): Pat Lane, Gridwise\n", TodayCard.Render(inputs), StringComparison.Ordinal);
        Assert.DoesNotContain("Polite nos", TodayCard.Render(inputs with { Declines = "" }), StringComparison.Ordinal);
        Assert.Equal(DeclineLedger.SentPath(new DateOnly(2026, 12, 8)), TodayDeclines.Path(new DateOnly(2026, 12, 8)));
    }

    [Fact]
    public void The_health_route_lists_REPLY_DECLINE_shadow_until_it_says_on()
    {
        string? before = Environment.GetEnvironmentVariable(DeclineLedger.Setting);
        try
        {
            Environment.SetEnvironmentVariable(DeclineLedger.Setting, null);
            Assert.Equal("shadow", MergerWatch.Switches()["REPLY_DECLINE"]);
            Environment.SetEnvironmentVariable(DeclineLedger.Setting, "on");
            Assert.Equal("on", MergerWatch.Switches()["REPLY_DECLINE"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DeclineLedger.Setting, before);
        }
    }

    [Fact]
    public void A_LinkedIn_relay_s_item_has_the_LinkedIn_decline_step_and_an_item_with_no_ask_drafts_only()
    {
        var linkedIn = new WaitingReply("m5", "t5", "hit-reply@linkedin.com", "Pat Lane", "Rust", Now, "Hi");
        var ask = new DeclineAsk(true, [".NET", "Azure"]);
        string relay = ReplyDraft.Item(linkedIn, true, Now, decline: ask);
        Assert.Contains(ReplyDraft.DeclineStep, relay, StringComparison.Ordinal);
        Assert.DoesNotContain("Class A, OFF-TARGET", relay, StringComparison.Ordinal);
        Assert.Contains("LINKEDIN_DECLINE is shadow", relay, StringComparison.Ordinal);
        Assert.DoesNotContain(ReplyDraft.DeclineStep, ReplyDraft.Item(linkedIn with { To = "pat@gridwise.test" }, true, Now), StringComparison.Ordinal);
        string item = ReplyDraft.Item(linkedIn with { To = "pat@gridwise.test" }, true, Now, decline: ask);
        Assert.Contains("a title holding any of \".NET\", \"Azure\" is never class A", item, StringComparison.Ordinal);
        Assert.Contains("a named referral or intro", item, StringComparison.Ordinal);
        Assert.DoesNotContain((char)0x2014, item);
    }

    private static string Mail1Address(string from) => from[(from.IndexOf('<', StringComparison.Ordinal) + 1)..^1];

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed record Mail(string Id, string Thread, string From, string Subject, DateTimeOffset At, string Text);

    private sealed class Sender : IMailSender, ISentReader
    {
        public List<OutgoingMail> Sent { get; } = [];

        public bool Seen { get; set; } = true;

        public string? Held { get; init; }

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            Sent.Add(mail);
            return Task.FromResult(new SentMail($"g{Sent.Count}", mail.ThreadId ?? "", null));
        }

        public string? HeldReason(OutgoingMail mail) => Held;

        public Task<bool> InSentAsync(string messageId, CancellationToken ct) => Task.FromResult(Seen);
    }

    private sealed class Archive : IMessageArchive
    {
        public Task<bool> ArchiveAsync(string id, CancellationToken ct) => Task.FromResult(true);
    }

    private sealed class Inbox(params Mail[] mails) : IInboxReader
    {
        public Task<IReadOnlyList<string>> FindAsync(MailSearch search, int max, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([.. mails.Where(m => m.From != Steve).Select(m => m.Id)]);

        public Task<IReadOnlyList<(string Id, string? ThreadId)>> FindInThreadsAsync(MailSearch search, int max, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<(string Id, string? ThreadId)>>([.. mails.Where(m => m.From != Steve).Select(m => (m.Id, (string?)m.Thread))]);

        public Task<InboxMessage> ReadAsync(string id, CancellationToken ct)
        {
            var mail = mails.Single(m => m.Id == id);
            return Task.FromResult(new InboxMessage(mail.Id, mail.Thread, mail.From, mail.Subject, mail.At, mail.Text));
        }

        public Task<IReadOnlyList<string>> ThreadSendersAsync(string threadId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([.. mails.Where(m => m.Thread == threadId).OrderBy(m => m.At).Select(m => m.From)]);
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
