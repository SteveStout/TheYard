namespace JobHunt.Server.Tests;

/// <summary>
/// The floor check's slot: at 12:00 and 16:00 Central J:\dispatch\floor_check.py reruns a
/// sending lane that is under its daily floor as `run --slot floor-&lt;HHMM&gt;`, with no hand-off. The slot works the
/// invites and messages lanes only, in their own folders and card, so a lane the 06:00 run already closed clean runs
/// again from its next worklist row; no slot runs from 05:30 to 07:00, and every ceiling and gate is the morning's.
/// The CLI is scripted; nothing opens LinkedIn.
/// </summary>
public sealed class FloorSlotTests
{
    private static readonly DateOnly Today = new(2026, 11, 3);

    // 12:00 Central on 3 November 2026.
    private static readonly DateTimeOffset Noon = new(2026, 11, 3, 18, 0, 0, TimeSpan.Zero);

    private static bool IsLane(ClaudeRequest request, Lane lane) => request.Arguments[1].Contains(RunSlot.Doc(lane), StringComparison.Ordinal)
        && !request.Arguments[1].Contains("section Recount", StringComparison.Ordinal);

    [Theory]
    [InlineData("floor-1200", true)]
    [InlineData("floor-1600", true)]
    [InlineData("floor-0930", true)]
    [InlineData("floor-2460", false)]
    [InlineData("floor-12", false)]
    [InlineData("floor-12000", false)]
    [InlineData("floor-12a0", false)]
    [InlineData("floor-", false)]
    public void A_floor_slot_is_floor_and_a_clock_time(string slot, bool floor)
    {
        Assert.Equal(floor, RunSlot.IsFloor(slot));
        Assert.Equal(floor, RunSlot.IsSlot(slot));
    }

    [Fact]
    public void The_command_line_takes_a_floor_slot_with_no_hand_off_and_only_a_sending_lane()
    {
        Assert.Equal(new RunOptions(false, null, "floor-1200"), RunOptions.Parse(["run", "--slot", "floor-1200"]));
        Assert.Equal(new RunOptions(true, Lane.Messages, "floor-1600"), RunOptions.Parse(["run", "--slot", "floor-1600", "--lane", "messages", "--dry-run"]));
        Assert.Equal(new RunOptions(false, Lane.Invites, "floor-1600"), RunOptions.Parse(["run", "--lane", "invites", "--slot", "floor-1600"]));
        Assert.Null(RunOptions.Parse(["run", "--slot", "floor-1200", "--lane", "apply"]));
        Assert.Null(RunOptions.Parse(["run", "--slot", "floor-1200", "--role", "nightly/pounce/20261103-153501Z-12786.json"]));
        Assert.Null(RunOptions.Parse(["run", "--slot", "floor-99"]));
        Assert.Equal(new[] { Lane.Invites, Lane.Messages }, RunSlot.FloorOrder);
        Assert.Equal("nightly/2026-11-03/floor-1200-invites-sonnet-5-5", RunSlot.RunFolder(Today, Lane.Invites, "claude-sonnet-5-5", false, "floor-1200"));
        Assert.Equal("nightly/2026-11-03/floor-1200-card.md", RunSlot.Card(Today, "floor-1200"));
    }

    [Fact]
    public async Task A_floor_slot_reruns_invites_after_the_morning_s_invites_closed_clean_and_works_no_other_lane()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        morning.Share.Files["nightly/2026-11-03/0600-invites-sonnet-5-5/DONE.md"] = "# DONE: server6am invites, Tue 11/3 06:00 to 06:20 Central, claude-sonnet-5-5\n";
        morning.Time.Now = Noon;
        await morning.Lanes().ExecuteAsync(new RunOptions(false, Lane.Invites), default);
        Assert.DoesNotContain(morning.Claude.Requests, request => IsLane(request, Lane.Invites));

        morning.Time.Now = Noon.AddMinutes(1);
        (int exit, string output) = await morning.Lanes().ExecuteAsync(new RunOptions(false, null, "floor-1200"), default);

        Assert.True(exit == 0, output);
        Assert.Single(morning.Claude.Requests, request => IsLane(request, Lane.Invites));
        Assert.True(morning.Share.Files.ContainsKey("nightly/2026-11-03/floor-1200-invites-sonnet-5-5/DONE.md"));
        Assert.True(morning.Share.Files.ContainsKey("nightly/2026-11-03/floor-1200-card.md"));
        Assert.DoesNotContain(morning.Claude.Requests, request => IsLane(request, Lane.Apply) || IsLane(request, Lane.Feed) || IsLane(request, Lane.Network));
        Assert.DoesNotContain(morning.Share.Files.Keys, key => key.StartsWith("nightly/2026-11-03/floor-1200-apply", StringComparison.Ordinal));
        Assert.Contains("invites", output, StringComparison.Ordinal);
        Assert.Contains(morning.Share.Files, file => file.Key.StartsWith("inbox/append-inbox/state.md/", StringComparison.Ordinal) && file.Value.Contains("for slot floor-1200", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_floor_slot_does_nothing_inside_the_morning()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        morning.Time.Now = new DateTimeOffset(2026, 11, 3, 12, 0, 0, TimeSpan.Zero);
        (int exit, string output) = await morning.Lanes().ExecuteAsync(new RunOptions(false, null, "floor-0600"), default);
        Assert.Equal(0, exit);
        Assert.Contains("no slot run starts from 05:30 to 07:00 Central", output, StringComparison.Ordinal);
        Assert.Empty(morning.Claude.Requests);
    }
}
