namespace JobHunt.Server.Tests;

/// <summary>
/// The apply lane's room is its clock. On 12/2 the night's JOBS file carried eleven READY rows that cleared every gate,
/// and the room held ten back over three weeks while postings aged out at 21 days; outreach-limits.md puts no ceiling on
/// applications. A live morning now takes every row that clears the gates up to the runtime bound of twelve, and its
/// turns and minutes grow with the list, 60 turns and 7 minutes a row, so a full list is not ended mid-form. A caught
/// role's one row keeps the configured ceilings, and a dry run its own. The day is read again before the apply lane: on
/// 12/2 the Laptop submitted Pomelo Care and VidMob at 06:09 and 06:12, the morning's tracker read was from 06:00, and the
/// box's 06:42 apply lane submitted both again.
/// </summary>
public sealed class ApplyRoomTests
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(Morning.At.UtcDateTime);

    private static string Jobs(int rows) =>
        "## READY TO APPLY\n| # | Company | Role | Link | Board | Band | Posted | Notes |\n|---|---|---|---|---|---|---|---|\n"
        + string.Concat(Enumerable.Range(1, rows).Select(row => $"| {row} | Roomco{row:00} | Staff Software Engineer | https://jobs.lever.co/roomco{row:00}/a | lever | PASS | 2026-11-02 | |\n"));

    private static async Task<Worklist> LiveAsync(int rows)
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"));
        morning.Share.Files.Remove("APPLY-SWEEP-2026-10-28-ainative.md");
        morning.Share.Files[$"JOBS-{Today:yyyy-MM-dd}.md"] = Jobs(rows);
        var builder = new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config);
        var reads = await new DayReader(morning.Share).ReadAsync(Today, default);
        return await builder.ApplyAsync(reads, null, false, default);
    }

    [Fact]
    public async Task Eleven_ready_rows_that_clear_the_gates_all_reach_the_live_worklist()
    {
        Worklist list = await LiveAsync(11);
        Assert.Equal(11, list.Rows.Count(row => row.Company.StartsWith("Roomco", StringComparison.Ordinal)));
        Assert.DoesNotContain(list.Dropped, dropped => dropped.Reason.StartsWith("over the day's room", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Rows_past_the_runtime_bound_of_twelve_stay_queued()
    {
        Worklist list = await LiveAsync(14);
        Assert.Equal(12, list.Rows.Count);
        Assert.Equal(["Roomco13", "Roomco14"], list.Dropped.Where(dropped => dropped.Reason == "over the day's room, stays queued" && dropped.What.StartsWith("Roomco", StringComparison.Ordinal)).Select(dropped => dropped.What));
    }

    [Fact]
    public void A_full_live_apply_list_gets_sixty_turns_and_seven_minutes_a_row()
    {
        var config = new LaneConfig { MaxTurns = 300, TimeoutMinutes = 60 };
        LaneConfig fitted = LaneBudget.Fit(config, Lane.Apply, new ServerConfig().MostApplications, dry: false);
        Assert.Equal((740, 90), (fitted.MaxTurns, fitted.TimeoutMinutes));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(12, true)]
    public void A_caught_role_s_one_row_and_a_dry_run_keep_the_configured_ceilings(int rows, bool dry)
    {
        var config = new LaneConfig { MaxTurns = 300, TimeoutMinutes = 60 };
        LaneConfig fitted = LaneBudget.Fit(config, Lane.Apply, rows, dry);
        Assert.Equal((300, 60), (fitted.MaxTurns, fitted.TimeoutMinutes));
    }

    [Fact]
    public async Task A_form_another_computer_sent_after_the_morning_s_first_read_is_off_the_apply_list()
    {
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        morning.Share.Files.Remove("APPLY-SWEEP-2026-10-28-ainative.md");
        morning.Share.Files[$"JOBS-{Today:yyyy-MM-dd}.md"] = Jobs(2);
        var laptop = new LaptopSubmits(morning.Share, "4200,NA,Roomco02,Lever,11/3/2026,https://jobs.lever.co/roomco02/a,\"APPLICATION SUBMITTED by Claude (chat, Steve's Laptop Chrome), Staff Software Engineer.\"\n");

        await morning.Lanes(desktop: laptop).ExecuteAsync(new RunOptions(false, Lane.Apply), default);

        string worklist = morning.Share.Files[$"{RunSlot.RunFolder(Today, Lane.Apply, "claude-sonnet-5-5", false, RunSlot.Hour)}/worklist.tsv"];
        Assert.Contains("https://jobs.lever.co/roomco01/a", worklist, StringComparison.Ordinal);
        Assert.DoesNotContain("roomco02", worklist, StringComparison.Ordinal);
    }

    /// <summary>The desktop check, which runs after the morning's first read: the Laptop's chat writes its tracker row then.</summary>
    private sealed class LaptopSubmits(MemoryShare share, string row) : IDesktop
    {
        public Task<string?> EnsureChromeAsync(CancellationToken ct)
        {
            share.Files["Job_Hunt_Tracker.csv"] += row;
            return Task.FromResult<string?>(null);
        }
    }
}
