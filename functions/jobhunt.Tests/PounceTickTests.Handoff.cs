using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The hand-off: each role a tick passed gets one JSON file under nightly/pounce/ and one dispatcher
/// item in dispatch/ready/ that starts the 6 AM program once for that role, a dry run unless POUNCE_RUN says live, and
/// the switch "off" writes neither. The item is a wrapper that holds nothing, and the rows the dispatcher builds from
/// its header never name the browser or the network, so it cannot hold the program it starts.
/// </summary>
public sealed partial class PounceTickTests
{
    private const string HandoffJson = """{"key":12786,"company":"Zephyr Labs","title":"Staff Software Engineer - Web","url":"https://job-boards.greenhouse.io/zephyr/jobs/1","band":"PASS","live_at":"2026-11-11T15:25:00+00:00","live_known":true,"budget":false,"passed_at":"2026-11-11T16:05:00+00:00"}""";

    private static PounceRole Caught(bool budget = false) =>
        new(12786, "Zephyr Labs", Now.AddMinutes(-40), true, Now.AddMinutes(-35), Now, null, "PASS", budget);

    [Fact]
    public async Task A_passed_role_gets_a_hand_off_and_one_ready_item_that_starts_one_dry_run()
    {
        using var scratch = new Scratch();
        int written = (await PounceHandoffs.WriteAsync(scratch.Store, [(Caught(), "Staff Software Engineer - Web", "https://job-boards.greenhouse.io/zephyr/jobs/1")], PounceHandoff.Dry, CancellationToken.None)).Items;

        Assert.Equal(1, written);
        Assert.Equal(HandoffJson, scratch.Text("nightly/pounce/20261111-160500Z-12786.json"));
        string item = scratch.Text("dispatch/ready/10-pounce-12786.md");
        var header = item.Split('\n').TakeWhile(line => line.Contains(':', StringComparison.Ordinal) && !line.StartsWith('#')).ToList();
        Assert.Equal("Lane: pounce-12786", header[0]);
        Assert.Contains("Holds:", header);
        Assert.Contains(@"Done_note: J:\nightly\pounce\20261111-160500Z-12786-DONE.md", header);
        Assert.DoesNotContain(header.Where(line => !line.StartsWith("Needs:", StringComparison.Ordinal)), line => Holding().IsMatch(line));
        Assert.Contains("systemd-run --user --unit=pounce-12786 --collect", item, StringComparison.Ordinal);
        Assert.Contains("run --slot pounce-12786 --role nightly/pounce/20261111-160500Z-12786.json --dry-run\n", item, StringComparison.Ordinal);
        Assert.Single(Directory.GetFiles(Path.Combine(scratch.Root, "dispatch", "ready"), "10-*"));
        Assert.DoesNotContain((char)0x2014, item);
    }

    [Fact]
    public async Task Live_drops_the_dry_run_flag_off_writes_nothing_and_the_switch_reads_three_ways()
    {
        using var scratch = new Scratch();
        await PounceHandoffs.WriteAsync(scratch.Store, [(Caught(budget: true), "Staff Engineer", "https://x/1")], PounceHandoff.Live, CancellationToken.None);
        string item = scratch.Text("dispatch/ready/10-pounce-12786.md");
        Assert.Contains("--role nightly/pounce/20261111-160500Z-12786.json\n", item, StringComparison.Ordinal);
        Assert.Contains("budget flag", item, StringComparison.Ordinal);
        Assert.Contains("\"budget\":true", scratch.Text("nightly/pounce/20261111-160500Z-12786.json"), StringComparison.Ordinal);

        using var off = new Scratch();
        Assert.Equal(0, (await PounceHandoffs.WriteAsync(off.Store, [(Caught(), "Staff Engineer", "https://x/1")], PounceHandoff.Off, CancellationToken.None)).Items);
        Assert.False(off.Has("nightly/pounce/20261111-160500Z-12786.json"));

        Assert.Equal((PounceHandoff.Dry, PounceHandoff.Off, PounceHandoff.Live, PounceHandoff.Dry), (PounceHandoff.Mode(null), PounceHandoff.Mode(" Off "), PounceHandoff.Mode("LIVE"), PounceHandoff.Mode("on")));
    }

    [Fact]
    public async Task The_tick_carries_each_passed_role_s_address_and_a_share_that_does_not_answer_fails_no_tick()
    {
        using var scratch = new Scratch();
        var postings = new Postings();
        postings.Add(1, Role(), Now.AddMinutes(-20), Now.AddMinutes(-31), "C# on .NET and Azure");
        var tick = await new PounceTick(scratch.Store, postings, new Tracker(), new Book(postings), new Fixed(Now)).RunAsync(false, CancellationToken.None);
        Assert.Equal("https://job-boards.greenhouse.io/acme/jobs/1", Assert.Single(tick.Passed).Url);

        var run = new RunLine("Pounce", Now);
        await PounceTimer.HandOffAsync(new Down(), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, run, tick, PounceHandoff.Dry, CancellationToken.None);
        Assert.Equal(("success", 1L), (run.Outcome, run.Counts["handoff_failed"]));
        var handed = new RunLine("Pounce", Now);
        await PounceTimer.HandOffAsync(scratch.Store, Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, handed, tick, PounceHandoff.Dry, CancellationToken.None);
        Assert.Equal(1L, handed.Counts["handed"]);
    }

    [Theory]
    [InlineData("https://www.okta.com/company/careers/job-listing/?gh_jid=8458121", "okta", "8458121", "https://job-boards.greenhouse.io/embed/job_app?for=okta&token=8458121")]
    [InlineData("https://copilotiq.com/careers/?gh_jid=5324699007", "copilotiq", "5324699007", "https://job-boards.greenhouse.io/embed/job_app?for=copilotiq&token=5324699007")]
    [InlineData("https://job-boards.greenhouse.io/onestream/jobs/4533401009", "onestream", "4533401009", "https://job-boards.greenhouse.io/onestream/jobs/4533401009")]
    public async Task A_role_whose_board_sends_the_applicant_to_the_company_s_site_is_handed_off_with_the_form_the_box_can_fill(string url, string token, string id, string handed)
    {
        using var scratch = new Scratch();
        var postings = new Postings();
        postings.Add(1, Role() with { Url = url, BoardToken = token, PostingId = id }, Now.AddMinutes(-20), Now.AddMinutes(-31), "C# on .NET and Azure");
        var tick = await new PounceTick(scratch.Store, postings, new Tracker(), new Book(postings), new Fixed(Now)).RunAsync(false, CancellationToken.None);
        await PounceHandoffs.WriteAsync(scratch.Store, tick.Passed, PounceHandoff.Live, CancellationToken.None);

        Assert.Contains($"\"url\":\"{handed}\"", scratch.Text("nightly/pounce/20261111-160500Z-1.json"), StringComparison.Ordinal);
        Assert.Contains(handed, scratch.Text("dispatch/ready/10-pounce-1.md"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_fresh_read_takes_the_board_s_own_id_where_its_reader_looks_for_it()
    {
        string sql = (string)typeof(SqlPounceBook).Assembly.GetType("JobHunt.Infrastructure.Features.Jobs.PounceSql", throwOnError: true)!
            .GetField("Fresh", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!.GetRawConstantValue()!;
        string[] columns = [.. sql[(sql.IndexOf("SELECT", StringComparison.Ordinal) + 6)..sql.IndexOf("FROM", StringComparison.Ordinal)].Split(',', StringSplitOptions.TrimEntries)];
        Assert.Equal(("p.[BoardToken]", "p.[Country]", "p.[PostingId]"), (columns[2], columns[16], columns[17]));
    }

    [Fact]
    public void A_role_passed_where_its_run_could_reach_the_morning_waits_for_seven_and_one_passed_by_day_does_not()
    {
        var early = Caught() with { JudgedAt = new DateTimeOffset(2026, 11, 11, 10, 30, 0, TimeSpan.Zero) };
        var caught = new CaughtRole(early.Key, early.Company, "Staff Engineer", "https://x/1", early.BandFlag, early.LiveAt, early.LiveKnown, early.BudgetFlag, early.JudgedAt);
        Assert.Contains("\nNot_before: 2026-11-11T07:00 CST\n", PounceHandoff.Item(caught, PounceHandoff.Dry), StringComparison.Ordinal);
        Assert.Contains("\nNot_before: 2026-11-11T07:00 CST\n", PounceHandoff.Item(caught with { PassedAt = new DateTimeOffset(2026, 11, 11, 9, 45, 0, TimeSpan.Zero) }, PounceHandoff.Dry), StringComparison.Ordinal);
        Assert.Contains("\nNot_before: 2026-11-11T07:00 CST\n", PounceHandoff.Item(caught with { PassedAt = new DateTimeOffset(2026, 11, 11, 9, 30, 0, TimeSpan.Zero) }, PounceHandoff.Dry), StringComparison.Ordinal);
        Assert.Contains("\nNot_before: 2026-11-11T07:00 CST\n", PounceHandoff.Item(caught with { PassedAt = new DateTimeOffset(2026, 11, 11, 9, 15, 0, TimeSpan.Zero) }, PounceHandoff.Dry), StringComparison.Ordinal);
        Assert.DoesNotContain("\nNot_before:", PounceHandoff.Item(caught with { PassedAt = new DateTimeOffset(2026, 11, 11, 9, 14, 0, TimeSpan.Zero) }, PounceHandoff.Dry), StringComparison.Ordinal);
        Assert.DoesNotContain("\nNot_before:", PounceHandoff.Item(caught with { PassedAt = Now }, PounceHandoff.Dry), StringComparison.Ordinal);
    }

    [Fact]
    public void A_wrapper_the_dispatcher_starts_inside_the_morning_window_defers_itself_to_seven_and_never_sleeps_it_out()
    {
        var caught = new CaughtRole(12786, "Zephyr Labs", "Staff Engineer", "https://x/1", "PASS", Now.AddMinutes(-40), true, false, new DateTimeOffset(2026, 11, 11, 9, 10, 0, TimeSpan.Zero));
        string item = PounceHandoff.Item(caught, PounceHandoff.Dry);
        string step1 = item.Split('\n').Single(line => line.StartsWith("1. ", StringComparison.Ordinal));
        string step2 = item.Split('\n').Single(line => line.StartsWith("2. ", StringComparison.Ordinal));

        Assert.DoesNotContain("sleep", step1, StringComparison.Ordinal);
        Assert.Contains("TZ=America/Chicago date", step1, StringComparison.Ordinal);
        Assert.Contains("sed -e '/^Not_before:/d' -e \"0,/^\\$/s/^\\$/Not_before: $(TZ=America/Chicago date +%F)T07:00 CST\\n/\" /mnt/j/dispatch/running/pounce-12786/prompt.md > /mnt/j/nightly/pounce/requeue/10-pounce-12786.md", item, StringComparison.Ordinal);
        Assert.Contains(@"FOLLOW-ON: J:\nightly\pounce\requeue\10-pounce-12786.md", step2, StringComparison.Ordinal);
        Assert.Contains("CLOSED row (step 8)", step2, StringComparison.Ordinal);
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"linkedin|connection request|invite|claude in chrome|chrome", System.Text.RegularExpressions.RegexOptions.IgnoreCase)]
    private static partial System.Text.RegularExpressions.Regex Holding();
}
