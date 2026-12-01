using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The reply screen inside the reply pass, on a throwaway folder and a fake inbox (RULE 79): on, a screened message gets
/// no marker, no item and no draft, one tracker row a company in 30 days, one screened line and the archive; in shadow
/// the pass does exactly what it did before and writes what it would screen; one flag rides in the marker; an item's own
/// screened close is recorded the same way. Companies, people and addresses are invented.
/// </summary>
public sealed class ReplyScreenPassTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 16, 0, 0, TimeSpan.Zero);

    private const string Steve = "Steve Stout <stevenstout11@gmail.com>";

    private const string Tracker = "3649,Rae Blast,Hurdle Works (Gigco),Email,11/15/2026,rae@hurdleworks.test,\"INBOUND. RED FLAG: RED, 6 flags\"\r\n"
        + "3650,Ana Cole,Tidewater Systems,Email,11/20/2026,ana@tidewater.test,\"INBOUND, a call booked\"\r\n"
        + "3655,Jo Recruit,Brightline,Email,11/28/2026,jo.recruit@gmail.com,INBOUND\r\n"
        + "3656,Vic Example,Quarry Hire,Email,11/28/2026,vic@quarryhire.test,INBOUND\r\n";

    private const string List = "| Added | Person | Address | Company | Steve's words | Why |\n|---|---|---|---|---|---|\n| 2026-09-29 15:11 CDT | Vic Example | vic@quarryhire.test | Quarry Hire LLC | \"x\" | y |\n";

    private static Mail[] Mails() => [
        new("m1", "t1", "Rae Blast <rae@hurdleworks.test>", "Paid project", Now.AddMinutes(-4), "We are hiring voice actors."),
        new("m2", "t2", "Rae Blast <rae@hurdleworks.test>", "Paid project", Now.AddMinutes(-3), "We are hiring voice actors."),
        new("m3", "t3", "Vic Example <vic@quarryhire.test>", "Ripple contract", Now.AddMinutes(-5), "Call me"),
        new("m4", "t4", "Ana Cole <ana@tidewater.test>", "Senior Software Engineer", Now.AddMinutes(-6), "Please complete the ID.me check before we submit you."),
        new("m5", "t5", "Jo Recruit <jo.recruit@gmail.com>", "Voice recording project", Now.AddMinutes(-7), "Paid at $8 per hour.\n\nJo\nBrightline Staffing"),
    ];

    private static async Task<(ReplyDraftPass Pass, Archive Archive)> RunAsync(Scratch scratch, Mail[] mails, bool on, DateTimeOffset? at = null)
    {
        var archive = new Archive();
        var pass = await new ReplyDrafts(scratch.Store, new Inbox(mails), null, new Fixed(at ?? Now)) { ScreenOn = on, Archive = archive }.RunAsync(CancellationToken.None);
        return (pass, archive);
    }

    /// <summary>The rows the screen dropped in the tracker's spool; none when it never made the folder.</summary>
    private static string[] Rows(Scratch scratch)
    {
        string folder = Path.Combine(scratch.Root, "inbox", "tracker-inbox");
        return Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
    }

    private static Scratch Folder()
    {
        var scratch = new Scratch();
        scratch.Master(Tracker);
        scratch.Write(Blacklist.File, List);
        return scratch;
    }

    [Fact]
    public async Task On_a_blacklisted_sender_leaves_no_item_one_row_one_line_and_the_archive()
    {
        using var scratch = Folder();
        var (pass, archive) = await RunAsync(scratch, [Mails()[2]], on: true);

        Assert.False(scratch.Has("inbox-pass/reply-drafts/m3.md"));
        Assert.False(scratch.Has("dispatch/ready/12-replydraft-m3.md"));
        Assert.True(scratch.Has("inbox-pass/reply-drafts/m3.skipped"));
        string row = Assert.Single(Rows(scratch));
        Assert.Contains("BLACKLISTED, no reply", File.ReadAllText(row), StringComparison.Ordinal);
        Assert.Equal(["m3"], archive.Done);
        Assert.Contains("\tm3\tvic@quarryhire.test\tQuarry Hire\tblacklist\t", scratch.Text(ReplyScreen.ScreenedPath(new DateOnly(2026, 11, 30))), StringComparison.Ordinal);
        Assert.Equal((0, 1), (pass.Queued, pass.Screened));
    }

    [Fact]
    public async Task On_a_carried_verdict_screens_every_copy_and_rows_the_company_once()
    {
        using var scratch = Folder();
        var (pass, archive) = await RunAsync(scratch, Mails()[..2], on: true);

        Assert.Equal((0, 2), (pass.Queued, pass.Screened));
        Assert.Equal(["m1", "m2"], archive.Done.Order());
        Assert.Single(Rows(scratch));
        Assert.Contains("screened m2: red: carried from Count 3649", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
    }

    [Fact]
    public async Task On_two_first_contact_flags_screen_and_one_rides_in_the_marker()
    {
        using var scratch = Folder();
        var mails = Mails();
        var (pass, _) = await RunAsync(scratch, [mails[4], mails[3]], on: true);

        Assert.Contains("red: first contact F1 G1", scratch.Text(ReplyDraft.Log), StringComparison.Ordinal);
        Assert.False(scratch.Has("inbox-pass/reply-drafts/m5.md"));
        // A known firm that names the role: its identity ask is no flag, and it is drafted.
        Assert.True(scratch.Has("dispatch/ready/12-replydraft-m4.md"));
        Assert.DoesNotContain("flags=", scratch.Text("inbox-pass/reply-drafts/m4.md"), StringComparison.Ordinal);
        Assert.Equal(1, pass.Queued);

        using var one = Folder();
        await RunAsync(one, [mails[4] with { Text = "Paid at $8 per hour." }], on: true);
        Assert.Contains("\nflags=G1\n---\n", one.Text("inbox-pass/reply-drafts/m5.md"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_thread_Steve_wrote_in_is_never_a_first_contact()
    {
        using var scratch = Folder();
        var mails = Mails();
        Mail[] thread = [mails[4], new("m0", "t5", Steve, "Voice recording project", Now.AddDays(-1), "Tell me more")];
        var (pass, archive) = await RunAsync(scratch, thread, on: true);

        Assert.Equal((1, 0), (pass.Queued, pass.Screened));
        Assert.Empty(archive.Done);
    }

    [Fact]
    public async Task Shadow_changes_nothing_and_writes_what_it_would_screen()
    {
        using var on = Folder();
        using var shadow = Folder();
        using var before = Folder();
        var mails = Mails();
        var (pass, archive) = await RunAsync(shadow, mails, on: false);
        var plain = await new ReplyDrafts(before.Store, new Inbox(mails), null, new Fixed(Now)).RunAsync(CancellationToken.None);

        Assert.Equal(plain, pass);
        Assert.Equal(4, pass.Screened);
        Assert.Empty(archive.Done);
        Assert.Empty(Rows(shadow));
        Assert.False(shadow.Has(ReplyScreen.ScreenedPath(new DateOnly(2026, 11, 30))));
        Assert.Equal(4, shadow.Text(ReplyScreen.WouldScreenPath(new DateOnly(2026, 11, 30))).Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        foreach (string id in new[] { "m1", "m3", "m4", "m5" })
        {
            Assert.Equal(before.Has($"dispatch/ready/12-replydraft-{id}.md"), shadow.Has($"dispatch/ready/12-replydraft-{id}.md"));
        }
    }

    [Theory]
    [InlineData(true, "archived")]
    [InlineData(false, "shadow: nothing done")]
    public async Task An_item_s_screened_close_is_recorded_and_the_message_closes_with_no_draft(bool on, string done)
    {
        using var scratch = Folder();
        var mails = Mails();
        await RunAsync(scratch, [mails[3]], on: false);
        scratch.Write(ReplyDraft.ScreenedPath("m4"), "screened: FIT: CANDIDATE-PAID resume rewrite, Count 3600\n");
        var archive = new Archive();

        await new ReplyDrafts(scratch.Store, new Inbox(mails[3]), new Drafts(), new Fixed(Now.AddMinutes(5))) { ScreenOn = on, Archive = archive }.RunAsync(CancellationToken.None);

        Assert.StartsWith("screened: FIT: CANDIDATE-PAID", scratch.Text(ReplyDraft.StalePath("m4")), StringComparison.Ordinal);
        string path = on ? ReplyScreen.ScreenedPath(new DateOnly(2026, 11, 30)) : ReplyScreen.WouldScreenPath(new DateOnly(2026, 11, 30));
        string line = scratch.Text(path);
        Assert.Contains("\tm4\tana@tidewater.test\tTidewater Systems\titem\tred: FIT: CANDIDATE-PAID resume rewrite, Count 3600\t", line, StringComparison.Ordinal);
        Assert.EndsWith(done + "\n", line, StringComparison.Ordinal);
        Assert.Equal(on ? ["m4"] : [], archive.Done);
    }

    [Fact]
    public void The_item_runs_the_fit_line_before_any_reading_for_voice_and_answers_an_identity_ask_with_his_words()
    {
        string item = ReplyDraft.Item(new WaitingReply("m9", "t9", "sam@acme.test", "Sam Reed", "Re: a role", Now, "x"), live: true, Now);
        int fit = item.IndexOf("\n1. " + ReplyDraft.FitStep, StringComparison.Ordinal);
        Assert.True(fit > 0 && fit < item.IndexOf("Read /mnt/j/writing-samples.md", StringComparison.Ordinal));
        Assert.Contains("python3 /mnt/j/tools/fit_line.py --root /mnt/j --company", item, StringComparison.Ordinal);
        Assert.Contains("--address sam@acme.test", item, StringComparison.Ordinal);
        Assert.Contains("The `FIT:` line and the `RED FLAG:` line are the first two lines of your DONE note.", item, StringComparison.Ordinal);
        Assert.Contains("/mnt/j/inbox-pass/reply-drafts/m9.screened", item, StringComparison.Ordinal);
        Assert.Contains(ReplyDraft.IdentityStep + " When the message asks for a Social Security number", item, StringComparison.Ordinal);
        Assert.Contains("It never states or confirms any identity detail.", item, StringComparison.Ordinal);
        Assert.Contains("`## LEFT FOR STEVE` with the `FIT:` and `RED FLAG:` lines as its first two lines", item, StringComparison.Ordinal);
        Assert.DoesNotContain((char)0x2014, item);
    }

    [Fact]
    public void The_card_closes_with_the_screened_tally()
    {
        var inputs = new TodayInputs(new DateTime(2026, 12, 1, 7, 30, 0), null, "", new Dictionary<string, string>(), new HashSet<string>(), new Dictionary<string, string>(), "", "", "", "", "", null, "", "", [])
        {
            Screened = "2026-11-30 10:00\tm1\ta@x.test\tHurdle Works\tcarried\tred: carried from Count 3649\tarchived\n",
        };
        Assert.EndsWith("\nScreened out (1): Hurdle Works red: carried from Count 3649\n", TodayCard.Render(inputs), StringComparison.Ordinal);
        Assert.DoesNotContain("Screened out", TodayCard.Render(inputs with { Screened = "" }), StringComparison.Ordinal);
    }

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed record Mail(string Id, string Thread, string From, string Subject, DateTimeOffset At, string Text);

    private sealed class Archive : IMessageArchive
    {
        public List<string> Done { get; } = [];

        public Task<bool> ArchiveAsync(string id, CancellationToken ct)
        {
            Done.Add(id);
            return Task.FromResult(true);
        }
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
        public Task<string> CreateDraftAsync(ThreadReply reply, ReplyMail mail, CancellationToken ct) => Task.FromResult("r-1");
    }
}
