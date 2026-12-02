using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TheYard.Tests;

/// <summary>
/// A browser that opens /resume goes straight to the review route (ADR: The resume has an address, the addendum
/// that ends the door page): a temporary redirect to /?view=review that keeps a link code and nothing else, with the door word
/// still recorded. ?pdf=1 and every caller that does not ask for a page get the locked PDF, and the deleted door
/// page's words are on no served page and in no code that draws one, so a merge cannot bring the door back.
/// </summary>
public class ResumeRedirectTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string BrowserAccept = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";

    /// <summary>The deleted door page's own sentences.</summary>
    private static readonly string[] DoorWords = ["Open the PDF on its own", "The system it describes is running"];

    private readonly HttpClient _client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private async Task<HttpResponseMessage> AsABrowserAsync(string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Accept.ParseAdd(BrowserAccept);
        return await _client.SendAsync(request);
    }

    [Theory]
    [InlineData("/resume", "/?view=review")]
    [InlineData("/resume?src=email&r=k7f2qa", "/?view=review&r=k7f2qa")]
    [InlineData("/resume?r=junk&src=linkedin", "/?view=review")]
    [InlineData("/resume?src=x&r=%3Cscript%3E&utm_source=card", "/?view=review")]
    public async Task A_browser_is_sent_to_the_review_route_with_a_link_code_and_nothing_else(string asked, string location)
    {
        using var response = await AsABrowserAsync(asked);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal(location, response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task The_pdf_query_answers_the_locked_bytes_to_a_browser()
    {
        using var response = await AsABrowserAsync("/resume?pdf=1&src=email");
        byte[] body = await response.Content.ReadAsByteArrayAsync();
        string locked = File.ReadAllText(Path.Combine(Repo.Root(), "api", "TheYard.Api", "wwwroot", "docs", "resume.sha256")).Trim();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal(ResumeDoor.FileName, response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal(locked, Convert.ToHexStringLower(SHA256.HashData(body)));
    }

    [Fact]
    public async Task A_caller_that_asks_for_a_pdf_still_gets_the_pdf()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/resume?src=email");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/pdf"));
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task The_redirect_still_records_the_door_word()
    {
        using var response = await AsABrowserAsync("/resume?src=email");
        string metrics = await _client.GetStringAsync("/api/admin/metrics");

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        // The request ring records the same path the activity hook does.
        Assert.Contains("\"/resume/email\"", metrics, StringComparison.Ordinal);
        Assert.DoesNotContain("src=", metrics, StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_served_page_carries_the_deleted_door_pages_words()
    {
        var follow = factory.CreateClient();
        follow.DefaultRequestHeaders.Accept.ParseAdd(BrowserAccept);
        string[] addresses = [.. ServedAddresses.All(frontendServed: false)
            .Where(address => address.Kind != "api")
            .Select(address => address.Address), "/resume?src=email&r=k7f2qa"];
        var carrying = new List<string>();
        foreach (string address in addresses)
        {
            using var response = await follow.GetAsync(address);
            if (response.Content.Headers.ContentType?.MediaType != "text/html")
            {
                continue;
            }
            string html = await response.Content.ReadAsStringAsync();
            carrying.AddRange(DoorWords.Where(words => html.Contains(words, StringComparison.Ordinal)).Select(words => $"{address}: {words}"));
        }

        Assert.Empty(carrying);
    }

    [Fact]
    public void No_code_that_draws_a_page_carries_the_deleted_door_pages_words()
    {
        string root = Repo.Root();
        var drawing = new[] { "src", "render", "public", "data", Path.Combine("api", "TheYard.Api") }
            .Select(folder => Path.Combine(root, folder))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            .Where(path => path.EndsWith(".ts", StringComparison.Ordinal) || path.EndsWith(".tsx", StringComparison.Ordinal)
                || path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".json", StringComparison.Ordinal)
                || path.EndsWith(".html", StringComparison.Ordinal) || path.EndsWith(".css", StringComparison.Ordinal))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}node_modules{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                && !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Append(Path.Combine(root, "index.html"));
        var carrying = drawing.Where(File.Exists)
            .Where(path => File.ReadAllText(path) is var text && DoorWords.Any(words => text.Contains(words, StringComparison.Ordinal)))
            .Select(path => Path.GetRelativePath(root, path));

        Assert.Empty(carrying);
    }
}
