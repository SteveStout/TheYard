namespace JobHunt.Server.Tests;

/// <summary>
/// A live messages run gets the turns and the minutes its worklist needs, the way a live invites run does
/// (InviteTurnsTests). The messages worklist is filled to the day's room, 26 messages a day (outreach-limits.md), and
/// the shipped ceiling is the same flat 200 turns and 40 minutes that stopped the invites lane on row 9 on 11/29. No
/// messages run between 11/8 and 11/29 reached the model (every one closed with nothing to send or held), so no
/// messages stream gives a pace; the scripted CLI here replays the invites' 11/29 pace (8 turns to start, about 24 turns
/// and 2.4 minutes a row) against whatever ceiling it is handed, on the Morning's fake share (RULE 79).
/// </summary>
public sealed class MessageTurnsTests
{
    private static readonly DateOnly Day = new(2026, 11, 30);

    private const int StartTurns = 8;
    private const int TurnsPerRow = 24;
    private const double MinutesPerRow = 2.4;
    private const int DaysRoom = 26;

    /// <summary>What the CLI writes when the turns run out, as on 11/29.</summary>
    private const string OutOfTurns = """{"type":"result","subtype":"error_max_turns","is_error":true,"num_turns":201,"duration_ms":1213226,"total_cost_usd":2.25,"terminal_reason":"max_turns","errors":["Reached maximum number of turns (200)"],"usage":{"input_tokens":402,"cache_creation_input_tokens":120442,"cache_read_input_tokens":14887951,"output_tokens":28084}}""";

    private static Worklist List(int rows) => new(
        [.. Enumerable.Range(1, rows).Select(row => new WorkRow(row, $"Person {row}", "Acme", WorkAction.Message, $"texts/{row:00}.txt", "abc123", $"https://www.linkedin.com/in/row{row}/", "QUEUE-hotmgr-2026-11-30.md:7"))],
        Enumerable.Range(1, rows).ToDictionary(row => row, row => $"Person {row},\n\nA note.\n\nThanks,\nSteve"),
        [],
        []);

    private static int Turns(ClaudeRequest request) =>
        int.Parse(request.Arguments[request.Arguments.ToList().IndexOf("--max-turns") + 1], System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// The CLI at that pace: it works rows until the turns or the minutes run out. Short of the last row it writes the
    /// rows it reached to progress.tsv and ends on error_max_turns; with room for every row it gives the result.
    /// </summary>
    private static ClaudeRun Replay(Morning morning, ClaudeRequest request, int rows, string folder)
    {
        int byTurns = (Turns(request) - StartTurns - 1) / TurnsPerRow;
        int byMinutes = (int)(request.Timeout.TotalMinutes / MinutesPerRow);
        int reached = Math.Min(rows, Math.Min(byTurns, byMinutes));
        if (reached < rows)
        {
            morning.Share.Files[$"{folder}/progress.tsv"] = string.Concat(Enumerable.Range(1, reached).Select(row => $"{row}\tsent\tPerson {row}\n"));
            return new ClaudeRun(1, byMinutes < byTurns, OutOfTurns);
        }
        string done = string.Join(",", Enumerable.Range(1, rows).Select(row => $$"""{"row":{{row}},"outcome":"skipped","reason":"replayed: the row finished inside the run","person":null,"title":null,"profile_url":null,"evidence":null}"""));
        return new ClaudeRun(0, false, ResultLine.With($$"""{"rows":[{{done}}],"live_invite_count":null,"stop_condition":"none","stop_detail":null,"stop_screenshot":null}"""));
    }

    private static async Task<(Morning Morning, LaneReport Report)> RunAsync(int rows, bool dry = false, int maxTurns = 200, int timeout = 40)
    {
        Morning? held = null;
        string folder = RunSlot.RunFolder(Day, Lane.Messages, "claude-sonnet-5-5", dry, RunSlot.Hour);
        var morning = new Morning(request => Replay(held!, request, rows, folder));
        held = morning;
        morning.Config.Lanes["messages"] = new LaneConfig { Model = "claude-sonnet-5-5", Effort = "low", MaxTurns = maxTurns, TimeoutMinutes = timeout, TargetModel = "claude-haiku-5-5" };
        var runner = new LaneRunner(morning.Share, morning.Claude, morning.Usage, morning.Config, morning.Time);
        LaneReport report = await runner.RunAsync(new LaneStart(Lane.Messages, Day, dry, null, [], 4), List(rows), default);
        return (morning, report);
    }

    [Fact]
    public async Task A_full_day_s_room_of_messages_all_finish_inside_the_run()
    {
        var (morning, report) = await RunAsync(DaysRoom);
        Assert.False(report.CutShort);
        Assert.Equal(DaysRoom, report.Answer!.Rows.Count);
        Assert.False(morning.Share.Files.ContainsKey($"{RunSlot.RunFolder(Day, Lane.Messages, "claude-sonnet-5-5", false, RunSlot.Hour)}/progress.tsv"));
    }

    [Fact]
    public async Task A_full_messages_worklist_gets_the_invites_numbers_20_and_30_a_row_6_and_3_minutes_a_row()
    {
        var (morning, _) = await RunAsync(DaysRoom);
        ClaudeRequest request = morning.Claude.Requests.Single();
        Assert.Equal(20 + (30 * DaysRoom), Turns(request));
        Assert.Equal(TimeSpan.FromMinutes(6 + (3 * DaysRoom)), request.Timeout);
    }

    [Fact]
    public async Task A_short_messages_worklist_keeps_the_configured_ceilings()
    {
        var (morning, report) = await RunAsync(3);
        ClaudeRequest request = morning.Claude.Requests.Single();
        Assert.Equal(200, Turns(request));
        Assert.Equal(TimeSpan.FromMinutes(40), request.Timeout);
        Assert.False(report.CutShort);
    }

    [Fact]
    public async Task A_dry_messages_run_keeps_the_configured_ceilings()
    {
        var (morning, _) = await RunAsync(DaysRoom, dry: true, timeout: 4);
        ClaudeRequest request = morning.Claude.Requests.Single();
        Assert.Equal(200, Turns(request));
        Assert.Equal(TimeSpan.FromMinutes(4), request.Timeout);
    }

    [Fact]
    public async Task A_configured_messages_ceiling_above_the_worklist_s_need_is_never_lowered()
    {
        var (morning, _) = await RunAsync(DaysRoom, maxTurns: 1200, timeout: 120);
        ClaudeRequest request = morning.Claude.Requests.Single();
        Assert.Equal(1200, Turns(request));
        Assert.Equal(TimeSpan.FromMinutes(120), request.Timeout);
    }
}
