namespace JobHunt.Application.Features.Campaign;

/// <summary>An employer's own page on the open web, read once a night for the role it states (CareerPageScan).</summary>
public interface IPageReader
{
    /// <summary>The page's HTML, or null when it did not answer with a page.</summary>
    Task<string?> ReadAsync(Uri page, CancellationToken ct);
}
