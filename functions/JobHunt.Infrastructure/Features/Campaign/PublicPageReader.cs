namespace JobHunt.Infrastructure.Features.Campaign;

/// <summary>
/// An employer's own page, one keyless GET a night (CareerPageScan): the body when it answers 200 with HTML, null
/// when it does not answer, answers anything else, or runs past <see cref="Timeout"/>. The body is cut at
/// <see cref="MostChars"/>, so one heavy page never holds the hour. A redirect to plain http, which the handler
/// never follows from https, is asked again at the same address over https, at most <see cref="MostUpgrades"/> times.
/// </summary>
public sealed class PublicPageReader(IHttpClientFactory http) : IPageReader
{
    /// <summary>The most characters of a page read; a posting's page is tens of kilobytes, a site's whole careers app a few hundred.</summary>
    public const int MostChars = 2_000_000;

    /// <summary>How many redirects to plain http are asked again over https before the page counts as not answered.</summary>
    public const int MostUpgrades = 3;

    /// <summary>How long one page may take to answer, every hop together; the tests set it shorter.</summary>
    public TimeSpan Timeout { get; init; } = PublicBoardReader.RequestCap;

    /// <inheritdoc />
    public async Task<string?> ReadAsync(Uri page, CancellationToken ct)
    {
        using var cap = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cap.CancelAfter(Timeout);
        try
        {
            var client = http.CreateClient();
            for (int hop = 0; ; hop++)
            {
                using var answer = await client.GetAsync(page, HttpCompletionOption.ResponseHeadersRead, cap.Token);
                if (Upgraded(page, answer) is { } next)
                {
                    if (hop == MostUpgrades)
                    {
                        return null;
                    }
                    page = next;
                    continue;
                }
                if (!answer.IsSuccessStatusCode || answer.Content.Headers.ContentType?.MediaType is not ("text/html" or "application/xhtml+xml"))
                {
                    return null;
                }
                await using var body = await answer.Content.ReadAsStreamAsync(cap.Token);
                using var reader = new StreamReader(body);
                var buffer = new char[MostChars];
                int read = await reader.ReadBlockAsync(buffer.AsMemory(), cap.Token);
                return new string(buffer, 0, read);
            }
        }
        catch (Exception ex) when (PublicBoardReader.DidNotAnswer(ex, ct))
        {
            return null;
        }
    }

    /// <summary>
    /// The https address of a redirect to plain http on its default port (a site whose bare name answers 301 to
    /// its http www. name, which answers 301 to its https www. name), else null: any other answer, and a redirect
    /// the handler follows itself. Plain http is never asked.
    /// </summary>
    private static Uri? Upgraded(Uri from, HttpResponseMessage answer)
    {
        if ((int)answer.StatusCode is < 300 or > 399 || answer.Headers.Location is not { } location)
        {
            return null;
        }
        var to = location.IsAbsoluteUri ? location : new Uri(from, location);
        return to.Scheme == Uri.UriSchemeHttp && to.IsDefaultPort ? new UriBuilder(to) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri : null;
    }
}
