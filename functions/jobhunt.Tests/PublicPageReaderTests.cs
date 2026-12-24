using System.Net;
using System.Text;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// PublicPageReader's redirects, at the port with a fake handler: a redirect to plain http, which the real handler
/// never follows from https, is asked again over https and never over http; a loop or another port ends as no page.
/// </summary>
public sealed class PublicPageReaderTests
{
    private const string Html = "<meta name=\"description\" content=\"Beemo is a scheduling app for studios.\">";

    [Fact]
    public async Task A_redirect_to_plain_http_is_read_over_https_and_http_is_never_asked()
    {
        var hops = new Hops
        {
            ["https://beemo.example/"] = Moved("http://www.beemo.example/"),
            ["https://www.beemo.example/"] = () => Page(HttpStatusCode.OK, Html),
        };

        Assert.Equal(Html, await new PublicPageReader(hops).ReadAsync(new Uri("https://beemo.example/"), CancellationToken.None));
        Assert.Equal(["https://beemo.example/", "https://www.beemo.example/"], hops.Asked);
    }

    [Fact]
    public async Task A_relative_redirect_to_plain_http_keeps_its_path_over_https()
    {
        var hops = new Hops
        {
            ["https://beemo.example/"] = Moved("http://beemo.example/en/"),
            ["https://beemo.example/en/"] = () => Page(HttpStatusCode.OK, Html),
        };

        Assert.Equal(Html, await new PublicPageReader(hops).ReadAsync(new Uri("https://beemo.example/"), CancellationToken.None));
    }

    [Fact]
    public async Task A_loop_of_redirects_to_plain_http_ends_as_no_page_after_the_cap()
    {
        var hops = new Hops { ["https://beemo.example/"] = Moved("http://beemo.example/") };

        Assert.Null(await new PublicPageReader(hops).ReadAsync(new Uri("https://beemo.example/"), CancellationToken.None));
        Assert.Equal(PublicPageReader.MostUpgrades + 1, hops.Asked.Count);
        Assert.DoesNotContain(hops.Asked, a => a.StartsWith("http:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("http://beemo.example:8080/")]
    [InlineData("https://www.beemo.example/")]
    public async Task A_redirect_the_reader_does_not_upgrade_is_no_page(string location)
    {
        var hops = new Hops { ["https://beemo.example/"] = Moved(location) };

        Assert.Null(await new PublicPageReader(hops).ReadAsync(new Uri("https://beemo.example/"), CancellationToken.None));
        Assert.Single(hops.Asked);
    }

    [Fact]
    public async Task A_wall_stays_no_page()
    {
        var hops = new Hops { ["https://beemo.example/"] = () => Page(HttpStatusCode.Forbidden, "<title>Just a moment...</title>") };

        Assert.Null(await new PublicPageReader(hops).ReadAsync(new Uri("https://beemo.example/"), CancellationToken.None));
    }

    private static Func<HttpResponseMessage> Moved(string location) => () =>
        new HttpResponseMessage(HttpStatusCode.MovedPermanently) { Headers = { Location = new Uri(location) } };

    private static HttpResponseMessage Page(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "text/html") };

    private sealed class Hops : Dictionary<string, Func<HttpResponseMessage>>, IHttpClientFactory
    {
        public List<string> Asked { get; } = [];

        public HttpClient CreateClient(string name) => new(new Handler(this), disposeHandler: true);

        private sealed class Handler(Hops hops) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                string at = request.RequestUri!.AbsoluteUri;
                hops.Asked.Add(at);
                return Task.FromResult(hops.TryGetValue(at, out var answer) ? answer() : new HttpResponseMessage(HttpStatusCode.NotFound));
            }
        }
    }
}
