# ADR: The recommendations have a page

Status: accepted, 2026-11-07, at 1.0.4.153. The recommendations on Steven's LinkedIn profile get a page of their own at `/?view=recommendations`, with a short door at `/recommendations` that keeps a tagged link's code, drawn whole by the rendering service from `/api/recommendations` and grouped by where each writer stood.

## Reading list

1. [ADR: The sidebar](https://theyard.stevenstout.biz/?doc=adr-sidebar): the one file the words live in, and the addendum of 1.0.4.152 that makes the count, the years and the groups worked out rather than stated.
2. [ADR: Ten minutes, seven stops](https://theyard.stevenstout.biz/?doc=adr-ten-minutes-seven-stops): the review route, whose view, short door and tagged open this page copies.
3. [ADR: Tagged links, who opened what](https://theyard.stevenstout.biz/?doc=adr-tagged-links-who-opened-what): why a page reports its own open under its own path.
4. [ADR: The landing page and the site map](https://theyard.stevenstout.biz/?doc=adr-landing-page): the one map the sidebar row and the landing tile come from.

## In plain words

Thirteen people who worked with Steven wrote a recommendation on LinkedIn. Until now they stood in a column on the landing page and on About Steven, where a reader scrolling past might read a line or two. Now they have a page that holds every word, says how each writer knew him, and links each name to the writer's own profile, so a reader can check any of them in one click.

What that is worth: a hiring manager who doubts what a candidate says about himself can read what thirteen other people said, grouped by whether they reported to him, sat beside him, worked across the building or came from another company, and can check each one where it was written. It is the one proof on the site a reader cannot put down to self-report.

## Context

On 7 November Steve asked whether there should be a recommendations page, saw it mocked up, and asked for it built from one data source so a new person moves every number on their own. The site's own numbers that morning said the people who matter open the resume and stop: 104 people opened it in seven days and 2 went into the app. The recommendations were on the site but nowhere a link could point to.

## Decision

1. **A view, at `/?view=recommendations`.** It is one of the pages that cover the rest of the app, beside the blog and the review route: the address bar holds which of the three is open, and one close shuts all three.
2. **A short door, `/recommendations`.** It answers 301 to the view with the query kept, the same handler as `/review`, so a tagged `/recommendations?r=<code>` reaches the page that reports it. The page reports its open under `/recommendations` (the Links slice's page views), and the door itself is not an open, so a visit counts once.
3. **Drawn whole, from the one read.** The rendering service reads `/api/recommendations` for this address and draws the page from it, every name and the count in the title, so a crawler and a link preview see the people and not a placeholder. The browser starts from the same answer and reads it again.
4. **Grouped as the API groups.** The page draws the groups the API answers, in their order, and works nothing out: the title's count, the three tiles (how many, the years, the vantage points) and every group come off the wire. Each card has the writer's name linking to their profile, their title, the relationship line and the month, the full text against a gold rule, and two pills: the recommendation on LinkedIn and the writer's profile. An index of every name sits beside the groups at a desk's width and above them on a phone.
5. **A row and a tile.** The sidebar's Who and why section gains Recommendations after Author, as a section whose one row is a link to the view; the landing page's site map draws its tile from the same entry.

What was considered: a third list on the landing page (a longer page, and still nothing a link can point to), and an eighth stop on the review route (the route stays seven stops; its last stop links here in the next version).

The pattern has carried two more pages since: the stack (ADR-140) and, third, About Steven at `/?view=about` (ADR-013, the addendum on About Steven as a page).

## What holds it

`recommendationsPage.test.ts` holds the anchors, the sections and the tiles; `render/recommendations.test.ts` the page drawn whole from its one read with the count from the file; `recommendations.spec.ts` the page at 1280 and 390 against the API's own answer, its tagged open and its short door; `RecommendationsOpenTests` the open counted once; `siteMap.test.ts` the row and the tile.

## Where it sits

A page component under `src/components/recommendations/`, a pure lib beside the others in `src/lib`, one more flag in the address bar, one more read in the rendering service, and one more route in the Docs slice beside `/review`.

## Files

- [`src/components/recommendations/RecommendationsPage/`](https://github.com/SteveStout/TheYard/tree/main/src/components/recommendations/RecommendationsPage) - the page
- [`src/lib/recommendationsPage.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/recommendationsPage.ts) - the sections, the anchors and the tiles
- [`src/app/pageOpen.ts`](https://github.com/SteveStout/TheYard/blob/main/src/app/pageOpen.ts) - which page is open
- [`render/loaders.ts`](https://github.com/SteveStout/TheYard/blob/main/render/loaders.ts) - the one read
- [`api/TheYard.Api/Features/Docs/DocumentationEndpoints.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Docs/DocumentationEndpoints.cs) - the short door

## Addendum, 2026-11-20 (1.0.5.142): the page's foot

The last card, That is everyone, keeps its two links, Check my work and About Steven, and is the page's Where next (`data-mock` where-next, each link next-link); the site's one closing row (ADR: The sales pages set the site's look, the addendum on the one close) follows it in its own glass card, so the page ends on the question and its three moves, and Book 20 minutes opens the review page's booking sheet.

## Addendum, 2026-11-26 (1.0.5.166): the count is a badge, and the names fold on a phone

What stopped being true: that a group's count ran into its words, and that the index stood open on a phone. Each group head is its words, then its count in a badge of its own (`data-mock="group-count"` inside the h2). Under 640 px the "On this page" index folds under its title: the title is a button (`data-mock="names-toggle"`, `aria-expanded`, closed at first) over the list (`data-mock="names-list"`), hidden until it is pressed, so the first recommendation is on the second screen rather than the third; all thirteen names stay in the page. It is a button and a list rather than `<details>` because one drawn page serves a phone and a desk, and from 640 px up the list stands open whatever the button says. A writer's name is 28 px tall on a phone. No words were added and nothing was removed; recommendations.spec.ts holds the fold at 390, the open list at 1280 and the badges.

## Addendum, 2026-12-22 (1.0.5.389): the page head's grid, numbered groups, and "led"

What stopped being true: that the page draws a grid of its own, 910 px of groups beside a 260 px index, with plain 15 px group headings and an unnumbered close. From 1280 px it takes the page head's grid every other landing page draws (ADR: One layout on every page): the head, the three tiles and the groups in the 810 px main column, On this page the 344 px side 32 px from it, standing beside the head and still following the reader. Each group opens with the shared numbered section head, 01 to 04 in the order the API answers, its count in the same badge and its line under it, 48 px between groups from 1024 px; the close takes the next number. The title stands where the other landing pages' do, 8 px higher than before. The senior group's line now reads "The view from the people he led", fixed where it is written (`RecommendationFacts.cs`). On this page is its own component, `RecommendationsIndex`, with its own sheet. What holds it: `recommendations.spec.ts` (the shared edges, 810 and 344 px 32 apart, the numbers from 01 to the close) and `RecommendationFactsTests` (the line says "led").

## Addendum, 2026-12-22 (1.0.5.390): On this page follows the reader below the numbered path

What stopped being true: that On this page stuck 16 px from the window's top, where the numbered path's bar, now drawn on this page too (ADR: One layout on every page, decision 5), covered its title. From 1024 px it sticks below the bar, at the room the sections' scroll margin already leaves clear for it (`calc(var(--space-8) + var(--space-6))`, as `op-case` in sales.css). Each group's section holds the path's anchor, `group-<key>`, its head now `group-<key>-title`, and the close holds `talk`; each takes the same scroll margin, so a step lands with its head clear of the bar. What holds it: `path.spec.ts` (at 1280 by 800, scrolled until the bar is on, the side's top is at or below the bar's bottom).

## Addendum, 2026-12-22 (1.0.5.392): Keep going before the close, and That is everyone gives its links to it

What stopped being true: that the page ends on That is everyone's two links and then the close. Under the groups and their end panel stands Keep going (ADR: One layout on every page, decision 6), numbered after the groups, with three doors: Check my work, About Steven and Blog; the close takes the number after it. From 1280 the row runs under both columns, as the close does. That is everyone keeps its heading and its sentence word for word and loses its two links, Check my work and About Steven, which are the row's first two doors right under it. The numbered path's steps are the groups, then Keep going and Talk. What holds it: `next.spec.ts` and `recommendations.spec.ts` (the groups' numbers, Keep going's and the close's).

## Addendum, 2026-12-22 (1.0.5.394): On this page follows the reader only beside the groups

What stopped being true: that On this page, from 1280, could follow the reader down over Keep going and the close. A sticky part is held inside the box it stands in, and from 1280 the side stood in the whole page's grid, which since 1.0.5.392 holds Keep going and the close across both columns; scrolled to the page's foot, the side stood over Keep going's doors. The head, the tiles and the groups with the side beside them are now one box of their own, the page head's grid, and Keep going and the close stand under it at the page's full width, so the side stops where the groups end. Found by the live check of One layout on every page at 1440. What holds it: `path.spec.ts` (at 1280 and 1440, at the last group, at Keep going and at the close, the side's bottom is above Keep going's top).
