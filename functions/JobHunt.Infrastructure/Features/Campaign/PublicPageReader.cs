namespace JobHunt.Infrastructure.Features.Campaign;

/// <summary>
/// An employer's own page, one keyless GET a night (CareerPageScan): the body when it answers 200 with HTML, null
/// when it does not answer, answers anything else, or runs past <see cref="Timeout"/>. The body is cut at
/// <see cref="MostChars"/>, so one heavy page never holds the hour.
/// </summary>
public sealed class PublicPageReader(IHttpClientFactory http) : IPageReader
{
    /// <summary>The most characters of a page read; a posting's page is tens of kilobytes, a site's whole careers app a few hundred.</summary>
    public const int MostChars = 2_000_000;

    /// <summary>How long one page may take to answer; the tests set it shorter.</summary>
    public TimeSpan Timeout { get; init; } = PublicBoardReader.RequestCap;

    /// <inheritdoc />
    public async Task<string?> ReadAsync(Uri page, CancellationToken ct)
    {
        using var cap = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cap.CancelAfter(Timeout);
        try
        {
            using var answer = await http.CreateClient().GetAsync(page, HttpCompletionOption.ResponseHeadersRead, cap.Token);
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
        catch (Exception ex) when (PublicBoardReader.DidNotAnswer(ex, ct))
        {
            return null;
        }
    }
}
