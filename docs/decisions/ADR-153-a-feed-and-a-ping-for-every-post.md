# ADR: A feed and a ping for every post

Status: accepted, 2026-12-03, at 1.0.5.268. Steve's words, 3 December 2026, 09:22 CST: "make sure our scanner pages are always scanned for my lattest blogs".

## Reading list

Read on 3 December 2026.

1. [ADR: Search engines are told about every post](https://theyard.stevenstout.biz/?doc=adr-search-engines-are-told-about-every-post): the sitemap and llms.txt read the store per request; this record adds the feed, the ping and the pages a crawler reads without JavaScript.
2. [ADR: Every LinkedIn post is also a blog post](https://theyard.stevenstout.biz/?doc=adr-every-linkedin-post-is-also-a-blog-post): the store and the feed at `/api/blog/rss.xml`, which stays.
3. The IndexNow protocol, indexnow.org: one POST shared by every engine that reads it, a key the site proves by serving it as a file.
4. RSS 2.0, the RSS Advisory Board's specification: the channel and item elements a reader expects.

## In plain words

When Steve publishes a post, the places a search engine, an AI tool or a link preview reads without running the site's JavaScript now carry it within the minute, with no release: a feed at the address feed readers look for, a short list of the newest posts on the About page a crawler reads, and the newest three in the home page's plain summary. The site also tells Bing and the other engines that read IndexNow the moment the post is saved, instead of waiting for them to read the sitemap again.

What that is worth: a hiring manager who searches a topic Steve wrote about can find the post the day it goes up, and an AI tool that reads the site quotes the newest writing, not last month's.

## Context

- **Measured 3 December, raw HTTP, no JavaScript.** robots.txt, sitemap-blog.xml (28 posts, the day's post listed) and llms.txt were right. `/feed.xml` and `/rss.xml` answered 404. `/about`, the page drawn for crawlers, linked no post. The raw HTML of `/` and `/?view=review` linked no post either.
- **The feed already existed, at an address nobody looks.** `/api/blog/rss.xml` carried every post at the address the request arrived on; readers and crawlers try `/feed.xml` and `/rss.xml` at the root and the link a page's head names.
- **Google reads the sitemap and does not read IndexNow.** Bing, Yandex, Seznam and Naver do, through one endpoint that shares the ping.

## Decision

1. **`/feed.xml`**, RSS 2.0: the newest twenty posts read from the store per request, the same read as sitemap-blog.xml, each with its title, its canonical address as link and guid, its day, its summary as description and its tags as categories. `/rss.xml` answers 301 to it. `/api/blog/rss.xml` stays as it was.
2. **Every page's head names it**: `<link rel="alternate" type="application/rss+xml">` on the app's page (index.html), `/about` and the diagram pages. llms.txt gains a Feed line.
3. **`/about` lists the newest five** after Why I write, inside the page's one card: the title linked to its canonical address, the day and the summary's first sentence, then the blog and the feed. Read per request through the Blog slice (`ILatestPosts`, a shared port the Docs slice draws from); a store that cannot be read draws no block, never an empty one.
4. **The no-JavaScript summary lists the newest three.** The rendering service reads the blog's first page at most once a minute and writes three links into the summary's list at its mark. A browser that runs JavaScript never shows that summary, so the drawn page is unchanged.
5. **A save pings IndexNow** with the post's address, the blog's, the sitemap and the feed. The key is public by design, served as `/<key>.txt`; no account, no spend. The ping is wired on production only, never fails a save and is never retried: a lost ping leaves the sitemap to do the work.

## Consequences

- What stops being true: that a new post reaches a crawler only through the sitemap. What holds it: BlogScanTests (the feed, the move, the heads, the block, the ping and its body), page.test.ts (the summary's three links), and an hourly watch on the box that reads the live pages and opens a heal item when the newest post is missing from any of them fifteen minutes after it was published.
- The cost: one more read of the store for each `/about` and each `/feed.xml`, and one read of the blog's first page a minute by the rendering service. Nothing new in Azure.

## Where it sits

The host ring: two routes in the Blog slice, the head line and the block in the Docs slice, the port between them in `Shared/Documentation`, and one read in the rendering service. The Application ring gains the ping's port, `ISearchPing`, which the save calls. A post's own page and the sitemap are unchanged.

## Files

- [`api/TheYard.Api/Features/Blog/BlogFeed.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Blog/BlogFeed.cs): `/feed.xml`, `/rss.xml` and the feed's text.
- [`api/TheYard.Api/Features/Blog/IndexNowPing.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Blog/IndexNowPing.cs): the ping and its key.
- [`api/TheYard.Api/Features/Blog/LatestPostsReader.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Blog/LatestPostsReader.cs): the newest posts for a server-drawn page.
- [`api/TheYard.Api/Shared/Documentation/LatestPosts.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Shared/Documentation/LatestPosts.cs): the port the two slices share.
- [`api/TheYard.Api/Features/Docs/AboutPage.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Docs/AboutPage.cs): the Latest writing block.
- [`api/TheYard.Application/Features/Blog/SavePostHandler.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Application/Features/Blog/SavePostHandler.cs): the save and the ping's port.
- [`render/page.ts`](https://github.com/SteveStout/TheYard/blob/main/render/page.ts): the newest three in the no-JavaScript summary.
- [`api/TheYard.Tests/BlogScanTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/BlogScanTests.cs): the tests that hold it.

## Addendum, 2026-12-29 (1.0.5.426): the feed's addresses

What stopped being true: that the feed, `/about`'s newest posts, the no-JavaScript summary and the ping name a post at `/?view=blog&post=<slug>`. From this version each names `/blog/<slug>` and the blog `/blog` ([ADR: Posts live at /blog/slug](https://theyard.stevenstout.biz/?doc=adr-posts-live-at-blog-slug)); a feed reader may show the posts once more as new, because a guid is the post's address.
