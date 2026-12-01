using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The call watch (CallWatchPass) inside the reply pass: a booked call an email cancels is told to Steve in one mail a
/// call a day, its Outlook twin makes one item that carries the class, only a draft the Function placed and nobody
/// edited is deleted, and shadow mails and deletes nothing. Fakes at every port and a folder thrown away with the test;
/// people and companies are invented, at example.com.
/// </summary>
public sealed class CallWatchTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 19, 52, 0, TimeSpan.Zero);

    private static readonly BookedCall Screen = new(new DateTime(2026, 12, 1, 11, 30, 0), "Pat Lane and Steven Stout", ["pat@example.com"]);

    private const string Tracker = "3501,Pat Lane,Example Co,Email,11/28/2026,pat@example.com,screen booked\r\n";

    private const string Filled = "Steven, Unfortunately we filled this role now internally. As a result, I plan to cancel our interview planned tomorrow. Best, Pat";

    private static Message Gmail() => new("p1", "w1", "Pat Lane <pat@example.com>", "Re: Pat Lane and Steven Stout", Now.AddSeconds(-71), Filled);

    private static Message Twin() => new("p2", "w2", "Pat Lane <pat@example.com>", "Canceled: Pat Lane and Steven Stout", Now.AddSeconds(-59), "Unfortunately we filled this role now internally.");

    [Fact]
    public async Task A_cancellation_and_its_twin_make_one_mail_one_card_line_one_row_and_one_item_that_carries_the_class()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        var inbox = new Inbox([Gmail(), Twin()]);
        var mail = new Sender();

        var pass = await new ReplyDrafts(scratch.Store, inbox, null, new Fixed(Now)) { Calls = Watch(scratch, inbox, true, mail) }.RunAsync(CancellationToken.None);

        Assert.Equal((1, 2), (pass.Queued, pass.CallChanges));
        var sent = Assert.Single(mail.Sent);
        Assert.Equal((HumanMail.Steve, "CALL CANCELLED: Pat Lane, Example Co, Tue 12/1 11:30 AM"), (sent.To, sent.Subject));
        Assert.Contains("Their words: \"Steven, Unfortunately we filled this role now internally. As a result, I plan to cancel our interview planned tomorrow.\"", sent.Text, StringComparison.Ordinal);
        Assert.Contains("Gmail thread w1", sent.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("?", sent.Text, StringComparison.Ordinal);
        string item = scratch.Text(ReplyDraft.ReadyPath("p1"));
        Assert.StartsWith("CLASS: call cancelled\nLane: replydraft-p1\n", item, StringComparison.Ordinal);
        Assert.Contains(ReplyDraft.CallStep + " This message cancelled a booked call: no \"looking forward\"", item, StringComparison.Ordinal);
        Assert.False(scratch.Has(ReplyDraft.ReadyPath("p2")));
        string card = scratch.Text(CallChangeText.Path);
        Assert.Single(card.Split('\n'), l => l.StartsWith("- 2026-11-30 13:50 CST | CALL CANCELLED: Pat Lane, Example Co, Tue 12/1 11:30 AM.", StringComparison.Ordinal));
        string row = File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(scratch.Root, "inbox", "tracker-inbox"), "*-callwatch-p1.csv")));
        Assert.Contains("Pat Lane,Example Co,Email received: call cancelled,11/30/2026,pat@example.com,", row, StringComparison.Ordinal);
        Assert.Contains("Gmail thread w1.", row, StringComparison.Ordinal);

        var again = await new ReplyDrafts(scratch.Store, inbox, null, new Fixed(Now.AddMinutes(5))) { Calls = Watch(scratch, inbox, true, mail) }.RunAsync(CancellationToken.None);
        Assert.Equal(0, again.CallChanges);
        Assert.Single(mail.Sent);
    }

    [Fact]
    public async Task One_mail_a_call_a_day_however_many_messages()
    {
        using var scratch = new Scratch();
        var inbox = new Inbox([]);
        var mail = new Sender();
        var watch = Watch(scratch, inbox, true, mail);
        await watch.SeeAsync(Read(Gmail()), true, [], Now, CancellationToken.None);
        await watch.SeeAsync(Read(Twin()), true, [], Now, CancellationToken.None);
        await watch.SeeAsync(Read(new Message("p3", "w3", "Pat Lane <pat@example.com>", "Re: x", Now.AddMinutes(-1), "To confirm, I have to cancel.")), true, [], Now, CancellationToken.None);
        Assert.Single(mail.Sent);

        var morning = new DateTimeOffset(2026, 12, 1, 13, 0, 0, TimeSpan.Zero);
        await Watch(scratch, inbox, true, mail).SeeAsync(Read(new Message("p4", "w4", "Pat Lane <pat@example.com>", "Re: x", morning.AddMinutes(-1), "Again, we cancel today's interview.")), true, [], morning, CancellationToken.None);
        Assert.Equal(2, mail.Sent.Count);
    }

    [Fact]
    public async Task Only_a_draft_the_Function_placed_and_nobody_edited_is_deleted()
    {
        using var scratch = new Scratch();
        var (inbox, drafts) = FourDrafts(scratch);
        var mail = new Sender();

        await Watch(scratch, inbox, true, mail, drafts).SeeAsync(Read(Gmail()), true, [], Now, CancellationToken.None);

        Assert.Equal(["d-a"], drafts.Deleted);
        string text = Assert.Single(mail.Sent).Text;
        Assert.Contains("deleted draft d-a, which the Function placed and nobody edited: \"Looking forward to our call tomorrow.\"", text, StringComparison.Ordinal);
        Assert.Contains("do not send draft d-b (thread w1)", text, StringComparison.Ordinal);
        Assert.Contains("do not send draft d-c (thread w9)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("d-d", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Shadow_mails_nothing_deletes_nothing_rows_nothing_and_writes_what_it_would_do()
    {
        using var scratch = new Scratch();
        var (inbox, drafts) = FourDrafts(scratch);
        var mail = new Sender();

        var verdict = await Watch(scratch, inbox, false, mail, drafts).SeeAsync(Read(Gmail()), true, [], Now, CancellationToken.None);

        Assert.Equal(CallChange.Cancelled, verdict!.Class);
        Assert.Empty(mail.Sent);
        Assert.Empty(drafts.Deleted);
        Assert.False(Directory.Exists(Path.Combine(scratch.Root, "inbox", "tracker-inbox")));
        string would = File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(scratch.Root, "inbox-pass", "call-changes"), "*-p1.would-mail.txt")));
        Assert.Contains("Subject: CALL CANCELLED: Pat Lane, example, Tue 12/1 11:30 AM", would, StringComparison.Ordinal);
        Assert.Contains("would delete draft d-a", would, StringComparison.Ordinal);
        Assert.Contains("Would row: Pat Lane,example,Email received: call cancelled,", would, StringComparison.Ordinal);
        Assert.Contains("(CALL_WATCH shadow: not mailed, nothing deleted)", scratch.Text(CallChangeText.Path), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_call_the_calendar_dropped_after_its_cancellation_is_still_matched_from_the_last_read()
    {
        using var scratch = new Scratch();
        var inbox = new Inbox([]);
        await Watch(scratch, inbox, false, null).SeeAsync(Read(new Message("o1", "w0", "Pat Lane <pat@example.com>", "Re: x", Now.AddHours(-2), "See you tomorrow.")), true, [], Now.AddHours(-2), CancellationToken.None);
        Assert.Contains("2026-12-01T11:30\tPat Lane and Steven Stout\tpat@example.com", scratch.Text(CallWatchPass.CallsPath), StringComparison.Ordinal);

        var gone = new CallWatchPass(scratch.Store, new Calendar([]), false);
        var verdict = await gone.SeeAsync(Read(Gmail()), false, [], Now, CancellationToken.None);

        Assert.Equal("Tue 12/1 11:30 AM", CallChange.When(verdict!.Call));
    }

    [Fact]
    public void The_card_prints_the_last_72_hours_beside_the_DARK_lines_and_the_file_keeps_seven_days()
    {
        string file = CallChangeText.Prepend(CallChangeText.Prepend(string.Empty, "2026-11-22 09:00 CST | CALL MOVED: old", Now.AddDays(-8)), "2026-11-26 09:00 CST | CALL MOVED: four days", Now.AddDays(-4));
        file = CallChangeText.Prepend(file, "2026-11-30 13:50 CST | CALL CANCELLED: Pat Lane, Example Co, Tue 12/1 11:30 AM.", Now);
        Assert.DoesNotContain("CALL MOVED: old", file, StringComparison.Ordinal);
        Assert.Equal(["2026-11-30 13:50 CST | CALL CANCELLED: Pat Lane, Example Co, Tue 12/1 11:30 AM."], TodayCallChanges.Recent(file, Now));
        Assert.Equal(CallChangeText.Path, TodayCallChanges.Path);

        var inputs = new TodayInputs(new DateTime(2026, 12, 1, 7, 30, 0), null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(),
            string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, ["Tue 12/1 11:30 AM Central, Pat Lane and Steven Stout: https://teams.microsoft.com/x"])
        {
            Dark = ["DARK: LinkedIn messages (6 AM): 0 sent in 22 days. Why: x. Fix: y."],
            CallChanges = TodayCallChanges.Recent(file, Now),
        };
        string[] card = TodayCard.Render(inputs).Split('\n');
        Assert.StartsWith("DARK: LinkedIn messages", card[6], StringComparison.Ordinal);
        Assert.StartsWith("2026-11-30 13:50 CST | CALL CANCELLED: Pat Lane", card[7], StringComparison.Ordinal);
        Assert.True(Array.FindIndex(card, l => l.StartsWith("## Calls in the next 72 hours", StringComparison.Ordinal)) > 7);
    }

    [Fact]
    public async Task The_replay_reads_who_was_on_a_call_and_the_calendar_change_subjects_and_writes_only_its_table()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        var invite = new Message("i1", "w8", "Pat Lane <pat@example.com>", "Pat Lane and Steven Stout", Now.AddDays(-2),
            "Event Name Recruiter Video Interview Need to make changes to this event? Cancel<https://calendly.com/cancellations/a> Reschedule<https://calendly.com/reschedulings/a>");
        var inbox = new Inbox([Gmail(), Twin(), invite]);

        string table = await new CallWatchReplay(scratch.Store, inbox, new Calendar([Screen])).RunAsync(Now.AddMinutes(10), [], CancellationToken.None);

        Assert.Contains("Messages read: 3 ", table, StringComparison.Ordinal);
        Assert.Contains("Flagged: 2, of them cancelled 2.", table, StringComparison.Ordinal);
        Assert.Contains("| i1 | pat@example.com | Pat Lane and Steven Stout | none |", table, StringComparison.Ordinal);
        Assert.Contains("| p2 | pat@example.com | Canceled: Pat Lane and Steven Stout | cancelled |", table, StringComparison.Ordinal);
        Assert.Single(Directory.GetFiles(Path.Combine(scratch.Root, "inbox-pass", "call-changes"), "replay-*.md"));
        Assert.False(scratch.Has(CallChangeText.Path));
    }

    [Fact]
    public void The_health_route_lists_CALL_WATCH_shadow_until_it_says_on()
    {
        string? before = Environment.GetEnvironmentVariable(CallChange.Setting);
        try
        {
            Environment.SetEnvironmentVariable(CallChange.Setting, null);
            Assert.Equal("shadow", MergerWatch.Switches()["CALL_WATCH"]);
            Environment.SetEnvironmentVariable(CallChange.Setting, "on");
            Assert.Equal("on", MergerWatch.Switches()["CALL_WATCH"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(CallChange.Setting, before);
        }
    }

    private static CallWatchPass Watch(Scratch scratch, Inbox inbox, bool on, Sender? mail, Drafts? drafts = null) =>
        new(scratch.Store, new Calendar([Screen]), on) { Mail = mail, Drafts = drafts ?? new Drafts() };

    /// <summary>Four drafts to Pat: a, placed and untouched; b, placed and edited since; c, never placed here; d, written after the cancellation.</summary>
    private static (Inbox, Drafts) FourDrafts(Scratch scratch)
    {
        var drafts = new Drafts();
        drafts.Html["d-a"] = "<div>Looking forward to our call tomorrow.</div>\r\n";
        drafts.Html["d-b"] = "<div>Looking forward to it, and one more thing.</div>";
        scratch.Write(CallWatchPass.PlacedPath, $"d-a\t{DraftDrop.Hash("<div>Looking forward to our call tomorrow.</div>")}\tq1\nd-b\t{DraftDrop.Hash("<div>Looking forward to it.</div>")}\tq2\n");
        drafts.Listed.AddRange(
            [
                new DraftSeen("d-a", "w1", "Looking forward to our call tomorrow.", Now.AddHours(-5)),
                new DraftSeen("d-b", "w1", "Looking forward to it, and one more thing.", Now.AddHours(-5)),
                new DraftSeen("d-c", "w9", "Looking forward to tomorrow, Pat.", Now.AddHours(-4)),
                new DraftSeen("d-d", "w1", "Thank you for letting me know.", Now.AddMinutes(1)),
            ]);
        return (new Inbox([]), drafts);
    }

    private static InboxMessage Read(Message m) => new(m.Id, m.Thread, m.From, m.Subject, m.At, m.Text);

    private sealed record Message(string Id, string Thread, string From, string Subject, DateTimeOffset At, string Text);

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Calendar(IReadOnlyList<BookedCall> calls) : ICallCalendar
    {
        public Task<IReadOnlyList<BookedCall>?> CallsAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken ct) => Task.FromResult<IReadOnlyList<BookedCall>?>(calls);
    }

    private sealed class Sender : IMailSender
    {
        public List<OutgoingMail> Sent { get; } = [];

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            Sent.Add(mail);
            return Task.FromResult(new SentMail($"s{Sent.Count}", $"t{Sent.Count}", null));
        }
    }

    private sealed class Drafts : ICallDrafts
    {
        public List<DraftSeen> Listed { get; } = [];

        public Dictionary<string, string> Html { get; } = new(StringComparer.Ordinal);

        public List<string> Deleted { get; } = [];

        public Task<IReadOnlyList<DraftSeen>> ToAsync(string address, CancellationToken ct) => Task.FromResult<IReadOnlyList<DraftSeen>>(Listed);

        public Task<string?> ReadHtmlAsync(string draftId, CancellationToken ct) => Task.FromResult(Html.GetValueOrDefault(draftId));

        public Task DeleteDraftAsync(string draftId, CancellationToken ct)
        {
            Deleted.Add(draftId);
            return Task.CompletedTask;
        }
    }

    private sealed class Inbox(Message[] mails) : IInboxReader
    {
        public Task<IReadOnlyList<string>> FindAsync(MailSearch search, int max, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([.. mails.Select(m => m.Id)]);

        public Task<IReadOnlyList<(string Id, string? ThreadId)>> FindInThreadsAsync(MailSearch search, int max, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<(string Id, string? ThreadId)>>([.. mails.Select(m => (m.Id, (string?)m.Thread))]);

        public Task<InboxMessage> ReadAsync(string id, CancellationToken ct) => Task.FromResult(Read(mails.Single(m => m.Id == id)));

        public Task<IReadOnlyList<string>> ThreadSendersAsync(string threadId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>([.. mails.Where(m => m.Thread == threadId).Select(m => m.From)]);
    }
}
