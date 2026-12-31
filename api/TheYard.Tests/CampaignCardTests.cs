using System.Text.Json;
using System.Text.RegularExpressions;
using TheYard.Api.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The email campaign's card (ADR-118, Decision 6; the review, F14): the sends dial against the cap the Function
/// holds, the reply rate, the four questions with nothing read and with reads, red at two bounces in a day and at
/// no send by 9 AM with leads ready, the Sunday table, every row and line sourced, the count's start date named,
/// and nothing on the wire that could be a name, an address or a code; the source's minute and hour from a fake
/// reader; the connection string built from the site's own.
/// </summary>
public sealed class CampaignCardTests
{
    // 10:00 CDT on Sunday 25 October 2026.
    private static readonly DateTimeOffset Ten = new(2026, 10, 25, 15, 0, 0, TimeSpan.Zero);

    private static ResourceCardInputs Inputs(IReadOnlyDictionary<string, string?>? facts, double sent = 0, double written = 0, double bounced = 0, double? first = null, double? follow = null)
    {
        var values = new Dictionary<string, double?> { ["sent_today"] = sent, ["written_today"] = written, ["bounced_today"] = bounced, ["replies_today"] = 0, ["first_today"] = first, ["followups_today"] = follow };
        var lastHour = Enumerable.Range(0, 60).Select(i => new ResourceMinute(Ten.AddMinutes(i - 60), values, "test")).ToList();
        var bucket = new ResourceBucket(Ten.AddMinutes(-5), 5, values, values, values, "test");
        IReadOnlyList<ResourceHour> hours = facts is null ? [] : [new ResourceHour(Ten.AddHours(-1), "/subscriptions/s/resourceGroups/RG-THEYARD-SS/providers/Microsoft.Sql/servers/sql-theyard-ss-westus3/databases/sqldb-jobhunt-ss", null, facts, [])];
        return new ResourceCardInputs("24h", TimeSpan.FromDays(1), Ten, new PlanHistoryAvailability(true, "kept in the test"), facts is null ? [] : lastHour, [bucket], [bucket], hours, 1.02);
    }

    private static Dictionary<string, string?> Facts(string mode, string days, string withAddress = "4") => new(StringComparer.Ordinal)
    {
        ["switch"] = mode,
        ["days"] = days,
        ["open"] = "12",
        ["with_address"] = withAddress,
        ["waiting_address"] = "8",
        ["blocked"] = "1",
        ["no_mx"] = "0",
        ["companies"] = "15",
        ["stopped"] = "1",
        ["boards"] = "9",
        ["last_scan"] = "2026-10-25T13:00:04+00:00",
        ["first_written"] = "2026-10-25T13:00:10+00:00",
        ["weeks"] = "B v1, track B\tSunday\tai\t1 of 3 (33 %)",
    };

    [Fact]
    public void The_cap_is_the_Function_s_own_and_the_trip_is_its_two_bounces()
    {
        string rules = File.ReadAllText(Path.Combine(Repo.Root(), "functions", "JobHunt.Domain", "Features", "Campaign", "CampaignRules.cs"));
        string trip = File.ReadAllText(Path.Combine(Repo.Root(), "functions", "JobHunt.Domain", "Features", "Campaign", "DeliveryFailure.cs"));
        Assert.Contains($"public const int DailyCap = {CampaignCard.DailyCap};", rules, StringComparison.Ordinal);
        Assert.Contains($"public const int Bounces = {CampaignCard.Trip};", trip, StringComparison.Ordinal);
    }

    [Fact]
    public void The_cost_row_claims_nothing_of_its_own_and_names_the_shared_database()
    {
        var cost = CampaignCard.View(Inputs(Facts("shadow", "2026-10-25,0,6,0,0"), written: 6)).Rows.Single(r => r.Key == "cost");

        Assert.Equal("nothing of its own this month", cost.Answer);
        Assert.StartsWith("shares the site's Basic database, already on the bill ($1.02 this month on the Azure SQL card)", cost.Detail[0].Text, StringComparison.Ordinal);
        Assert.DoesNotContain("a flat price", cost.Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void With_nothing_read_every_question_says_so_and_nothing_is_red()
    {
        var card = CampaignCard.View(Inputs(null));

        Assert.Equal(["sending", "leads", "answering", "cost"], card.Rows.Select(r => r.Key));
        Assert.All(card.Rows.Take(3), row => Assert.StartsWith("not read", row.Answer, StringComparison.Ordinal));
        Assert.DoesNotContain(card.Rows, row => row.Tone == "alarm");
        Assert.Equal("The email campaign", card.Title);
    }

    [Fact]
    public void In_shadow_the_dial_counts_the_would_sends_and_the_count_names_its_first_day()
    {
        var card = CampaignCard.View(Inputs(Facts("shadow", "2026-10-25,0,6,0,0"), written: 6));

        Assert.Equal(("Written today, in shadow", "6 of 10", 60d), (card.Dials[0].Name, card.Dials[0].Big, card.Dials[0].Percent!.Value));
        Assert.Equal("Shadow: 6 written today", card.Rows[0].Answer);
        Assert.Contains("counting from Sun 25 Oct, 08:00 Central", card.Rows[0].Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("12 open", card.Rows[1].Answer);
        Assert.Contains("4 with an address from a public page · 8 waiting on one (no finder)", card.Rows[1].Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("Nothing sent yet", card.Rows[2].Answer);
        Assert.Equal("good", card.Rows[0].Tone);
    }

    [Fact]
    public void On_it_counts_first_emails_against_the_cap_and_the_reply_rate_over_thirty_days()
    {
        var card = CampaignCard.View(Inputs(Facts("on", "2026-10-23,3,0,0,1;2026-10-24,5,0,0,1;2026-10-25,10,0,0,0"), sent: 10, first: 10, follow: 0));

        Assert.Equal(("First emails today", "10 of 10", 100d), (card.Dials[0].Name, card.Dials[0].Big, card.Dials[0].Percent!.Value));
        Assert.Equal(("2 of 18 sent", "11 %"), (card.Dials[1].Absolute.Replace(" replies", "", StringComparison.Ordinal), card.Dials[1].Big));
        Assert.Equal("10 first emails and 0 cold follow-ups sent today", card.Rows[0].Answer);
        Assert.Equal("2 replies in 30 days", card.Rows[2].Answer);
        Assert.Equal(["Template", "Weekday", "Proof", "Replies of sent"], card.Rows[2].Table.Columns);
    }

    [Fact]
    public void The_twelve_twenty_nine_send_reads_eight_first_emails_on_the_ring_and_nine_cold_follow_ups_under_it()
    {
        var facts = Facts("on", "2026-10-25,17,0,0,0");
        facts["sent_days"] = "2026-10-24,10,0;2026-10-25,8,9";
        var card = CampaignCard.View(Inputs(facts, sent: 17, first: 8, follow: 9));
        var dial = card.Dials[0];

        Assert.Equal(("First emails today", "8 of 10", 80d, "the daily cap"), (dial.Name, dial.Big, dial.Percent!.Value, dial.Absolute));
        Assert.Equal((100d, "cap 10", (double?)null, (string?)null), (dial.Amber!.Value, dial.AmberText, dial.Red, dial.RedText));
        Assert.Equal("9 cold follow-ups also went today, outside the cap. 17 emails in all.", dial.Evidence);
        Assert.Equal(((double?)null, (double?)null), (card.Dials[1].Amber, card.Dials[1].Red));
        Assert.Equal("8 first emails and 9 cold follow-ups sent today", card.Rows[0].Answer);
        Assert.Contains("at most 10 first emails, cold follow-ups outside the cap", card.Rows[0].Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal(["First emails, 60 min", "Bounces, 60 min", "Replies, 60 min"], card.Sparks.Select(spark => spark.Name));
        Assert.Equal([false, true, true], card.Sparks.Select(spark => spark.Count));
        Assert.Equal(80d, card.Sparks[0].Values[^1]);
        Assert.Equal("First emails", card.Chart.Series[0].Name);
        Assert.Equal(80d, card.Chart.Series[0].Points[^1].Value);
        Assert.StartsWith("teal first emails · green written in shadow · red the daily cap of ten first emails; cold follow-ups are outside the cap and are not drawn · each red mark", card.Chart.Legend, StringComparison.Ordinal);
        Assert.Equal("10 first emails a day; cold follow-ups are outside it; 3, 5 and 10 on the first three days of on", card.Readout.Lines.Single(l => l.Label == "The cap").Value);
        Assert.Equal("8 of 10", CardFrame.Complete(card, "the campaign database").Headline);
    }

    [Fact]
    public void Before_the_split_is_read_the_ring_shows_no_share_and_never_the_whole_day_over_the_cap()
    {
        var card = CampaignCard.View(Inputs(Facts("on", "2026-10-25,17,0,0,0"), sent: 17));
        var dial = card.Dials[0];

        Assert.Equal(("First emails today", "17 sent", (double?)null, "split not read yet"), (dial.Name, dial.Big, dial.Percent, dial.Absolute));
        Assert.Equal(((double?)null, (double?)null), (dial.Amber, dial.Red));
        Assert.Equal("First emails and cold follow-ups are counted apart by the Function; its answer is read within the hour. Cold follow-ups are outside the cap of 10.", dial.Evidence);
        Assert.Equal("17 sent today", card.Rows[0].Answer);
        Assert.Equal("Sent", card.Chart.Series[0].Name);
        Assert.StartsWith("teal every email sent, cold follow-ups included · green written in shadow · red the daily cap of ten first emails", card.Chart.Legend, StringComparison.Ordinal);
        Assert.Equal("17 sent", CardFrame.Complete(card, "the campaign database").Headline);
        // A split that does not add up to the day's count (the minutes after the send) is no split.
        Assert.Equal("17 sent", CampaignCard.View(Inputs(Facts("on", "2026-10-25,17,0,0,0"), sent: 17, first: 8, follow: 0)).Dials[0].Big);
    }

    [Fact]
    public void With_no_cold_follow_ups_the_sentence_says_they_are_outside_the_cap_and_shadow_keeps_its_own_dial()
    {
        var none = CampaignCard.View(Inputs(Facts("on", "2026-10-25,6,0,0,0"), sent: 6, first: 6, follow: 0)).Dials[0];
        var one = CampaignCard.View(Inputs(Facts("on", "2026-10-25,7,0,0,0"), sent: 7, first: 6, follow: 1)).Dials[0];
        var shadow = CampaignCard.View(Inputs(Facts("shadow", "2026-10-25,0,6,0,0"), written: 6, first: 6, follow: 0)).Dials[0];

        Assert.Equal(("6 of 10", "No cold follow-ups went today; they are outside the cap."), (none.Big, none.Evidence));
        Assert.Equal("1 cold follow-up also went today, outside the cap. 7 emails in all.", one.Evidence);
        Assert.Equal(("Written today, in shadow", "6 of 10", "cap 10", (double?)null), (shadow.Name, shadow.Big, shadow.AmberText, shadow.Red));
    }

    [Theory]
    [InlineData("on", "true", true)]
    [InlineData("on", "false", false)]
    [InlineData("shadow", "true", false)]
    [InlineData(null, null, false)]
    public void Cold_mail_every_day_reads_a_listed_day_as_any_other_day_and_the_next_send_as_the_next_eight_oclock(string? cold, string? everyDay, bool goes)
    {
        var facts = Facts("on", "2026-10-24,10,0,0,0");
        facts["no_email_today"] = "true";
        facts["next_email_day"] = "2026-10-28";
        facts["cold_followup"] = cold;
        facts["cold_every_day"] = everyDay;
        var card = CampaignCard.View(Inputs(facts, sent: 0));
        string next = card.Readout.Lines.Single(l => l.Label == "Next send").Value;
        string listed = card.Readout.Lines.Single(l => l.Label == "No-email day").Value;

        if (goes)
        {
            Assert.NotEqual("Held: no-email day", card.Rows[0].Answer);
            Assert.Contains("today is listed in J:\\dispatch\\NO-EMAIL-DAYS.txt; cold email still goes · counting from", card.Rows[0].Detail[0].Text, StringComparison.Ordinal);
            Assert.Equal("Mon 26 Oct, 8:00 AM Central; cold email goes every day", next);
            Assert.Equal("today, listed; cold email still goes", listed);
        }
        else
        {
            Assert.Equal("Held: no-email day", card.Rows[0].Answer);
            Assert.Equal("Wed 28 Oct, 8:00 AM Central", next);
            Assert.Equal("today, listed", listed);
        }
    }

    [Fact]
    public void Two_bounces_in_a_day_or_no_send_by_nine_with_leads_ready_is_red()
    {
        var bounced = CampaignCard.View(Inputs(Facts("on", "2026-10-25,4,0,2,0"), sent: 4, bounced: 2));
        var silent = CampaignCard.View(Inputs(Facts("on", "2026-10-24,10,0,0,0"), sent: 0));
        var silentNoLeads = CampaignCard.View(Inputs(Facts("on", "2026-10-24,10,0,0,0", withAddress: "0"), sent: 0));

        Assert.Equal("alarm", bounced.Rows[0].Tone);
        // A red answer names what made it red, never the sent count alone beside an alarm.
        Assert.Equal("2 bounces today, 4 sent", bounced.Rows[0].Answer);
        Assert.Equal("none sent by 9 AM, 4 ready", silent.Rows[0].Answer);
        Assert.Contains("2 bounces today: held in shadow until a person clears campaign/switch.log", bounced.Rows[0].Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("alarm", silent.Rows[0].Tone);
        Assert.Contains("none sent by 9 AM with 4 ready", silent.Rows[0].Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("good", silentNoLeads.Rows[0].Tone);
    }

    [Fact]
    public void A_switch_turned_on_after_the_8_o_clock_pass_is_not_a_morning_with_no_send()
    {
        // The 8 o'clock pass wrote six in shadow today.
        var onNow = Facts("on", "2026-10-24,10,0,0,0;2026-10-25,0,6,0,0");
        IReadOnlyList<ResourceHour> Hours(string modeAtSeven, IReadOnlyDictionary<string, string?> now) =>
            [new ResourceHour(Ten.AddHours(-3), "db", null, Facts(modeAtSeven, "2026-10-24,10,0,0,0"), []), new ResourceHour(Ten.AddHours(-1), "db", null, now, [])];

        var lateOn = CampaignCard.View(Inputs(onNow, sent: 0) with { Hours = Hours("shadow", onNow) });
        var onAtPass = CampaignCard.View(Inputs(onNow, sent: 0) with { Hours = Hours("on", onNow) });

        Assert.Equal("good", lateOn.Rows[0].Tone);
        Assert.Contains("the switch was shadow at the 8 AM pass; the first sends come at the next one", lateOn.Rows[0].Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("alarm", onAtPass.Rows[0].Tone);
        Assert.Contains("none sent by 9 AM with 4 ready", onAtPass.Rows[0].Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_shadow_morning_whose_pass_wrote_nothing_is_still_a_morning_with_no_send()
    {
        var silent = Facts("on", "2026-10-24,10,0,0,0;2026-10-25,0,0,0,0");
        var card = CampaignCard.View(Inputs(silent, sent: 0) with
        {
            Hours = [new ResourceHour(Ten.AddHours(-3), "db", null, Facts("shadow", "2026-10-24,10,0,0,0"), []), new ResourceHour(Ten.AddHours(-1), "db", null, silent, [])],
        });

        Assert.Equal("alarm", card.Rows[0].Tone);
        Assert.Contains("none sent by 9 AM with 4 ready", card.Rows[0].Detail[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_switch_at_the_pass_is_the_newest_early_hour_on_both_sides_of_the_clock_change()
    {
        ResourceHour Hour(DateTimeOffset at, string mode) => new(at, "db", null, Facts(mode, ""), []);
        var today = new DateOnly(2026, 10, 25);

        // 05:00, 06:00 and 07:00 CDT: the newest of the three is the one the pass ran under, in either order.
        var shadowLast = Inputs(null) with { Hours = [Hour(Ten.AddHours(-3), "shadow"), Hour(Ten.AddHours(-5), "on"), Hour(Ten.AddHours(-4), "on")] };
        var onLast = Inputs(null) with { Hours = [Hour(Ten.AddHours(-5), "shadow"), Hour(Ten.AddHours(-3), "on"), Hour(Ten.AddHours(-4), "shadow")] };
        Assert.Equal("shadow", CampaignCard.AtPass(shadowLast, today));
        Assert.Equal("on", CampaignCard.AtPass(onLast, today));

        // Sunday 1 November, the day the clock goes back: 13:30 UTC is 07:30 CST, before the pass; 14:10 UTC is 08:10, after it.
        var fallBack = Inputs(null) with
        {
            Hours = [Hour(new DateTimeOffset(2026, 11, 1, 13, 30, 0, TimeSpan.Zero), "shadow"), Hour(new DateTimeOffset(2026, 11, 1, 14, 10, 0, TimeSpan.Zero), "on")],
        };
        Assert.Equal("shadow", CampaignCard.AtPass(fallBack, new DateOnly(2026, 11, 1)));
    }

    [Fact]
    public void Every_row_and_line_names_its_source_and_the_wire_carries_no_address_or_code()
    {
        var card = CampaignCard.View(Inputs(Facts("shadow", "2026-10-25,0,6,0,0"), written: 6));

        Assert.All(card.Rows, row => Assert.False(string.IsNullOrEmpty(row.Source), row.Key));
        Assert.All(card.Readout.Lines, line => Assert.False(string.IsNullOrEmpty(line.Source), line.Label));
        string wire = JsonSerializer.Serialize(card);
        Assert.DoesNotContain("@", wire, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex("r=[a-z0-9]{6}"), wire);
        Assert.Contains("Sun 25 Oct, 8:00 AM Central", CampaignCard.Next(Ten.AddHours(-3)), StringComparison.Ordinal);
        Assert.Contains("Mon 26 Oct, 8:00 AM Central", CampaignCard.Next(Ten), StringComparison.Ordinal);
        Assert.Contains("Mon 2 Nov, 8:00 AM Central", CampaignCard.Next(new DateTimeOffset(2026, 11, 1, 15, 0, 0, TimeSpan.Zero)), StringComparison.Ordinal);
    }

    private sealed class FakeCounts(CampaignCountsRead read) : ICampaignCounts
    {
        public Task<CampaignCountsRead> ReadAsync(CancellationToken cancellation) => Task.FromResult(read);
    }

    [Fact]
    public async Task The_source_keeps_today_s_four_counts_a_minute_and_the_tables_an_hour()
    {
        var read = new CampaignCountsRead(true, null,
            [new CampaignDay(new DateOnly(2026, 10, 24), 0, 9, 0, 0), new CampaignDay(new DateOnly(2026, 10, 25), 0, 6, 0, 0)],
            new CampaignLeadCounts(12, 4, 8, 1, 0, 0, 15, 1, 9, null, Ten.AddHours(-2), null, null),
            [new CampaignWeekRow("B v1", "Sunday", "B", "ai", 3, 1)]);
        var source = new CampaignSource(new FakeCounts(read), _ => Task.FromResult<FunctionHealth?>(null), _ => Task.FromResult<(string, string?)?>(("/db", null)), "campaign-db");

        var minute = (await source.MinutesAsync(Ten.AddMinutes(-1), Ten, "v", CancellationToken.None)).Single();
        var hour = await source.HourAsync(Ten, Ten.AddHours(-1), CancellationToken.None);
        var unread = await new CampaignSource(new FakeCounts(CampaignCountsRead.Unread("not configured here")), _ => Task.FromResult<FunctionHealth?>(null), _ => Task.FromResult<(string, string?)?>(null), "campaign-db")
            .HourAsync(Ten, Ten.AddHours(-1), CancellationToken.None);

        Assert.Equal((6d, 0d), (minute.Values["written_today"]!.Value, minute.Values["sent_today"]!.Value));
        Assert.Equal("2026-10-24,0,9,0,0;2026-10-25,0,6,0,0", hour.Facts["days"]);
        Assert.Equal("12", hour.Facts["open"]);
        Assert.Equal("B v1, track B\tSunday\tai\t1 of 3 (33 %)", hour.Facts["weeks"]);
        Assert.Equal("/db", hour.ResourceId);
        Assert.Equal("not configured here", unread.Facts[ResourceView.MissingFact]);
    }

    [Theory]
    [InlineData("Server=tcp:sql-theyard-ss-westus3.database.windows.net,1433;Initial Catalog=sqldb-theyard-ss-basic;Authentication=Active Directory Managed Identity;User Id=abc;", true)]
    [InlineData("Data Source=/tmp/yard.db", false)]
    [InlineData(null, false)]
    public void The_campaign_s_connection_is_the_site_s_own_with_the_catalog_changed(string? site, bool built)
    {
        string? campaign = SqlCampaignCounts.For(site, "sqldb-theyard-ss-basic");
        Assert.Equal(built, campaign is not null);
        if (campaign is not null)
        {
            Assert.Contains("Initial Catalog=sqldb-theyard-ss-basic", campaign, StringComparison.Ordinal);
            Assert.Contains("ActiveDirectoryManagedIdentity", campaign.Replace(" ", "", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Password", campaign, StringComparison.OrdinalIgnoreCase);
        }
    }
}
