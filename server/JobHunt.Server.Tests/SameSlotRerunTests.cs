using JobHunt.Server.Infrastructure.Shared.Share;

namespace JobHunt.Server.Tests;

/// <summary>
/// A lane whose DONE note says the browser was down runs again in the same slot, as a held one does; every other finished
/// lane does not. Unlike a held lane it may have sent before it stopped, so its records are set aside first: the second
/// run's progress is its own, and a crash in it still holds the lane. The CLI is scripted; nothing opens LinkedIn.
/// </summary>
public sealed class SameSlotRerunTests
{
    private const string Folder = "nightly/2026-11-03/0600-messages-sonnet-5-5";

    private static string Note(string end, string row = "sent") =>
        $"# DONE\n\n## Rows\n| 1 | Ann Example | AccuLynx | {row} | x |\n\n{end}\n";

    private static string Stop(string condition) => Note($"## Stop condition: {condition}\nwhat the page said (screenshot ). Left on screen, nothing attempted.");

    private static bool IsMessages(ClaudeRequest request) => request.Arguments[1].Contains(RunSlot.Doc(Lane.Messages), StringComparison.Ordinal);

    private static Morning With(string note, string? progress = null, Func<Morning, ClaudeRun>? answer = null)
    {
        string tracker = Fixture.Read("tracker.csv").TrimEnd() + "\n2999,Ann Example,AccuLynx,LinkedIn,10/27/2026,,\"SCOPED CONNECTION REQUEST SENT by Claude. Profile linkedin.com/in/annexample75\"\n";
        Morning morning = null!;
        morning = new Morning(_ => answer?.Invoke(morning) ?? new ClaudeRun(0, false, ResultLine.Empty), tracker);
        morning.Share.Files["nightly/2026-10-27/0400-reply-opus-5-5/drafts/li-followup-acculynx.txt"] = "Ann,\n\nThanks for connecting. My work: theyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to take a look?\n\nThanks,\nSteve\n";
        morning.Share.Files[$"{Folder}/DONE.md"] = note;
        if (progress is not null)
        {
            morning.Share.Files[$"{Folder}/progress.tsv"] = progress;
        }
        return morning;
    }

    private static Task<(int Exit, string Output)> Run(Morning morning) => morning.Lanes().ExecuteAsync(new RunOptions(false, Lane.Messages), default);

    [Fact]
    public async Task A_lane_that_stopped_on_browser_down_runs_again_in_its_slot_with_its_first_records_set_aside()
    {
        string first = Stop("browser_down");
        Morning morning = With(first, "1\tsent\tSomebody Else\n");
        await Run(morning);

        Assert.Single(morning.Claude.Requests, IsMessages);
        Assert.DoesNotContain("browser_down", morning.Share.Files[$"{Folder}/DONE.md"], StringComparison.Ordinal);
        // The first run's send is not read as the second run's, and nothing of the first run is lost.
        Assert.DoesNotContain($"{Folder}/progress.tsv", morning.Share.Files.Keys);
        Assert.DoesNotContain("Somebody Else", morning.Share.Files[$"{Folder}/DONE.md"], StringComparison.Ordinal);
        Assert.Contains(morning.Share.Files, file => file.Key.StartsWith($"{Folder}/before-", StringComparison.Ordinal) && file.Key.EndsWith("-DONE.md", StringComparison.Ordinal) && file.Value == first);
        Assert.Contains(morning.Share.Files, file => file.Key.EndsWith("-progress.tsv", StringComparison.Ordinal) && file.Value == "1\tsent\tSomebody Else\n");
    }

    [Theory]
    [InlineData("checkpoint")]
    [InlineData("captcha")]
    [InlineData("sign_in")]
    [InlineData("restriction")]
    [InlineData("weekly_limit")]
    public async Task A_lane_that_met_a_security_stop_already_ran(string stop) => await StaysAsync(Stop(stop));

    [Fact]
    public async Task A_lane_that_finished_already_ran() => await StaysAsync(Note("Start 06:00:00, end 06:10:00, wall 10.0 minutes."));

    [Fact]
    public async Task A_down_browser_beside_a_blocked_row_a_defect_or_another_stop_already_ran()
    {
        await StaysAsync(Note("## Stop condition: browser_down\n", "blocked"));
        await StaysAsync(Stop("browser_down") + "- DEFECT: the model reported a send on row 77, which is not on the worklist\n");
        await StaysAsync(Stop("browser_down") + "- TRACKER ROW NOT WRITTEN\n");
        await StaysAsync(Stop("checkpoint") + "## Stop condition: browser_down\n");
        await StaysAsync(Note("The page said ## Stop condition: browser_down"));
        await StaysAsync(Note("## The model's note\nall sent\n## Stop condition: browser_down\nx"));
    }

    [Fact]
    public async Task A_rerun_a_gate_holds_keeps_the_first_run_s_note_and_runs_on_the_next_try()
    {
        string first = Stop("browser_down");
        Morning morning = With(first);
        morning.Share.Files["nightly/2026-11-03/0600-linkedin-closed.md"] = "the feed lane met checkpoint: verify\n";
        await Run(morning);

        Assert.Empty(morning.Claude.Requests);
        Assert.Equal(first, morning.Share.Files[$"{Folder}/DONE.md"]);
        Assert.Contains("HELD: ", morning.Share.Files[$"{Folder}/HELD.md"], StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_apply_lane_a_down_browser_stopped_already_ran_because_a_form_may_not_say_it_was_sent()
    {
        const string apply = "nightly/2026-11-03/0600-apply-sonnet-5-5";
        var morning = new Morning(_ => new ClaudeRun(0, false, ResultLine.Empty));
        morning.Share.Files[$"{apply}/DONE.md"] = Stop("browser_down");
        await morning.Lanes().ExecuteAsync(new RunOptions(false, Lane.Apply), default);
        Assert.Empty(morning.Claude.Requests);
    }

    [Fact]
    public async Task A_rerun_that_dies_after_a_send_holds_the_lane_as_any_crash_does()
    {
        Morning morning = With(Stop("browser_down"), "1\tsent\tAnn Example\n", m =>
        {
            m.Share.Files[$"{Folder}/progress.tsv"] = "1\tsent\tJo Example\n";
            throw new InvalidOperationException("the box lost power");
        });
        await Run(morning);
        Assert.DoesNotContain($"{Folder}/DONE.md", morning.Share.Files.Keys);

        morning.Time.Now += TimeSpan.FromMinutes(30);
        (_, string output) = await Run(morning);
        Assert.Contains("sends with no records", output, StringComparison.Ordinal);
        Assert.Single(morning.Claude.Requests, IsMessages);
    }

    [Fact]
    public async Task The_share_renames_a_file_in_its_own_folder_never_over_another_and_never_outside_the_policy()
    {
        string root = Directory.CreateTempSubdirectory("aside-").FullName;
        try
        {
            var share = new ShareFolder(root);
            await share.WriteAsync($"{Folder}/DONE.md", "first", default);
            await share.SetAsideAsync($"{Folder}/DONE.md", "before-1-DONE.md", default);
            Assert.False(await share.ExistsAsync($"{Folder}/DONE.md", default));
            Assert.Equal("first", await share.ReadAsync($"{Folder}/before-1-DONE.md", default));

            await share.WriteAsync($"{Folder}/DONE.md", "second", default);
            await Assert.ThrowsAsync<IOException>(() => share.SetAsideAsync($"{Folder}/DONE.md", "before-1-DONE.md", default));
            Assert.Equal("first", await share.ReadAsync($"{Folder}/before-1-DONE.md", default));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => share.SetAsideAsync("state.md", "old.md", default));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => share.SetAsideAsync($"{Folder}/DONE.md", "../DONE.md", default));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task StaysAsync(string note)
    {
        Morning morning = With(note);
        await Run(morning);
        Assert.Empty(morning.Claude.Requests);
        Assert.Equal(note, morning.Share.Files[$"{Folder}/DONE.md"]);
    }
}
