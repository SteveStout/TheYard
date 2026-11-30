
using TheYard.Application.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// The LinkedIn posting card's status and the 60-day clock (ADR: LinkedIn posting through the self-serve API): each
/// state by day with the mockups' sentences and dates, the sealed token's round trip, a changed signing key reading as
/// lapsed, and the day-50 calendar file. Memory stores and a hand-moved clock; nothing reaches LinkedIn.
/// </summary>
public sealed class LinkedInStatusTests
{
    private static async Task<LinkedInStatus> StatusAsync(LinkedInKit kit) =>
        await new ReadLinkedInStatusHandler(kit.Store, kit.Tools).HandleAsync(new ReadLinkedInStatusQuery(), CancellationToken.None);

    private static string Fact(LinkedInStatus status, string reading) => status.Facts.Single(f => f.Key == reading).Value;

    [Fact]
    public async Task Before_the_hookup_the_card_says_not_set_up_with_ten_readings_in_order()
    {
        var kit = new LinkedInKit(setUp: false);
        var status = await new ReadLinkedInStatusHandler(kit.Store, kit.Tools).HandleAsync(new ReadLinkedInStatusQuery(), CancellationToken.None);
        Assert.Equal(("not_set_up", "info", "Not set up yet. Posts go out by the browser."), (status.State, status.Tone, status.Line));
        Assert.Equal(["Posts go out by", "LinkedIn app", "Connected as", "Connected on", "Good until", "Reconnect from", "Carousel upload", "First comment", "Last post sent", "LinkedIn API version"],
            status.Facts.Select(f => f.Key));
        Assert.Equal(["The browser", "Not set up yet", "Nobody yet", "Not yet", "Not connected", "Not connected", "Not checked yet", "Not tried yet", "None yet", "2026-11"],
            status.Facts.Select(f => f.Value));
        Assert.StartsWith("Waiting on the app's two values, LINKEDIN_CLIENT_ID and LINKEDIN_CLIENT_SECRET", status.OperatorNote, StringComparison.Ordinal);
        Assert.False(status.Connected);
    }

    [Fact]
    public async Task Tables_not_published_yet_read_as_not_set_up_even_with_the_app_s_values()
    {
        var status = await StatusAsync(new LinkedInKit(ready: false));
        Assert.Equal("not_set_up", status.State);
        Assert.Equal("Set up", Fact(status, "LinkedIn app"));
    }

    [Fact]
    public async Task Set_up_and_nobody_connected_offers_the_connect()
    {
        var status = await StatusAsync(new LinkedInKit());
        Assert.Equal(("not_connected", "info", "Set up, not connected yet. Posts go out by the browser."), (status.State, status.Tone, status.Line));
        Assert.Equal("LinkedIn asks you to allow TheYard Publisher. That pins your account: after it, only your account can reconnect.", status.OperatorNote);
    }

    [Theory]
    [InlineData(0.04, "connected", "good", "Connected. 60 days left.")]
    [InlineData(49, "connected", "good", "Connected. 11 days left.")]
    [InlineData(50, "expiring", "warn", "Reconnect by Fri, Jan 29, 2027. 10 days left.")]
    [InlineData(59, "expiring", "warn", "Reconnect by Fri, Jan 29, 2027. 1 day left.")]
    [InlineData(60, "lapsed", "bad", "Lapsed on Fri, Jan 29, 2027. Posts go out by the browser until you reconnect.")]
    public async Task Each_day_reads_its_state_and_its_sentence(double day, string state, string tone, string line)
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        kit.Clock.Now = LinkedInKit.Monday.AddDays(day);
        var status = await StatusAsync(kit);
        Assert.Equal((state, tone, line), (status.State, status.Tone, status.Line));
        Assert.Equal("Mon, Nov 30, 2026", Fact(status, "Connected on"));
        Assert.Equal("Steven W. Stout", Fact(status, "Connected as"));
        Assert.Equal("Allowed, checked at connect", Fact(status, "Carousel upload"));
        if (state == "lapsed")
        {
            Assert.Equal(("The browser", "Lapsed Fri, Jan 29, 2027", "Now"), (Fact(status, "Posts go out by"), Fact(status, "Good until"), Fact(status, "Reconnect from")));
            Assert.Equal("LinkedIn will show its Allow screen this time. Tap Allow and posting is back on the API.", status.OperatorNote);
        }
        else
        {
            Assert.Equal(("LinkedIn's API", "Fri, Jan 29, 2027", "Tue, Jan 19, 2027"), (Fact(status, "Posts go out by"), Fact(status, "Good until"), Fact(status, "Reconnect from")));
            Assert.Equal("Reconnect any day. While the yes is still good, LinkedIn skips its Allow screen, so it is one tap.", status.OperatorNote);
        }
        Assert.Equal("Tue, Jan 19, 2027", status.ReconnectFrom);
    }

    [Fact]
    public void Days_left_round_up_and_reconnect_from_is_day_50()
    {
        var expires = LinkedInKit.Monday.AddDays(60);
        Assert.Equal(60, LinkedInClock.DaysLeft(expires, LinkedInKit.Monday.AddHours(1)));
        Assert.Equal(10, LinkedInClock.DaysLeft(expires, LinkedInKit.Monday.AddDays(50)));
        Assert.Equal(0, LinkedInClock.DaysLeft(expires, expires.AddDays(3)));
        Assert.Equal(LinkedInKit.Monday.AddDays(50), LinkedInClock.ReconnectFrom(expires));
        Assert.False(LinkedInClock.Expiring(expires, LinkedInKit.Monday.AddDays(49).AddHours(1)));
        Assert.True(LinkedInClock.Expiring(expires, LinkedInKit.Monday.AddDays(50)));
    }

    [Fact]
    public void The_seal_opens_what_it_sealed_never_twice_the_same_and_not_under_another_key()
    {
        var seal = new LinkedInTokenSeal("the first signing key");
        var (first, nonce) = seal.Seal("AQX-the-token");
        var (second, other) = seal.Seal("AQX-the-token");
        Assert.Equal("AQX-the-token", seal.Open(first, nonce));
        Assert.Equal(12, nonce.Length);
        Assert.NotEqual(nonce, other);
        Assert.NotEqual(first, second);
        Assert.DoesNotContain("AQX", System.Text.Encoding.UTF8.GetString(first), StringComparison.Ordinal);
        Assert.Null(new LinkedInTokenSeal("a changed signing key").Open(first, nonce));
        Assert.Null(seal.Open(null, nonce));
        first[0] ^= 1;
        Assert.Null(seal.Open(first, nonce));
    }

    [Fact]
    public async Task A_row_sealed_under_another_signing_key_reads_as_lapsed_one_reconnect()
    {
        var before = new LinkedInKit(signingKey: "the key before the rotation");
        await before.ConnectAsync();
        var after = new LinkedInKit(signingKey: "the key after the rotation");
        await after.Store.KeepConnectionAsync((await before.Store.ConnectionAsync(CancellationToken.None))!, CancellationToken.None);
        var status = await StatusAsync(after);
        Assert.Equal(("lapsed", "bad"), (status.State, status.Tone));
        Assert.StartsWith("Lapsed on Mon, Nov 30, 2026.", status.Line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_status_is_kept_half_a_minute_and_dropped_by_a_connect()
    {
        var kit = new LinkedInKit();
        Assert.Equal("not_connected", (await StatusAsync(kit)).State);
        await kit.ConnectAsync();
        Assert.Equal("not_connected", (await StatusAsync(kit)).State);
        kit.Clock.Now = kit.Clock.Now.AddSeconds(31);
        Assert.Equal("connected", (await StatusAsync(kit)).State);
        kit.Tools.Statuses.Drop();
        Assert.Equal("connected", (await StatusAsync(kit)).State);
    }

    [Fact]
    public async Task The_status_never_carries_the_token_the_sub_or_a_secret()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        string json = System.Text.Json.JsonSerializer.Serialize(await StatusAsync(kit));
        foreach (string secret in new[] { "the-test-token", "sub-steve", "client-secret", "client-id" })
        {
            Assert.DoesNotContain(secret, json, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task The_reminder_is_day_50_at_8_Central_with_the_link_and_an_alarm()
    {
        var kit = new LinkedInKit(origin: "https://theyard.stevenstout.biz");
        var handler = new ReadLinkedInReminderHandler(kit.Store, kit.Tools);
        Assert.Null(await handler.HandleAsync(new ReadLinkedInReminderQuery(), CancellationToken.None));
        await kit.ConnectAsync();
        string ics = (await handler.HandleAsync(new ReadLinkedInReminderQuery(), CancellationToken.None))!;
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", ics, StringComparison.Ordinal);
        Assert.Contains("\r\nDTSTART:20270119T140000Z\r\n", ics, StringComparison.Ordinal);
        Assert.Contains("\r\nSUMMARY:Reconnect LinkedIn posting (one tap)\r\n", ics, StringComparison.Ordinal);
        Assert.Contains("\r\nURL:https://theyard.stevenstout.biz/api/linkedin/connect\r\n", ics, StringComparison.Ordinal);
        Assert.Contains("https://theyard.stevenstout.biz/api/linkedin/connect", ics.Replace("\r\n ", "", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Contains("BEGIN:VALARM\r\nACTION:DISPLAY", ics, StringComparison.Ordinal);
        Assert.Contains("TRIGGER;RELATED=START:PT0S", ics, StringComparison.Ordinal);
        Assert.All(ics.Split("\r\n"), line => Assert.True(System.Text.Encoding.UTF8.GetByteCount(line) <= 75, line));
    }
}
