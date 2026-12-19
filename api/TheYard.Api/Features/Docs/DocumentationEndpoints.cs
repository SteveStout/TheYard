using Microsoft.AspNetCore.Http.HttpResults;
using TheYard.Application.Features.Docs;
using TheYard.Application.Shared;
using TheYard.Application.Shared.Links;

namespace TheYard.Api.Features.Docs;

/// <summary>
/// The documents the sidebar opens: every markdown record, the pictures they
/// carry, the diagrams on pages of their own, the Bicep and the resume. Read
/// from the repository root this process found at startup, never from an
/// address a caller supplies.
/// </summary>
public static class DocumentationEndpoints
{
    /// <summary>Maps the document routes under /api/docs.</summary>
    public static IEndpointRouteBuilder MapDocumentationEndpoints(this IEndpointRouteBuilder app)
    {
        #region docs-endpoint
        // One route for every document (ADR-017): the slug is looked up in the catalog
        // (DocumentationCatalog.cs, the same slugs src/library/records.ts and pages.ts carry), the file
        // is read from the repo root and its live blocks are expanded (ADR-014). A slug
        // missing from the catalog is a 404, never a file read. The Bicep file and the
        // resume keep their own routes below because they are not markdown; a literal
        // route wins over the {slug} pattern.
        app.MapGet("/api/docs/{slug}", Document)
            .WithName("GetDocument")
            .WithTags("Documents")
            .WithSummary("One of the served documents, as markdown with its code samples expanded")
            .WithDescription("The slug is one the sidebar offers: readme, architecture, a record such as adr-openapi. "
                + "Every live block is read from this build at request time.")
            .Produces<string>(StatusCodes.Status200OK, "text/markdown")
            .ProducesProblem(StatusCodes.Status404NotFound);
        #endregion docs-endpoint

        #region docs-images-endpoint
        // A document's picture, from the repository (DocImages.cs). The
        // name is held to one shape, so an address cannot climb out of docs/images, and
        // a name that is not there is a 404 with nothing read. Cached for a day, the
        // same as the photographs: a drawing changes with a commit, and a day is the
        // most a reader would see the old one.
        app.MapGet("/api/docs/images/{name}", Picture)
            .WithName("GetDocumentImage")
            .WithTags("Documents")
            .WithSummary("A picture one of the served documents carries")
            .WithDescription("The name is one a served document names, such as app-home.jpg or infrastructure.svg; the file is read from docs/images and nowhere else.")
            .Produces<byte[]>(StatusCodes.Status200OK, "image/png", "image/jpeg", "image/svg+xml", "image/webp")
            .ProducesProblem(StatusCodes.Status404NotFound);
        #endregion docs-images-endpoint

        #region diagram-page
        // A diagram on its own page (ADR-020): the SVG inlined in a small HTML document,
        // so it opens in a new tab, zooms with the browser, and keeps its text
        // selectable. The name is looked up in the catalog; nothing else is read.
        app.MapGet("/api/docs/diagrams/{name}", Diagram)
            .WithName("GetDiagram")
            .WithTags("Documents")
            .WithSummary("One diagram on its own page")
            .WithDescription("The SVG inlined in a small HTML document, so it zooms with the browser and keeps its text selectable.")
            .Produces<string>(StatusCodes.Status200OK, "text/html")
            .ProducesProblem(StatusCodes.Status404NotFound);
        #endregion diagram-page

        #region about-page
        // Who built this, on its own page for the reader who searched his name (AboutPage.cs,
        // ADR-020's pattern). Outside /api because it is a page a search engine lists, not a
        // resource; a literal route wins over the app's fallback. Each container names itself
        // from Site:Url, and without one (a developer's machine, the test host) from the request.
        // A link already sent as /about?r=<code> is a door, the same shape as /review: it answers 302 to the
        // author page with the code kept, and the page reports the open (ADR: Tagged links, the addendum on the
        // About link). Without a code, or with a value that is not one, it is the page for crawlers.
        app.MapGet("/about", About).ExcludeFromDescription();
        #endregion about-page

        app.MapGet("/api/docs/bicep", Bicep)
            .WithName("GetBicep")
            .WithTags("Documents")
            .WithSummary("The infrastructure definition, as a markdown page")
            .Produces<string>(StatusCodes.Status200OK, "text/markdown");

        #region enforced-endpoint
        // The marks in the sidebar's Decision Records index (ADR-029, the addendum on the marks): how many of the
        // rulebook's rules cite each record, from the table the records' own sections read (EnforcedBy.Marks). A
        // literal route, so it wins over {slug}; the section asks for it when it is opened, never on the first load.
        app.MapGet("/api/docs/enforced", Enforced)
            .WithName("GetEnforcedRecords")
            .WithTags("Documents")
            .WithSummary("How many of the rulebook's rules cite each decision record")
            .WithDescription("Keyed by the record's three-digit number. Above zero, a test holds the record on every release; "
                + "zero, review holds it. Read by the sidebar when its Decision Records section is opened.")
            .Produces<Dictionary<string, int>>(StatusCodes.Status200OK);
        #endregion enforced-endpoint

        app.MapGet("/api/docs/resume", Resume)
            .WithName("GetResume")
            .WithTags("Documents")
            .WithSummary("The author's resume")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/pdf");

        #region resume-address
        // The resume at an address a person can type and a link can carry (ADR: The resume has an
        // address): the same file as /api/docs/resume, inline, under his name and the lock's date.
        // The door in ?src= becomes one allowed word for the activity hook; the query is dropped.
        // A browser that asks for a page is sent straight to the review route, the link's code kept (ADR: The
        // resume has an address, the addendum that ends the door page); ?pdf=1 and every other caller get the file.
        app.MapGet("/resume", ResumeAtItsAddress)
            .WithName("GetResumeAtItsAddress")
            .WithTags("Documents")
            .WithSummary("The resume at an address a link can carry: the review route for a browser, the PDF for everything else")
            .WithDescription("The same PDF as /api/docs/resume, opened in the browser under the author's name. "
                + "A request whose Accept header lists text/html is sent to the review route instead, /?view=review, with the link's code kept when it is one and every other query dropped. "
                + "?pdf=1 asks for the PDF itself whatever the caller accepts; paste /resume?pdf=1 into a field that wants a document file. "
                + "An optional ?src= names the door the link was handed out through (linkedin, application, email, signature, post); "
                + "it is counted and never stored, and any other value counts as other.")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/pdf")
            .Produces(StatusCodes.Status302Found);
        #endregion resume-address

        #region review-address
        // The review route's short door (ADR: Ten minutes, seven stops): a permanent redirect to the
        // view, carrying the link's query, so /review?r=<code> on a card reaches the page that reports it.
        app.MapGet("/review", ReviewAtItsAddress).ExcludeFromDescription();
        // The recommendations page's short door (ADR: The recommendations have a page), the same shape.
        app.MapGet("/recommendations", RecommendationsAtItsAddress).ExcludeFromDescription();
        #endregion review-address

        return app;
    }

    // #region rendered-documents
    // A document is rewritten whole by its live fences, so it cannot be streamed, and the longest
    // ones are over 42,500 characters, a large object on every read. Each one is rendered once per
    // build and kept, bounded by count and bytes, so the large object heap sees a document once
    // rather than once per reader (ADR: The store does the work, rule d).
    private static readonly BoundedCache<string, string> Rendered =
        new(64, 16L << 20, TimeSpan.FromMinutes(30), text => text.Length * 2L, comparer: StringComparer.Ordinal);

    private static async Task<Results<ContentHttpResult, ProblemHttpResult>> Document(string slug, ReadDocumentHandler handler, HttpContext http, CanonicalSite site, CancellationToken cancellation)
    {
        // A retitled document keeps answering at its former address, and names its page by the address it has now.
        slug = DocumentationCatalog.Current(slug);
        if (await handler.HandleAsync(new ReadDocumentQuery(slug), cancellation) is not { Kind: ReadingKind.Read, Body: string text })
        {
            return TypedResults.Problem(detail: "No document has that slug.", statusCode: 404, title: "No such document");
        }
        NameItsPage(http, site, slug);
        return TypedResults.Text(text, "text/markdown");
    }

    // #region document-canonical
    /// <summary>
    /// The markdown stays served for AI tools and llms.txt, and names the page a search engine should list in its place,
    /// /?doc=&lt;slug&gt;, the address the rendering service draws with this document's own head (ADR: Search engines
    /// are told about every post, the addendum on the documents).
    /// </summary>
    /// <param name="site">The public address every canonical link names, with no trailing slash.</param>
    /// <param name="slug">The document's slug.</param>
    public static string PageLink(string site, string slug) => $"<{site}/?doc={Uri.EscapeDataString(slug)}>; rel=\"canonical\"";

    private static void NameItsPage(HttpContext http, CanonicalSite site, string slug) =>
        http.Response.Headers.Link = PageLink(site.Origin, slug);
    // #endregion document-canonical

    /// <summary>The rendered markdown of the document with this slug, kept once a build, or null when the catalogue has none.</summary>
    /// <param name="slug">The catalogue's slug.</param>
    /// <param name="paths">Where the repository's files are.</param>
    /// <param name="build">The build, whose commit keys the kept copy and the live fences.</param>
    internal static string? Render(string slug, HostPaths paths, BuildInfo build)
    {
        if (!DocumentationCatalog.Files.TryGetValue(slug, out var file))
        {
            return null;
        }
        string key = $"{build.Commit}/{slug}";
        if (!Rendered.TryGet(key, out var text))
        {
            // The pictures are named here rather than on GitHub's raw host (DocImages.cs).
            // A decision record gains its "Enforced by" section (EnforcedBy.cs), and the changelog each measured
            // version's quality reading (ChangelogQuality.cs).
            text = DocImages.Rewrite(EnforcedBy.Append(file, ChangelogQuality.Append(file, LiveCounts.Expand(LiveSamples.Expand(File.ReadAllText(Path.Combine(paths.RepoRoot, file)), paths.RepoRoot, build.Commit), paths.RepoRoot), paths.RepoRoot), paths.RepoRoot), paths.RepoRoot);
            Rendered.Set(key, text);
        }
        return text;
    }
    // #endregion rendered-documents

    private static Results<PhysicalFileHttpResult, ProblemHttpResult> Picture(string name, HttpContext http, HostPaths paths)
    {
        string? path = DocImages.PathOf(paths.RepoRoot, name);
        if (path is null || !File.Exists(path))
        {
            return TypedResults.Problem(detail: "No served document carries a picture by that name.", statusCode: 404, title: "No such picture");
        }

        http.Response.Headers.CacheControl = "public, max-age=86400";
        return TypedResults.PhysicalFile(path, DocImages.ContentType(name));
    }

    private static Results<ContentHttpResult, ProblemHttpResult> Diagram(string name, HostPaths paths, CanonicalSite site) =>
        DocumentationCatalog.Diagrams.TryGetValue(name, out var diagram)
            ? TypedResults.Content(
                DiagramPage.Render(diagram.Title, File.ReadAllText(Path.Combine(paths.RepoRoot, diagram.File)), diagram.File, SiteFace.StyleFor(paths.AssetsRoot), $"{site.Origin}/api/docs/diagrams/{Uri.EscapeDataString(name)}"),
                "text/html; charset=utf-8")
            : TypedResults.Problem(detail: "No diagram has that name.", statusCode: 404, title: "No such diagram");

    private static async Task<Results<RedirectHttpResult, ContentHttpResult>> About(HttpContext http, SiteHosts hosts, HostPaths paths, ILatestPosts latest, string? r, CancellationToken cancellation)
    {
        if (LinkCodes.IsOne(r))
        {
            return TypedResults.Redirect($"/?doc=author&r={r}");
        }
        // The Yard name the request arrived on, then Site:Url, then the request's own address.
        string site = hosts.LinkOrigin(http);
        var reply = RecommendationsFile.OrNull(paths.RecommendationsPath);
        var hooks = PageHooks.Of(paths.HooksPath);
        string hook = PageHooks.Html(hooks, "about", HookCounts(reply));
        var posts = await latest.NewestAsync(AboutPage.LatestCount, cancellation);
        return TypedResults.Content(AboutPage.Render(site, AboutPage.LeadImage, SiteFace.StyleFor(paths.AssetsRoot), AboutRecommendations.Html(reply), hook, PageHooks.NextHtml(hooks, "about", r, HookCounts(reply)), posts), "text/html; charset=utf-8");
    }

    /// <summary>The counts a hook's link may name, each read from its own file: none when the file is missing or out of shape.</summary>
    private static Dictionary<string, int> HookCounts(RecommendationsReply? reply) =>
        reply is null || RecommendationsFile.Problems(reply).Count > 0
            ? []
            : new() { ["recommendations"] = reply.Recommendations.Count };

    private static ContentHttpResult Bicep(HttpContext http, CanonicalSite site, HostPaths paths)
    {
        NameItsPage(http, site, "bicep");
        return TypedResults.Text("# infra/main.bicep" + "\n\nWhat runs, as code: one App Service plan, the one web app that serves both sites and The Shed (the module below it) and the rendering service's web app (infra/render.bicep), with Azure Front Door and the origin lock behind a parameter that stays off while the subscription refuses Front Door. Deployed in incremental mode only; the Hosting overview explains both.\n\n```bicep\n" + File.ReadAllText(Path.Combine(paths.RepoRoot, "infra", "main.bicep")) + "\n```\n\n## infra/appservice.bicep\n\nThe plan and the one web app: the three names it answers to and every setting it carries.\n\n```bicep\n" + File.ReadAllText(Path.Combine(paths.RepoRoot, "infra", "appservice.bicep")) + "\n```\n", "text/markdown");
    }

    private static Ok<IReadOnlyDictionary<string, int>> Enforced(HttpContext http, HostPaths paths)
    {
        // The marks change only with a build, the same as a drawing; five minutes is the most a reader sees the old ones.
        http.Response.Headers.CacheControl = "public, max-age=300";
        return TypedResults.Ok(EnforcedBy.Marks(paths.RepoRoot));
    }

    private static PhysicalFileHttpResult Resume(HostPaths paths) =>
        TypedResults.PhysicalFile(paths.ResumePath, "application/pdf");

    /// <summary>The review route's short door: /review to /?view=review.</summary>
    private static RedirectHttpResult ReviewAtItsAddress(HttpRequest request) => ViewAtItsAddress(request, "review");

    /// <summary>The recommendations page's short door: /recommendations to /?view=recommendations.</summary>
    private static RedirectHttpResult RecommendationsAtItsAddress(HttpRequest request) => ViewAtItsAddress(request, "recommendations");

    /// <summary>The redirect to /?view=<paramref name="view"/> with every other part of the request's query kept, in its order.</summary>
    private static RedirectHttpResult ViewAtItsAddress(HttpRequest request, string view)
    {
        var kept = request.Query
            .Where(pair => !string.Equals(pair.Key, "view", StringComparison.Ordinal))
            .SelectMany(pair => pair.Value.Select(value => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(value ?? "")}"));
        return TypedResults.Redirect(string.Join("&", kept.Prepend($"/?view={view}")), permanent: true);
    }

    /// <summary>
    /// /resume: the door word recorded first, then a browser with no pdf query sent to the review route with the link's
    /// code when it is one, by a temporary redirect so no browser keeps it; the locked PDF for everything else.
    /// </summary>
    private static Results<RedirectHttpResult, PhysicalFileHttpResult> ResumeAtItsAddress(HttpContext http, HostPaths paths, CanonicalSite site, string? src, string? r, string? pdf)
    {
        http.Items[ResumeDoor.ItemKey] = ResumeDoor.PathFor(src);
        if (pdf is null && AsksForAPage(http.Request))
        {
            return TypedResults.Redirect(LinkCodes.IsOne(r) ? $"/?view=review&r={r}" : "/?view=review");
        }
        http.Response.Headers.ContentDisposition = $"inline; filename=\"{ResumeDoor.FileName}\"";
        // One address for the file whatever door it was opened by: the one the sitemap lists.
        http.Response.Headers.Link = $"<{site.Origin}{ResumeDoor.PdfAddress}>; rel=\"canonical\"";
        return TypedResults.PhysicalFile(paths.ResumePath, "application/pdf");
    }

    /// <summary>True when the request's Accept header lists text/html, which browsers send and almost nothing that wants a PDF does.</summary>
    private static bool AsksForAPage(HttpRequest request) =>
        request.Headers.Accept.Any(value => value is not null && value.Contains("text/html", StringComparison.OrdinalIgnoreCase));
}
