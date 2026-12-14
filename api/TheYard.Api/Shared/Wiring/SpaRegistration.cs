namespace TheYard.Api.Shared.Wiring;

/// <summary>
/// Answers any address that is not an API route or a real file: the React app's page, with a 404 and noindex, because
/// the client reads its views from the query and has no page at any other path but the blog's (ADR: Search engines are
/// told about every post, the addendum on one address for one page). "/" is the file itself and never reaches this.
/// </summary>
public static class SpaRegistration
{
    /// <summary>Maps the single-page app fallback.</summary>
    public static IEndpointRouteBuilder MapTheYardSpa(this IEndpointRouteBuilder app)
    {
        #region spa-fallback
        // An address that looks like a file (a hashed bundle name that no longer exists, say) is a bare 404, never a
        // page dressed as a script. Any other unknown path gets the page with a 404 and noindex: a person with
        // JavaScript sees what the app draws, and a search engine is told the address is no page of its own.
        // GET and HEAD only, as a page is: a POST to a path a route answers by GET stays a 405.
        app.MapFallback("{*path:nonfile}", AnswerNoPage).WithMetadata(new HttpMethodMetadata(["GET", "HEAD"]));
        #endregion spa-fallback

        #region blog-paths
        // The blog at /blog and a post at /blog/<slug> are the client's own addresses (src/lib/viewAddress.ts), answered
        // with the page at 200 whichever of the app and the edge goes live first. A post's pictures under /blog/images
        // are routes of their own and win over these; a segment that is not a slug is no page, the 404 above.
        app.MapFallbackToFile("blog", "index.html");
        app.MapFallbackToFile("blog/{slug:regex(^[a-z0-9]+(-[a-z0-9]+)*$)}", "index.html");
        #endregion blog-paths
        return app;
    }

    /// <summary>The built index.html with a 404 and noindex; a bare 404 on a host built without the page.</summary>
    /// <param name="context">The request.</param>
    private static Task AnswerNoPage(HttpContext context)
    {
        var page = context.RequestServices.GetRequiredService<IWebHostEnvironment>().WebRootFileProvider.GetFileInfo("index.html");
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        context.Response.Headers[SearchHeaders.RobotsHeader] = SearchHeaders.NoIndex;
        if (!page.Exists)
        {
            return Task.CompletedTask;
        }
        context.Response.ContentType = "text/html; charset=utf-8";
        return context.Response.SendFileAsync(page, context.RequestAborted);
    }
}
