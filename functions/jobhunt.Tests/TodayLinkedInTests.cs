using System.Net;
using System.Text;
using JobHunt.Domain.Features.Card;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// LinkedIn posting's line on the morning card (TheYard's ADR: LinkedIn posting through the self-serve API): one line a
/// state, after the NOT WORKING block and before the roles only Steve can unblock; lapsed joins the NOT WORKING block;
/// connected, or a status nobody could read, draws nothing. The status is a made-up answer; nothing reaches the site.
/// </summary>
public sealed class TodayLinkedInTests
{
    private const string Link = "https://theyard.stevenstout.biz/api/linkedin/connect";

    private static string Card(LinkedInPosting? posting, params string[] notWorking) =>
        TodayCard.Render(new TodayInputs(new DateTime(2026, 11, 30, 7, 30, 0), null, string.Empty, new Dictionary<string, string>(), new HashSet<string>(),
            new Dictionary<string, string>(), string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, null, string.Empty, string.Empty, [])
        { LinkedIn = posting, NotWorking = notWorking });

    [Fact]
    public void From_day_50_the_card_says_reconnect_by_the_day_with_the_one_tap_link()
    {
        string card = Card(new LinkedInPosting("expiring", "Fri, Jan 29, 2027", Link));
        Assert.Contains($"\nLinkedIn posting: reconnect by Fri, Jan 29, 2027 (one tap): {Link}\n\n", card, StringComparison.Ordinal);
        Assert.DoesNotContain("## NOT WORKING", card, StringComparison.Ordinal);
    }

    [Fact]
    public void Lapsed_joins_the_not_working_block_after_its_own_lines()
    {
        string card = Card(new LinkedInPosting("lapsed", "Fri, Jan 29, 2027", Link), "NOT WORKING: the nightly run (dispatch)");
        Assert.Contains($"## NOT WORKING (dispatch/NOT-WORKING.md)\n\n- NOT WORKING: the nightly run (dispatch)\n- NOT WORKING: LinkedIn posting is on the browser until you reconnect: {Link}\n\n", card, StringComparison.Ordinal);
        Assert.DoesNotContain("LinkedIn posting: ", card, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not_set_up")]
    [InlineData("not_connected")]
    public void Before_the_hookup_the_card_points_at_its_steps(string state)
    {
        string card = Card(new LinkedInPosting(state, null, Link));
        Assert.Contains(@"LinkedIn posting: your 15-minute hookup is waiting: J:\mentor\linkedinapi1129\STEVE-HOOKUP-STEPS.md" + "\n\n", card, StringComparison.Ordinal);
    }

    [Fact]
    public void Connected_or_not_read_draws_nothing()
    {
        string quiet = Card(null);
        Assert.Equal(quiet, Card(new LinkedInPosting("connected", "Fri, Jan 29, 2027", Link)));
        Assert.DoesNotContain("LinkedIn posting", quiet, StringComparison.Ordinal);
    }

    [Fact]
    public void The_line_sits_after_the_not_working_block_and_before_the_written_line_s_followers()
    {
        string card = Card(new LinkedInPosting("expiring", "Fri, Jan 29, 2027", Link), "NOT WORKING: something");
        int block = card.IndexOf("## NOT WORKING", StringComparison.Ordinal);
        int line = card.IndexOf("LinkedIn posting: reconnect by", StringComparison.Ordinal);
        Assert.True(block > 0 && line > block, card);
    }

    [Fact]
    public async Task The_source_reads_the_site_s_public_status_and_a_failed_read_is_no_line()
    {
        const string answer = """{"state":"expiring","tone":"warn","expires_at":"Fri, Jan 29, 2027","reconnect_url":"https://theyard.stevenstout.biz/api/linkedin/connect","facts":[]}""";
        var asked = new List<Uri>();
        using var scratch = new Scratch();
        var reader = new JobHunt.Infrastructure.Features.Card.TodayCardSource(scratch.Store, new Answering(asked, HttpStatusCode.OK, answer), new Clock());
        var inputs = await reader.ReadAsync(CancellationToken.None);
        Assert.Equal(new LinkedInPosting("expiring", "Fri, Jan 29, 2027", Link), inputs.LinkedIn);
        Assert.Contains(new Uri("https://theyard.stevenstout.biz/api/linkedin/status"), asked);

        var failed = new JobHunt.Infrastructure.Features.Card.TodayCardSource(scratch.Store, new Answering([], HttpStatusCode.BadGateway, "{}"), new Clock());
        Assert.Null((await failed.ReadAsync(CancellationToken.None)).LinkedIn);
    }

    /// <summary>A client factory whose every call answers one made-up status and is written down.</summary>
    private sealed class Answering(List<Uri> asked, HttpStatusCode status, string body) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new Handler(asked, status, body));

        private sealed class Handler(List<Uri> asked, HttpStatusCode status, string body) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                asked.Add(request.RequestUri!);
                bool linkedIn = request.RequestUri!.AbsolutePath == "/api/linkedin/status";
                return Task.FromResult(new HttpResponseMessage(linkedIn ? status : HttpStatusCode.NotFound)
                {
                    Content = new StringContent(linkedIn ? body : "{}", Encoding.UTF8, "application/json"),
                });
            }
        }
    }

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 30, 13, 30, 0, TimeSpan.Zero);
    }
}
