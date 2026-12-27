using System.Net;
using System.Text.Json;
using JobHunt.Application.Features.Watch;
using JobHunt.Domain.Features.Watch;
using JobHunt.Infrastructure.Features.Watch;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// W17's public media address, read from the Function as a television outside the house reads it: the judge, the read
/// through a fake web port, the web port over a fake HTTP handler that answers, is down and times out, and the heal
/// ladder treating it as a box reading. No call leaves the test (RULE 79).
/// </summary>
public sealed class MediaAddressTests
{
    private const string Jellyfin = """{"LocalAddress": "http://192.168.50.2:8096", "ServerName": "WickedAwsome", "Version": "10.10.7", "ProductName": "Jellyfin Server", "StartupWizardCompleted": true}""";

    private static readonly DateTimeOffset NineThirteen = new(2026, 11, 20, 15, 13, 0, TimeSpan.Zero);

    [Fact]
    public void The_judge_passes_Jellyfin_with_its_version_and_fails_no_answer_or_another_product()
    {
        var up = WatchJudge.MediaAddress("Jellyfin Server", "10.10.7");
        Assert.Equal(new WatchResult("W17", "the public media address", true, "10.10.7", "https://media.stevenstout.biz/System/Info/Public (outside the house)"), up);
        Assert.Equal("no version", WatchJudge.MediaAddress("Jellyfin Server", null).Number);

        var down = WatchJudge.MediaAddress(null, null);
        Assert.False(down.Pass);
        Assert.Equal("no answer", down.Number);
        Assert.Equal("answered as Emby Server", WatchJudge.MediaAddress("Emby Server", "4.8").Number);
        Assert.False(WatchJudge.MediaAddress("Emby Server", "4.8").Pass);
        Assert.Equal("answered with no ProductName", WatchJudge.MediaAddress(string.Empty, null).Number);
    }

    [Theory]
    [InlineData(Jellyfin, true, "10.10.7")]
    [InlineData(null, false, "no answer")]
    [InlineData("""{"title": "Caddy"}""", false, "answered with no ProductName")]
    [InlineData("""["Jellyfin Server"]""", false, "no answer")]
    public async Task The_read_asks_the_public_address_once_and_judges_what_it_answered(string? body, bool pass, string number)
    {
        var web = new FakeWeb(body);
        var result = await MediaAddressWatch.ReadAsync(web, default);
        Assert.Equal("https://media.stevenstout.biz/System/Info/Public", Assert.Single(web.Asked));
        Assert.Equal(pass, result.Pass);
        Assert.Equal(number, result.Number);
    }

    [Fact]
    public async Task The_web_port_answers_the_JSON_when_the_address_is_up_with_no_credential()
    {
        var up = new Handler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Jellyfin) });
        using var info = await new WatchWeb(up).GetAsync(MediaAddressWatch.Info, default);
        Assert.Equal("Jellyfin Server", info!.RootElement.GetProperty("ProductName").GetString());
        Assert.Equal(MediaAddressWatch.Info, up.Asked!.RequestUri!.ToString());
        Assert.Null(up.Asked.Headers.Authorization);
        Assert.DoesNotContain(up.Asked.Headers, h => h.Key.StartsWith("X-Emby", StringComparison.OrdinalIgnoreCase) || h.Key.StartsWith("X-MediaBrowser", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task The_web_port_answers_null_when_the_address_is_down_refused_or_times_out_and_the_row_fails()
    {
        var down = new Handler(_ => new HttpResponseMessage(HttpStatusCode.BadGateway) { Content = new StringContent("502 Bad Gateway") });
        var refused = new Handler(_ => throw new HttpRequestException("Connection refused (media.stevenstout.biz:443)"));
        // HttpClient's own timeout surfaces as a TaskCanceledException over a TimeoutException, with the caller's token still live.
        var slow = new Handler(_ => throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 20 seconds elapsing.", new TimeoutException()));
        foreach (var handler in new[] { down, refused, slow })
        {
            var result = await MediaAddressWatch.ReadAsync(new WatchWeb(handler), default);
            Assert.False(result.Pass);
            Assert.Equal("no answer", result.Number);
        }
    }

    [Fact]
    public async Task A_tick_with_the_web_writes_the_row_beside_the_other_watchers()
    {
        using var s = new Scratch();
        s.Write("dispatch/HEARTBEAT", "2026-11-20T15:10:00Z | dispatch.py\n");
        var result = await new WatchPass(s.Store, _ => null, new At(NineThirteen), new FakeWeb(Jellyfin)).RunAsync(WatchMode.Shadow, default);
        var watchers = result.Results.Where(r => r.Test == "W17").Select(r => r.Name).ToList();
        Assert.Equal(["the dispatcher's heartbeat", "the watch's last tick", "the box card's snapshot", "the dispatcher's pause", "the public media address"], watchers);
        Assert.Contains("| W17 | the public media address | pass | 10.10.7 | https://media.stevenstout.biz/System/Info/Public (outside the house) |", s.Text(WatchTick.File), StringComparison.Ordinal);

        var none = await new WatchPass(s.Store, _ => null, new At(NineThirteen)).RunAsync(WatchMode.Shadow, default);
        Assert.DoesNotContain(none.Results, r => r.Name == "the public media address");
    }

    [Fact]
    public void A_dark_address_opens_no_heal_item_is_said_at_its_second_failing_tick_and_waits_out_the_router_window()
    {
        var dark = WatchJudge.MediaAddress(null, null);
        string FailedAt(string hhmm) => $"06:13\tW17\t{dark.Name}\tpass\t10.10.7\n{hhmm}\tW17\t{dark.Name}\tFAIL\tno answer\n";
        HashSet<string> open = [];

        var first = HealLadder.Plan([dark], FailedAt("09:13"), string.Empty, string.Empty, open, true, NineThirteen);
        Assert.Empty(first.Items);
        Assert.Empty(first.NotWorking);
        var second = HealLadder.Plan([dark], FailedAt("08:58"), string.Empty, string.Empty, open, true, NineThirteen);
        Assert.Empty(second.Items);
        Assert.StartsWith("NOT WORKING: W17 the public media address since 11/20 08:58.", Assert.Single(second.NotWorking), StringComparison.Ordinal);

        // The router's nightly restart takes the address down with it: held to 20 minutes past the window, as the box's other readings are.
        var router = new DateTimeOffset(2026, 12, 28, 8, 13, 0, TimeSpan.Zero);
        Assert.Empty(HealLadder.Plan([dark], FailedAt("01:58"), string.Empty, string.Empty, open, true, router, routerWindows: ["01:41-02:26"]).NotWorking);
        Assert.Single(HealLadder.Plan([dark], FailedAt("01:58"), string.Empty, string.Empty, open, true, router, routerWindows: []).NotWorking);
    }

    private sealed class At(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class FakeWeb(string? media) : IWatchWeb
    {
        public List<string> Asked { get; } = [];

        public Task<JsonDocument?> GetAsync(string url, CancellationToken ct)
        {
            Asked.Add(url);
            return Task.FromResult(url.StartsWith(MediaAddressWatch.Info, StringComparison.Ordinal) && media is not null ? JsonDocument.Parse(media) : null);
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler, IHttpClientFactory
    {
        public HttpRequestMessage? Asked { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request;
            return Task.FromResult(answer(request));
        }
    }
}
