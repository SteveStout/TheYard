using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The stale nudge of 12/26 (thread 19f3e503f85d70c3): Steve's FOLLOWUP7 nudge went 12/18 07:55, Ben answered at 18:49
/// that he was out of office for the next 10 days, a reply to that answer was drafted at 18:57, and the 12/26 pass drafted
/// the same nudge again. No nudge repeats one of Steve's earlier messages, none goes while the person's out-of-office
/// window runs, none goes where their newest message already has a reply drafted, and a waiting draft any of those
/// (or a dated hold) catches is taken back by the next pass's re-read.
/// </summary>
public sealed class WeekStaleTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 4, TimeSpan.Zero);

    private static readonly DateTimeOffset Nudged = new(2026, 12, 18, 13, 55, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset Answered = new(2026, 12, 19, 0, 49, 42, TimeSpan.Zero);

    private const string Nudge = "Ben, It has been a week since we talked about the Remote Sr Software Engineer - Team lead role. Is it a bad idea to stay in contact? Do you have any status? theyard.stevenstout.biz/?view=review&r=ofitpu Thanks, Steve";

    private const string Away = "Hi Steve, With the holiday slowdown, things are moving a bit slower than usual, though we are still actively moving your process forward. I have requested your next step, a technical exercise with one of our Team Lead Engineers, and Rosanna will reach out next week to confirm the schedule. I will be out of office for the next 10 days and will follow up once I am back.";

    private readonly ReconnectWorld _world = new();

    public void Dispose() => _world.Dispose();

    private static ThreadMessage Steve(DateTimeOffset at, string words) => new("Steven Stout <stevenstout11@gmail.com>", at, true, false, words, "ben.nagrani@meridianlink.com", $"<s-{at.ToUnixTimeSeconds()}@gmail.com>");

    private static ThreadMessage Ben(DateTimeOffset at, string words, string id = "1a28bc6b46e0e942") =>
        new("Ben Nagrani <Ben.Nagrani@meridianlink.com>", at, false, false, words.Length > 200 ? words[..200] : words, "stevenstout11@gmail.com", $"<b-{at.ToUnixTimeSeconds()}@meridianlink.com>", id);

    [Fact]
    public void A_thread_that_already_holds_steves_nudge_repeats_it()
    {
        Assert.True(WeekStale.Repeats([Steve(Nudged, Nudge), Ben(Answered, Away)], Now));
        Assert.False(WeekStale.Repeats([Steve(Nudged, "Ben, the updated 90-day plan is attached."), Ben(Answered, Away)], Now));
    }

    [Fact]
    public void Only_steves_own_messages_before_the_point_count_as_a_repeat()
    {
        Assert.False(WeekStale.Repeats([Ben(Answered, "> Is it a bad idea to stay in contact? Do you have any status?")], Now));
        Assert.False(WeekStale.Repeats([Steve(Now.AddHours(1), Nudge)], Now));
    }

    [Theory]
    [InlineData("I will be out of office for the next 10 days and will follow up once I am back.", "2026-12-28")]
    [InlineData("I am out of the office until Monday, January 4 with limited access to email.", "2027-01-04")]
    [InlineData("I am currently out of office through 12/31.", "2026-12-31")]
    [InlineData("I'll be on vacation for two weeks.", "2027-01-01")]
    [InlineData("I am out of the office with limited access to email.", "2027-01-01")]
    public void An_out_of_office_line_gives_the_day_the_window_ends(string words, string until)
    {
        Assert.Equal(DateOnly.Parse(until, System.Globalization.CultureInfo.InvariantCulture), WeekStale.AwayUntil(words, Answered));
    }

    [Theory]
    [InlineData("I am out of the office and back on 1/4.", "2027-01-04")]
    [InlineData("OOO, returning January 4th.", "2027-01-04")]
    [InlineData("I am on PTO for 3 days.", "2026-12-21")]
    [InlineData("Thank you, I'm out of office till Dec 22.", "2026-12-22")]
    public void Other_out_of_office_forms_read_their_end_too(string words, string until)
    {
        Assert.Equal(DateOnly.Parse(until, System.Globalization.CultureInfo.InvariantCulture), WeekStale.AwayUntil(words, Answered));
    }

    [Fact]
    public void Their_newest_message_is_theirs_even_when_steve_wrote_after_it()
    {
        var theirs = WeekStale.TheirNewest([Ben(Nudged, "first", "m-1"), Ben(Answered, Away), Steve(Answered.AddHours(1), "Thanks Ben.")]);
        Assert.Equal(Answered, theirs?.At);
        Assert.Null(WeekStale.TheirNewest([Steve(Nudged, Nudge)]));
    }

    [Fact]
    public async Task A_reply_marker_on_an_older_message_does_not_hold_a_nudge_steve_already_answered_past()
    {
        await BenRowAsync();
        _world.Thread("t-ben", "Follow up from MeridianLink", Ben(Nudged.AddDays(-1), "Here is the plan.", "m-old"), Steve(Nudged, "Ben, the updated 90-day plan is attached."));
        _world.Write(ReplyDraft.PlacedPath("m-old"), "r-1 2026-12-17T00:00:00Z\n");
        _world.Rows.Store["ben.nagrani@meridianlink.com"] = _world.Rows.Store["ben.nagrani@meridianlink.com"] with { LastInboundAt = Nudged.AddDays(-1) };
        await RunAsync(Now);
        Assert.Single(_world.Drafts.Written);
    }

    [Fact]
    public void The_reply_marker_read_is_the_one_the_reply_lane_writes()
    {
        Assert.Equal(ReplyDraft.PlacedPath("1a28bc6b46e0e942"), WeekFiles.ReplyPlaced("1a28bc6b46e0e942"));
    }

    [Fact]
    public void A_message_with_no_out_of_office_line_has_no_window()
    {
        Assert.Null(WeekStale.AwayUntil("I will be sure to share these verbatim with Orlando.", Answered));
        Assert.Null(WeekStale.AwayUntil(string.Empty, Answered));
    }

    private async Task<Conversation> BenRowAsync()
    {
        var row = new Conversation
        {
            Id = 7, PersonKey = "ben.nagrani@meridianlink.com", FirstName = "Ben", FullName = "Ben Nagrani", Company = "meridianlink", CompanyKey = "meridianlink.com",
            Email = "ben.nagrani@meridianlink.com", Source = "gmail", ThreadIds = ["t-ben"], FirstTwoWayAt = Nudged.AddDays(-10), LastChannel = Channel.Email,
            LastSubject = "Follow up from MeridianLink", LastOutboundAt = Nudged, LastInboundAt = Answered,
        };
        await _world.Rows.UpsertAsync(row, Now, CancellationToken.None);
        _world.Write(WeekFiles.Topics, "ben.nagrani@meridianlink.com\tthe Remote Sr Software Engineer - Team lead role\n");
        return _world.Rows.Store[row.PersonKey];
    }

    private async Task<WeekResult> RunAsync(DateTimeOffset at) =>
        await new WeekFollowUps(_world.Rows, _world.Gmail, _world.Drafts, _world.Share, new NetworkFakes.FixedTime(at))
            .RunAsync(WeekMode.On, DateOnly.FromDateTime(CentralClock.Local(at)), await _world.Rows.OpenAsync(CancellationToken.None), at, CancellationToken.None);

    [Fact]
    public async Task Bens_thread_of_12_26_gets_no_second_nudge()
    {
        await BenRowAsync();
        _world.Thread("t-ben", "Follow up from MeridianLink", Steve(Nudged, Nudge), Ben(Answered, Away));
        var result = await RunAsync(Now);
        Assert.Empty(_world.Drafts.Written);
        Assert.Contains(result.Lines, l => l.Status == "skipped" && l.Detail.Contains("repeats", StringComparison.Ordinal));
    }

    [Fact]
    public async Task No_nudge_goes_while_their_out_of_office_window_runs_even_when_the_line_is_past_the_snippet()
    {
        await BenRowAsync();
        _world.Thread("t-ben", "Follow up from MeridianLink", Steve(Nudged, "Ben, the updated 90-day plan is attached."), Ben(Answered, Away));
        _world.Gmail.Texts["1a28bc6b46e0e942"] = Away;
        var result = await RunAsync(Now);
        Assert.Empty(_world.Drafts.Written);
        Assert.Contains(result.Lines, l => l.Status == "skipped" && l.Detail.Contains("out of office until 2026-12-28", StringComparison.Ordinal));
    }

    [Fact]
    public async Task No_nudge_goes_where_their_newest_message_already_has_a_reply_drafted()
    {
        await BenRowAsync();
        _world.Thread("t-ben", "Follow up from MeridianLink", Steve(Nudged, "Ben, the updated 90-day plan is attached."), Ben(Answered, "Rosanna will reach out next week to confirm the schedule."));
        _world.Write(ReplyDraft.PlacedPath("1a28bc6b46e0e942"), "r-813248370616003130 2026-12-19T00:57:04Z\n");
        var result = await RunAsync(Now);
        Assert.Empty(_world.Drafts.Written);
        Assert.Contains(result.Lines, l => l.Status == "skipped" && l.Detail.Contains("reply is drafted", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_clean_thread_is_still_drafted()
    {
        await BenRowAsync();
        _world.Thread("t-ben", "Follow up from MeridianLink", Steve(Nudged, "Ben, the updated 90-day plan is attached."), Ben(Answered, "Rosanna will reach out next week to confirm the schedule."));
        _world.Gmail.Texts["1a28bc6b46e0e942"] = "Rosanna will reach out next week to confirm the schedule.";
        await RunAsync(Now);
        Assert.Single(_world.Drafts.Written);
    }

    [Fact]
    public async Task A_waiting_draft_that_repeats_steves_nudge_is_taken_back_by_the_next_re_read()
    {
        var ben = await BenRowAsync();
        _world.Thread("t-ben", "Follow up from MeridianLink", Steve(Nudged, Nudge), Ben(Answered, Away));
        _world.Write(WeekFiles.Ledger, $"{ben.PersonKey}\tr-old\tt-ben\t{Now.AddHours(-1):o}\n");
        _world.Drafts.Existing.Add("r-old");
        _world.Rows.Store[ben.PersonKey] = ben with { State = ConversationState.Drafted, DraftId = "r-old", DraftedAt = Now.AddHours(-1) };
        var result = await RunAsync(Now);
        Assert.Equal(1, result.Dropped);
        Assert.DoesNotContain("r-old", _world.Drafts.Existing);
        Assert.Contains(result.Lines, l => l.Status == "dropped" && l.Detail.Contains("repeats", StringComparison.Ordinal));
        Assert.Empty(_world.Drafts.Written);
    }

    [Fact]
    public async Task A_waiting_draft_whose_person_is_held_to_a_later_day_is_taken_back()
    {
        var ben = await BenRowAsync();
        _world.Thread("t-ben", "Follow up from MeridianLink", Steve(Nudged, "Ben, the updated 90-day plan is attached."));
        _world.Write(DatedHolds.Path, $"{ben.PersonKey}\tuntil 2027-01-29\tSteve 12/22: after the holidays\n");
        _world.Write(WeekFiles.Ledger, $"{ben.PersonKey}\tr-old\tt-ben\t{Now.AddDays(-2):o}\n");
        _world.Drafts.Existing.Add("r-old");
        var result = await RunAsync(Now);
        Assert.Equal(1, result.Dropped);
        Assert.Contains(result.Lines, l => l.Status == "dropped" && l.Detail.Contains("held until 2027-01-29", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Seven_days_unsent_is_counted_in_central_days_so_a_pass_a_second_early_still_takes_it_back()
    {
        var ben = await BenRowAsync();
        _world.Thread("t-ben", "Follow up from MeridianLink", Steve(Nudged, "Ben, the updated 90-day plan is attached."));
        _world.Write(WeekFiles.Ledger, $"{ben.PersonKey}\tr-old\tt-ben\t{Now.AddDays(-7).AddSeconds(1):o}\n");
        _world.Drafts.Existing.Add("r-old");
        var result = await RunAsync(Now);
        Assert.Contains(result.Lines, l => l.Status == "dropped" && l.Detail.Contains("unsent for 7 days", StringComparison.Ordinal));
    }
}
