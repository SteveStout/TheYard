using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The reply pass's rows, which decide: every decision is written as a row in an in-memory row store, an id with a row
/// is settled by it without asking the share, an id the files settled with no row gets one by reading through, a draft
/// is looked for only while its row is queued, a pass with nothing new asks the share at most twice, a row store that
/// fails never stops the pass and hands the decisions back to the files, and the table is asked for once while it is
/// there and once an hour while it is not. No database runs here (RULE 79).
/// </summary>
public sealed partial class ReplyDraftTests
{
    [Fact]
    public async Task Every_decision_the_files_make_is_written_as_a_row_and_the_files_still_decide()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        var rows = new Rows();

        var pass = await new ReplyDrafts(scratch.Store, Mailbox(), null, new Fixed(Now)) { Rows = new ReplyDraftLedger(rows) }.RunAsync(CancellationToken.None);

        Assert.Equal(new ReplyDraftPass(6, 1, 1, 0, 0, 2, Rows: 3, Mismatch: 0, SqlError: 0), pass);
        Assert.True(scratch.Has("dispatch/ready/12-replydraft-m1.md"));
        Assert.True(scratch.Has("inbox-pass/reply-drafts/m2.skipped"));
        Assert.Equal(new ReplyDraftRow("m1", "t1", ReplyDraftRow.Queued), rows.Kept["m1"]);
        Assert.Equal(new ReplyDraftRow("m2", "t2", ReplyDraftRow.Skipped, "not a job thread"), rows.Kept["m2"]);
        Assert.Equal(ReplyDraftRow.Skipped, rows.Kept["m6"].Status);
        Assert.Equal(3, rows.Kept.Count);

        scratch.Write("inbox-pass/reply-drafts/m1.draft.md", "Dana,\n\nThursday works.\n\nThanks,\nSteve\n");
        var live = await new ReplyDrafts(scratch.Store, Mailbox(), new Drafts(), new Fixed(Now.AddMinutes(5))) { Rows = new ReplyDraftLedger(rows) }.RunAsync(CancellationToken.None);

        Assert.Equal((1, 3, 0, 0), (live.Placed, live.Rows, live.Mismatch, live.SqlError));
        Assert.Equal(new ReplyDraftRow("m1", "t1", ReplyDraftRow.Placed, null, "r-1"), rows.Kept["m1"]);
        Assert.Equal(Now.AddMinutes(5), rows.At["m1"]);
    }

    [Fact]
    public async Task An_id_the_files_settled_with_no_row_gets_its_row_and_then_the_row_decides()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        await new ReplyDrafts(scratch.Store, Mailbox(), null, new Fixed(Now)).RunAsync(CancellationToken.None);
        var rows = new Rows();

        var read = await new ReplyDrafts(scratch.Store, Mailbox(), null, new Fixed(Now.AddMinutes(5))) { Rows = new ReplyDraftLedger(rows) }.RunAsync(CancellationToken.None);

        Assert.Equal((0, 1, 3, 0), (read.Queued, read.Already, read.Rows, read.Mismatch));
        Assert.Equal(new ReplyDraftRow("m1", "t1", ReplyDraftRow.Queued), rows.Kept["m1"]);
        Assert.Equal(new ReplyDraftRow("m6", "t6", ReplyDraftRow.Skipped), rows.Kept["m6"]);

        rows.Kept["m4"] = new ReplyDraftRow("m4", "t4", ReplyDraftRow.Skipped);
        var mail = Mailbox();
        var again = await new ReplyDrafts(scratch.Store, mail, null, new Fixed(Now.AddMinutes(10))) { Rows = new ReplyDraftLedger(rows) }.RunAsync(CancellationToken.None);

        Assert.Equal((4, 0, 1), (again.Rows, again.Mismatch, again.Already));
        Assert.DoesNotContain("m4", mail.Reads);  // settled by its row: not read again, though no file says so
    }

    [Fact]
    public async Task A_pass_with_nothing_new_asks_the_share_at_most_twice_and_places_from_the_queued_rows()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        var rows = new Rows();
        var writer = new Drafts();
        await new ReplyDrafts(scratch.Store, Mailbox(), writer, new Fixed(Now)) { Rows = new ReplyDraftLedger(rows), Backfill = true }.RunAsync(CancellationToken.None);
        scratch.Write("inbox-pass/reply-drafts/m1.draft.md", "Dana,\n\nThursday works.\n\nThanks,\nSteve\n");

        var placing = new CountingStore(scratch.Store);
        var placed = await new ReplyDrafts(placing, Mailbox(), writer, new Fixed(Now.AddMinutes(5))) { Rows = new ReplyDraftLedger(rows) }.RunAsync(CancellationToken.None);
        Assert.Equal(1, placed.Placed);
        Assert.Equal(new ReplyDraftRow("m1", "t1", ReplyDraftRow.Placed, null, "r-1"), rows.Kept["m1"]);

        var quiet = new CountingStore(scratch.Store);
        var idle = await new ReplyDrafts(quiet, Mailbox(), writer, new Fixed(Now.AddMinutes(10))) { Rows = new ReplyDraftLedger(rows) }.RunAsync(CancellationToken.None);
        Assert.Equal((0, 0, 0), (idle.Queued, idle.Placed, idle.SqlError));
        Assert.InRange(quiet.Calls, 0, 2);
        Assert.Single(writer.Made);
    }

    [Fact]
    public async Task A_first_pass_gives_an_open_marker_with_no_row_its_row_so_its_draft_is_placed()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        await new ReplyDrafts(scratch.Store, Mailbox(), null, new Fixed(Now)).RunAsync(CancellationToken.None);  // queued before the rows
        scratch.Write("inbox-pass/reply-drafts/m1.draft.md", "Dana,\n\nThursday works.\n\nThanks,\nSteve\n");
        var rows = new Rows();
        var writer = new Drafts();

        var pass = await new ReplyDrafts(scratch.Store, new Inbox(), writer, new Fixed(Now.AddHours(3))) { Rows = new ReplyDraftLedger(rows), Backfill = true }.RunAsync(CancellationToken.None);

        Assert.Equal(1, pass.Placed);  // the message is out of the window; only its backfilled row brought it back
        Assert.Equal(ReplyDraftRow.Placed, rows.Kept["m1"].Status);
        Assert.False(rows.Kept.ContainsKey("m2"));  // a skipped file needs no row: it is settled and never placed
    }

    [Fact]
    public async Task The_backfill_takes_no_DONE_note_for_a_marker_so_the_firing_keeps_its_rows()
    {
        // 15:07 UTC 11/28, the first firing on the rows: the items' DONE notes beside the markers were read as markers,
        // their names overran the table's key, and the firing fell back to its files with sql_error=1.
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        scratch.Write("inbox-pass/reply-drafts/a1b2c3d4e5f60718.md", "id=a1b2c3d4e5f60718\n");
        scratch.Write("inbox-pass/reply-drafts/20261112-194700Z-a1b2c3d4e5f60718-DONE.md", "# DONE\n");
        var rows = new Rows();

        var pass = await new ReplyDrafts(scratch.Store, new Inbox(), null, new Fixed(Now)) { Rows = new ReplyDraftLedger(rows), Backfill = true }.RunAsync(CancellationToken.None);

        Assert.Equal(0, pass.SqlError);
        Assert.Equal(["a1b2c3d4e5f60718"], rows.Kept.Keys);
        Assert.Equal(ReplyDraftRow.Queued, rows.Kept["a1b2c3d4e5f60718"].Status);
        Assert.False(ReplyDraftRow.IsMessageId("20261112-194700Z-a1b2c3d4e5f60718-DONE"));
    }

    [Fact]
    public async Task A_queued_row_whose_files_say_placed_is_moved_to_match_and_counted()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        var rows = new Rows();
        rows.Kept["q1"] = new ReplyDraftRow("q1", "tq", ReplyDraftRow.Queued);
        scratch.Write("inbox-pass/reply-drafts/q1.md", "id=q1\n");
        scratch.Write("inbox-pass/reply-drafts/q1.placed", "r-9 2026-11-11T15:00:00Z\n");

        var pass = await new ReplyDrafts(scratch.Store, new Inbox(), new Drafts(), new Fixed(Now)) { Rows = new ReplyDraftLedger(rows) }.RunAsync(CancellationToken.None);

        Assert.Equal((0, 1), (pass.Placed, pass.Mismatch));
        Assert.Equal(ReplyDraftRow.Placed, rows.Kept["q1"].Status);
    }

    [Fact]
    public async Task A_row_store_that_fails_never_stops_the_pass_and_is_counted_once()
    {
        using var scratch = new Scratch();
        scratch.Master(Tracker);
        var rows = new Rows { Fail = true };

        var pass = await new ReplyDrafts(scratch.Store, Mailbox(), null, new Fixed(Now)) { Rows = new ReplyDraftLedger(rows) }.RunAsync(CancellationToken.None);

        Assert.Equal(new ReplyDraftPass(6, 1, 1, 0, 0, 2, Rows: 0, Mismatch: 0, SqlError: 1), pass);
        Assert.Equal(1, rows.Calls);
        Assert.True(scratch.Has("dispatch/ready/12-replydraft-m1.md"));
        Assert.True(scratch.Has("inbox-pass/reply-drafts/m1.md"));
        Assert.True(scratch.Has("inbox-pass/reply-drafts/m6.skipped"));
    }

    [Fact]
    public void The_files_say_skipped_then_placed_then_stale_then_queued()
    {
        var names = new HashSet<string>(["a.md", "a.placed", "b.md", "b.stale", "c.md", "d.skipped", "e.draft.md"], StringComparer.Ordinal);
        Assert.Equal(
            [ReplyDraftRow.Placed, ReplyDraftRow.Stale, ReplyDraftRow.Queued, ReplyDraftRow.Skipped, null],
            new[] { "a", "b", "c", "d", "e" }.Select(id => ReplyDraftRow.FromFiles(id, names)));
    }

    [Fact]
    public async Task The_table_is_asked_for_once_while_it_is_there_and_once_an_hour_while_it_is_not()
    {
        int asked = 0;
        bool there = false;
        Task<bool> Ask(CancellationToken ct)
        {
            asked++;
            return Task.FromResult(there);
        }
        var table = new ReplyDraftSwitch(TimeSpan.FromHours(1));

        Assert.False(await table.PresentAsync(Ask, Now, CancellationToken.None));
        there = true;
        Assert.False(await table.PresentAsync(Ask, Now.AddMinutes(59), CancellationToken.None));
        Assert.Equal(1, asked);
        Assert.True(await table.PresentAsync(Ask, Now.AddMinutes(60), CancellationToken.None));
        there = false;
        Assert.True(await table.PresentAsync(Ask, Now.AddHours(5), CancellationToken.None));
        Assert.Equal(2, asked);
    }

    [Fact]
    public void Every_column_the_rows_name_is_declared_by_the_sql_project_and_the_table_holds_no_mail_text()
    {
        string table = File.ReadAllText(Path.Combine(Repo(), "functions", "JobHunt.Database", "Tables", "ReplyDrafts.sql"));
        var declared = TableColumn().Matches(table).Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(["MessageId", "ThreadId", "Status", "Reason", "DraftId", "CreatedAt", "UpdatedAt"], declared);
        Assert.Contains("CHECK ([Status] IN ('skipped', 'queued', 'placed', 'stale'))", table, StringComparison.Ordinal);
        Assert.Contains($"[MessageId] varchar({ReplyDraftRow.IdWidth})", table, StringComparison.Ordinal);
        Assert.Contains("CREATE INDEX [IX_ReplyDrafts_Queued] ON [jobhunt].[ReplyDrafts] ([Status]) WHERE [Status] = 'queued';", table, StringComparison.Ordinal);
        Assert.Equal(["placed", "queued", "skipped", "stale"],
            typeof(ReplyDraftRow).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).Order(StringComparer.Ordinal));

        var statements = typeof(SqlReplyDraftRows).Assembly.GetType("JobHunt.Infrastructure.Features.Ats.ReplyDraftSql", throwOnError: true)!
            .GetFields(BindingFlags.NonPublic | BindingFlags.Static).Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).ToList();
        var named = statements.SelectMany(sql => RowColumn().Matches(sql)).Select(m => m.Groups[1].Value)
            .Where(name => name is not ("jobhunt" or "ReplyDrafts" or "value")).Distinct().ToList();
        Assert.All(named, name => Assert.Contains(name, declared));
        Assert.Equal(4, statements.Count);
        Assert.Single(statements, sql => sql.Contains("INSERT", StringComparison.Ordinal) || sql.Contains("UPDATE", StringComparison.Ordinal));
        Assert.DoesNotContain(statements, sql => sql.Contains("DELETE", StringComparison.OrdinalIgnoreCase) || sql.Contains("TRUNCATE", StringComparison.OrdinalIgnoreCase));
    }

    private static string Repo()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "functions", "JobHunt.Database")))
            {
                return dir.FullName;
            }
        }
        throw new InvalidOperationException("functions/JobHunt.Database not found above " + AppContext.BaseDirectory);
    }

    [GeneratedRegex(@"^\s*\[(\w+)\]\s+\w", RegexOptions.Multiline)]
    private static partial Regex TableColumn();

    [GeneratedRegex(@"\[(\w+)\]")]
    private static partial Regex RowColumn();

    /// <summary>The rows in memory, as the table would keep them; Fail makes every call throw as a lost database would.</summary>
    private sealed class Rows : IReplyDraftRows
    {
        public Dictionary<string, ReplyDraftRow> Kept { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, DateTimeOffset> At { get; } = new(StringComparer.Ordinal);

        public bool Fail { get; init; }

        public int Calls { get; private set; }

        public Task<bool> ReadyAsync(CancellationToken ct) => Task.FromResult(Called());

        public Task<IReadOnlyList<ReplyDraftRow>> FindAsync(IReadOnlyCollection<string> ids, CancellationToken ct)
        {
            Called();
            return Task.FromResult<IReadOnlyList<ReplyDraftRow>>([.. ids.Where(Kept.ContainsKey).Select(id => Kept[id])]);
        }

        public Task<IReadOnlyList<ReplyDraftRow>> QueuedAsync(CancellationToken ct)
        {
            Called();
            return Task.FromResult<IReadOnlyList<ReplyDraftRow>>([.. Kept.Values.Where(r => r.Status == ReplyDraftRow.Queued)]);
        }

        public Task UpsertAsync(ReplyDraftRow row, DateTimeOffset at, CancellationToken ct)
        {
            Called();
            if (row.MessageId.Length > ReplyDraftRow.IdWidth)
            {
                throw new InvalidOperationException("String or binary data would be truncated in table 'jobhunt.ReplyDrafts', column 'MessageId'");
            }
            Kept[row.MessageId] = Kept.TryGetValue(row.MessageId, out var old)
                ? row with { ThreadId = row.ThreadId ?? old.ThreadId, DraftId = row.DraftId ?? old.DraftId }
                : row;
            At[row.MessageId] = at;
            return Task.CompletedTask;
        }

        private bool Called()
        {
            Calls++;
            return Fail ? throw new InvalidOperationException("the database is gone") : true;
        }
    }
}
