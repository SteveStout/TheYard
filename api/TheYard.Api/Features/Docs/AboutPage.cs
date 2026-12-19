using System.Globalization;
using System.Net;

namespace TheYard.Api.Features.Docs;

/// <summary>
/// Who built this, on a page of its own at /about, for the reader who searched
/// his name rather than the one who came to see the auction. Served by the API
/// on the diagram pages' pattern (ADR-020): one small HTML document with the
/// palette inline, a viewport line and selectable text, and nothing fetched
/// from another host, not even the font, which is the site's own file (SiteFace). Every sentence is drawn from the served
/// resume, the README and his own words for How I lead; the page invents
/// nothing about him. It ends on the site's one closing row (AskCloseHtml) and its Where next, in a card of its own.
/// </summary>
public static class AboutPage
{
    // #region words
    /// <summary>The resume's own title line, as the page and its structured data state it.</summary>
    public const string JobTitle = "Staff .NET Engineer";

    /// <summary>The tab's title, which is also the headline a search result shows.</summary>
    public const string Title = "Steven Stout, Staff .NET Engineer and Software Architect";

    /// <summary>What a search result shows under the title: one sentence, under 160 characters.</summary>
    public const string Description =
        "Steven Stout, Staff .NET engineer and software architect, St. Louis area. Twelve years full stack .NET, seven fully remote: C#, ASP.NET Core, Azure and React.";

    /// <summary>The roles line under the title line: what he is, and where he held Lead, two facts a reader can check.</summary>
    public static readonly string[] Roles = ["Staff Software Engineer and software architect", "Lead Software Engineer at Storee Construction"];

    /// <summary>The line under the roles: the stack he builds in, and where he works from.</summary>
    public static readonly string[] Stack = ["C#, ASP.NET Core, Azure, SQL Server, Cosmos DB, React, TypeScript", "St. Louis area, fully remote"];

    /// <summary>The two profiles that are him, for the page's links and the structured data's sameAs.</summary>
    public static readonly string[] Profiles =
    [
        "https://www.linkedin.com/in/stevenwstout/",
        "https://github.com/SteveStout/TheYard",
    ];

    /// <summary>
    /// What the structured data's sameAs names: the two profiles the page links, and his GitHub profile itself, so a
    /// search engine joins the person and not only the repository (ADR: Search engines are told about every post, the
    /// addendum on the documents). The home page's Person names the same three.
    /// </summary>
    public static readonly string[] SameAs = [.. Profiles, "https://github.com/SteveStout"];

    /// <summary>
    /// The picture beside How I lead, a path the site serves (public/about-lead.svg,
    /// an original drawing in the site's palette), or null for none. Null draws no
    /// frame at all, so the page never shows an empty box.
    /// </summary>
    public const string? LeadImage = "/about-lead.svg";

    /// <summary>What the picture beside How I lead shows, for a reader who cannot see it.</summary>
    public const string LeadImageAlt = "A team drawn in teal, formed into an arrow, with one gold figure out in front";

    /// <summary>Where he comes from as a builder, in his own words, word for word as he approved them.</summary>
    public const string Workshop =
        "I have been building things since I was a kid. My grandpa and I built my first birdhouse together, and I have kept woodworking in my garage ever since. Software is the same habit for me: plan the cut, build it to last, and finish what I start.";

    /// <summary>The small drawing beside Workshop, a path the site serves (public/about-birdhouse.svg, in the site's palette).</summary>
    public const string WorkshopImage = "/about-birdhouse.svg";

    /// <summary>What the drawing beside Workshop shows, for a reader who cannot see it.</summary>
    public const string WorkshopImageAlt = "Wooden birdhouse with a teal roof";

    /// <summary>How many of the newest posts the Latest writing block lists.</summary>
    public const int LatestCount = 5;

    /// <summary>Why he writes the blog, in his own words, word for word as he gave them; the About page reads the same line from docs/author/AUTHOR.md.</summary>
    public const string WhyIWrite =
        "I started blogging after my friend Lee Markum, a SQL Server blogger, pushed me to write. Every post here is also on LinkedIn, with the code and the live pages it talks about. I find it a good way to share information that isn't being talked about, and a good place for others to learn.";
    // #endregion words

    // #region page
    /// <summary>
    /// The page for a site reached at <paramref name="siteUrl"/>, which is the
    /// container's Site:Url, or the request's own address where none is set.
    /// Both containers serve it, each under its own name.
    /// </summary>
    public static string Render(string siteUrl) => Render(siteUrl, LeadImage);

    /// <summary>
    /// The same page with <paramref name="leadImage"/> as the picture beside How I
    /// lead, or none when it is null, and <paramref name="face"/> as the style line that
    /// declares the site's face from its own file (SiteFace), or none for the fallback face, and
    /// <paramref name="vouches"/> as the list of what colleagues said (AboutRecommendations), or none, and
    /// <paramref name="hook"/> as the page's hook (PageHooks, ADR-132), the first box under the title, or none, and
    /// <paramref name="next"/> as its "Where next" footer (PageHooks.NextHtml, ladder v7), the last thing in the page, or none, and
    /// <paramref name="latest"/> as the newest posts the Latest writing block lists after Why I write, or none for no block.
    /// </summary>
    public static string Render(string siteUrl, string? leadImage, string face = "", string vouches = "", string hook = "", string next = "", IReadOnlyList<LatestPost>? latest = null)
    {
        string site = siteUrl.TrimEnd('/');
        string canonical = site + "/about";
        string e(string value) => WebUtility.HtmlEncode(value);
        string figure = leadImage is null
            ? ""
            : $"<figure class=\"lead-image\"><img src=\"{e(leadImage)}\" alt=\"{e(LeadImageAlt)}\" width=\"960\" height=\"540\" loading=\"lazy\"></figure>";
        string person = AboutPerson.Json(site, canonical);
        return $$"""
            <!doctype html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{e(Title)}}</title>
            <meta name="description" content="{{e(Description)}}">
            <meta name="author" content="Steven Stout">
            <link rel="canonical" href="{{e(canonical)}}">
            {{FeedLink.Html(site)}}
            <link rel="icon" href="{{ApiDocument.Favicon}}">
            <meta name="theme-color" content="#0f4452">
            <meta property="og:type" content="profile">
            <meta property="og:site_name" content="TheYard">
            <meta property="og:url" content="{{e(canonical)}}">
            <meta property="og:title" content="{{e(Title)}}">
            <meta property="og:description" content="{{e(Description)}}">
            <meta property="og:image" content="{{e(site + "/og.png")}}">
            <meta property="og:image:width" content="1200">
            <meta property="og:image:height" content="630">
            <meta property="profile:first_name" content="Steven">
            <meta property="profile:last_name" content="Stout">
            <meta name="twitter:card" content="summary_large_image">
            <meta name="twitter:title" content="{{e(Title)}}">
            <meta name="twitter:description" content="{{e(Description)}}">
            <meta name="twitter:image" content="{{e(site + "/og.png")}}">
            <script type="application/ld+json">{{person}}</script>
            {{face}}
            <style>
              html { background: #f3f7f6; }
              html, body { margin: 0; color: #524b48; font-family: 'IBM Plex Sans', 'Segoe UI', system-ui, Arial, sans-serif; font-variant-numeric: tabular-nums; line-height: 1.6; }
              body { min-height: 100vh; background: linear-gradient(90deg, #deeaed 0%, #f3f7f6 45%, #ffffff 100%) fixed; }
              main { max-width: 720px; margin: 0 auto; padding: 32px 16px 48px; }
              .op-glass { position: relative; padding: 24px 24px 20px; background: rgba(255, 255, 255, 0.72); border: 1px solid rgba(16, 73, 90, 0.18); border-top: 3px solid #10495a; border-radius: 10px; box-shadow: 0 8px 24px rgba(16, 73, 90, 0.1), inset 0 1px 0 rgba(255, 255, 255, 0.8); }
              .op-glass::before, .op-glass::after { content: ''; position: absolute; width: 18px; height: 18px; border-color: #10495a; border-style: solid; pointer-events: none; }
              .op-glass::before { left: -1px; top: -3px; border-width: 3px 0 0 2px; border-top-left-radius: 10px; }
              .op-glass::after { right: -1px; bottom: -1px; border-width: 0 2px 2px 0; border-bottom-right-radius: 10px; }
              h1 { display: inline-block; margin: 0; padding-bottom: 4px; font-size: 32px; line-height: 1.2; color: #3f3a37; border-bottom: 3px solid #b8923f; border-image: linear-gradient(90deg, #7d582e 0%, #c9a95c 30%, #e6cb7e 50%, #ad8e57 80%, #7d582e 100%) 1; }
              .hook { position: relative; margin: 0 0 20px; padding: 12px 16px; background: rgba(222, 234, 237, 0.6); border: 1px solid rgba(16, 73, 90, 0.18); border-top: 3px solid #b8923f; border-radius: 8px; }
              .hook::before { content: ''; position: absolute; left: -1px; top: -3px; width: 18px; height: 18px; border: solid #10495a; border-width: 3px 0 0 2px; border-top-left-radius: 10px; pointer-events: none; }
              .hook-lines { margin: 0 0 6px; padding: 0; list-style: none; }
              .hook-lines li { margin: 0 0 4px; font-size: 18px; font-weight: 600; line-height: 1.4; color: #10495a; }
              .hook-link { font-size: 14px; font-weight: 600; }
              .title { margin: 8px 0 20px; font-size: 14px; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; color: #10495a; }
              .facts { margin: -10px 0 20px; font-size: 14px; line-height: 1.5; color: #524b48; }
              .facts ul { margin: 0 0 2px; padding: 0; list-style: none; }
              .facts li { display: inline; }
              .facts li + li::before { content: '\00b7  '; white-space: pre; }
              .facts-roles { font-weight: 600; color: #3f3a37; }
              @media (max-width: 639.98px) { .facts li { display: block; } .facts li + li::before { content: none; } }
              p { margin: 0 0 16px; }
              a { color: #12677f; }
              .lead { margin: 28px 0 0; padding-top: 20px; border-top: 1px solid rgba(16, 73, 90, 0.18); }
              h2 { margin: 0 0 12px; font-size: 20px; line-height: 1.3; color: #3f3a37; }
              .lede { font-weight: 600; color: #10495a; }
              ul.tenets { margin: 0; padding: 0; list-style: none; }
              ul.tenets li { margin: 0 0 14px; padding-left: 14px; border-left: 3px solid #b8923f; }
              ul.tenets strong { color: #3f3a37; }
              .lead-image { margin: 0 0 16px; }
              .lead-image img { display: block; width: 100%; height: auto; border-radius: 8px; }
              .workshop { margin: 28px 0 0; padding-top: 20px; border-top: 1px solid rgba(16, 73, 90, 0.18); }
              .workshop-row { display: flex; align-items: center; gap: 20px; }
              .workshop-row p { flex: 1 1 auto; min-width: 0; margin: 0; }
              .workshop-image { flex: 0 0 160px; margin: 0; }
              .workshop-image img { display: block; width: 100%; height: auto; border: 1px solid rgba(16, 73, 90, 0.18); border-radius: 8px; }
              @media (max-width: 639.98px) { .workshop-row { flex-direction: column; align-items: flex-start; } .workshop-image { flex-basis: auto; width: 160px; } }
              .latest-list { margin: 0; padding: 0; list-style: none; }
              .latest-list li { margin: 0 0 14px; padding-left: 14px; border-left: 3px solid #b8923f; }
              .latest-list a { font-weight: 600; color: #10495a; }
              .latest-list time { display: block; font-size: 13px; color: #4a4e57; }
              .latest-list p { margin: 2px 0 0; }
              .latest-more { margin: 4px 0 0; font-size: 14px; font-weight: 600; }
              .vouches h2 { margin-top: 24px; }
              .vouch-list { margin: 0; padding: 0; list-style: none; }
              .vouch-list li { margin: 0 0 16px; }
              .vouch-list blockquote { margin: 0 0 4px; padding-left: 12px; border-left: 3px solid #b8923f; }
              .vouch-list blockquote p, .vouch-list .who { margin: 0; }
              .vouch-list .who { font-size: 14px; }
              footer { max-width: 720px; margin: 0 auto; padding: 0 16px 32px; font-size: 13px; color: #4a4e57; }
              nav.where-next { margin-top: 16px; padding: 16px 24px; background: rgba(255, 255, 255, 0.88); border: 1px solid rgba(16, 73, 90, 0.18); border-top: 3px solid #10495a; border-radius: 10px; }
              nav.where-next > p { margin: 0 0 8px; font-size: 12px; font-weight: 700; letter-spacing: 0.1168em; text-transform: uppercase; color: #10495a; }
              nav.where-next ul { display: grid; grid-template-columns: 1fr 1fr; gap: 12px 24px; margin: 0; padding: 0; list-style: none; }
              nav.where-next a { color: #10495a; font-weight: 600; text-decoration: underline; text-decoration-color: #b8923f; text-underline-offset: 3px; }
              nav.where-next span { display: block; font-size: 13px; color: #524b48; }
              @media (max-width: 639.98px) { nav.where-next ul { grid-template-columns: 1fr; } nav.where-next a { display: inline-flex; align-items: center; min-height: 44px; } }
            {{AskCloseHtml.Style}}
            </style>
            </head>
            <body>
            <main>
            <article class="op-glass">
            <h1>Steven Stout</h1>
            <p class="title" data-mock="about-title">{{e(JobTitle)}}</p>
            <div class="facts" data-mock="about-facts">
            <ul class="facts-roles" data-mock="about-roles">{{Items(Roles)}}</ul>
            <ul data-mock="about-stack">{{Items(Stack)}}</ul>
            </div>
            {{hook}}
            <p>A Staff .NET engineer who takes work from requirements through production, across front end, back end, database and integrations, and owns it after release. Twelve years full stack .NET and seven fully remote. Most recently the first lead-level engineering hire at Storee, where I set the architecture, built the team, and consolidated four applications onto a single .NET 10 platform on Azure without interrupting production releases.</p>
            <p><a href="/">TheYard</a> is a used-vehicle auction platform I built and run on Azure: 100,000 vehicles, live bidding, and the same build on Azure SQL Database and on Azure Cosmos DB. It is the working proof of how I build: read <a href="/?doc=performance">how it performs</a>, <a href="https://github.com/SteveStout/TheYard/tree/main/docs">the decision records</a> behind each choice, <a href="/api/reference">the API reference</a>, <a href="https://github.com/SteveStout/TheYard/blob/main/data/test-results.json">the test record</a> of the gate every version passes, and <a href="/?doc=incidents">a root cause analysis</a> when it breaks.</p>
            <section class="lead" aria-labelledby="how-i-lead">
            <h2 id="how-i-lead">How I lead</h2>
            {{figure}}
            <p class="lede">I build the systems that make delivery boring in the best way, then coach people inside them.</p>
            <ul class="tenets">
              <li><strong>Decisions written down.</strong> Every architectural choice in TheYard has <a href="https://github.com/SteveStout/TheYard/tree/main/docs">a decision record</a>, served from inside the running app. A new engineer reads the reason beside the code.</li>
              <li><strong>Tests that guard the business.</strong> Every version passes one gate before it ships: the .NET tests on both databases and the front end's unit and browser suites. <a href="https://github.com/SteveStout/TheYard/blob/main/data/test-results.json">The test record</a> shows the last run.</li>
              <li><strong>Tradeoffs in the open.</strong> When the roadmap is bigger than the team, I put scope and date on the table, with the cost of each, and leadership chooses. <a href="https://github.com/SteveStout/TheYard/blob/main/docs/decisions/ADR-059-a-second-store-priced.md">Adding a second database</a> was one of those calls, priced in writing before it shipped.</li>
              <li><strong>Coaching inside the system.</strong> Good systems give engineers a safe place to learn fast. My favorite part of leading is helping each person on the team become the best version of themselves.</li>
            </ul>
            </section>
            <section class="workshop" aria-labelledby="the-workshop">
            <h2 id="the-workshop">The workshop</h2>
            <div class="workshop-row">
            <p>{{e(Workshop)}}</p>
            <figure class="workshop-image"><img src="{{e(WorkshopImage)}}" alt="{{e(WorkshopImageAlt)}}" width="600" height="600" loading="lazy"></figure>
            </div>
            </section>
            <section class="workshop" aria-labelledby="why-i-write">
            <h2 id="why-i-write">Why I write</h2>
            <p>{{e(WhyIWrite)}}</p>
            </section>
            {{LatestHtml(latest ?? [])}}
            {{vouches}}
            {{AskCloseHtml.Html(Profiles[0], Profiles[1])}}
            </article>
            {{next}}
            </main>
            <footer><a href="/">TheYard</a> &middot; <a href="/?view=about">About Steven, the longer version</a></footer>
            </body>
            </html>
            """;
    }

    /// <summary>Each fact its own list item, one to a source line, so a crawler reads phrases and never one run-on word.</summary>
    private static string Items(IEnumerable<string> facts) =>
        string.Join("\n", facts.Select(fact => $"<li>{WebUtility.HtmlEncode(fact)}</li>"));
    // #endregion page

    // #region latest-writing
    /// <summary>
    /// The Latest writing block (ADR: Search engines are told about every post, the addendum on the feed and the ping):
    /// the newest posts, each its title linked to its canonical address, its day and its one line, then the blog and the
    /// feed; nothing at all when there are none, so the page never shows an empty list.
    /// </summary>
    /// <param name="posts">The newest posts, newest first.</param>
    public static string LatestHtml(IReadOnlyList<LatestPost> posts)
    {
        if (posts.Count == 0)
        {
            return string.Empty;
        }
        string e(string value) => WebUtility.HtmlEncode(value);
        string items = string.Join("\n", posts.Select(post =>
            $"<li data-mock=\"latest-post\"><a href=\"{e(post.Path)}\">{e(post.Title)}</a>"
            + $"<time datetime=\"{post.PublishedAt.UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}\">{post.PublishedAt.UtcDateTime.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture)}</time>"
            + $"<p>{e(post.Line)}</p></li>"));
        return $"""
            <section class="workshop" aria-labelledby="latest-writing" data-mock="latest-writing">
            <h2 id="latest-writing">Latest writing</h2>
            <ol class="latest-list">
            {items}
            </ol>
            <p class="latest-more"><a href="/?view=blog">Every post on the blog</a> &middot; <a href="{FeedLink.Path}">The RSS feed</a></p>
            </section>
            """;
    }
    // #endregion latest-writing
}
