namespace JobHunt.Server.Tests;

/// <summary>
/// A live invites run is told the note cap the program already holds every note to. On 12/8 the model took its one
/// screenshot of row 1's empty note box at scale 0.5, read LinkedIn's counter as 0/200 when the canary at 05:17 had read
/// 0/300 as text and the dialog showed the account's Premium badge, failed row 1, and failed rows 2 to 10 without opening
/// them, "Expected count N is over the 200 character note limit seen on row 1": 0 of 10 sent on notes of 211 to 293
/// characters that every check had passed.
/// </summary>
public sealed class InviteCounterTests
{
    private const string Share = "/mnt/j";
    private const string RunDir = "/mnt/j/nightly/2026-12-08/0600-invites-sonnet-5-5";

    /// <summary>The 12/8 worklist's expected counts, rows 1 to 10.</summary>
    private static readonly int[] Expected = [275, 227, 218, 215, 293, 215, 211, 251, 230, 249];

    private static string Live(Lane lane = Lane.Invites) => ClaudeArguments.Prompt(lane, Share, RunDir, dry: false);

    [Fact]
    public void The_fixture_s_notes_all_pass_the_program_s_own_cap()
    {
        Assert.All(Expected, count => Assert.True(count < TextCheck.InviteCap));
        Assert.Equal(TextCheck.InviteCap, JobLinkNote.Limit);
    }

    [Fact]
    public void A_live_invites_run_is_told_every_note_fits_the_cap_the_program_checked()
    {
        string prompt = Live();
        Assert.Contains(InviteCounter.Line, prompt, StringComparison.Ordinal);
        Assert.Contains($"under LinkedIn's {TextCheck.InviteCap} characters", InviteCounter.Line, StringComparison.Ordinal);
        Assert.Contains("never a reason to fail a row", InviteCounter.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void No_row_is_failed_on_what_another_row_s_dialog_showed()
    {
        Assert.Contains("open its own dialog", InviteCounter.Line, StringComparison.Ordinal);
        Assert.Contains("never on what another row's dialog showed", InviteCounter.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void The_counter_is_never_read_off_a_half_scale_screenshot()
    {
        Assert.Contains("scale 1", InviteCounter.Line, StringComparison.Ordinal);
        Assert.Contains("never at scale 0.5", InviteCounter.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void Dry_runs_the_canary_and_other_lanes_keep_their_prompts()
    {
        Assert.DoesNotContain(InviteCounter.Line, ClaudeArguments.Prompt(Lane.Invites, Share, RunDir, dry: true), StringComparison.Ordinal);
        Assert.DoesNotContain(InviteCounter.Line, ClaudeArguments.Prompt(Lane.Invites, Share, RunDir, dry: true, canary: true), StringComparison.Ordinal);
        Assert.DoesNotContain(InviteCounter.Line, Live(Lane.Messages), StringComparison.Ordinal);
        Assert.DoesNotContain(InviteCounter.Line, Live(Lane.Apply), StringComparison.Ordinal);
    }
}
