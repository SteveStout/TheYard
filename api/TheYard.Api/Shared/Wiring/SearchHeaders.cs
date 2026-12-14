// What a search engine reads in an answer's headers (ADR: Search engines are told about every post, the addendum on
// one address for one page): a page on a name that is not the site is kept out of the index, and the API reference,
// a page the site does not draw, names its own address as canonical. A header and never a meta tag, because the
// rendering service reads this host's page on its azurewebsites address and serves that body to everyone.
namespace TheYard.Api.Shared.Wiring;

/// <summary>The robots rule for a page, the reference page's canonical, and the step that writes both as an answer starts.</summary>
public static class SearchHeaders
{
    /// <summary>The header that keeps an answer out of a search engine's index.</summary>
    public const string RobotsHeader = "X-Robots-Tag";

    /// <summary>Its one value here.</summary>
    public const string NoIndex = "noindex";

    /// <summary>The reference page's own address, the one that answers 200: /api/reference answers 302 to it.</summary>
    public const string ReferencePage = ApiDocument.ReferenceRoute + "/";

    // #region the-rule
    /// <summary>
    /// Whether a page answered to this request is kept out of the index: when this process has names at all, a request
    /// that arrived on none of them (the web app's own azurewebsites address), and a Yard site whose origin is not the
    /// canonical one (the second store's name). A guest's name and the main site's are listed as they are; a test host
    /// and a developer's machine have no names and are never marked.
    /// </summary>
    /// <param name="hosts">The names this process answers to.</param>
    /// <param name="site">The origin every canonical link names.</param>
    /// <param name="context">The request.</param>
    public static bool KeptOutOfTheIndex(SiteHosts hosts, CanonicalSite site, HttpContext context)
    {
        if (hosts.All.Count == 0)
        {
            return false;
        }
        if (hosts.Of(context) is not { } name)
        {
            return true;
        }
        return hosts.StoreFor(name) is not null
            && site.Origin.Length > 0
            && !string.Equals($"https://{name}", site.Origin, StringComparison.OrdinalIgnoreCase);
    }
    // #endregion the-rule

    /// <summary>Writes the robots header on an HTML answer the rule marks, and the reference page's canonical Link.</summary>
    /// <param name="app">The built host.</param>
    /// <param name="hosts">The names this process answers to.</param>
    /// <param name="site">The origin every canonical link names.</param>
    public static WebApplication UseTheYardSearchHeaders(this WebApplication app, SiteHosts hosts, CanonicalSite site)
    {
        app.Use(async (context, next) =>
        {
            context.Response.OnStarting(() =>
            {
                var response = context.Response;
                bool html = (response.ContentType ?? "").StartsWith("text/html", StringComparison.OrdinalIgnoreCase);
                if (html && KeptOutOfTheIndex(hosts, site, context))
                {
                    response.Headers[RobotsHeader] = NoIndex;
                }
                if (html && response.StatusCode == StatusCodes.Status200OK && context.Request.Path.Equals(ReferencePage, StringComparison.Ordinal))
                {
                    response.Headers.Link = $"<{site.Origin}{ReferencePage}>; rel=\"canonical\"";
                }
                return Task.CompletedTask;
            });
            await next();
        });
        return app;
    }
}
