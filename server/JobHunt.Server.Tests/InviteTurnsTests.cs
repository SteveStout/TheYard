namespace JobHunt.Server.Tests;

/// <summary>
/// A live invites run gets the turns and the minutes its worklist needs. On 11/29 the day's room put 14 rows on the
/// worklist, the shipped ceiling was a flat 200 turns, and the model spent 8 turns starting and about 24 a row (profile,
/// More, Connect, Add a note, type, Send, read back), so the CLI stopped it at "Reached maximum number of turns (200)"
/// on row 9: 8 sends stood UNVERIFIED, the card read "0 sent verified of 14, cut short", and messages and network were
/// held behind it. The scripted CLI here replays that pace against whatever ceiling it is handed, on the Morning's fake
/// share (RULE 79).
/// </summary>
public sealed class InviteTurnsTests
{
    private static readonly DateOnly Day = new(2026, 11, 29);

    private const int StartTurns = 8;
    private const int TurnsPerRow = 24;
    private const double MinutesPerRow = 2.4;

    /// <summary>The 11/29 worklist's fourteen people, by row.</summary>
    private static readonly string[] People =
    [
        "Sathya Prasad", "Ryan Burch", "Alek Hartzog", "Ivan Batanov", "Ron West", "Manoj A.", "Kristine Huang",
        "Shailesh Pai", "Nikki Pechet", "Anna Salonga", "John Waters", "John Sherwood", "Anuradha Purushothaman", "Ruby Agarwal",
    ];

    /// <summary>The 11/29 stream's result line, as the CLI wrote it when the turns ran out.</summary>
    private const string OutOfTurns = """{"type":"result","subtype":"error_max_turns","is_error":true,"num_turns":201,"duration_ms":1213226,"total_cost_usd":2.25,"terminal_reason":"max_turns","errors":["Reached maximum number of turns (200)"],"usage":{"input_tokens":402,"cache_creation_input_tokens":120442,"cache_read_input_tokens":14887951,"output_tokens":28084}}""";

    private static Worklist List(int rows) => new(
        [.. People.Take(rows).Select((person, index) => new WorkRow(index + 1, person, "Acme", WorkAction.Invite, $"texts/{index + 1:00}.txt", "abc123", $"https://www.linkedin.com/in/row{index + 1}/", "QUEUE-hotmgr-2026-11-29.md:7"))],
        People.Take(rows).Select((person, index) => (index + 1, $"{person.Split(' ')[0]},\n\nA note.\n\nThanks,\nSteve")).ToDictionary(pair => pair.Item1, pair => pair.Item2),
        [],
        []);

    private static int Turns(ClaudeRequest request) =>
        int.Parse(request.Arguments[request.Arguments.ToList().IndexOf("--max-turns") + 1], System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// The CLI at the 11/29 pace: it works rows until the turns or the minutes run out. Short of the last row it writes
    /// the rows it reached to progress.tsv and ends the way 11/29 ended; with room for every row it gives the result.
    /// </summary>
    private static ClaudeRun Replay(Morning morning, ClaudeRequest request, int rows, string folder)
    {
        int byTurns = (Turns(request) - StartTurns - 1) / TurnsPerRow;
        int byMinutes = (int)(request.Timeout.TotalMinutes / MinutesPerRow);
        int reached = Math.Min(rows, Math.Min(byTurns, byMinutes));
        if (reached < rows)
        {
            morning.Share.Files[$"{folder}/progress.tsv"] = string.Concat(People.Take(reached).Select((person, index) => $"{index + 1}\tsent\t{person}\n"));
            return new ClaudeRun(1, byMinutes < byTurns, OutOfTurns);
        }
        string done = string.Join(",", Enumerable.Range(1, rows).Select(row => $$"""{"row":{{row}},"outcome":"skipped","reason":"replayed: the row finished inside the run","person":null,"title":null,"profile_url":null,"evidence":null}"""));
        return new ClaudeRun(0, false, ResultLine.With($$"""{"rows":[{{done}}],"live_invite_count":4,"stop_condition":"none","stop_detail":null,"stop_screenshot":null}"""));
    }

    private static async Task<(Morning Morning, LaneReport Report)> RunAsync(int rows, bool dry = false, int maxTurns = 200, int timeout = 40)
    {
        Morning? held = null;
        string folder = RunSlot.RunFolder(Day, Lane.Invites, "claude-sonnet-5-5", dry, RunSlot.Hour);
        var morning = new Morning(request => Replay(held!, request, rows, folder));
        held = morning;
        morning.Config.Lanes["invites"] = new LaneConfig { Model = "claude-sonnet-5-5", Effort = "low", MaxTurns = maxTurns, TimeoutMinutes = timeout, TargetModel = "claude-haiku-5-5" };
        var runner = new LaneRunner(morning.Share, morning.Claude, morning.Usage, morning.Config, morning.Time);
        LaneReport report = await runner.RunAsync(new LaneStart(Lane.Invites, Day, dry, null, [], 4), List(rows), default);
        return (morning, report);
    }

    [Fact]
    public async Task The_fixture_fourteen_invite_rows_at_the_11_29_pace_all_finish_inside_the_run()
    {
        var (morning, report) = await RunAsync(14);
        Assert.False(report.CutShort);
        Assert.Equal(14, report.Answer!.Rows.Count);
        Assert.False(morning.Share.Files.ContainsKey($"{RunSlot.RunFolder(Day, Lane.Invites, "claude-sonnet-5-5", false, RunSlot.Hour)}/progress.tsv"));
    }

    [Fact]
    public async Task A_full_day_s_worklist_gets_the_turns_and_minutes_its_rows_need()
    {
        var (morning, _) = await RunAsync(14);
        ClaudeRequest request = morning.Claude.Requests.Single();
        Assert.True(Turns(request) >= StartTurns + (TurnsPerRow * 14) + 1, $"--max-turns {Turns(request)} is short of 14 rows");
        Assert.True(request.Timeout.TotalMinutes >= MinutesPerRow * 14, $"the limit {request.Timeout.TotalMinutes} minutes is short of 14 rows");
    }

    [Fact]
    public async Task A_short_worklist_keeps_the_configured_ceilings()
    {
        var (morning, report) = await RunAsync(3);
        ClaudeRequest request = morning.Claude.Requests.Single();
        Assert.Equal(200, Turns(request));
        Assert.Equal(TimeSpan.FromMinutes(40), request.Timeout);
        Assert.False(report.CutShort);
    }

    [Fact]
    public async Task A_dry_run_keeps_the_configured_ceilings_so_the_canary_s_four_minutes_stand()
    {
        var (morning, _) = await RunAsync(14, dry: true, timeout: 4);
        ClaudeRequest request = morning.Claude.Requests.Single();
        Assert.Equal(200, Turns(request));
        Assert.Equal(TimeSpan.FromMinutes(4), request.Timeout);
    }

    [Fact]
    public async Task A_configured_ceiling_above_the_worklist_s_need_is_never_lowered()
    {
        var (morning, _) = await RunAsync(14, maxTurns: 900, timeout: 90);
        ClaudeRequest request = morning.Claude.Requests.Single();
        Assert.Equal(900, Turns(request));
        Assert.Equal(TimeSpan.FromMinutes(90), request.Timeout);
    }

    [Theory]
    [InlineData(Lane.Network)]
    [InlineData(Lane.Apply)]
    public void A_lane_with_no_fitted_pace_keeps_its_settings(Lane lane)
    {
        var config = new LaneConfig { MaxTurns = 200, TimeoutMinutes = 40 };
        LaneConfig fitted = LaneBudget.Fit(config, lane, 14, dry: false);
        Assert.Equal(200, fitted.MaxTurns);
        Assert.Equal(40, fitted.TimeoutMinutes);
    }
}
