# ADR: The landing page and the site map

Status: accepted, 2026-09-22. Asked for over one morning: a landing page at the site's address with an icon for each entry in the navigation, the Author section at the top beside Inventory in larger buttons, and, on how it is built, one data structure in React that feeds both the navigation and the landing page so it is easier to configure. Shipped as 1.0.1.0, the release Steve called the first polished one.

## In plain words

This page decides that the site's address opens a landing page with a tile for each section. The sidebar and those tiles are drawn from one shared list (the site map), so they cannot drift apart, and every older link that meant the inventory still opens it.

What that is worth: a developer adds or renames a section in one file and both places follow, held by a test that reads the same map. The organization's visitors see everything the site holds on the first screen instead of hunting for a sidebar.

## Context

Until 1.0.0.187 the address opened the inventory. A reviewer who follows a link from LinkedIn lands on a grid of cars and has to find the sidebar to learn that the site also carries its architecture and its decision records. Its pipeline and its author are there too. The sidebar held that map, and it was the only place that did.

A landing page that lists the same sections is a second list, and a second list drifts: the first section added to the sidebar and not to the landing page makes the landing page wrong, and nothing would notice.

## What was considered

| Option | What it buys | What it costs |
| --- | --- | --- |
| A landing page with its own list of tiles | Quick to write, free to order however reads best | Two lists that must be kept in step by hand, which is the drift this project writes tests against everywhere else |
| Keep the inventory as the front door and add a banner | No change to any address | The map stays hidden in the rail, and on a phone behind the hamburger |
| **One site map that both the sidebar and the landing page are drawn from** | A section added, removed, renamed or reordered changes both places at once, and a test can read the map | The landing page's order is the sidebar's order, not an order chosen for the landing page alone |

**Decision: `src/lib/siteMap.ts` holds the shape of the site, and the landing page is what the address opens.** `SITE_MAP.sections` is the sidebar's section order and the landing grid's order, each with an icon, one line and whether it is shown large; `SITE_MAP.actions` holds Inventory, Sign in, Admin, the resume and the repository, each saying whether it is a sidebar row and whether it is a landing tile. What a section contains stays in the menus in `DocsMenu.tsx` (since the UI split, `src/library/sections.ts`). The file imports no React, so `siteMap.test.ts` holds it on its own, and `landing.spec.ts` reads its expected tiles off the same map.

## Old links keep working

Every address shared before 1.0.1.0 opened the inventory, so the rule is that any address that already meant the inventory still opens it: `?view=inventory`, any filter or sort, and `?vehicle=`. `opensInventory()` in `src/lib/inventory.ts` is that rule in one function, tested in `inventory.test.ts`. A bare address opens the landing page and the brand goes home to it; Back returns from it.

## What is not done, and is said here

- The rail's pinned block is one row taller with Inventory in it, so on a screen 900 px tall the section list scrolls sooner. The list already scrolled on shorter screens, and Author is the large tile on the landing page.
- Admin's "Back to inventory" goes back in history, which is the landing page when Admin was opened from it. The label is Admin's own and is left for a later change.

## Addendum, 2026-09-22 (1.0.1.1): a Home row

Steve asked for the landing page to be on the navigation too. The site map's first action is Home: a sidebar row and not a tile. It opens the landing page and is the current row while it shows, so the rail says where the reader is on the landing page as it does everywhere else. The brand still goes home too. He chose the label Home over Dashboard, which could read as the Admin tab's figures.

## Addendum, 2026-09-22 (1.0.1.4): three groups, two photographs and one live reading

Steve answered eight questions on the landing page that morning, and four of them change this record.

- **The sections are grouped, in both places, from the one map.** Each section in `SITE_MAP` names its group, and `SITE_GROUPS` holds the three headings in order: How it is built (App Architecture, API Reference, SQL vs Cosmos DB, Diagrams, Style, Built with AI), How it is run (Performance, Hosting, CI/CD, Best Practices), and Who and why (Decision Records, Changelog, About, and Author, which the landing page still shows large at the top). The map lists a group's sections together, so `MENU_ORDER` is still the one order, and the sidebar and the landing page draw each heading above its group's first section. Sign in, Admin and GitHub stay last on the landing page, and the sidebar's pinned rows are unchanged. `siteMap.test.ts` holds the order he gave and that no group is split.
- **The two large tiles wear a photograph in the badge.** The Author tile shows the vineyard selfie of Steve and Katie (option A of his mock), and the Inventory tile one of the inventory's own photographs, the yellow Nissan Fairlady Z (option B, "maybe a car for the inventory?"), each a square crop in the same 88 px round gold ring, cut on the machine and served from `/api/images/badges/`. The car's photographer and licence are its line in `credits.json`, carried on the picture as its title.
- **One live reading, on the Admin tile only.** The landing page reads `/api/health` once when it opens and puts a dot and a word under the Admin tile: Healthy is green, Degraded amber, and no answer red. Before this the tile was drawn green whatever the site said, which was a claim the page had not checked. He said no to an auction count on Inventory and no to a live line under the title.
- **What it costs:** the grid is no longer four even rows of four on a desk; the first group is six tiles: a row and a half. The groups are the order he asked for, and a group is easier to scan than an even grid.

## Addendum, 2026-09-22 (1.0.2.0): the reviewer's first minute

The landing page was drawn for a reader who explores. The reader it actually gets is a reviewer with a minute, and three things were in their way.

- **The resume was a sidebar row.** The one file that reader came for opened from the rail, which on a phone is behind the menu button. It is a large tile now. After Inventory and Author it is third across the top, and it still opens the PDF this site serves. Large tiles take an explicit `featuredRank`, because their order is a judgement about a reader and not the map's own order.
- **The Author tile said that he exists, not what he is.** "Steven Stout, who built it." It now carries his resume's own opening line: a staff-level .NET engineer who owns platform architecture end to end, twelve years full stack and seven fully remote. The words are the resume's so the two cannot say different things.
- **The site's argument was behind the tiles.** Every version runs three suites in one gate and rolls only if they are green, and the only way to learn that was to open Built with AI or CI/CD. The evidence strip under the title now says it in four figures: the tests the gate ran, how long the gate took, how many decision records the site holds, and that one codebase serves two stores. The counts come from `/api/tests/summary`, the gate's own results file added up, and the record count is the site map's own list, so neither can drift from what the site actually has. A test is counted once rather than once per store, a suite the gate carried forward from an earlier version says so, and a red gate is reported as failures rather than drawn as green.

## Addendum, 2026-10-04: the first screen says only what is true

A cold read of the landing page found four lines a reviewer could catch out. The Hosting tile named
Front Door, which the Hosting page says is not deployed; it now reads "Azure, a free edge in front,
and the web app behind it." The Author tile, the About page and the Author document gave three
levels; all three now give the resume's title line, Lead / Staff .NET engineer. The tests tile counts
each suite once, so it says so ("test runs in the gate, each suite once"), and the gate tile names
its target beside the time ("one gate, target 300 s"), in the label, so the detail under the number
keeps to two lines on a phone and every number in the row stays on one baseline. The Author badge is the vineyard photograph
cropped to Steve alone, so a reader knows which person is the author. The cropped badge is served under a new name (`steve-176`, `steve-264`), because the edge and the browser keep an image for a day by its address and the old name went on showing the couple.

## Where it sits

The site map lives in the front end: src/lib/siteMap.ts and its entries import nothing from React, Landing and SideNav both draw from them, and the host Api adds only TestSummary.cs for the evidence strip's counts. It follows the open/closed principle, adding behaviour without editing core code, in data form: a new section is one more entry in siteMapEntries.ts, and neither the sidebar nor the landing page needs a change. The cost is that the landing grid's order is the sidebar's order, softened only by featuredRank on the large tiles. A landing page that needed its own grouping or copy apart from the sidebar would justify a second list and a test holding the two together.

## Files

- [`src/lib/siteMap.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/siteMap.ts): the one structure, its groups and the two badge photographs.
- [`src/lib/landingHealth.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/landingHealth.ts): the Admin tile's health dot, as a word and a tone.
- [`src/lib/landingProof.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/landingProof.ts): the evidence strip's three figures, from the gate's own counts.
- [`api/TheYard.Api/Features/Admin/Operations/TestSummary.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Admin/Operations/TestSummary.cs): those counts, read out of the results file the gate wrote.
- [`src/components/landing/Landing/Landing.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/Landing/Landing.tsx): the landing page drawn from it.
- [`src/components/layout/SideNav/SideNav.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/layout/SideNav/SideNav.tsx): the sidebar's pinned rows drawn from it.
- [`src/lib/inventory.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/inventory.ts): `opensInventory()`, which keeps every older address on the inventory.
- [`tests/e2e/landing.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/landing.spec.ts): the landing page against the map.

## Addendum, 2026-10-17: the first screen proves it

The landing page carried a sentence with figures in it and a strip of four counts from the gate. The figures in the sentence were true the day they were typed, and a sentence is not a thing anybody edits when a number moves.

The figures leave the sentence. A band of three instruments sits under the title and reads the running site from `/api/pulse` (ADR: One reading for the first screen): how fast it answers, what it has cost Azure this month, and how long it has been up since the last roll. Under the band the strip keeps the three counts that are facts about the build rather than readings of it: the tests the gate ran, the decision records, and the two stores.

The gate's own seconds leave the landing page for the Admin tab. Beside a target, to a stranger, that figure reads as a miss before it reads as a gate; the target is held by a test and the card on the Admin tab has the room to say what it means.

## Addendum, 2026-10-23 (1.0.4.36): the groups run the width of the page

Steve asked for the landing page's tile groups to run the full width of the page. From 900 px of the page's own box the body is three grid rows where it was two: the featured tiles on the left of row 1, the evidence strip, Latest posts and Tech stack on the left of row 2, What colleagues say on the right of rows 1 and 2, and on row 3 a band of its own, `.wide`, across both columns (`grid-column: 1 / -1`), holding the three groups under their headings and the Sign in, Admin and GitHub row. The quotations column keeps `grid-row: 1 / 3` and ends above the band. Below 900 px the page is one column in the order it had, the groups last. Every `data-testid`, `id` and `aria` attribute on the groups is as it was; the band adds `data-testid="landing-wide"`.

What stopped being true: the left column no longer runs on one set of three columns all the way down. The featured row and the strip still share three, and the groups share three of their own across the page's width, so the third group tile ends where the quotations column ends, not where the third featured tile does. The band keeps `container-type: inline-size`, so its grids still read their own width and go three across. The cost is a gap: the ten quotations run longer than the left column, so the left side stands empty under Tech stack until the band starts below the last quotation. That gap is measured live at 1280 and 1440 in the lane's DONE note (DONE-THEYARD-WIDE-GROUPS.md).

`landing.spec.ts` holds it at 1280: the featured row and the strip end on the same third, the band starts at the left column's left edge, ends at the quotations column's right edge and stands below the last quotation, and How it is built's third and seventh tiles end at the page's right. The recommendations column test and `mobile.spec.ts` run unchanged.

## Addendum, 2026-11-03 (1.0.4.130): a fourth featured entry, drawn as a banner

The site map gains an action, `review`, directly after Home: the review route at `/?view=review` (ADR: Ten minutes, seven stops). It is featured, at rank 4, and it is drawn as a banner rather than a large tile: `SiteAction` takes `banner`, and `landingTiles()` hands the banners out apart from the photo tiles, by rank. The resume takes `banner` too.

What stopped being true on this day: the resume is no longer the third large tile across the top, as the addendum of 1.0.2.0 put it. The top row is Inventory and Author, the two photographs, each half of the width the strip's three columns share, and under them one row of two banners from 640 px of column (480 px beside the quotations), the resume first and the review route second, stacked on a narrower column. The resume's banner still opens the PDF this site serves in a new tab; the review's opens the view in place. Nothing new sits under the title.

The tile drawing left `Landing.tsx` for a component of its own (`LandingTile`), and the banners are `LandingBanners`, because the page was at the 300-line cap. `siteMap.test.ts` holds the order and that exactly two actions are banners; `landing.spec.ts` holds the two banners in order at 390 and 1280, and the featured row's second tile ending where the strip's third figure ends.

## Addendum, 2026-11-19 (1.0.5.121): the home page's order, from its whole-page picture

What stopped being true: that the home page opens on the hook with the readings under it and the site map's tiles below a column of every recommendation in full. Measured on the live page at 1.0.5.117: 6,791 px tall at 1568 and 15,561 on a phone, his name first 796 px down at a desk. Built from the engagement review's whole-page picture of the home page, ported rule by rule.

**The order.** The hook in its split layout (ADR-132's addendum): the name line, the claim, who built it, the hook's sentences and three moves ("Check my work in 2 minutes", "Resume (PDF)", "or browse the live auction"), with the chart, its link and the newest post beside them. Then the live readings; "Start here", the four large tiles in one row of one shape in this order: the review route, Author, Inventory and the resume, each with a chip that says what it costs ("2 min", "3 min", "Live", "PDF", the `cost` field on the entry, so one list still feeds the sidebar and the page); Latest posts beside three named voices (Cliff True, Sanders Crosby, Micah Johnson, through the shared `Voice` and `src/lib/voices.ts`) and "Read all N named recommendations"; "Tech stack" with the gate's three figures and the stack's header, its whole table now a page of its own (ADR: The stack has a page of its own); the small tiles under their three groups, five across at a desk, with GitHub in the first group and Sign in and Admin left to the sidebar; the review route's close with the home page's two lines, "Next step" and "Twenty minutes, by email or on LinkedIn.", whose Book 20 minutes opens the booking sheet; and Where next. On a phone a dock keeps "Check my work" and "Resume (PDF)" in reach once the moves have scrolled away.

**One unit.** Every section has the page's left and right edge and one 20 px gap (Where next keeps its 40); the two-column pieces are two columns from 1280 up and one under it, because the open sidebar leaves the page about 700 px under 1280. The page is about 3,050 px tall at 1568 and 6,400 on a phone.

**What holds it.** `siteMap.test.ts` (the doors' order and chips, the small tiles' groups), `landingMoves.test.ts` (the words), `render.test.ts` (the first screen and the doors in the first load, no table), `landing.spec.ts`, `hooks.spec.ts` and `home-look.spec.ts` (the edges, the gaps, the height, the first screen at 1568 by 772 and 390 by 844, Start here in one row, the newest post, the dock).

## Addendum, 2026-11-20 (1.0.5.140): the numbered heads and the first row

What stopped being true: that the home page's groups open with a heading of its own shape (a pill of glass round the words), that the first row holds three moves, and that the close says "Next step" and "Twenty minutes, by email or on LinkedIn." From this version every group opens with the sales pages' shared section head and its number, 01 Start here, 02 Latest posts, 03 What colleagues say, 04 Tech stack, 05 How it is built, 06 How it is run, 07 Who and why (ADR: The sales pages set the site's look, the addendum on the home page); the first row is "Check my work in 2 minutes", the gold "Resume (PDF)", "Book 20 minutes" (the outlined pill, opening the booking sheet) and the text link "or browse the live auction", each the row's width on a phone; and the close asks the review route's question under 08, "What has to work, where is it today, and what does success look like?", its heading for a screen reader still "Next step". The order of the sections, the doors, the posts, the voices, the stack and the tiles do not move. The stack page's one heading keeps plain bold words, as the section head draws them.

## Addendum, 2026-11-28 (1.0.5.190): the head with his face, the gate card, and Where teams are heading

What stopped being true: that the home page opens with its hook (the quality sentence as the page's heading, the ratchet chart beside it) and that its sections run 01 to 08. Steve asked on 27 November that the site make him "come off as approachable, human, and professional and low risk and a industry expert"; the profile audit of that day found the home page is the one page most readers see, and its first screen had no face, no employer and no colleague on it. From this version the page's order is: the head, the gate card, the live band, 01 Start here, 02 Where teams are heading, then everything that was there, 03 to 09.

- **The head** is the shared page head (ADR-142's addendum below): the name line, the review route's claim as the page's one h1 (read from `VERDICT.title`, never typed again), his photo in the gold ring beside "Hi, I'm Steve." and his How I lead line (`src/lib/hello.ts`, which a test holds to About's document word for word), the first two proof tiles from the record (Conway 200+ and Storee 50%, each a door to its case on the review route, `data-action="landing.work"`), the four moves in their order (before the tiles on a phone), and at the side Khushbu Shah's line as the lead quote, Micah Johnson's as a voice (`VOICES.hero`) and the newest post.
- **The gate card** is the hook kept whole, one glass card under the head (ADR-132's addendum): its sentence, its lede, the sentences from data/hooks.json, the ratchet chart, its caption and its link. Nothing was removed (Steve, 26 November): the moves and the newest post moved up into the head.
- **What colleagues say** names Cliff True, Sanders Crosby and Drew Dell (`VOICES.home`), so no voice is said twice on the page.
- **Where teams are heading** is 02, the case both sales pages carry (ADR-142's addendum on it), right after Start here.
- A post card in Latest posts prints its read count from 100 reads up (`readsLine` in `src/lib/blog.ts`); under that, its date and reading time only.

Built from the profileaudit1127 and aiteams1128 whole-page designs; held by `hello.test.ts`, `voices.test.ts`, `landingMoves.test.ts` (01 to 09 with no gap), `blog.test.ts`, `landing-shell.spec.ts` (at 390 and 1440: one h1, his photo and the primary button on the first screen, the head above 700 px at a desk, the gate card's h2 and chart, three voices none of them in the head, 02 after Start here) and `check_mockup.mjs` against the designs at 1920, 1568, 1440 and 390.

### Files

- [`src/components/landing/LandingHead/LandingHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/LandingHead/LandingHead.tsx) - the head
- [`src/components/landing/HelloLine/HelloLine.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/HelloLine/HelloLine.tsx) - his photo and the hello
- [`src/lib/hello.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/hello.ts) - the hello's words and the photo's cuts
- [`src/components/landing/Landing/Landing.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/Landing/Landing.tsx) - the page's order
- [`src/lib/voices.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/voices.ts) - who speaks in the head and in What colleagues say
- [`src/lib/landingMoves.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/landingMoves.ts) - the sections' numbers

## Addendum, 2026-11-29 (1.0.5.200): Verified comes between the head and the gate card

From this version the home page's order is the head, 01 Verified (ADR-142, the addendum on Verified), the gate card, the live readings, then 02 Start here to 09 Who and why, and the close under 10. Before it, Start here was 01 and the close was 09. Steve asked for it first on both pages because most screening calls start by asking who he is. The head's hello photo stays: it is the greeting, and the seal is the proof. Verified's way on lands on the gate card, which says how he works. Both take the review route's scroll margin when they are landed on.

### Files

- [`src/components/landing/Landing/Landing.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/Landing/Landing.tsx) - the home page
- [`src/lib/landingMoves.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/landingMoves.ts) - the section numbers, 01 to 10

## Addendum, 2026-12-01 (1.0.5.230): the four moves are four pills on one line

From this version the head's four moves are four pills on one line whose left and right edges are the proof tiles' edges and whose bottom is the side column's bottom, the newest post card taking the extra height; two by two under the tiles from 640 to 1279, one under the other on a phone. The auction move is a pill reading "Browse the live auction" (`MOVES.inventory`), no longer the text link "or browse the live auction". Steve, 1 December: "square this up... four buttons... a clean line". Held by `landingMoves.test.ts`, `render.test.ts` and `home-look.spec.ts` (the row's edges on the tiles' at every width, the side's bottom on the row's from 1280, four tops on one line at 1440).

## Addendum, 2026-12-02 (1.0.5.251): the posts and the voices, squared up

From this version, from 1280 up, 05 Latest posts and 06 What colleagues say are one grid of four rows: the two heads share the first, and post N and voice N share each of the next three, every card its row's height with its foot on the card's bottom line, so both columns end on one line. Each column takes the rows as a subgrid; the posts' card list gives its three cards to it, and the posts' band is no container there, because a container's layout containment would make the subgrid a grid of its own. What stopped being true: the "Read all N named recommendations" link under the three voices. The way to every recommendation now reads "All N recommendations" (`readAllLine`) and sits in the 06 head on the line "All posts" is on in the 05 head, in the same size, weight and colour. Under 1280 the two still stack, as before, with the link in the 06 head. The rules sit on the home page's own grid (`Landing.module.css`), so a short card, a voice and a section head look as they did on the review route and the blog. Held by `landingMoves.test.ts` (the words) and `home-look.spec.ts` (at 1280 and 1440 each row's top and bottom within 1 px, the columns' bottoms within 1 px, the two links' words within 2 px of one line; at 390 the two stacked with every card shown).

## Addendum, 2026-12-02 (1.0.5.255): four voices beside the three posts

From this version What colleagues say names four voices, Cliff True, Sanders Crosby, Drew Dell and Anthony Fortner (`VOICES.home`), none of them in the head. What stopped being true: post N and voice N sharing a row. From 1280 up the head row and the three posts' rows stay as the addendum above draws them; the four voices are one list (`landing-voices-list`) spanning the posts' three rows, split into four rows of one height with the posts' gap, so the first voice's top is the first post's, the last voice's bottom the last post's, and both columns still end on one line. The posts set the height: with the posts the live page carries, the four stand at their own height with room over, so the posts are as tall as they were beside three (199 px each on the live page that day). Only posts shorter than the four could be would grow the rows, to the voices' height, so no quote is cut or drawn over the next. Under 1280 the four stack under the posts, as before. Steve, 2 December: four voices "in the same height", the section kept square. Held by `voices.test.ts` (the list) and `home-look.spec.ts` (at 1280 and 1440, with posts shaped as the live ones: each post's height and the posts' column within 2 px of the reading with three voices, the first voice's top and the last voice's bottom on the posts' within 1 px, the three gaps equal within 1 px, every quote whole and every signature in its tile; at 390 the stack with all seven cards shown).

## Addendum, 2026-12-23 (1.0.5.399): the newest post card no longer takes the extra height

What stopped being true: the 1.0.5.230 addendum's "the newest post card taking the extra height". From this version, from 1280 up, the side's spare height goes to the lead quote and the voice under it, which fill it with the rest of each colleague's own recommendation (ADR: Square on a desk, the addendum of this version), and the newest post card is as tall as its words, 219 px against 398 on the live page that day. It takes the height again only when neither card has more to say. The side's bottom is still the tiles' bottom. What holds it: `tests/e2e/side-fill.spec.ts`.

## Addendum, 2026-12-29 (1.0.5.429): the factory strip in the moves

From this version the moves hold one more thing, the home strip of ADR: The software factory is a page of its own: one line on the dark live panel, "AI built my software factory", that opens the factory page. On a desk it is the row's full width under the four pills, and the strip is slimmed so the whole head still ends on the 1440 by 900 screen and the newest post on the 1568 by 900 one. On a phone it stands first in the row, over Check my work, as the approved design draws it. What stopped being true: that at 390 by 844 the first proof tile starts on the first screen. It now starts within the strip's height of it (about 40 px below), and Check my work starts by 800. What holds it: `home-look.spec.ts` (the moves' two rows measured from the primary, the tile within the strip's height of the first screen, the primary by 800), `factory.spec.ts` (the strip under Check my work at a desk and over it on a phone).
