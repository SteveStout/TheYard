using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The draft sweep (DraftSweepPass): only a Gmail draft with a placed file is ever read, an edited one is kept and never
/// read again, each of the four dead reasons deletes and records, shadow deletes nothing, a run deletes at most 25, and a
/// second run does nothing new. Fakes at every port and a folder thrown away with the test; people are invented, at
/// example.com.
/// </summary>
public sealed class DraftSweepTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 9, 3, 2, 0, TimeSpan.Zero);

    private const string Reply = "Pat,\n\nThank you for the note. Tuesday at 10 works for me.\n\nThanks,\nSteve";

    [Fact]
    public async Task A_draft_with_no_placed_record_is_never_read_listed_or_deleted()
    {
        using var scratch = new Scratch();
        var drafts = new Drafts();
        drafts.Html["r111"] = DraftSweep.Legacy("[Note to Steve: nothing to send.]");
        Item(scratch, "m1", "r222", "pat@example.com", Now.AddDays(-1), Reply);
        drafts.Html["r222"] = DraftSweep.Legacy(Reply);

        var result = await Sweep(scratch, drafts, on: true).RunAsync(Now, CancellationToken.None);

        Assert.DoesNotContain("r111", drafts.Read);
        Assert.Empty(drafts.Deleted);
        Assert.Equal(new DraftSweepResult(0, 0, 0, 0), result);
    }

    [Fact]
    public async Task An_edited_draft_is_kept_its_row_says_so_and_it_is_never_read_again()
    {
        using var scratch = new Scratch();
        var drafts = new Drafts();
        var rows = new Rows();
        Item(scratch, "m1", "r1", "pat@example.com", Now.AddDays(-9), Reply);
        drafts.Html["r1"] = DraftSweep.Legacy(Reply.Replace("Tuesday", "Wednesday", StringComparison.Ordinal));

        var first = await Sweep(scratch, drafts, on: true, rows).RunAsync(Now, CancellationToken.None);
        var second = await Sweep(scratch, drafts, on: true, rows).RunAsync(Now.AddHours(1), CancellationToken.None);

        Assert.Equal((0, 1), (first.Retired, first.Kept));
        Assert.Empty(drafts.Deleted);
        Assert.StartsWith(DraftSweep.Edited + " ", scratch.Text(DraftSweep.KeptPath("m1")), StringComparison.Ordinal);
        Assert.Equal(("placed", "kept: edited", "r1"), (rows.Kept["m1"].Status, rows.Kept["m1"].Reason, rows.Kept["m1"].DraftId));
        Assert.Single(drafts.Read);
        Assert.Equal(new DraftSweepResult(0, 0, 0, 0), second);
    }

    [Fact]
    public async Task Each_dead_reason_deletes_the_draft_and_records_it()
    {
        using var scratch = new Scratch();
        var drafts = new Drafts();
        var rows = new Rows();
        var inbox = new Inbox();
        string note = "[Note to Steve: this asks nothing; nothing to send.]";
        Item(scratch, "m1", "r1", "alerts@ats.example.com", Now.AddDays(-1), Reply);
        Item(scratch, "m2", "r2", "lee@example.com", Now.AddDays(-2), Reply);
        Item(scratch, "m3", "r3", "kim@example.com", Now.AddDays(-8), Reply);
        Item(scratch, "m4", "r4", "ash@example.com", Now.AddDays(-3), note);
        foreach (string id in new[] { "r1", "r2", "r3" })
        {
            drafts.Html[id] = DraftSweep.Legacy(Reply);
        }
        drafts.Html["r4"] = DraftSweep.Legacy(note);
        inbox.Senders["t-m2"] = ["Lee Park <lee@example.com>", $"Steve <{HumanMail.Steve}>"];

        var result = await Sweep(scratch, drafts, on: true, rows, inbox).RunAsync(Now, CancellationToken.None);

        Assert.Equal(new DraftSweepResult(4, 0, 0, 0), result);
        Assert.Equal(["r3", "r4", "r2", "r1"], drafts.Deleted);
        Assert.Equal([DraftSweep.Machine, DraftSweep.Answered, DraftSweep.Old, DraftSweep.Note],
            new[] { "m1", "m2", "m3", "m4" }.Select(id => scratch.Text(DraftSweep.RetiredPath(id)).Split(" 20", 2)[0]).ToArray());
        Assert.Equal("retired: " + DraftSweep.Answered, rows.Kept["m2"].Reason);
        Assert.Equal(ReplyDraftRow.Placed, rows.Kept["m2"].Status);
        string log = scratch.Text(ReplyDraft.Log);
        Assert.Contains("retired draft r3 for m3: seven days unsent; deleted in Gmail, nothing sent", log, StringComparison.Ordinal);
        Assert.Equal(4, log.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.False(scratch.Has(DraftSweep.WouldPath(Now)));
    }

    [Fact]
    public async Task A_live_draft_to_a_person_is_left_and_read_again_next_run()
    {
        using var scratch = new Scratch();
        var drafts = new Drafts();
        Item(scratch, "m1", "r1", "pat@example.com", Now.AddDays(-2), Reply);
        drafts.Html["r1"] = DraftSweep.Legacy(Reply);

        var first = await Sweep(scratch, drafts, on: true).RunAsync(Now, CancellationToken.None);
        await Sweep(scratch, drafts, on: true).RunAsync(Now.AddHours(1), CancellationToken.None);

        Assert.Equal(new DraftSweepResult(0, 0, 0, 0), first);
        Assert.Empty(drafts.Deleted);
        Assert.False(scratch.Has(DraftSweep.RetiredPath("m1")) || scratch.Has(DraftSweep.KeptPath("m1")));
        Assert.Equal(["r1", "r1"], drafts.Read);
    }

    [Fact]
    public async Task Shadow_deletes_nothing_marks_nothing_and_writes_each_draft_once_a_day()
    {
        using var scratch = new Scratch();
        var drafts = new Drafts();
        var rows = new Rows();
        Item(scratch, "m1", "r1", "alerts@ats.example.com", Now.AddDays(-1), Reply);
        Item(scratch, "m2", "r2", "pat@example.com", Now.AddDays(-9), Reply);
        Item(scratch, "m3", "r3", "kim@example.com", Now.AddDays(-9), Reply);
        drafts.Html["r1"] = DraftSweep.Legacy(Reply);
        drafts.Html["r2"] = DraftSweep.Legacy(Reply + "\nP.S. edited");

        var first = await Sweep(scratch, drafts, on: false, rows).RunAsync(Now, CancellationToken.None);
        var second = await Sweep(scratch, drafts, on: false, rows).RunAsync(Now.AddHours(1), CancellationToken.None);

        Assert.Equal(new DraftSweepResult(1, 1, 1, 0), first);
        Assert.Equal(new DraftSweepResult(0, 0, 0, 0), second);
        Assert.Empty(drafts.Deleted);
        Assert.Empty(rows.Kept);
        Assert.False(scratch.Has(DraftSweep.RetiredPath("m1")) || scratch.Has(DraftSweep.KeptPath("m2")) || scratch.Has(ReplyDraft.Log));
        string[] lines = scratch.Text(DraftSweep.WouldPath(Now)).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(["kept\tr2\tm2", "would-retire\tr3\tm3", "would-retire\tr1\tm1"], lines.Select(l => string.Join('\t', l.Split('\t')[..3])).ToArray());
        Assert.EndsWith("\talerts@ats.example.com\t" + DraftSweep.Machine, lines[2], StringComparison.Ordinal);
        Assert.EndsWith("\tkim@example.com\t" + DraftSweep.Gone, lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task One_run_deletes_at_most_twenty_five_oldest_first_and_the_next_run_takes_the_rest()
    {
        using var scratch = new Scratch();
        var drafts = new Drafts();
        for (int i = 0; i < 30; i++)
        {
            Item(scratch, $"m{i:00}", $"r{i:00}", "alerts@ats.example.com", Now.AddDays(-1).AddMinutes(-i), Reply);
            drafts.Html[$"r{i:00}"] = DraftSweep.Legacy(Reply);
        }

        var first = await Sweep(scratch, drafts, on: true).RunAsync(Now, CancellationToken.None);

        Assert.Equal(DraftSweep.Most, first.Retired);
        Assert.Equal("r29", drafts.Deleted[0]);
        Assert.DoesNotContain("r00", drafts.Deleted);
        var second = await Sweep(scratch, drafts, on: true).RunAsync(Now.AddHours(1), CancellationToken.None);
        Assert.Equal(5, second.Retired);
        Assert.Equal(30, drafts.Deleted.Distinct().Count());
        var third = await Sweep(scratch, drafts, on: true).RunAsync(Now.AddHours(2), CancellationToken.None);
        Assert.Equal(new DraftSweepResult(0, 0, 0, 0), third);
        Assert.Equal(30, drafts.Read.Count);
    }

    [Fact]
    public async Task A_hashed_draft_is_told_by_its_hash_and_a_gone_one_is_recorded_without_a_delete()
    {
        using var scratch = new Scratch();
        var drafts = new Drafts();
        string html = "<div>Pat,</div><div><br></div><div>Tuesday works.</div>";
        Item(scratch, "m1", "r1", "pat@example.com", Now.AddDays(-8), "draft file that no longer matches");
        Item(scratch, "m2", "r2", "kim@example.com", Now.AddDays(-8), Reply);
        scratch.Write(CallWatchPass.PlacedPath, $"r1\t{DraftDrop.Hash(html)}\tm1\n");
        drafts.Html["r1"] = html + "\r\n";

        var result = await Sweep(scratch, drafts, on: true).RunAsync(Now, CancellationToken.None);

        Assert.Equal(new DraftSweepResult(1, 0, 1, 0), result);
        Assert.Equal(["r1"], drafts.Deleted);
        Assert.StartsWith(DraftSweep.Gone, scratch.Text(DraftSweep.RetiredPath("m2")), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_drop_folder_draft_is_swept_by_its_placed_file_and_a_deleted_one_is_never_read()
    {
        using var scratch = new Scratch();
        var drafts = new Drafts();
        string html = "<div>Pat,</div><div>[Note to Steve: check the date.]</div>";
        scratch.Write(DraftDrop.PlacedPath("20261208T010000Z-chat"), $"draft=r5\nplaced={Now.AddDays(-1):O}\nlane=chat\nto=pat@example.com\nthread=t9\nhtml_sha256={DraftDrop.Hash(html)}\n");
        scratch.Write(DraftDrop.PlacedPath("20261201T010000Z-chat"), $"draft=r6\nplaced={Now.AddDays(-8):O}\nto=pat@example.com\nhtml_sha256=x\ndeleted={Now.AddDays(-7):O} by another\n");
        drafts.Html["r5"] = html;
        drafts.Html["r6"] = html;

        var result = await Sweep(scratch, drafts, on: true).RunAsync(Now, CancellationToken.None);

        Assert.Equal(1, result.Retired);
        Assert.Equal(["r5"], drafts.Read);
        Assert.Equal(["r5"], drafts.Deleted);
        Assert.Contains("deleted=" + Now.ToString("O") + " by the draft sweep: " + DraftSweep.Note, scratch.Text(DraftDrop.PlacedPath("20261208T010000Z-chat")), StringComparison.Ordinal);
    }

    [Fact]
    public void The_rules_read_the_placed_files_the_old_placer_and_the_switch()
    {
        Assert.Equal(new PlacedDraft("r-42", "m1", new DateTimeOffset(2026, 11, 19, 20, 52, 0, TimeSpan.Zero), false), DraftSweep.Read("m1", "r-42 2026-11-19T20:52:00.0000000+00:00\n"));
        Assert.Null(DraftSweep.Read("m1", "linkedin: text ready 2026-12-04T13:47:00.0000000+00:00\n"));
        Assert.Equal("Pat &amp; Lee,<br><br>It&#39;s set.", DraftSweep.Legacy("\r\nPat & Lee,\r\n\r\nIt's set.\n"));
        Assert.True(DraftSweep.Unedited("<div>Pat,</div>\n<div>Hi</div>", null, "Pat,<br>Hi"));
        Assert.False(DraftSweep.Unedited("Pat,<br>Hi there", null, "Pat,<br>Hi"));
        Assert.False(DraftSweep.Unedited("Pat,<br>Hi", null, null));
        Assert.Equal((DraftSweep.Shadow, DraftSweep.Shadow, DraftSweep.On), (DraftSweep.Mode(null), DraftSweep.Mode("off"), DraftSweep.Mode(" On ")));
        Assert.Equal((true, false), (DraftSweep.Due(Now), DraftSweep.Due(Now.AddMinutes(5))));
        Assert.Null(DraftSweep.Dead("pat@example.com", "Re: the role", Now.AddDays(-6), Now, "Pat,<br>Hi"));
        Assert.Equal(DraftSweep.Note, DraftSweep.Dead("pat@example.com", "Re: the role", Now, Now, "Pat,<br>OBJECTIVE: book the call"));
    }

    [Fact]
    public void The_health_route_reads_the_switch_as_the_pass_does()
    {
        string? before = Environment.GetEnvironmentVariable(DraftSweep.Setting);
        try
        {
            Environment.SetEnvironmentVariable(DraftSweep.Setting, null);
            Assert.Equal("shadow", MergerWatch.Switches()[DraftSweep.Setting]);
            Environment.SetEnvironmentVariable(DraftSweep.Setting, "on");
            Assert.Equal("on", MergerWatch.Switches()[DraftSweep.Setting]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(DraftSweep.Setting, before);
        }
    }

    private static DraftSweepPass Sweep(Scratch scratch, Drafts drafts, bool on, Rows? rows = null, Inbox? inbox = null) =>
        new(scratch.Store, inbox ?? new Inbox(), drafts, on) { Rows = rows is null ? null : new ReplyDraftLedger(rows) };

    /// <summary>A reply item as the pass leaves it once placed: its marker, its draft file and its placed file.</summary>
    private static void Item(Scratch scratch, string id, string draft, string to, DateTimeOffset placed, string body)
    {
        scratch.Write(ReplyDraft.Marker(id), $"id={id}\nthread=t-{id}\nto={to}\nsubject=Re: the role\n---\nHello\n");
        scratch.Write(ReplyDraft.DraftPath(id), body + "\n");
        scratch.Write(ReplyDraft.PlacedPath(id), $"{draft} {placed:O}\n");
    }

    private sealed class Drafts : ICallDrafts
    {
        public Dictionary<string, string> Html { get; } = new(StringComparer.Ordinal);

        public List<string> Read { get; } = [];

        public List<string> Deleted { get; } = [];

        public Task<IReadOnlyList<DraftSeen>> ToAsync(string address, CancellationToken ct) => throw new InvalidOperationException("the sweep never lists drafts");

        public Task<string?> ReadHtmlAsync(string draftId, CancellationToken ct)
        {
            Read.Add(draftId);
            return Task.FromResult(Deleted.Contains(draftId) ? null : Html.GetValueOrDefault(draftId));
        }

        public Task DeleteDraftAsync(string draftId, CancellationToken ct)
        {
            Deleted.Add(draftId);
            return Task.CompletedTask;
        }
    }

    private sealed class Inbox : IInboxReader
    {
        public Dictionary<string, string[]> Senders { get; } = new(StringComparer.Ordinal);

        public Task<IReadOnlyList<string>> FindAsync(MailSearch search, int max, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);

        public Task<InboxMessage> ReadAsync(string id, CancellationToken ct) => throw new InvalidOperationException("the sweep reads no message");

        public Task<IReadOnlyList<string>> ThreadSendersAsync(string threadId, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<string>>(Senders.GetValueOrDefault(threadId) ?? ["Pat Lane <pat@example.com>"]);
    }

    /// <summary>The rows in memory, as the table would keep them.</summary>
    private sealed class Rows : IReplyDraftRows
    {
        public Dictionary<string, ReplyDraftRow> Kept { get; } = new(StringComparer.Ordinal);

        public Task<bool> ReadyAsync(CancellationToken ct) => Task.FromResult(true);

        public Task<IReadOnlyList<ReplyDraftRow>> FindAsync(IReadOnlyCollection<string> ids, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<ReplyDraftRow>>([.. ids.Where(Kept.ContainsKey).Select(id => Kept[id])]);

        public Task<IReadOnlyList<ReplyDraftRow>> QueuedAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<ReplyDraftRow>>([]);

        public Task UpsertAsync(ReplyDraftRow row, DateTimeOffset at, CancellationToken ct)
        {
            Kept[row.MessageId] = row;
            return Task.CompletedTask;
        }
    }
}
