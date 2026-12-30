# ADR: One layout on every page

Status: accepted, 2026-12-22, at 1.0.5.388. Steve's words, 22 December 2026, 14:17 CST, on the whole-page pictures of nine pages at six widths: "all of this lookks good to me". Decision 1 lands in this version; the other six decisions land one version at a time, each as an addendum to this record that says what it changed.

## Reading list

Read on 22 December 2026.

1. [ADR: The sales pages set the site's look](https://theyard.stevenstout.biz/?doc=adr-the-sales-pages-set-the-sites-look): the shared parts (the page head, the numbered sections, the numbered path, the one close) this record carries to every page.
2. [ADR: The review route's first screen holds every door](https://theyard.stevenstout.biz/?doc=adr-the-review-routes-first-screen-holds-every-door): the phone's order, moves then the roles card then the tiles, which decision 1 takes to a desk.
3. [ADR: Square on a desk](https://theyard.stevenstout.biz/?doc=adr-square-on-a-desk): the side that still ends on the main column's line.
4. [ADR: The site says what it is on its first screen](https://theyard.stevenstout.biz/?doc=adr-the-site-says-what-it-is-on-its-first-screen): the block over the moves, and the line its side ends on.

## In plain words

The pages a reader is sent to did not look like one site. The landing pages drew one column and the stack, the inventory and Admin another; titles came in three sizes; three pages had no eyebrow; the recommendations had a grid of their own. And on a laptop's window the page's one ask, "Check my work", sat under the fold. This record sets one layout for every page. Its first step moves the buttons up: from a 640 px window the head reads the title, the lede, what the site is, the moves, then the proof tiles, the order a phone already had.

## Context

Measured on the live pages at 1440 wide on 22 December 2026:

- **Two columns.** The six landing pages drew 1186 px of content, from 159 to 1345, while the stack, the inventory and Admin drew 1120 px, from 296 to 1416, with the rail open. A press from a landing page to one of those three moved the page 137 px right and made it 66 px narrower.
- **Three title sizes** (40, 28 and 24 px), and three pages with no eyebrow.
- **A grid of its own.** The recommendations drew 910 px and 260 px, where every other page with a side draws 810 and 344.
- **The ask under the fold.** At 1280 by 800, a common laptop window, the home page's "Check my work" ended at 843 px and the review route's "See the work" at 805: both under the fold. The browser tests read 1440 by 900, a screen size, and a window on that screen is about 100 px shorter.

## Decision

1. **Moves before proof from 640 px.** On home and the review route the head's body reads the moves, then (on the review route) the roles card with its five doors, then the proof tiles, as on a phone. From 1280 the tiles take the height the body has over, so the side ends on the tiles' bottom line. The order is the document's own, so a keyboard and a screen reader meet the moves first too.

## Not chosen

- **Folding the Strengths on a phone**, four shown and one press for the other six. It would make the phone's home page about 785 px shorter, but it hides six of ten behind a press, and nothing is removed from a page to make it shorter.

## Consequences

- What stops being true: that from 640 px the proof tiles stand between what the site is and the moves.
- What holds it: `ReviewVerdict.test.ts` (the moves, the roles card, then the tiles, in the document's order), `home-look.spec.ts` (the moves over the tiles at every width, the side ending on the tiles' bottom from 1280, the primary move on the first screen at 1280 by 800 beside 1440 by 900), `review.spec.ts` (See the work and the five doors before the tiles and on the first screen at 1280 by 800 and 1440 by 900), and the design check specs beside the pictures, run against the live pages at 390, 1024, 1280, 1440, 1568 and 1920.

## Where it sits

The presentation only: the order of three parts in two components and their rules in the head's sheets. No ring of the API is touched, nothing is stored, and nothing new runs in Azure.

## Files

- [`src/components/landing/LandingHead/LandingHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/LandingHead/LandingHead.tsx): the home page's moves over its tiles.
- [`src/components/review/ReviewVerdict/ReviewVerdict.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewVerdict/ReviewVerdict.tsx): the review route's moves, roles card and tiles.
- [`src/components/review/ReviewVerdict/ReviewVerdict.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewVerdict/ReviewVerdict.module.css) and [`src/components/landing/Landing/Landing.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/Landing/Landing.module.css): the order and the gaps.
- [`tests/e2e/home-look.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/home-look.spec.ts) and [`tests/e2e/review.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/review.spec.ts): what holds it.

## Addendum, 2026-12-22 (1.0.5.389): one page head, numbered sections and one close

Decisions 3 and 4 land here.

3. **One page head.** The stack, the inventory and Admin open with the head the landing pages draw (`PageHead`): an eyebrow that says where the reader is ("Steven Stout / How it is built / Tech stack", "Steven Stout / Car auction demo / Sample data", "Steven Stout / How it runs / Admin"), the 40 px title on its gold rule across the main column's 810 px, and on the inventory the line that the cars are sample data. Admin's way back stands at the far end of the title's row, in its own words. The recommendations take the head's grid: the head, the tiles and the groups in the 810 px column, On this page the 344 px side 32 px from it. What stops being true: the three title sizes (40, 28 and 24 px), the three pages with no eyebrow, and the recommendations' 910 and 260 px.
4. **Numbered sections and one close, numbered next.** Every section of a landing page opens with the shared section head and its number. The stack's table is 01 Tech stack and its close, which it did not have, is 02; the recommendations' groups are 01 to 04 in the order the API answers and their close is 05. The senior group's line says "the people he led".

The column the three pages sit in does not move here: with the rail open they still draw 1120 px from 296 to 1416 until decision 2 lands. What holds it: `layout.spec.ts` (the eyebrow, the 40 px title 810 px wide and the line on each of the three pages, the stack's 01 then its close), `recommendations.spec.ts` (the shared edges, 810 and 344 px 32 apart, the numbers from 01 to the close), `next.spec.ts` (the recommendations' close numbered after their groups), `mobile.spec.ts` (Admin's first tile whole on a phone's first screen under the head), `RecommendationFactsTests` and `StyleRulesTests` (one title rule, in `sales.css`).

## Addendum, 2026-12-22 (1.0.5.390): the numbered path on the four sales pages

Decision 5 lands here.

5. **The numbered path on the four sales pages.** The review route's path bar (`PathBar`) now takes its steps from the page: home's eleven, Verified to Talk; About's five, Strengths, How I lead, The work, Who worked with him says and Talk; and the recommendations' groups in the words and order the API answers, then Talk. Each list is one line a step in `src/lib/pathSteps.ts`, the recommendations' built from the groups the page draws. The bar comes on once the page's first screen has gone: on home its primary move, on About its primary move, on the recommendations the three tiles. Past nine steps the names do not fit beside the two moves at any width the site draws, so the bar names only the current step at every width (`data-compact`); home has eleven. Its two moves report under the page's own name (landing, about, next) and only the review route counts them. On a phone the row sits on the dock's top on home and the review route, and on the window's bottom edge on About and the recommendations, which have no dock. The recommendations' On this page follows the reader below the bar, never under it.

What stopped being true: that the path was the review route's alone, and that the phone's row floated 3 px above the dock (it stood 64 px up over a dock 61 px tall; it now takes the dock's height from the dock's own parts, the phone's bottom inset included). What holds it: `pathSteps.test.ts` (each page's steps, the built list, past nine) and `path.spec.ts` (home's eleven with only the current step named, About's five, the recommendations' groups read from the API then Talk, On this page below the bar at 1280 by 800, the phone's row on the dock or on the window's edge at 390 by 844), with `review.spec.ts` holding the review route's own.


## Addendum, 2026-12-22 (1.0.5.391): one column and a closed rail on every view

Decision 2 lands here.

2. **One column and a closed rail on every view.** The rail starts closed on every view, not only the landing views: the stack, the inventory, Admin, a vehicle's page, Account and Sign in, and whatever stands under a document's window. Why every view: opening a car from a narrow inventory must not throw the rail open. A visitor's own choice is still kept and wins everywhere (`src/lib/railStorage.ts`). Main takes the landing views' box on every view, `--landing-width`, so at 1440 every page draws 1186 px from 159 to 1345, measured on the review route, the stack, the inventory, Admin and Account, and a press from a landing page to any of them moves nothing. The store band stays where it was: the review route's live sentence over the landing views, the SQL / Cosmos DB toggle over every other view.

What stopped being true: the 1120 px from 296 to 1416 the stack, the inventory and Admin drew with the rail open. What holds it: `landing-shell.spec.ts` (every other view opens with the rail closed, in the landing views' column, with the store toggle; a returning visitor's open rail is kept), and the specs about the open rail's rows open it with its own button first, as a visitor does (`expandTheRail` in `tests/e2e/app.ts`).

## Addendum, 2026-12-22 (1.0.5.392): Keep going before the close

Decision 6 lands here.

6. **One Keep going row of three doors before the close, and no two-link footer on a post or the stack.** The review route, About, the blog list, a post, the recommendations and the stack each draw a section, Keep going, with the next number, directly above their close, which moves on one: three doors drawn as the home page's Start here doors, three across at a desk and one column on a phone, where a door ends where its words end instead of keeping the 248 px that squares a row. Each page's three are the ones it is not: the review route Recommendations, About Steven and Blog; About Check my work, Recommendations and Blog; the blog list and a post Check my work, About Steven and Recommendations; the recommendations and the stack Check my work, About Steven and Blog. Home has none; its Start here doors are the same doors. Their words live once (`src/lib/keepGoing.ts`), the two counts are the ones the page already reads (the posts every page reads once; the recommendations the page holds, or on the blog one background read a page load), and before a count lands its line reads without it and its chip is not drawn. A door is an ordinary link carrying the visit's code, so nothing new is counted. The numbered path gains the row as a step: the review route's ten, About's six, the recommendations' groups then Keep going and Talk, so the review route's bar now names only the current step at every width.

What stopped being true: the review route's nine steps and nine numbers, the Where next under a post and the stack, and the two links in the recommendations' "That is everyone", which are now the first two doors of the row under it. What holds it: `keepGoing.test.ts` (each page's three, the words, a count read or left out), `next.spec.ts` (the row above the close on all six pages, three across at 1440 and one column at 390 with no door taller than 210 px, none on home, a post and the stack with no Where next, a door's count and the visit's code), `pathSteps.test.ts`, `review.spec.ts` and `strengths.spec.ts` (ten numbers and ten steps, only the current one named).

## Addendum, 2026-12-22 (1.0.5.393): the small mistakes, and gold as label ink

Decision 7 lands here.

7. **The small mistakes found on the way, fixed where they are written.** On a phone the home head's six doors are each a thumb's height, `--touch-target`, and the live band's three links take that height by padding around their line. Under 640 the band's two charts keep their 34 px box but draw their marks in 20 px and their two end labels as words under the drawing at `--chart-text-sm` on a 14 px line, because a half-band-wide drawing had scaled its labels to about 5 px. The blog's search field and its two selects carry an edge of 3.35 to 1 on their white, the teal at 70 per cent, where the glass edge read 1.37. Where next, which a document still draws, takes the site's link teal. About's three How I lead labels wear the personal rows' own label as the rows draw it, in the gold bar's dark tone (ADR-016, the addendum on gold as label ink), and Why I write holds its newest post on the row's glass with no card inside the card (ADR-142 M4). The review route's two panels titled The stack are named apart as landmarks, The stack at Conway and The stack at Storee, with the words on screen unchanged. The dev server sends the API exactly /about, the shape /review uses, so the About page's drawings in `public/` stay the dev server's.

What stopped being true: the six doors at 24 px, the 5 px chart labels, the 1.37 to 1 field edges, the browser's blue in Where next, How I lead's labels in teal, the card inside Why I write, two landmarks with one name, and a dev proxy key that matched any address starting with /about. What holds it: `fixes.spec.ts` (each of them on the page it fixes, at 390 and 1440 where the width matters), `reviewCases.test.ts` (the panels' names), `DevProxyTests` (every proxy key a whole address but the API's two folders), and `StyleRulesTests` (the gold ink's two pairings and its place in GoldAllowed).

## Addendum, 2026-12-24 (1.0.5.404): the blog grid's check spec

The blog's Every post grid (ADR: Square on a desk, the addendum on the grid) has a check spec of its own beside its mockup, run against the built page and the live one at 1920, 1568, 1440, 1280, 1024 and 390: one grid of nine cards on the first page, each with its picture at 1600 to 2002 and no tags, three across at every desk width and one on a phone, the grid on the Latest post section's left and right lines, no card taller than 720 px, one Pause slides button that says so at the top of the page before the grid is on screen, and Every post between Latest post and the close. Its pictures are taken with reduced motion, so the built page draws no button where the mockup draws one. The same rules are held in the repository by `blog-grid.spec.ts` on the faked blog, since the gate's store has no posts.

Its hooks are `data-mock="every-grid"`, `"card"`, `"media"` and `"pause"`; every grid card also keeps `data-testid="blog-mini"`, so the specs that count the list's cards count it unchanged.

## Addendum, 2026-12-30 (1.0.5.437): Keep going is one 48 px step down, on every page that draws it

What stopped being true: decision 6's Keep going stood more than a section's step under what came before it on four of the six pages, because the row carries its own 48 px margin for the pages that do not space their sections and was given it on pages that already do. Measured on the live pages at 390, 1440, 1568 and 1920: 96 px above it on the blog list and on a post (the page's 48 px gap and the row's 48 px margin), 68 px above it and under it on the stack (the column's 20 px gap and a 48 px margin), and 64 px above it and under it on the recommendations (the page's 16 px gap and a 48 px margin).

From this version Keep going stands 48 px under what comes before it and the close 48 px under Keep going, at every width, on all six pages: on the blog list and a post the row drops its own margin, since the page's gap is the step; on the stack the row and the close take 28 px over the column's 20; on the recommendations 32 px over the page's 16. The review route and About already measured 48 and are unchanged. A post with neither an older nor a newer post no longer draws the empty row of the two, which took a second 48 px gap of the page's above Keep going.

What holds it: `next.spec.ts` (on all six pages at 1440 and 390, the step above Keep going and the one under it to the close each at most 48 px).
