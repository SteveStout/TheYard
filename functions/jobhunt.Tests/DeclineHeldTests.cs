using System.Net;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// A decided no never reaches Steve as free text, on a throwaway folder and fakes (RULE 79): a below-range reply in the
/// thread he wrote in sends itself although the tracker holds a call that was only proposed, is marked read and labelled;
/// one a real step at the company holds goes to Drafts in its class's own checked words, with the gate named in its note
/// and on the card, and is neither marked nor labelled; a draft that writes a no in its own words is refused and its item
/// written again with the decided-no step. People, companies and addresses are invented.
/// </summary>
public sealed class DeclineHeldTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 15, 27, 0, TimeSpan.Zero);

    private const string Id = "1a00000000000071";

    private const string Thread = "1a00000000000070";

    private const string Text = "This role is set to be an on-site role (4days on-site ;1 day remote) and not open to remote right now I got the rate this morning and its $70/hr. Im guessing that is too low from what I remember! > On Wed Steve wrote: the Software Engineer role at Fenn/Morrow";

    private const string Decline = "{\"class\":\"B\",\"first_name\":\"Wes\",\"quote\":\"I got the rate this morning and its $70/hr. Im guessing that is too low from what I remember!\",\"figure\":\"$70/hr\",\"role\":\"Software Engineer\",\"onsite\":\"This role is set to be an on-site role (4days on-site ;1 day remote) and not open to remote right now\",\"client\":\"Fenn/Morrow\"}";

    private const string Proposed = "6001,Wes Calder,Bramwell Staffing,LinkedIn,11/24/2026,,\"SENT: 'Is Tuesday, December 1 at 10:00 AM Central a bad time for a call?' to his InMail 'Recruiter - Schedule a phone call', intake call ask. No calendar event yet.\"\r\n"
        + "6002,Wes Calder,Bramwell Staffing,LinkedIn,11/24/2026,,\"INBOUND: a call may take a week to schedule; offered 9 intake questions instead.\"\r\n"
        + "6003,Wes Calder,Bramwell Staffing,Email,11/25/2026,wes@bramwell.test,\"INBOUND: ID.me verification and two references\"\r\n"
        + $"6004,Wes Calder,Bramwell Staffing,Email,12/16/2026,wes@bramwell.test,\"EMAIL SENT 3:55 PM, thread {Thread}: asks the flexibility and the range\"\r\n";

    private const string RealStep = "6005,Ivy Stone,Bramwell Staffing,Email,12/9/2026,ivy@bramwell.test,\"INBOUND: interview booked 12/18 for a Staff .NET role\"\r\n";

    private static Scratch Folder(string tracker)
    {
        var scratch = new Scratch();
        scratch.Master(tracker);
        scratch.Write(Blacklist.File, "| Added | Person | Address | Company | Steve's words | Why |\n|---|---|---|---|---|---|\n");
        scratch.Write(DeclineInputs.Targeting, "Targets: .NET, C#, Azure.");
        scratch.Write(PayAsk.File, "| ASK | 180000 | x |\n| ASK_HOURLY | 100 | x |\n");
        scratch.Write(ReplyDraft.Card, "# Today\n");
        return scratch;
    }

    private static void Queue(Scratch scratch, string decline = Decline, string to = "wes@bramwell.test")
    {
        scratch.Write(ReplyDraft.Marker(Id), ReplyDraft.MarkerText(new WaitingReply(Id, Thread, to, "Calder, Wes", "RE: New Local Role", Now.AddMinutes(-6), Text, "<m@x>", "<m@x>"), Now));
        if (decline.Length > 0)
        {
            scratch.Write(DeclineRequest.Path(Id), decline);
        }
    }

    private static async Task<ReplyDraftPass> PassAsync(Scratch scratch, Box box, Marks? marks, bool linkedIn = false)
    {
        var declines = new ReplyDeclines(scratch.Store, box, on: true) { LinkedInOn = linkedIn, LowballOn = true, Mail = box, SentBox = box, Marks = marks };
        return await new ReplyDrafts(scratch.Store, box, box, new Fixed(Now)) { Declines = declines }.RunAsync(CancellationToken.None);
    }

    private static string Expected(string code) => $"Wes,\n\nGood morning!\n\nThank you for getting the rate and for being straight with me. You remember correctly; $70/hr sits below my range, and with 4 days on-site, Fenn/Morrow is not the right fit for me.\n\n"
        + $"{Lowball.KeepWorking} {Lowball.RemoteTargets}\n\n{Lowball.NextOne}\n\nMy portfolio and resume are here.\nhttps://theyard.stevenstout.biz/?view=review&r={code}\n\nHave a wonderful week,\nSteve";

    private static string Code(string text) => text[(text.IndexOf("&r=", StringComparison.Ordinal) + 3)..][..6];

    [Fact]
    public async Task A_below_range_reply_whose_thread_holds_only_a_proposed_call_sends_itself_is_marked_read_and_labelled()
    {
        using var scratch = Folder(Proposed);
        Queue(scratch);
        var box = new Box();
        var marks = new Marks();
        await PassAsync(scratch, box, marks);
        await PassAsync(scratch, box, marks);

        var sent = Assert.Single(box.Sent);
        Assert.Equal(Expected(Code(sent.Text)), sent.Text);
        Assert.Equal([(Id, Thread, "Polite no sent")], marks.Made);
        Assert.Empty(box.Drafts);
        Assert.False(scratch.Has(DeclineRequest.HeldPath(Id)));
        Assert.Contains("marked read, labelled \"Polite no sent\"", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_real_step_at_the_company_holds_it_as_its_own_fixed_text_in_Drafts_never_a_drafter_s_and_marks_nothing()
    {
        using var scratch = Folder(Proposed + RealStep);
        Queue(scratch);
        var box = new Box();
        var marks = new Marks();
        await PassAsync(scratch, box, marks);
        await PassAsync(scratch, box, marks);

        Assert.Empty(box.Sent);
        Assert.Empty(marks.Made);
        var draft = Assert.Single(box.Drafts);
        Assert.Equal(Expected(Code(draft.Text)), draft.Text);
        Assert.Contains("<b>My portfolio and resume are here.</b>", draft.Html, StringComparison.Ordinal);
        Assert.False(scratch.Has(ReplyDraft.HeldReadyPath(Id)));
        string note = scratch.Text(ReplyDraft.HeldNotePath(Id, Now));
        Assert.Contains("\nHeld by: a live process at the company in 60 days\n", note, StringComparison.Ordinal);
        Assert.Contains(draft.Text, note, StringComparison.Ordinal);
        Assert.Single(scratch.Text(ReplyDraft.Card).Split('\n'), l => l.Contains("held by a live process at the company in 60 days", StringComparison.Ordinal));
        Assert.Contains($"{Code(draft.Text)},\"Calder, Wes\"", File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(scratch.Root, "inbox", "link-tokens")))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_held_LinkedIn_no_is_made_ready_to_paste_in_its_fixed_text()
    {
        using var scratch = Folder("6006,Calder Wes,Bramwell Staffing,LinkedIn,12/9/2026,,\"phone screen booked 12/18\"\r\n");
        Queue(scratch, Decline, "hit-reply@linkedin.com");
        scratch.Write(ReplyDraft.Marker(Id), ReplyDraft.MarkerText(new WaitingReply(Id, Thread, "hit-reply@linkedin.com", "Calder Wes", "Message", Now, Text), Now));
        var box = new Box();
        await PassAsync(scratch, box, new Marks(), linkedIn: true);

        Assert.Empty(box.Drafts);
        string ready = scratch.Text(ReplyDraft.LinkedInPath(Id));
        Assert.StartsWith("Wes,\n\nThank you for thinking of me for the Software Engineer role.\n\nThe $70/hr sits below my range.", ready, StringComparison.Ordinal);
        Assert.Contains(Lowball.Bold(Lowball.Heading), ready, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_message_that_is_not_its_class_is_still_written_again_as_an_item()
    {
        using var scratch = Folder(Proposed);
        Queue(scratch, Decline.Replace("$70/hr", "$170/hr", StringComparison.Ordinal));
        var box = new Box();
        await PassAsync(scratch, box, new Marks());

        Assert.Empty(box.Sent);
        Assert.Empty(box.Drafts);
        Assert.True(scratch.Has(ReplyDraft.HeldReadyPath(Id)));
    }

    [Fact]
    public async Task A_thread_he_answered_gets_no_draft_when_the_no_is_held()
    {
        using var scratch = Folder(Proposed + RealStep);
        Queue(scratch);
        var box = new Box { Newest = HumanMail.Steve };
        await PassAsync(scratch, box, new Marks());

        Assert.Empty(box.Drafts);
        Assert.Contains("Steve has answered the thread", scratch.Text(ReplyDraft.StalePath(Id)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task In_shadow_the_send_goes_and_the_mark_is_only_said()
    {
        using var scratch = Folder(Proposed);
        Queue(scratch);
        var box = new Box();
        await PassAsync(scratch, box, null);

        Assert.Single(box.Sent);
        Assert.Contains("would mark it read and label it (MARK_READ_ON_DECLINE shadow)", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_mark_that_fails_is_said_and_the_no_is_never_sent_again()
    {
        using var scratch = Folder(Proposed);
        Queue(scratch);
        var box = new Box();
        var marks = new Marks { Fails = true };
        await PassAsync(scratch, box, marks);
        await PassAsync(scratch, box, marks);

        Assert.Single(box.Sent);
        Assert.Contains("not marked: Gmail answered 500", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_no_written_in_free_text_is_refused_and_its_item_comes_back_with_the_decided_no_step()
    {
        using var scratch = Folder(Proposed);
        Queue(scratch, decline: "");
        const string Free = "OBJECTIVE: \"x\"\n\nWes,\n\nGood morning!\n\nThe rate is below my range, so I am going to pass on the Fenn/Morrow position.\n\nDo you have any remote roles open now?\n\nThanks,\nSteve\n";
        scratch.Write(ReplyDraft.DraftPath(Id), Free);
        var box = new Box();
        await PassAsync(scratch, box, new Marks());

        Assert.Empty(box.Drafts);
        string item = scratch.Text(ReplyDraft.FixReadyPath(Id));
        Assert.Contains(ReplyDraft.DeclineStep, item, StringComparison.Ordinal);
        Assert.Contains("DECLINE IN FREE TEXT", item, StringComparison.Ordinal);

        scratch.Write(ReplyDraft.DraftPath(Id), Free);
        await PassAsync(scratch, box, new Marks());
        Assert.Empty(box.Drafts);
        Assert.Contains("REPLY NEEDED", scratch.Text(ReplyDraft.Card), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("The rate is below my range, so I am going to pass on this position.", true)]
    [InlineData("I will pass on this one.", true)]
    [InlineData("$70/hr sits below my range.", true)]
    [InlineData("I will pass it along to a friend.", false)]
    [InlineData("I will pass this along to the hiring manager.", false)]
    [InlineData("I will pass on the details to a friend who fits.", false)]
    [InlineData("I will pass on this role.", true)]
    [InlineData("Could you pass my resume to the hiring manager?", false)]
    [InlineData("All tests pass on every release.", false)]
    public void Free_text_that_declines_is_told_from_text_that_does_not(string prose, bool declines) =>
        Assert.Equal(declines, ReplyDraftBody.FreeDecline(prose, lowball: true));

    [Fact]
    public void With_the_below_range_reply_in_shadow_a_drafter_may_still_say_the_figure_is_below_his_range()
    {
        Assert.False(ReplyDraftBody.FreeDecline("$70/hr sits below my range.", lowball: false));
        Assert.True(ReplyDraftBody.FreeDecline("I will pass on this one.", lowball: false));
    }

    [Fact]
    public async Task A_held_no_whose_draft_Gmail_refused_is_tried_again_the_next_pass_and_counts_as_placed_once()
    {
        using var scratch = Folder(Proposed + RealStep);
        Queue(scratch);
        var box = new Box { Refusals = 1 };
        await Assert.ThrowsAsync<HttpRequestException>(() => PassAsync(scratch, box, new Marks()));
        Assert.False(scratch.Has(DeclineRequest.HeldPath(Id)));

        var second = await PassAsync(scratch, box, new Marks());
        var third = await PassAsync(scratch, box, new Marks());
        Assert.Single(box.Drafts);
        Assert.True(scratch.Has(DeclineRequest.HeldPath(Id)));
        Assert.Equal((1, 0), (second.Placed, third.Placed));
    }

    [Fact]
    public async Task A_send_missed_twice_whose_thread_does_not_read_stays_open_and_is_drafted_the_next_pass()
    {
        using var scratch = Folder(Proposed);
        Queue(scratch);
        var box = new Box { Seen = false };
        await PassAsync(scratch, box, new Marks());
        await PassAsync(scratch, box, new Marks());
        Assert.Equal(2, box.Sent.Count);

        box.ThreadFails = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => PassAsync(scratch, box, new Marks()));
        box.ThreadFails = false;
        await PassAsync(scratch, box, new Marks());
        Assert.Equal(2, box.Sent.Count);
        Assert.Equal(Expected(Code(Assert.Single(box.Drafts).Text)), box.Drafts[0].Text);
    }

    [Fact]
    public async Task The_adapter_labels_the_thread_takes_UNREAD_off_the_message_and_reads_it_back()
    {
        var gmail = new ScriptedGmail();
        gmail.On("GET", "/labels", """{"labels":[{"id":"L1","name":"Other"}]}""");
        gmail.On("POST", "/labels", """{"id":"L9","name":"Polite no sent"}""");
        for (int i = 0; i < 2; i++)
        {
            gmail.On("POST", "/threads/t1/modify", "{}");
            gmail.On("POST", "/messages/m1/modify", "{}");
        }
        gmail.On("GET", "/messages/m1?format=minimal", """{"id":"m1","labelIds":["INBOX","L9"]}""");
        gmail.On("GET", "/messages/m1?format=minimal", """{"id":"m1","labelIds":["INBOX","UNREAD","L9"]}""");
        var google = new GoogleCredentials("id", "secret", "refresh");
        var marks = new JobHunt.Infrastructure.Features.NetworkLog.GmailDrafts(gmail, google, TimeProvider.System);

        Assert.True(await marks.MarkAnsweredAsync("m1", "t1", DeclineLedger.SentLabel, CancellationToken.None));
        Assert.False(await marks.MarkAnsweredAsync("m1", "t1", DeclineLedger.SentLabel, CancellationToken.None));
        Assert.Single(gmail.Requests, r => r.StartsWith("POST", StringComparison.Ordinal) && r.EndsWith("/labels", StringComparison.Ordinal));
        Assert.Contains("""{"removeLabelIds":["UNREAD"]}""", gmail.Bodies);
        Assert.DoesNotContain(gmail.Bodies, b => b.Contains("INBOX", StringComparison.Ordinal) || b.Contains("TRASH", StringComparison.Ordinal));
    }

    [Fact]
    public void The_health_route_lists_MARK_READ_ON_DECLINE_shadow_until_it_says_on()
    {
        string? before = Environment.GetEnvironmentVariable(DeclineLedger.MarkSetting);
        try
        {
            Environment.SetEnvironmentVariable(DeclineLedger.MarkSetting, null);
            Assert.Equal("shadow", MergerWatch.Switches()["MARK_READ_ON_DECLINE"]);
            Environment.SetEnvironmentVariable(DeclineLedger.MarkSetting, "on");
            Assert.Equal("on", MergerWatch.Switches()["MARK_READ_ON_DECLINE"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DeclineLedger.MarkSetting, before);
        }
    }

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Marks : IDeclineMarks
    {
        public List<(string Message, string Thread, string Label)> Made { get; } = [];

        public bool Fails { get; init; }

        public Task<bool> MarkAsync(string messageId, string threadId, string label, CancellationToken ct)
        {
            if (Fails)
            {
                throw new HttpRequestException("Gmail answered 500", null, HttpStatusCode.InternalServerError);
            }
            Made.Add((messageId, threadId, label));
            return Task.FromResult(true);
        }
    }

    /// <summary>The mailbox of one thread: Steve wrote in it, then the recruiter answered; its window is empty, since the marker is already queued.</summary>
    private sealed class Box : IMailSender, ISentReader, IInboxReader, IReplyDraftWriter
    {
        public List<OutgoingMail> Sent { get; } = [];

        public List<ReplyMail> Drafts { get; } = [];

        public string Newest { get; init; } = "wes@bramwell.test";

        public int Refusals { get; set; }

        public bool Seen { get; init; } = true;

        public bool ThreadFails { get; set; }

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            Sent.Add(mail);
            return Task.FromResult(new SentMail($"g{Sent.Count}", mail.ThreadId ?? "", null));
        }

        public Task<bool> InSentAsync(string messageId, CancellationToken ct) => Task.FromResult(Seen);

        public Task<IReadOnlyList<string>> FindAsync(MailSearch search, int max, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);

        public Task<InboxMessage> ReadAsync(string id, CancellationToken ct) => throw new InvalidOperationException("nothing is read");

        public Task<IReadOnlyList<string>> ThreadSendersAsync(string threadId, CancellationToken ct) =>
            ThreadFails ? throw new HttpRequestException("Gmail answered 503") : Task.FromResult<IReadOnlyList<string>>([HumanMail.Steve, Newest]);

        public Task<string> CreateDraftAsync(ThreadReply reply, ReplyMail mail, CancellationToken ct)
        {
            if (Refusals-- > 0)
            {
                throw new HttpRequestException("Gmail answered 503");
            }
            Drafts.Add(mail);
            return Task.FromResult($"r-{Drafts.Count}");
        }
    }
}
