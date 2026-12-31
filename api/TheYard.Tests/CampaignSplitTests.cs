using System.Text.Json;
using TheYard.Api.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The campaign's split as the site reads it (ADR-118, the addendum on first emails against the cap): the health route's
/// cold_followup, cold_every_day and sent_days kept only in their own shapes; the source's minute keeping today's first
/// emails and cold follow-ups only while they add up to today's total; and the route read again when they do not, at most
/// once every five minutes. Fakes of the ports only.
/// </summary>
public sealed class CampaignSplitTests
{
    /// <summary>08:05 CST on Tuesday 29 December 2026, minutes after the send.</summary>
    private static readonly DateTimeOffset AfterSend = new(2026, 12, 29, 14, 5, 0, TimeSpan.Zero);

    private static readonly CampaignCountsRead Seventeen = new(true, null, [new CampaignDay(new DateOnly(2026, 12, 29), 17, 0, 0, 0)], null, []);

    [Fact]
    public void The_health_answer_keeps_the_three_fields_and_drops_each_that_is_not_its_shape()
    {
        FunctionHealth Read(string json)
        {
            using var answer = JsonDocument.Parse(json);
            return FunctionHealth.From(answer.RootElement);
        }
        var full = Read("""{"cold_followup":"on","cold_every_day":true,"sent_days":[{"day":"2026-12-28","capped":10,"outside_cap":0},{"day":"2026-12-29","capped":8,"outside_cap":9}]}""");
        var none = Read("""{"switches":{"EMAIL_CAMPAIGN":"on"}}""");
        var wrong = Read("""{"cold_followup":"maybe","cold_every_day":"yes","sent_days":[{"day":"2026-12-29","capped":"8","outside_cap":9}]}""");
        var negative = Read("""{"sent_days":[{"day":"29 Dec","capped":8,"outside_cap":9}]}""");

        Assert.Equal(("on", "true", "2026-12-28,10,0;2026-12-29,8,9"), (full.ColdFollowUp, full.ColdEveryDay, full.SentDays));
        Assert.Equal(((string?)null, (string?)null, (string?)null), (none.ColdFollowUp, none.ColdEveryDay, none.SentDays));
        Assert.Equal(((string?)null, (string?)null, (string?)null), (wrong.ColdFollowUp, wrong.ColdEveryDay, wrong.SentDays));
        Assert.Null(negative.SentDays);
    }

    [Fact]
    public void A_day_the_fact_does_not_list_sent_none_and_no_fact_is_no_split()
    {
        var day = new DateOnly(2026, 12, 29);

        Assert.Equal((8, 9), CampaignSource.SplitOf("2026-12-28,10,0;2026-12-29,8,9", day));
        Assert.Equal((0, 0), CampaignSource.SplitOf("2026-12-28,10,0", day));
        Assert.Null(CampaignSource.SplitOf(null, day));
    }

    [Fact]
    public async Task The_minute_keeps_the_split_only_while_it_adds_up_and_reads_the_route_again_no_sooner_than_five_minutes()
    {
        int reads = 0;
        string sentDays = "2026-12-28,10,0";
        var source = new CampaignSource(new Counts(Seventeen), _ =>
        {
            reads++;
            return Task.FromResult<FunctionHealth?>(new FunctionHealth(null, null, null) { SentDays = sentDays });
        }, _ => Task.FromResult<(string, string?)?>(null), "campaign-db");

        // The route still says nothing of today: no split is kept, never a stale one.
        var first = (await source.MinutesAsync(AfterSend, AfterSend, "test", CancellationToken.None)).Single();
        var soon = (await source.MinutesAsync(AfterSend, AfterSend.AddMinutes(2), "test", CancellationToken.None)).Single();
        sentDays = "2026-12-28,10,0;2026-12-29,8,9";
        var still = (await source.MinutesAsync(AfterSend, AfterSend.AddMinutes(4), "test", CancellationToken.None)).Single();
        var caught = (await source.MinutesAsync(AfterSend, AfterSend.AddMinutes(5), "test", CancellationToken.None)).Single();
        var after = (await source.MinutesAsync(AfterSend, AfterSend.AddMinutes(6), "test", CancellationToken.None)).Single();

        Assert.Equal((17d, (double?)null, (double?)null), (first.Values["sent_today"]!.Value, first.Values["first_today"], first.Values["followups_today"]));
        Assert.Null(soon.Values["first_today"]);
        Assert.Null(still.Values["first_today"]);
        Assert.Equal((8d, 9d), (caught.Values["first_today"]!.Value, caught.Values["followups_today"]!.Value));
        Assert.Equal(8d, after.Values["first_today"]!.Value);
        // Read once at the start and once at five minutes; the minute after it agrees, so no read.
        Assert.Equal(2, reads);
        Assert.Contains("first_today", CampaignSource.Readings);
    }

    [Fact]
    public async Task The_hour_keeps_the_three_facts_and_null_when_the_route_does_not_say()
    {
        var answered = new CampaignSource(new Counts(Seventeen), _ => Task.FromResult<FunctionHealth?>(new FunctionHealth(null, null, null) { ColdFollowUp = "on", ColdEveryDay = "true", SentDays = "2026-12-29,8,9" }),
            _ => Task.FromResult<(string, string?)?>(null), "campaign-db");
        var silent = new CampaignSource(new Counts(Seventeen), _ => Task.FromResult<FunctionHealth?>(null), _ => Task.FromResult<(string, string?)?>(null), "campaign-db");

        var hour = await answered.HourAsync(AfterSend, AfterSend.AddHours(-1), CancellationToken.None);
        var none = await silent.HourAsync(AfterSend, AfterSend.AddHours(-1), CancellationToken.None);

        Assert.Equal(("on", "true", "2026-12-29,8,9"), (hour.Facts["cold_followup"], hour.Facts["cold_every_day"], hour.Facts["sent_days"]));
        Assert.Null(none.Facts["sent_days"]);
    }

    private sealed class Counts(CampaignCountsRead read) : ICampaignCounts
    {
        public Task<CampaignCountsRead> ReadAsync(CancellationToken cancellation) => Task.FromResult(read);
    }
}
