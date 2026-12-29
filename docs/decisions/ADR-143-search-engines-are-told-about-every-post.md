# ADR: Search engines are told about every post

Status: accepted, 2026-11-20, at 1.0.5.143. The blog's sitemap at `/sitemap-blog.xml`, its line in robots.txt, `/llms.txt` written with every post, the IndexNow ping after a post is saved, and what he knows and where he studied on his Person node ship at 1.0.5.143. The list's post titles become links to each post's own address in the version after it, and the blog filters' case and back-button checks after that.

## Reading list

1. [ADR: The public face](https://theyard.stevenstout.biz/?doc=adr-public-face): robots.txt, the static sitemap, llms.txt and the Person node this record extends.
2. [ADR: Every LinkedIn post is also a blog post](https://theyard.stevenstout.biz/?doc=adr-every-linkedin-post-is-also-a-blog-post): the blog, its store and the head each post gets.

## In plain words

The goal is traffic. Sixteen posts were on the blog on 20 November and no search engine had been told about one of them: the sitemap listed the documents and no post, llms.txt never said the word blog, and the list drew each post's title as plain text with a button beside it, so a crawler reading the page found no address for most posts. When a manager or an AI search tool looks for ".NET AI code quality" or for Steven Stout, the posts should be what comes back.

## Context

- Each post already has its own head on the server (`render/heads.ts`): its title, its summary and a canonical link to `/?view=blog&post=<slug>`, with no tagged code.
- Posts reach the store from outside the repository: the operator saves them through `POST /api/admin/blog/posts`, and `blog-post.yml` saves a body again from `data/blog/<slug>.md`. A list written into a file at build time is out of date with the first post saved after the build.
- `public/sitemap.xml` is held to the document catalogue in both directions by `PublicFaceTests`, so a post cannot go there.

## Decision

1. **The addresses stay as they are.** A post's address is `/?view=blog&post=<slug>`, with a canonical link to itself; a query address with a self canonical is indexable, and the head is already right per post. No `/blog/<slug>` path routes.
2. **The blog has a sitemap of its own, written from the store.** `GET /sitemap-blog.xml` lists `/?view=blog` and every published post once, each `<loc>` the post's canonical exactly as the head writes it (`&` escaped as `&amp;`) and its `<lastmod>` the day it was published; the blog's own entry is dated by its newest post. It is read when it is asked for, so a post the operator saves is listed with no commit. A root path, because a sitemap may only list addresses at or under its own. It is kept like the RSS feed: no edge copy, the browser asks each time.
3. **robots.txt names both sitemaps.** A second `Sitemap:` line for `/sitemap-blog.xml`; `public/sitemap.xml` stays as it is, the documents only.
4. **llms.txt is the API's.** `/llms.txt` is the site's own words from `data/llms.txt` with a `## Blog` section read from the store: one line per post, `- [Title](canonical): its summary`, before the Optional section the format keeps last. The file left `public/`, because a file in the web root wins the route and could only be as current as the last build. A store that cannot be read leaves the section out and the rest stands.
5. **IndexNow is told after a save.** The key is a 32-character hex string, public by design, served as `public/<key>.txt` holding the key. `blog-post.yml` posts the post's canonical and `/?view=blog` to `https://api.indexnow.org/indexnow` after the body reads back on both names; an answer other than 200 or 202 is a warning and never fails the run. The workflow's `indexnow_only` input sends the ping alone, to prove it is answered. No Google Indexing API: it covers job postings and livestreams only.
6. **The list's titles are links.** Each title on the list, the full post's `<h2>` and every short card's `<h3>`, holds an `<a href>` to the post's own address (`postLink`), drawn on the server, so the HTML a crawler reads carries one address per post. It looks exactly as the title did, with an underline only on hover; a plain click still opens the post in place, a modified click opens the address.
7. **His Person node says what he knows and where he studied.** `knowsAbout` (.NET, C#, Azure, React, TypeScript, SQL Server, Software architecture, AI-assisted development, Code quality) and `alumniOf` the University of Missouri, on the home page and on `/about`; both are on his resume and his profile. Nothing else in the node changes.

```text
a post is saved (the operator, or blog-post.yml)
        |
        +--> the store --> GET /sitemap-blog.xml   (read at request time; robots.txt names it)
        |              --> GET /llms.txt           (the Blog section, read at request time)
        |              --> GET /?view=blog          (each title an <a href> drawn on the server)
        |
        +--> blog-post.yml, after the read-back --> POST api.indexnow.org (the post and the blog)
                                                          |
search engines and AI tools  <----------------------------+  crawl the sitemaps, the list and llms.txt
```

## Why

- **The store is the only list that is never stale.** A post is saved without a commit, so anything written at build time misses it.
- **The canonical is written once.** The sitemap and llms.txt write the address the head names, against the public address the configuration gives (`Azure:Resources:PublicSite`, which a test holds equal to the head's `SITE`; no name of the deployment is written in the code), so a crawler never meets two addresses for one post.
- **A link a crawler can follow is worth more than a sitemap entry.** The sitemap says a page exists; a link on a page says it matters, and the list is the one page every post is on.

## Consequences

- What stops being true: that `public/llms.txt` is the file `/llms.txt` serves (it is `data/llms.txt`, written with the posts), and that the Person node names only his name, title, profiles and city.
- Search Console is told of `/sitemap-blog.xml` by Steve; nothing here signs in to it.
- What holds it: `BlogSitemapTests` (every post once at its canonical, no `r=`, valid XML, the root path, the head's site; the Blog section before Optional; a store that cannot be read), `PublicFaceTests` (both Sitemap lines, the IndexNow key file and the workflow's key, the home page's Person), `DiagramPageTests` (the Person on `/about`), `DockerBuildInputsTests` (no `public/llms.txt` to hide the route) and `PageStatusTests` (the sweep reads both files at every roll).

## Where it sits

Two read-only routes in the API's Blog slice, each asking the feed's own query handler (`ReadFeedHandler`) in the Application ring: nothing new in the rings under it. The words of llms.txt are a file beside the dataset, read through `HostPaths`. The ping is the workflow's, outside the app.

## Files

- [`api/TheYard.Api/Features/Blog/BlogSitemap.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Blog/BlogSitemap.cs) - the blog's sitemap
- [`api/TheYard.Api/Features/Blog/LlmsText.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Blog/LlmsText.cs) and [`data/llms.txt`](https://github.com/SteveStout/TheYard/blob/main/data/llms.txt) - llms.txt with every post
- [`public/robots.txt`](https://github.com/SteveStout/TheYard/blob/main/public/robots.txt) - both sitemaps
- [`.github/workflows/blog-post.yml`](https://github.com/SteveStout/TheYard/blob/main/.github/workflows/blog-post.yml) - the IndexNow ping
- [`api/TheYard.Api/Features/Docs/AboutPage.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Docs/AboutPage.cs) and [`index.html`](https://github.com/SteveStout/TheYard/blob/main/index.html) - the Person node
- [`api/TheYard.Tests/BlogSitemapTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/BlogSitemapTests.cs) - what holds it

## Addendum, 2026-12-01 (1.0.5.240): every document at its page, the posts as articles, and the resume's text

The goal is the same, traffic, measured in a read of the live site on 1 December as Googlebot sees it (lane seo1201): the sitemap listed 212 addresses, 207 of them under `/api/docs/`, and 192 of those were documents served as markdown, with no title, no description, no canonical and no link to the author or the resume. The page each one opens on, `/?doc=<slug>`, is drawn on the server with the whole document in it, but its head was the build's: the title "Steven Stout, Lead / Staff .NET engineer" and a canonical to `/`, so a search engine read every document as a copy of the home page. A post previewed as a website, not an article, and the resume's text held "Sta\uFB00" where a recruiter's search types "Staff".

1. **A document's page has its own head.** The rendering service reads the document the address names beside the first load (render/page.ts, `keptDoc`, at most once every fifteen seconds an origin), and `headFor` writes its H1 as the title ("<H1> | Steven Stout"), its first paragraph of prose (not a heading, list, quote, table, fence, picture or the record's Status line), as plain text cut at a word under 160 characters, as the description, and `/?doc=<slug>` as the canonical, in every tag an unfurler reads (render/docHead.ts). A document the API cannot read keeps the catalogue's title and its own address. `/?doc=author` stays About Steven and `/?doc=quality` keeps its own words. `/?view=stack` gets its own head too.
2. **The markdown names its page.** `/api/docs/<slug>` and `/api/docs/bicep` still answer markdown for AI tools and llms.txt, and send `Link: <https://theyard.stevenstout.biz/?doc=<slug>>; rel="canonical"`, against the public address in configuration (`CanonicalSite`, which moved from the Blog slice to `Shared/Instance` so the documents can name it; ADR-114's table lists it). Nothing is marked noindex. Each diagram page keeps its own address, and gains a description and a canonical to itself.
3. **The sitemap lists pages.** `public/sitemap.xml` lists every catalogue document at `/?doc=<slug>` in place of `/api/docs/<slug>`, the author's at `/?view=about`, keeps the fifteen diagram pages, adds `/?view=recommendations`, `/?view=stack` and the resume at `/resume?pdf=1` (the address the home page links), and drops `/?view=admin`, whose canonical is home. 214 addresses: 191 documents, 15 diagrams, 8 pages.
4. **A post is an article.** A post's head says `og:type` article, with `article:published_time` and `article:modified_time` and one `article:tag` per tag from the blog's store, and carries a `BlogPosting`: headline, description, both days, the picture its preview carries (`og:image`), its address as `url` and `mainEntityOfPage`, its tags as keywords and its author by the Person's id, `https://theyard.stevenstout.biz/about#steven-stout`. The store keeps no time a post was last changed (a body saved again is the same post), so the modified day is the published day.
5. **Home's tab carries the words a search is made of.** Its title is "Steven Stout, Lead / Staff .NET Engineer (C#, Azure)"; the h1, og:title and twitter:title keep the hero's words.
6. **One h1 a page.** The no-JavaScript summary's "TheYard, by Steven Stout" is a paragraph at the size an h1 has there, so it looks as it did; when a document's window opens over home, the claim behind it steps down to an h2, so the document's title is the page's one h1.
7. **His Person names his GitHub profile** (`https://github.com/SteveStout`) beside LinkedIn and the repository, on home and on `/about`; the badge photographs on home's tiles say what they show.
8. **The resume's text.** The CSS the resume is printed from (J:\resume-design\style.css) turns ligatures off, so Chrome writes "ff", "fi" and "fl" as two letters; the 1 December file of record was drawn again with it (same words, same two pages) and is the file `/resume` serves ([ADR: The resume has an address](https://theyard.stevenstout.biz/?doc=adr-the-resume-has-an-address), the addendum of this version). Its PDF keeps the Title it had: no PDF library is in the build to write Author, Subject or Keywords, and none was added for it.

What stopped being true: that `public/sitemap.xml` lists the documents at their markdown addresses and lists Admin; that every address but the six named in render/heads.ts keeps the build's head; that a post previews as a website; that the home page's tab reads its hero's words. What holds it: heads.test.ts and render.test.ts (each document's head, the stack's, home's tab, the article and its BlogPosting, one h1 under a document and on the noscript summary, the Person's sameAs), PublicFaceTests (the sitemap at pages both ways, no markdown address but the diagrams, the pages and the resume listed, Admin not), DocumentationCatalogTests (the Link header on every document, no X-Robots-Tag), DiagramPageTests (each diagram's description and canonical, /about's sameAs) and ResumeTextTests (no ligature in the served resume's text, and "Staff").

## Addendum, 2026-12-01 (1.0.5.241): the paragraph that says what a document is

Read live on 1.0.5.240 across all 191 documents, 13 descriptions were the first paragraph but not one that says what the document is: a reading ("Date: 2026-08-31 Status: Accepted", "Current level: 0"), a dateline ("Read on 1 December 2026."), a lead-in to a list ("For Steve, when he is fresh, in this order:") or an italic pointer to another page (Architecture's). What stopped being true: that the description is the first paragraph that is not a heading, list, quote, table, fence, picture or Status line. It is now the first paragraph of at least 40 characters of text that is not a reading (a capitalised word or two and a colon), does not end in a colon and is not set wholly in italics; a document with none keeps the first paragraph of prose, as before. heads.test.ts holds each of the five shapes.

## Addendum, 2026-12-03 (1.0.5.268): the feed, the ping and the pages read without JavaScript

What stopped being true: that the sitemap and llms.txt are the only places a crawler finds a new post. On 3 December Steve asked that the pages scanners read always carry his newest posts ("make sure our scanner pages are always scanned for my lattest blogs"), and a raw read that morning found `/feed.xml` and `/rss.xml` at 404 and no post linked from `/about` or from the plain HTML of `/` and `/?view=review`.

From this version `/feed.xml` carries the newest twenty posts read per request, `/rss.xml` moves to it, every page's head names it, llms.txt has a Feed line, `/about` lists the newest five after Why I write, the no-JavaScript summary lists the newest three, and a save pings IndexNow. The decision and its reasons are their own record, [ADR: A feed and a ping for every post](https://theyard.stevenstout.biz/?doc=adr-a-feed-and-a-ping-for-every-post).

## Addendum, 2026-12-10 (1.0.5.329): his titles, his stack and his area, and what he knows from the resume

What stopped being true: item 5's title for home's tab, and item 7's list of what he knows. Steve, 10 December 15:57 CST: "Scan all of my blog and resume and yard and make sure all of the keywords and content are there for crawlers and web searches". A scan that day found the two titles a recruiter searches for (Staff Software Engineer, software architect), his area and most of his stack absent from every head a crawler reads.

- Home's tab reads "Steven Stout, Staff Software Engineer (.NET, C#, Azure, React)", in `render/heads.ts` and in `index.html`'s fallback, and its description opens "Steven Stout's portfolio", so a result says what the site is. The preview's title keeps the hero's words.
- The blog's tab reads "Blog on .NET, Azure and building with AI | Steven Stout" with a description of its own; the line the page shows under its title is his and unchanged.
- `/about`'s title is "Steven Stout, Staff .NET Engineer and Software Architect", its description names twelve years full stack .NET, seven fully remote and the St. Louis area, and two lines under the title line say what he is and where he held Lead, and his stack and where he works from.
- The Person, on both pages and the same field for field, gains the names he is found under, a two-sentence description with each title beside where he held it, the hello photo, and the St. Louis metropolitan area as homeLocation; its address still stops at Saint Charles.
- knowsAbout grows from nine terms to forty, and a test reads the served resume's text to hold each term to it, through four aliases written in the test, with a list of what is not on his record and is never claimed. "Code quality" became "Quality gates", the resume's phrase.
- A post's BlogPosting names its cover's full size first among its pictures. Its preview keeps the card: the covers are portrait slides, which a link preview crops through the headline.
- llms.txt's summary says what the site is, in the words home uses, and says .NET 11.

## Addendum, 2026-12-14 (1.0.5.345): one address for one page

What stopped being true: that every address the site answers names a page of its own, that a page reads the same on every crawl, and that the names that are not the site can be listed. Google Search Console wrote on 13 December that pages in the sitemap were kept out of search ("Duplicate, Google chose different canonical than user", and "Redirect error"). A crawl of both sitemaps on 14 December found the causes: while the API ran another build (every roll), the rendering service sent home's page, title, canonical "/" and landing, under every address; a post whose read missed declared the blog as its canonical; an unknown view, document or path was home at 200; a document's HTML carried home's landing behind its window, and every page held two `<main>`; `/api/reference` redirected, and it and the resume's PDF named no canonical; `/about` and `/?view=about` were both listed, under two titles; and the web app's own azurewebsites name and the Cosmos DB site answered every page with the main site's words.

1. **A content address never names another page as its canonical.** The rendering service writes the address's own head (`headFor`, from the same reads) while the API runs another build too, and sends `#root` empty off home, so a crawler never reads home's words under another address (`render/pageAnswer.ts`, `otherBuildPage`); home stays as served. A post whose read missed (a timeout, an error, a 5xx) keeps its own address with the blog's words. The app's own screens (the inventory, a vehicle, the filters, Admin, Account) keep the build's head as before: a hundred thousand vehicle addresses each asking to be listed is the wrong answer, and whether they get a noindex is a later decision.
2. **A document's HTML is the document.** While a document covers the landing and the page is not yet in the browser, App draws a block that holds main's height in the landing's place; the browser draws the landing behind the window as it always did. The no-JavaScript summary in `index.html` is a `<div>`, so every page has one `<main>`, the app's.
3. **An address no page has answers 404 with `X-Robots-Tag: noindex`,** its body still the page the app draws, so a person sees what they saw: on the rendering service, when the API runs its own build, a `?view=` the client does not read, a `?doc=` the catalogue does not know (`author` is About Steven's old address), and a post that is not a slug or that the API answered 404 for; a post read that missed is never a 404, because a 404 after every roll would tell a search engine real posts are gone. On the API, any path that is not a route or a file (`SpaRegistration.cs`).
4. **The names that are not the site are noindex,** by a header and never a meta tag, because the rendering service serves the body it reads from the API's own address: on the API, an HTML answer to a request that arrived on none of the configured names, or on a Yard name whose origin is not `CanonicalSite`'s (`SearchHeaders.cs`); on the rendering service, the bare `/` and `/site/<any name but the first>`. No host name is typed into code, and never a redirect: the edge proxies to those hosts and the renderer reads the API there.
5. **Every sitemap address answers 200 and names itself.** `/?view=about` leaves the sitemap (the page stays; `/about` is the page about him); the API reference is listed at `/api/reference/`, which sends `Link: <.../api/reference/>; rel="canonical"`, and the resume's PDF sends `Link: <.../resume?pdf=1>; rel="canonical"` from every door.

The tests: `render/pageAnswer.test.ts`, the renderer's "every address declares itself" cases in `render/render.test.ts`, `render/heads.test.ts`, `render/page.test.ts`, `SearchHeadersTests`, `PublicFaceTests` and `drawn.spec.ts`.

## Addendum, 2026-12-29 (1.0.5.426): posts live at /blog/slug

What stopped being true: decision 1, that a post's address is `/?view=blog&post=<slug>` with no `/blog/<slug>` path routes. On 14 December Steve chose clean addresses: a post is `/blog/<slug>` and the blog `/blog`, and the old addresses answer 301 to them from the rendering service. The decision and its reasons are their own record, [ADR: Posts live at /blog/slug](https://theyard.stevenstout.biz/?doc=adr-posts-live-at-blog-slug); the sitemap, llms.txt and the ping above write the new form from this version.

## Addendum, 2026-12-29 (1.0.5.428): the main sitemap lists every post

What stopped being true: that the posts are listed only in `/sitemap-blog.xml`, and that `/sitemap.xml` is a file served from the built site as it is. Google Search Console read `/sitemap.xml` (223 pages) and wrote that `/sitemap-blog.xml` "could not be read", on 24 December and again on 29 December after a resubmit, while the file answered 200 to a Googlebot user agent in 0.2 seconds with valid XML and robots.txt allowed it; `/blog` was "URL is unknown to Google". Why Google cannot read it is not known, so nothing here claims a cause: the blog's addresses go into the sitemap Google does read.

1. **`/sitemap.xml` is the API's route** (`BlogSitemap.MapBlogSitemap`, `GetSitemap`). It answers the documents' sitemap as the build made it (`public/sitemap.xml`, the day stamped in place of its placeholder by the Dockerfile, read from the web root; a checkout and the test host, which have no built site, read `public/sitemap.xml`) with the blog's address and every published post added after the documents' own entries, each at its canonical address with the day it was published, read from the store at request time. A post saved by the operator is listed with no release.
2. **One writer.** The entries are the same `BlogSitemap` writes for `/sitemap-blog.xml`, one an address, and an address the documents already list is not added again. The documents' entries are kept as they are, in their order.
3. **It never answers 503.** A store that cannot be read leaves the blog's entries out and the documents stand, as llms.txt does; `/sitemap-blog.xml` keeps its 503.
4. **The files ahead of routing leave it alone.** The web root still holds the stamped `sitemap.xml`; the static files step skips that one path so the route answers it (`ResponseKeeping.SitemapPath`).
5. **Unchanged:** `/sitemap-blog.xml`, robots.txt (both sitemaps named) and the IndexNow ping.

Where it is served: the edge proxies `/sitemap.xml` on both Yard names to the one web app, so the main site and the Cosmos DB site both list the posts, at the canonical origin's addresses; the rendering service answers pages only and has no `/sitemap.xml`. The tests: `BlogSitemapTests` (the merge, a duplicate, the route from an in-memory store, the store down), `SearchHeadersTests`.
