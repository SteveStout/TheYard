using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The second source for LinkedIn's decided nos, on a throwaway folder and fakes (RULE 79): an unread conversation the box
/// read, with no Gmail notice, becomes a decline-only item that opens no browser, and its below-range file is queued for the
/// box; one a notice's item already covers is skipped; pay at or above his ask, a blacklisted sender and a class that does
/// not check are left unread for Steve with nothing written to him; shadow only lists what it would queue. People,
/// companies and addresses are invented.
/// </summary>
public sealed class LinkedInInboxTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 16, 47, 0, TimeSpan.Zero);

    private static readonly DateOnly Day = new(2026, 12, 17);

    private const string Id = "li0123456789abcd";

    private const string Url = "https://www.linkedin.com/messaging/thread/2-YWJjMTIz==/";

    private const string Rate = "RATE - $42 per hour on W2 or $53 per hour on C2C";

    private const string Numbers = "| Name | Value |\n|---|---|\n| ASK | 180000 | Said out loud. |\n| ASK_HOURLY | 100 | A contract reply. |\n";

    private static Scratch Folder()
    {
        var scratch = new Scratch();
        scratch.Master("6100,Ivo Lund,Harborline,Email,12/1/2026,ivo@harborline.test,INBOUND\r\n");
        scratch.Write(Blacklist.File, "| Added | Person | Address | Company | Steve's words | Why |\n|---|---|---|---|---|---|\n| 2026-09-29 15:11 CDT | Vic Example | vic@quarryhire.test | Quarry Hire | \"x\" | y |\n| 2026-11-09 13:13 CST | ALL OF GREYLAKE (company-wide) | any @greylake.test address | Greylake | \"x\" | y |\n");
        scratch.Write(DeclineInputs.Targeting, "Targets: .NET, C#, Azure, SQL Server, Architect, Engineering Manager, Director, VP and AI roles.");
        scratch.Write(DeclineInputs.Answers, "- Contract floor and the $100/hr W2 rate are unchanged.");
        scratch.Write(PayAsk.File, Numbers);
        scratch.Write(PoliteNoRules.Responders, "## Owed\n- Rae Friend, my old teammate.\n");
        return scratch;
    }

    /// <summary>The file the box spools for one conversation it read.</summary>
    private static string Conversation(string person = "Mina Torr", string company = "Corvane Resourcing", string newest = Rate, string at = "2026-12-17T15:45:00+00:00", string id = Id, string url = Url) =>
        System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["id"] = id, ["person"] = person, ["company"] = company, ["thread_url"] = url, ["at"] = at,
            ["subject"] = "Hiring - Dot Net Developer - US (Remote) (Contract)", ["newest"] = newest, ["text"] = $"{person} (2026-12-17 09:45): {newest}",
        });

    private static void Spool(Scratch scratch, string json, string id = Id) => scratch.Write(InboxRead.Path(id), json);

    private static Task<ReplyDraftPass> PassAsync(Scratch scratch, bool on = true, int minutes = 0, params Mail[] mails) => WithRowsAsync(scratch, null, on, minutes, mails);

    private static async Task<ReplyDraftPass> WithRowsAsync(Scratch scratch, ReplyDraftLedger? rows, bool on = true, int minutes = 0, params Mail[] mails)
    {
        var inbox = new Inbox(mails);
        var declines = new ReplyDeclines(scratch.Store, inbox, on: true) { LinkedInOn = true, LowballOn = true };
        return await new ReplyDrafts(scratch.Store, inbox, new Drafts(), new Fixed(Now.AddMinutes(minutes))) { Declines = declines, InboxOn = on, Rows = rows, ScreenOn = true, Archive = new NoArchive() }.RunAsync(CancellationToken.None);
    }

    [Fact]
    public async Task An_unread_conversation_under_the_ask_with_no_Gmail_notice_becomes_an_item_and_a_queued_below_range_no()
    {
        using var scratch = Folder();
        Spool(scratch, Conversation());

        Assert.Equal(1, (await PassAsync(scratch)).Inbox);
        string item = scratch.Text(ReplyDraft.ReadyPath(Id));
        Assert.Contains("\nHolds:\n", item, StringComparison.Ordinal);
        Assert.Contains("Open no browser", item, StringComparison.Ordinal);
        Assert.Contains(Url, item, StringComparison.Ordinal);
        Assert.Contains("no reply: not a decided no", item, StringComparison.Ordinal);
        Assert.DoesNotContain("list_connected_browsers", item, StringComparison.Ordinal);
        Assert.DoesNotContain("check_draft.py", item, StringComparison.Ordinal);
        Assert.DoesNotContain((char)0x2014, item);
        string marker = scratch.Text(ReplyDraft.Marker(Id));
        Assert.Contains("name=Mina Torr\n", marker, StringComparison.Ordinal);
        Assert.Equal(Url, ReplyDraft.ReadWaiting(marker)!.Url);
        Assert.False(scratch.Has(InboxRead.Path(Id)));
        Assert.True(scratch.Has(InboxRead.DonePath(Id)));

        scratch.Write(DeclineRequest.Path(Id), "{\"class\":\"B\",\"first_name\":\"Mina\",\"role\":\"Dot Net Developer\",\"quote\":\"" + Rate + "\",\"figure\":\"$42 per hour on W2 or $53 per hour on C2C\",\"thread_url\":\"" + Url + "\",\"steve_wrote\":false}");
        await PassAsync(scratch, minutes: 5);
        Assert.Contains("queued the polite no", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);

        var line = Assert.Single(DeclineLedger.Read(scratch.Text(DeclineLedger.SentPath(Day))));
        Assert.Equal((Id, "linkedin:mina torr", "B", DeclineLedger.Queued), (line.Id, line.Address, line.Class, line.Status));
        Assert.StartsWith("Mina,\n", scratch.Text(DeclineLedger.LinkedInText(Day, Id, on: true)), StringComparison.Ordinal);
        Assert.Equal(0, (await PassAsync(scratch, minutes: 10)).Inbox);
    }

    [Fact]
    public async Task With_the_SQL_rows_deciding_a_real_conversation_s_long_address_is_queued_and_its_no_goes()
    {
        using var scratch = Folder();
        const string address = "https://www.linkedin.com/messaging/thread/2-MTIzNDU2NzgtOTBhYi1jZGVmLTEyMzQtNTY3ODkwYWJjZGVmXzIwMA==/";
        Spool(scratch, Conversation(url: address));
        var table = new Table();

        var first = await WithRowsAsync(scratch, new ReplyDraftLedger(table));
        Assert.Equal((1, 0), (first.Inbox, first.SqlError));
        Assert.Equal((ReplyDraftRow.Queued, null), (table.Kept[Id].Status, table.Kept[Id].ThreadId));

        scratch.Write(DeclineRequest.Path(Id), "{\"class\":\"B\",\"first_name\":\"Mina\",\"role\":\"Dot Net Developer\",\"quote\":\"" + Rate + "\",\"figure\":\"$42 per hour on W2 or $53 per hour on C2C\",\"thread_url\":\"" + address + "\"}");
        Assert.Equal(0, (await WithRowsAsync(scratch, new ReplyDraftLedger(table), minutes: 5)).SqlError);
        Assert.Equal(DeclineLedger.Queued, Assert.Single(DeclineLedger.Read(scratch.Text(DeclineLedger.SentPath(Day)))).Status);
        Assert.Equal(ReplyDraftRow.Placed, table.Kept[Id].Status);
    }

    [Fact]
    public void A_W2_or_C2C_rate_written_in_capitals_is_one_figure_and_reads_quietly_in_the_reply()
    {
        const string shouted = "RATE - $42 PER HOUR ON W2 OR $53 PER HOUR ON C2C";
        var request = LowballRules.Named(new DeclineRequest(DeclineClass.Rate, "Dot Net Developer", "Mina", shouted) { Figure = shouted[7..] }, shouted);
        Assert.Null(LowballRules.Below(request, shouted, PayAsk.Read(Numbers)));
        string text = Lowball.LinkedIn(request, false, "abc123");
        Assert.Contains("The $42 per hour on W2 or $53 per hour on C2C sits below my range.", text, StringComparison.Ordinal);
        Assert.Empty(Lowball.Check(text, request, "abc123"));
    }

    [Fact]
    public async Task A_conversation_a_Gmail_notice_s_item_already_covers_is_skipped()
    {
        using var scratch = Folder();
        var notice = new Mail("m9", "t9", "\"Mina Torr, PRC via LinkedIn\" <messaging-digest-noreply@linkedin.com>", "Mina just messaged you", Now.AddMinutes(-30), "1 new message");
        await PassAsync(scratch, minutes: -10, mails: notice);
        Assert.True(scratch.Has(ReplyDraft.ReadyPath("m9")));
        scratch.Write($"{ReplyDraft.Folder}/20261217-164000Z-m9-DONE.md", "no reply: not a decided no\n");
        Spool(scratch, Conversation(at: "2026-12-17T16:16:00+00:00"));

        Assert.Equal(0, (await PassAsync(scratch, mails: notice)).Inbox);
        Assert.False(scratch.Has(ReplyDraft.ReadyPath(Id)));
        Assert.Contains($"linkedin inbox {Id}: covered by the item of m9", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
        Assert.True(scratch.Has(InboxRead.DonePath(Id)));
    }

    [Fact]
    public async Task An_item_for_an_earlier_message_does_not_cover_a_later_one()
    {
        using var scratch = Folder();
        var notice = new Mail("m9", "t9", "\"Mina Torr via LinkedIn\" <messaging-digest-noreply@linkedin.com>", "Mina just messaged you", Now.AddMinutes(-110), "1 new message");
        await PassAsync(scratch, minutes: -100, mails: notice);
        scratch.Write($"{ReplyDraft.Folder}/20261217-151000Z-m9-DONE.md", "no reply: not a decided no\n");
        Spool(scratch, Conversation(at: "2026-12-17T16:30:00+00:00"));

        Assert.Equal(1, (await PassAsync(scratch)).Inbox);
    }

    [Theory]
    [InlineData("The contract pays $100/hr on W2.", "pay at or above the ask")]
    [InlineData("Base is $190,000 a year.", "pay at or above the ask")]
    [InlineData("The range is $150K to $190K.", "pay at or above the ask")]
    public async Task Pay_at_or_above_the_ask_is_left_unread_for_Steve(string newest, string why)
    {
        using var scratch = Folder();
        Spool(scratch, Conversation(newest: newest));

        Assert.Equal(0, (await PassAsync(scratch)).Inbox);
        Assert.False(scratch.Has(ReplyDraft.ReadyPath(Id)));
        Assert.Contains($"linkedin inbox {Id}: {why}, left unread for Steve", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Vic Example", "Some Other Firm")]
    [InlineData("Nan Hale", "Greylake")]
    public async Task A_blacklisted_sender_or_firm_gets_nothing(string person, string company)
    {
        using var scratch = Folder();
        Spool(scratch, Conversation(person, company));

        Assert.Equal(0, (await PassAsync(scratch)).Inbox);
        Assert.False(scratch.Has(ReplyDraft.ReadyPath(Id)));
        Assert.Contains($"linkedin inbox {Id}: blacklisted", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
    }

    [Fact]
    public async Task In_shadow_the_pass_lists_what_it_would_queue_and_writes_no_item()
    {
        using var scratch = Folder();
        Spool(scratch, Conversation());

        Assert.Equal(1, (await PassAsync(scratch, on: false)).Inbox);
        Assert.False(scratch.Has(ReplyDraft.ReadyPath(Id)));
        Assert.False(scratch.Has(ReplyDraft.Marker(Id)));
        Assert.True(scratch.Has(InboxRead.ShadowPath(Id)));
        string[] would = scratch.Text(InboxRead.WouldPath(Day)).Trim().Split('\t');
        Assert.Equal((Id, "Mina Torr", "Corvane Resourcing"), (would[1], would[2], would[3]));
        Assert.Contains("$42 per hour", would[5], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_no_that_is_not_its_class_after_all_writes_Steve_nothing_and_opens_no_browser_item()
    {
        using var scratch = Folder();
        Spool(scratch, Conversation());
        await PassAsync(scratch);
        scratch.Write(DeclineRequest.Path(Id), "{\"class\":\"B\",\"first_name\":\"Mina\",\"role\":\"Dot Net Developer\",\"quote\":\"words nobody wrote $42/hr\",\"figure\":\"$42/hr\",\"thread_url\":\"" + Url + "\"}");
        await PassAsync(scratch, minutes: 5);

        Assert.False(scratch.Has(ReplyDraft.HeldReadyPath(Id)));
        Assert.True(scratch.Has(ReplyDraft.SkippedPath(Id)));
        Assert.Contains("left unread for Steve", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
        Assert.False(scratch.Has(DeclineLedger.SentPath(Day)));
    }

    [Fact]
    public async Task A_no_a_gate_holds_is_made_ready_for_LinkedIn_without_asking_Gmail_for_its_thread()
    {
        using var scratch = Folder();
        scratch.Write(ReplyDraft.Card, "# TODAY\n");
        Spool(scratch, Conversation(person: "Rae Friend"));
        await PassAsync(scratch);
        scratch.Write(DeclineRequest.Path(Id), "{\"class\":\"B\",\"first_name\":\"Rae\",\"role\":\"Dot Net Developer\",\"quote\":\"" + Rate + "\",\"figure\":\"$42 per hour on W2 or $53 per hour on C2C\",\"thread_url\":\"" + Url + "\"}");
        await PassAsync(scratch, minutes: 5);

        Assert.True(scratch.Has(ReplyDraft.LinkedInPath(Id)));
        Assert.Contains("held by a named referral or a friend", scratch.Text(ReplyDraft.Card), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_item_s_screened_close_rows_the_sender_and_archives_nothing_in_Gmail()
    {
        using var scratch = Folder();
        Spool(scratch, Conversation());
        await PassAsync(scratch);
        scratch.Write(ReplyDraft.ScreenedPath(Id), "screened: RED FLAG: RED (F3)\n");
        await PassAsync(scratch, minutes: 5);

        Assert.True(scratch.Has(ReplyDraft.StalePath(Id)));
        Assert.Contains("left unread on LinkedIn", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("li0123456789abcd", "https://www.linkedin.com/messaging/thread/2-a==/", "Mina Torr", true)]
    [InlineData("li0123456789abcd", "https://evil.test/messaging/thread/2-a==/", "Mina Torr", false)]
    [InlineData("li0123456789abcd", "https://www.linkedin.com/messaging/thread/new/", "Mina Torr", false)]
    [InlineData("../../TODAY", "https://www.linkedin.com/messaging/thread/2-a==/", "Mina Torr", false)]
    [InlineData("li0123456789abcd", "https://www.linkedin.com/messaging/thread/2-a==/", "", false)]
    public void A_file_reads_only_with_the_box_s_id_a_conversation_s_address_and_a_person(string id, string url, string person, bool reads) =>
        Assert.Equal(reads, InboxRead.Read(Conversation(person, id: id, url: url)) is not null);

    [Fact]
    public async Task A_file_that_does_not_read_is_set_aside_and_logged_once()
    {
        using var scratch = Folder();
        Spool(scratch, "{not json");
        await PassAsync(scratch);
        await PassAsync(scratch, minutes: 5);

        Assert.Single(scratch.Text(ReplyDraft.Log).Split('\n'), l => l.Contains($"linkedin inbox {Id}: the file does not read", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Call me on 8329530711. " + Rate, 1)]
    [InlineData("We are a $3,000,000,000 a year business. " + Rate, 0)]
    public async Task A_number_too_large_for_pay_never_stops_the_pass(string newest, int queued)
    {
        using var scratch = Folder();
        Spool(scratch, Conversation(newest: newest));

        Assert.Equal(queued, (await PassAsync(scratch)).Inbox);
        Assert.True(scratch.Has(InboxRead.DonePath(Id)));
    }

    [Fact]
    public async Task A_conversation_shadow_set_aside_is_read_again_once_the_switch_is_on()
    {
        using var scratch = Folder();
        Spool(scratch, Conversation());
        await PassAsync(scratch, on: false);

        Assert.Equal(1, (await PassAsync(scratch, minutes: 5)).Inbox);
        Assert.True(scratch.Has(ReplyDraft.ReadyPath(Id)));
        Assert.False(scratch.Has(InboxRead.ShadowPath(Id)));
        Assert.Equal(0, (await PassAsync(scratch, minutes: 10)).Inbox);
    }

    [Fact]
    public async Task A_message_older_than_two_days_is_left_for_Steve()
    {
        using var scratch = Folder();
        Spool(scratch, Conversation(at: "2026-12-15T15:00:00+00:00"));

        Assert.Equal(0, (await PassAsync(scratch)).Inbox);
        Assert.Contains("older than two days, left unread for Steve", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_pass_that_stopped_between_the_marker_and_the_item_is_finished_by_the_next()
    {
        using var scratch = Folder();
        Spool(scratch, Conversation());
        await PassAsync(scratch);
        scratch.Write(ReplyDraft.TempPath(Id), scratch.Text(ReplyDraft.ReadyPath(Id)));
        File.Delete(Path.Combine(scratch.Root, ReplyDraft.ReadyPath(Id)));
        Spool(scratch, Conversation());

        Assert.Equal(1, (await PassAsync(scratch, minutes: 5)).Inbox);
        Assert.True(scratch.Has(ReplyDraft.ReadyPath(Id)));
        Assert.False(scratch.Has(ReplyDraft.TempPath(Id)));
        Assert.True(scratch.Has(InboxRead.DonePath(Id)));
    }

    [Fact]
    public async Task A_long_conversation_keeps_its_newest_words_in_the_marker()
    {
        using var scratch = Folder();
        string old = string.Concat(Enumerable.Repeat("an older message of theirs. ", 300));
        Spool(scratch, Conversation().Replace("\"text\":\"", "\"text\":\"" + old, StringComparison.Ordinal));

        Assert.Equal(1, (await PassAsync(scratch)).Inbox);
        Assert.Contains(Rate, scratch.Text(ReplyDraft.Marker(Id)), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Newest_words_too_long_for_the_marker_are_left_for_Steve()
    {
        using var scratch = Folder();
        Spool(scratch, Conversation(newest: Rate + string.Concat(Enumerable.Repeat(" and more words", 300))));

        Assert.Equal(0, (await PassAsync(scratch)).Inbox);
        Assert.Contains("too long to read whole, left unread for Steve", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
    }

    [Fact]
    public void The_health_route_lists_LINKEDIN_INBOX_READ_shadow_until_it_says_on()
    {
        string? before = Environment.GetEnvironmentVariable(InboxRead.Setting);
        try
        {
            Environment.SetEnvironmentVariable(InboxRead.Setting, null);
            Assert.Equal("shadow", MergerWatch.Switches()["LINKEDIN_INBOX_READ"]);
            Environment.SetEnvironmentVariable(InboxRead.Setting, "on");
            Assert.Equal("on", MergerWatch.Switches()["LINKEDIN_INBOX_READ"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(InboxRead.Setting, before);
        }
    }

    /// <summary>The rows in memory, refusing what the table's columns refuse.</summary>
    private sealed class Table : IReplyDraftRows
    {
        public Dictionary<string, ReplyDraftRow> Kept { get; } = new(StringComparer.Ordinal);

        public Task<bool> ReadyAsync(CancellationToken ct) => Task.FromResult(true);

        public Task<IReadOnlyList<ReplyDraftRow>> FindAsync(IReadOnlyCollection<string> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ReplyDraftRow>>([.. ids.Where(Kept.ContainsKey).Select(id => Kept[id])]);

        public Task<IReadOnlyList<ReplyDraftRow>> QueuedAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ReplyDraftRow>>([.. Kept.Values.Where(r => r.Status == ReplyDraftRow.Queued)]);

        public Task UpsertAsync(ReplyDraftRow row, DateTimeOffset at, CancellationToken ct)
        {
            if (row.MessageId.Length > 32 || row.ThreadId?.Length > 32)
            {
                throw new InvalidOperationException("String or binary data would be truncated in table 'jobhunt.ReplyDrafts'");
            }
            Kept[row.MessageId] = row;
            return Task.CompletedTask;
        }
    }

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed record Mail(string Id, string Thread, string From, string Subject, DateTimeOffset At, string Text);

    /// <summary>Gmail's archive, which a conversation that is not in Gmail must never reach.</summary>
    private sealed class NoArchive : IMessageArchive
    {
        public Task<bool> ArchiveAsync(string id, CancellationToken ct) =>
            InboxRead.IsId(id) ? throw new InvalidOperationException("a LinkedIn conversation has no Gmail message") : Task.FromResult(true);
    }

    /// <summary>Gmail, which fails on a thread id it does not hold, as the real one does.</summary>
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
            mails.Any(m => m.Thread == threadId)
                ? Task.FromResult<IReadOnlyList<string>>([.. mails.Where(m => m.Thread == threadId).Select(m => m.From)])
                : throw new InvalidOperationException($"Gmail has no thread {threadId}");

        public Task<bool> ThreadHasDraftAsync(string threadId, CancellationToken ct) =>
            mails.Any(m => m.Thread == threadId) ? Task.FromResult(false) : throw new InvalidOperationException($"Gmail has no thread {threadId}");
    }

    private sealed class Drafts : IReplyDraftWriter
    {
        public Task<string> CreateDraftAsync(ThreadReply reply, ReplyMail mail, CancellationToken ct) =>
            throw new InvalidOperationException("no Gmail draft is ever written for LinkedIn");
    }
}
