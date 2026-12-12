namespace JobHunt.Server.Tests;

/// <summary>
/// An invite row skipped for a reason that cannot change by tomorrow stops taking a seat in the room: a person the lane
/// read as moved, and a cold row (no role cell) whose Connect asks for an email address, are closed in their queue block
/// after the live run and never built into a worklist again, so the next row takes the room. Every other skip is still
/// carried, and a paired row's email gate is still RULE 87's InMail. Made-up people on the Morning's fake share (RULE 79).
/// </summary>
public sealed class CarriedSkipsTests
{
    private const string Queue = "linkedin-proof/QUEUE-hotmgr-2026-11-02.md";
    private static readonly DateOnly Today = new(2026, 11, 3);

    private const string Note = "{0},\n\nYour platform work caught my eye. I cut release cycle time 50% on one .NET platform.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve";

    private static readonly string[] People = ["Rae Moved", "Gia Gated", "Nod Found", "Lon Note", "Nex Waiting"];
    private static readonly string[] Companies = ["Movera", "Gatewell", "Findly", "Notely", "Nextco"];

    private static string Blocks() =>
        "> RULES FIRST\n\n# QUEUE-hotmgr-2026-11-02\n\n" + string.Concat(People.Select((person, i) =>
            $"### {i + 1}. {person}, {Companies[i]} (VP Engineering). Code [code].\n- Profile: https://www.linkedin.com/in/{person.ToLowerInvariant().Replace(' ', '-')}\n- Hot: C\n\n```\n"
            + string.Format(System.Globalization.CultureInfo.InvariantCulture, Note, person.Split(' ')[0]) + "\n```\n\n"));

    private static Morning Bare()
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"));
        foreach (string queue in morning.Share.Files.Keys.Where(path => path.StartsWith("linkedin-proof/QUEUE-", StringComparison.Ordinal)).ToList())
        {
            morning.Share.Files.Remove(queue);
        }
        morning.Share.Files[Queue] = Blocks();
        return morning;
    }

    private static RowResult Skip(Worklist list, string person, string outcome, string reason) =>
        new(list.Rows.Single(row => row.Person == person).Row, outcome, reason, null, null, null, null);

    /// <summary>The morning's run of four rows: one moved, one email-gated, one not found and one failed on its note.</summary>
    private static async Task<(Morning Morning, WorklistBuilder Builder, IReadOnlyList<Dropped> Closed, List<string> Lines)> RunAsync(bool dry = false, Func<WorkRow, WorkRow>? shape = null)
    {
        var morning = Bare();
        morning.Config.DryRows = 10;
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        Worklist list = await builder.InvitesAsync(await new DayReader(morning.Share).ReadAsync(Today, default), 4, dry, default);
        Assert.Equal(People[..4].Order(StringComparer.Ordinal), list.Rows.Select(row => row.Person).Order(StringComparer.Ordinal));
        list = list with { Rows = [.. list.Rows.Select(shape ?? (row => row))] };
        var result = new LaneResult(
            [
                Skip(list, "Rae Moved", "skipped", "Moved: profile now reads Senior Director of Cloud Infrastructure at Elsewhere, not Movera"),
                Skip(list, "Gia Gated", "skipped", "Connect asks for an email address (no role cell, so no InMail)"),
                Skip(list, "Nod Found", "skipped", "Profile not found on LinkedIn search"),
                Skip(list, "Lon Note", "failed", "Not opened. The note is over the limit"),
            ], 40, "none", null, null);
        var lines = new List<string>();
        IReadOnlyList<Dropped> closed = await InviteAfterword.WriteAsync(morning.Share, null, new LaneStart(Lane.Invites, Today, dry, null, []), list, result, [], lines, default);
        return (morning, builder, closed, lines);
    }

    [Fact]
    public async Task A_moved_row_and_an_email_gated_cold_row_are_closed_in_their_queue_block()
    {
        var (morning, _, closed, _) = await RunAsync();

        string queue = morning.Share.Files[Queue];
        Assert.Contains("\n- Item 1 (Rae Moved, Movera): DROPPED, moved (Moved: profile now reads Senior Director of Cloud Infrastructure at Elsewhere, not Movera), closed by the 6 AM program 2026-11-03 so it is not offered again\n", queue, StringComparison.Ordinal);
        Assert.Contains("\n- Item 2 (Gia Gated, Gatewell): DROPPED, Connect asks for an email address and the row has no role cell, so no InMail, closed by the 6 AM program 2026-11-03 so it is not offered again\n", queue, StringComparison.Ordinal);
        Assert.DoesNotContain("Nod Found, Findly): DROPPED", queue, StringComparison.Ordinal);
        Assert.DoesNotContain("Lon Note, Notely): DROPPED", queue, StringComparison.Ordinal);
        Assert.Equal(["Rae Moved Movera", "Gia Gated Gatewell"], closed.Select(line => line.What));
        Assert.All(closed, line => Assert.Contains("closed in its queue (QUEUE-hotmgr-2026-11-02.md item ", line.Reason, StringComparison.Ordinal));
        Assert.StartsWith("Connect asks for an email address and the row has no role cell", closed[1].Reason, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_next_morning_s_worklist_leaves_them_out_and_the_next_row_takes_their_room()
    {
        var (morning, builder, _, _) = await RunAsync();

        Worklist next = await builder.InvitesAsync(await new DayReader(morning.Share).ReadAsync(Today.AddDays(1), default), 3, dry: false, default);

        Assert.Equal(["Lon Note", "Nex Waiting", "Nod Found"], next.Rows.Select(row => row.Person).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(next.Dropped, line => line.What.StartsWith("Rae Moved", StringComparison.Ordinal) || line.What.StartsWith("Gia Gated", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_row_not_found_or_failed_on_its_note_is_still_carried()
    {
        var (morning, builder, _, _) = await RunAsync();

        Worklist next = await builder.InvitesAsync(await new DayReader(morning.Share).ReadAsync(Today.AddDays(1), default), 2, dry: false, default);

        Assert.Equal(["Lon Note", "Nod Found"], next.Rows.Select(row => row.Person).Order(StringComparer.Ordinal));
        Assert.Equal("over the day's room, stays queued", Assert.Single(next.Dropped, line => line.What.StartsWith("Nex Waiting", StringComparison.Ordinal)).Reason);
    }

    [Fact]
    public async Task A_paired_row_s_email_gate_is_still_carried_for_its_InMail()
    {
        var (morning, _, closed, _) = await RunAsync(shape: row => row.Person == "Gia Gated" ? row with { Role = "Principal Engineer" } : row);

        Assert.DoesNotContain("Gia Gated, Gatewell): DROPPED", morning.Share.Files[Queue], StringComparison.Ordinal);
        Assert.Equal(["Rae Moved Movera"], closed.Select(line => line.What));
    }

    [Fact]
    public async Task A_dry_run_closes_nothing()
    {
        var (morning, _, closed, lines) = await RunAsync(dry: true);

        Assert.Equal(Blocks(), morning.Share.Files[Queue]);
        Assert.Empty(closed);
        Assert.Empty(lines);
    }

    [Fact]
    public async Task A_queue_the_program_may_not_write_is_named_and_left_alone()
    {
        const string other = "linkedin-proof/QUEUE-linuxreach-2026-11-02-0900.md";
        var (morning, _, closed, lines) = await RunAsync(shape: row => row.Person == "Rae Moved" ? row with { Source = "QUEUE-linuxreach-2026-11-02-0900.md:5" } : row);

        Assert.False(morning.Share.Files.ContainsKey(other));
        Assert.Contains("NOT CLOSED: Rae Moved, Movera: moved, but the program may not write linkedin-proof/QUEUE-linuxreach-2026-11-02-0900.md, so the row stays carried.", lines);
        Assert.Equal(["Gia Gated Gatewell"], closed.Select(line => line.What));
    }
}
