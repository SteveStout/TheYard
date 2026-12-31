using System.Text;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The health route's three campaign fields (ADR-118, the addendum on first emails against the cap): cold_followup and
/// cold_every_day as the send pass reads them from the share, and sent_days, each day's real sends inside and outside the
/// cap, counted by the one rule the pass's own cap keeps; a count that fails leaves sent_days out and the rest stands.
/// Fakes of the ports only (RULE 79); every name below is made up.
/// </summary>
public sealed class MergerWatchCampaignTests
{
    /// <summary>The share's switches as they read on 12/29: cold follow-ups on, every day.</summary>
    private const string Switches = "# RULES FIRST\n- COLDFOLLOWUP: on\n- COLD_EVERY_DAY: on\n";

    /// <summary>08:30 CST Tuesday 12/29, after the morning's send.</summary>
    private static readonly DateTimeOffset AfterSend = new(2026, 12, 29, 14, 30, 0, TimeSpan.Zero);

    private static readonly DateOnly Day = new(2026, 12, 29);

    private static readonly MergerHealth Health = new(12, 0, 0, 0, null);

    /// <summary>The 12/29 send as pass.log wrote it: 8 first emails and 9 cold follow-ups, with a day before and a shadow row.</summary>
    private static IReadOnlyList<LoggedEmail> Rows() =>
    [
        .. Enumerable.Range(1, 8).Select(i => Email(i, Day, touch: 1)),
        .. Enumerable.Range(20, 9).Select(i => Email(i, Day, touch: 2)),
        Email(40, Day.AddDays(-1), touch: 1),
        Email(41, Day, touch: 1) with { Shadow = true },
    ];

    private static LoggedEmail Email(int lead, DateOnly day, int touch) =>
        new(lead, $"k{lead}", null, "Example Co", day, Shadow: false) { Touch = touch };

    [Fact]
    public void The_cap_counts_first_emails_and_leaves_cold_follow_ups_outside_it_only_while_cold_follow_ups_go()
    {
        var today = Rows().Where(e => e.CentralDay == Day && !e.Shadow).ToList();

        Assert.Equal(8, today.Count(e => CampaignRules.Capped(e.Touch, "on")));
        Assert.Equal(8, today.Count(e => CampaignRules.Capped(e.Touch, "shadow")));
        Assert.Equal(17, today.Count(e => CampaignRules.Capped(e.Touch, "off")));
    }

    [Fact]
    public void Sent_days_split_each_real_day_by_the_send_pass_s_own_rule_oldest_first()
    {
        var days = SentDays.Of(Rows(), "on");

        Assert.Equal([new SentDay(Day.AddDays(-1), 1, 0), new SentDay(Day, 8, 9)], days);
    }

    [Fact]
    public async Task The_route_answers_the_switches_and_the_days_beside_its_own_fields()
    {
        DateOnly? asked = null;
        Task<IReadOnlyList<LoggedEmail>> Since(DateOnly from, CancellationToken ct)
        {
            asked = from;
            return Task.FromResult(Rows());
        }
        var campaign = await MergerWatch.CampaignAsync(new Share(Switches), Since, AfterSend, CancellationToken.None);
        var answer = MergerWatch.Answer(Health, (true, "2026-12-30"), null, campaign);

        Assert.Equal(Day.AddDays(-59), asked);
        Assert.Equal("on", answer["cold_followup"]!.GetValue<string>());
        Assert.True(answer["cold_every_day"]!.GetValue<bool>());
        var today = answer["sent_days"]!.AsArray()[^1]!;
        Assert.Equal(("2026-12-29", 8, 9), (today["day"]!.GetValue<string>(), today["capped"]!.GetValue<int>(), today["outside_cap"]!.GetValue<int>()));
        Assert.Equal(12, answer["log_age_s"]!.GetValue<long>());
        Assert.True(answer["no_email_today"]!.GetValue<bool>());
    }

    [Fact]
    public async Task A_count_that_fails_or_no_database_leaves_sent_days_out_and_the_rest_stands()
    {
        static Task<IReadOnlyList<LoggedEmail>> Refuses(DateOnly from, CancellationToken ct) => throw new InvalidOperationException("the database refused");
        var failed = MergerWatch.Answer(Health, (false, "2026-12-30"), null, await MergerWatch.CampaignAsync(new Share(Switches), Refuses, AfterSend, CancellationToken.None));
        var none = MergerWatch.Answer(Health, (false, "2026-12-30"), null, await MergerWatch.CampaignAsync(new Share(null), null, AfterSend, CancellationToken.None));
        var before = MergerWatch.Answer(Health, (false, "2026-12-30"));

        Assert.False(failed.ContainsKey("sent_days"));
        Assert.Equal("on", failed["cold_followup"]!.GetValue<string>());
        Assert.Equal(12, failed["log_age_s"]!.GetValue<long>());
        // No switches file: the pass reads cold follow-ups off and cold mail every day, and the route says the same.
        Assert.Equal(("off", true, false), (none["cold_followup"]!.GetValue<string>(), none["cold_every_day"]!.GetValue<bool>(), none.ContainsKey("sent_days")));
        Assert.False(before.ContainsKey("cold_followup"));
    }

    private sealed class Share(string? switches) : IShareReader
    {
        public Task<bool> ExistsAsync(string path, CancellationToken ct) => Task.FromResult(switches is not null && path == ShareSwitch.File);

        public Task<byte[]> ReadAsync(string path, CancellationToken ct) => Task.FromResult(Encoding.UTF8.GetBytes(switches ?? ""));

        public Task<MergeEntry?> StatAsync(string path, CancellationToken ct) => Task.FromResult<MergeEntry?>(null);

        public Task<IReadOnlyList<MergeEntry>> ListFilesAsync(string folder, CancellationToken ct) => Task.FromResult<IReadOnlyList<MergeEntry>>([]);

        public Task<IReadOnlyList<string>> ListFoldersAsync(string folder, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);
    }
}
