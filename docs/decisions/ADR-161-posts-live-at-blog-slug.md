# ADR: Posts live at /blog/slug

Status: accepted, 2026-12-29, at 1.0.5.426. Steve chose clean addresses on 14 December 2026, 06:37 to 06:38 CST, on a four-step plan for Search Console ("Okay and consider this", then "Veryify everything one last review then start this coding"). It supersedes decision 1 of ADR: Search engines are told about every post, which kept posts at `/?view=blog&post=<slug>`.

## Reading list

1. [ADR: Search engines are told about every post](https://theyard.stevenstout.biz/?doc=adr-search-engines-are-told-about-every-post): the sitemap, llms.txt and the head each post gets, and its addendum on one address for one page, which this record finishes.
2. [ADR: A feed and a ping for every post](https://theyard.stevenstout.biz/?doc=adr-a-feed-and-a-ping-for-every-post): the feed, the ping and the summary a crawler reads without JavaScript, whose addresses move with this record.
3. [ADR: A rendering service beside the API](https://theyard.stevenstout.biz/?doc=adr-a-rendering-service-beside-the-api): the service that draws a page and now answers the old addresses' 301.
4. Netlify's redirect options (docs.netlify.com, read 14 December 2026): the first matching rule wins, a placeholder matches one path segment, a path matches with or without its trailing slash, and the query rides along on a 200 and a 301.

## In plain words

A post's address is now `/blog/<slug>`, and the blog's is `/blog`. Every old address still works: `/?view=blog` and `/?view=blog&post=<slug>` answer a permanent redirect to the new one, keeping everything else the link carried, so a tagged link still counts its open. A search engine sees one address per post, a path it treats as a page of its own, where before it saw a query it could fold into the home page.

## Context

- **Search Console, 13 December.** "Duplicate, Google chose different canonical than user" and "Redirect error" on pages in the sitemap. The addendum on one address for one page fixed what made one address say two things; a post at a query address was still the home page with a query on it to a crawler that weighs paths.
- **Every place that writes a post's address.** The page's head and BlogPosting, the list's links, the no-JavaScript summary, `/about`'s newest posts, the feed, the blog's sitemap, llms.txt, the IndexNow ping, the share link and the address bar. Outside the site: the operator's tagged links (`make_ref.py`), the job hunt's mail and messages (`LeadSpool.BlogFor`, `PounceFollowUp`, `BlogLine.Link`) and the IndexNow step in `blog-post.yml` move in the same version; a link already sent keeps working through the redirect.
- **The edge.** Netlify's query rules match only an address with exactly the named parameters, so a rule for `/?view=blog&post=:slug` never matches a tagged link with `&r=`. A redirect from a proxied service passes the edge unchanged (read 14 December: `/api/reference`'s 302 and `/review`'s 301 do).
- **The pictures.** A post's pictures are already served by the API at `/blog/images/<name>`.

## Decision

1. **The addresses.** The blog is `/blog`, a post `/blog/<slug>`. The blog's own parts of the address stay in the query: `/blog?topic=azure`, `/blog/<slug>?slide=3`. Every in-site link and listing writes the new form (`src/lib/blog.ts` `postLink`, `render/heads.ts` `postPath`, `BlogSitemap.PostAddress`), and the address bar writes it too (`src/lib/viewAddress.ts` `addressOf`); the views still read one query, the path read with it (`viewSearch`).
2. **The old addresses answer 301, from the rendering service** (`render/pageAnswer.ts` `movedTo`): `/?view=blog` to `/blog`, `/?view=blog&post=<slug>` to `/blog/<slug>`. The Location is a path, so each site's name keeps its own host; view and post leave the query and every other part stays, in its order. It is answered before anything is read and whatever build the API runs. A post value that is not a slug moves nowhere and is a 404; a slug the blog does not have moves, and its new address answers 404.
3. **Not the edge.** A rule there cannot see a tagged link (above), and cannot be tested inside the gate; the service's answer is held by `render.test.ts` on every version.
4. **A placeholder, never a splat.** The edge sends `/blog` and `/blog/:slug` on each name to the rendering service, the Cosmos DB name's rules above the plain ones. `/blog/*` would send every post picture to the service, which answers 404; a placeholder matches one segment, so `/blog/images/<name>` misses the rules and reaches the API as before.
5. **Tagged opens keep their name.** The page at `/blog/<slug>?r=<code>` reports its open under `/blog`, as `?view=blog` did (`reportPath`, `LinkOpens.cs`), so the open report counts it where it always has. The 301 itself is not an open.
6. **In two landings.** The first taught the edge, the service, the page and the API to answer `/blog` with nothing linking there; this one links there and redirects, so no instant of a roll sends a reader to an address nothing answers.

## Consequences

- What stops being true: that a post's canonical is `/?view=blog&post=<slug>` (ADR: Search engines are told about every post, decision 1), and that the feed's links and guids are query addresses: a feed reader may show the posts once more as new.
- A crawler that kept the old addresses follows one 301 to each post; the sitemap, the feed and llms.txt list only the new ones.
- A decline, follow-up or note already sent names the old form and keeps working through the redirect, one hop; everything sent after this version names the new one.

## Where it sits

`render/pageAnswer.ts` (`movedTo`, `pagePath`), `render/render.ts`, `render/heads.ts`, `render/page.ts`, `src/lib/viewAddress.ts`, `src/lib/blog.ts`, `edge/_redirects`, `api/TheYard.Api/Features/Blog/BlogSitemap.cs`, `BlogFeed.cs`, `api/TheYard.Api/Shared/Wiring/SpaRegistration.cs`.

## Files

- [`render/pageAnswer.ts`](https://github.com/SteveStout/TheYard/blob/main/render/pageAnswer.ts): `movedTo`, the 301, and `pagePath`, the paths the service answers.
- [`src/lib/viewAddress.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/viewAddress.ts): `viewSearch`, the path read with the query, and `addressOf`, the address bar's writer.
- [`render/heads.ts`](https://github.com/SteveStout/TheYard/blob/main/render/heads.ts): `postPath` and the blog's head, the canonical, og:url and BlogPosting.
- [`edge/_redirects`](https://github.com/SteveStout/TheYard/blob/main/edge/_redirects): the six page rules, a placeholder under /blog and never a splat.
- [`api/TheYard.Api/Features/Blog/BlogSitemap.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Blog/BlogSitemap.cs): `BlogPath` and `PostAddress`, which the sitemap, the feed, llms.txt and the ping write.
- [`api/TheYard.Api/Shared/Wiring/SpaRegistration.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Shared/Wiring/SpaRegistration.cs): `/blog` and `/blog/<a slug>` answered with the page.
- [`render/render.test.ts`](https://github.com/SteveStout/TheYard/blob/main/render/render.test.ts): the 301s with r, slide and topic kept, on both builds, and the blog at its paths.
- [`src/lib/viewAddress.test.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/viewAddress.test.ts): the reader and the writer, both ways, and the tagged open under /blog.
