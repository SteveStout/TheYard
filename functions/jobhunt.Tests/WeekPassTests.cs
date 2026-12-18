using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// WeekFollowUps end to end on the fakes: a quiet thread gets one Gmail draft in its thread for Steve's tap and nothing
/// sends; shadow writes only the list; the next day's re-read takes the draft back when Steve wrote since; a row whose
/// silence is over two weeks is left to the 21-day reconnect; an excluded company never reaches a draft.
/// </summary>
public sealed class WeekPassTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 5, 0, TimeSpan.Zero);

    private static readonly DateOnly Day = new(2026, 12, 18);

    private readonly ReconnectWorld _world = new();

    public void Dispose() => _world.Dispose();

    private async Task<Conversation> BenAsync(int quietDays = 7)
    {
        var row = new Conversation
        {
            Id = 7, PersonKey = "ben.nagrani@meridianlink.com", FirstName = "Ben", FullName = "Ben Nagrani", Company = "meridianlink", CompanyKey = "meridianlink.com",
            Email = "ben.nagrani@meridianlink.com", Source = "gmail", ThreadIds = ["t-ben"], FirstTwoWayAt = Now.AddDays(-12), LastChannel = Channel.Email,
            LastSubject = "an older thread's subject", LastOutboundAt = Now.AddDays(-quietDays).AddMinutes(-31), LastInboundAt = Now.AddDays(-quietDays),
        };
        await _world.Rows.UpsertAsync(row, Now, CancellationToken.None);
        _world.Thread("t-ben", "Follow up from MeridianLink",
            new ThreadMessage("Steven Stout <stevenstout11@gmail.com>", row.LastOutboundAt!.Value, true, false, "Ben, the updated 90-day plan is attached.", row.Email!, "<s-plan@gmail.com>"),
            new ThreadMessage("Ben Nagrani <Ben.Nagrani@meridianlink.com>", row.LastInboundAt!.Value, false, false, "I will be sure to share these verbatim with Orlando.", "stevenstout11@gmail.com", "<b-orlando@meridianlink.com>"));
        _world.Write(WeekFiles.Topics, "ben.nagrani@meridianlink.com\tthe Remote Sr Software Engineer - Team lead role\n");
        return _world.Rows.Store[row.PersonKey];
    }

    private async Task<WeekResult> RunAsync(WeekMode mode, DateTimeOffset at) =>
        await new WeekFollowUps(_world.Rows, _world.Gmail, _world.Drafts, _world.Share, new NetworkFakes.FixedTime(at))
            .RunAsync(mode, DateOnly.FromDateTime(CentralClock.Local(at)), await _world.Rows.OpenAsync(CancellationToken.None), at, CancellationToken.None);

    [Fact]
    public async Task Ben_gets_one_gmail_draft_in_his_thread_replying_to_his_newest_message_and_nothing_sends()
    {
        await BenAsync();
        var result = await RunAsync(WeekMode.On, Now);
        Assert.Equal(1, result.Drafted);
        var draft = Assert.Single(_world.Drafts.Written);
        Assert.Equal("t-ben", draft.ThreadId);
        Assert.Equal("<b-orlando@meridianlink.com>", draft.InReplyTo);
        Assert.Equal("Re: Follow up from MeridianLink", draft.Subject);
        Assert.StartsWith("Ben,\n\nIt has been a week since we talked about the Remote Sr Software Engineer - Team lead role.", draft.Text, StringComparison.Ordinal);
        Assert.Empty(_world.Mail.Sent);
        Assert.Equal(ConversationState.Drafted, _world.Rows.Store["ben.nagrani@meridianlink.com"].State);
        Assert.StartsWith("FOLLOW-UPS WAITING: 1 (top 3: Ben Nagrani (meridianlink))", WeekFiles.CardLine(WeekFiles.Parse(_world.Read(WeekFiles.ListPath(Day)))), StringComparison.Ordinal);
        Assert.Contains("ben.nagrani@meridianlink.com\tr-1\tt-ben", _world.Read(WeekFiles.Ledger), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_second_day_never_drafts_the_same_silence_again()
    {
        await BenAsync();
        await RunAsync(WeekMode.On, Now);
        await RunAsync(WeekMode.On, Now.AddDays(1));
        Assert.Single(_world.Drafts.Written);
    }

    [Fact]
    public async Task Shadow_lists_the_would_draft_and_writes_nothing_to_gmail()
    {
        await BenAsync();
        var result = await RunAsync(WeekMode.Shadow, Now);
        Assert.Equal(1, result.Drafted);
        Assert.Empty(_world.Drafts.Written);
        Assert.Contains("would-draft\tBen Nagrani", _world.Read(WeekFiles.ListPath(Day)), StringComparison.Ordinal);
        Assert.Contains("It has been a week since we talked about", _world.Read(WeekFiles.TextPath(Day)), StringComparison.Ordinal);
        Assert.Equal(ConversationState.Open, _world.Rows.Store["ben.nagrani@meridianlink.com"].State);
    }

    [Fact]
    public async Task Off_does_nothing()
    {
        await BenAsync();
        var result = await RunAsync(WeekMode.Off, Now);
        Assert.Empty(result.Lines);
        Assert.Equal(string.Empty, _world.Read(WeekFiles.ListPath(Day)));
    }

    [Fact]
    public async Task A_draft_is_taken_back_when_steve_wrote_in_the_thread_since_it_was_made()
    {
        await BenAsync();
        await RunAsync(WeekMode.On, Now);
        _world.Add("t-ben", new ThreadMessage("Steven Stout <stevenstout11@gmail.com>", Now.AddHours(3), true, false, "Ben, one more thing.", "ben.nagrani@meridianlink.com", "<s-more@gmail.com>"));
        var next = await RunAsync(WeekMode.On, Now.AddDays(1));
        Assert.Equal(1, next.Dropped);
        Assert.DoesNotContain("r-1", _world.Drafts.Existing);
        Assert.Equal(ConversationState.Open, _world.Rows.Store["ben.nagrani@meridianlink.com"].State);
    }

    [Fact]
    public async Task A_silence_over_two_weeks_is_left_to_the_reconnect_and_six_days_is_not_yet()
    {
        await BenAsync(quietDays: 15);
        Assert.Empty((await RunAsync(WeekMode.On, Now)).Lines);
        Assert.Empty(_world.Drafts.Written);
        _world.Rows.Store.Clear();
        await BenAsync(quietDays: 6);
        Assert.Empty((await RunAsync(WeekMode.On, Now)).Lines);
    }

    [Fact]
    public async Task A_never_listed_company_is_skipped_with_its_reason_and_no_draft()
    {
        await BenAsync();
        _world.Write(WeekGate.NeverPath, "company\tMeridianLink\ttest\n");
        var result = await RunAsync(WeekMode.On, Now);
        Assert.Empty(_world.Drafts.Written);
        Assert.Contains(result.Lines, l => l.Status == "skipped" && l.Detail.StartsWith("never.tsv: MeridianLink", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_row_with_no_topic_is_listed_and_not_drafted()
    {
        await BenAsync();
        _world.Write(WeekFiles.Topics, string.Empty);
        var result = await RunAsync(WeekMode.On, Now);
        Assert.Empty(_world.Drafts.Written);
        Assert.Contains(result.Lines, l => l.Detail.StartsWith("no topic yet", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_waiting_draft_is_taken_back_when_the_person_asks_to_stop_or_the_mail_bounces()
    {
        var ben = await BenAsync();
        await RunAsync(WeekMode.On, Now);
        await _world.Rows.SetStateAsync(ben.Id, ConversationState.Stopped, "stop", CancellationToken.None);
        var next = await RunAsync(WeekMode.On, Now.AddDays(1));
        Assert.Equal(1, next.Dropped);
        Assert.DoesNotContain("r-1", _world.Drafts.Existing);
        Assert.Equal(ConversationState.Stopped, _world.Rows.Store["ben.nagrani@meridianlink.com"].State);
    }

    [Fact]
    public async Task A_draft_left_unsent_for_seven_days_is_taken_back_and_the_row_opens_again()
    {
        await BenAsync();
        await RunAsync(WeekMode.On, Now);
        Assert.Equal(0, (await RunAsync(WeekMode.On, Now.AddDays(6))).Dropped);
        var late = await RunAsync(WeekMode.On, Now.AddDays(7));
        Assert.Equal(1, late.Dropped);
        Assert.Contains(late.Lines, l => l.Status == "dropped" && l.Detail.Contains("unsent for 7 days", StringComparison.Ordinal));
        Assert.Equal(ConversationState.Open, _world.Rows.Store["ben.nagrani@meridianlink.com"].State);
        Assert.Single(_world.Drafts.Written);
    }

    [Fact]
    public async Task A_draft_still_waiting_stays_on_the_list_and_a_same_day_rerun_keeps_it()
    {
        await BenAsync();
        await RunAsync(WeekMode.On, Now);
        var again = await RunAsync(WeekMode.On, Now.AddHours(1));
        Assert.Single(_world.Drafts.Written);
        Assert.Contains(again.Lines, l => l.Status == "drafted" && l.Detail.Contains("waiting since", StringComparison.Ordinal));
        Assert.StartsWith("FOLLOW-UPS WAITING: 1", WeekFiles.CardLine(WeekFiles.Parse(_world.Read(WeekFiles.ListPath(Day)))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_row_a_reconnect_was_sent_to_keeps_its_sent_id_for_the_company_count()
    {
        var ben = await BenAsync();
        _world.Rows.Store[ben.PersonKey] = ben with { DraftId = Reconnects.SentPrefix + "m-9", DraftedAt = Now.AddDays(-30) };
        var result = await RunAsync(WeekMode.On, Now);
        Assert.Empty(_world.Drafts.Written);
        Assert.Contains(result.Lines, l => l.Detail == "a reconnect went out in the last 60 days");
        Assert.Equal(Reconnects.SentPrefix + "m-9", _world.Rows.Store[ben.PersonKey].DraftId);
    }

    [Fact]
    public async Task A_re_read_that_fails_is_listed_and_the_pass_goes_on()
    {
        await BenAsync();
        _world.Write(WeekFiles.Ledger, $"ben.nagrani@meridianlink.com\tr-9\tt-missing\t{Now.AddDays(-1):o}\n");
        _world.Drafts.Existing.Add("r-9");
        var result = await RunAsync(WeekMode.On, Now);
        Assert.Contains(result.Lines, l => l.Detail.StartsWith("re-read failed", StringComparison.Ordinal));
        Assert.Equal(1, result.Drafted);
    }
}
