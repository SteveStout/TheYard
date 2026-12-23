# ADR: The stack has a page of its own

Status: accepted, 2026-11-19, at 1.0.5.121. The Tech stack table leaves the home page for a page of its own, `/?view=stack`; the home page keeps the table's header band and its four chips with one link to it.

## Reading list

1. [ADR: The landing page and the site map](https://theyard.stevenstout.biz/?doc=adr-landing-page): the home page's order, whose addendum of the same day this record serves.
2. [ADR: A hook on every page](https://theyard.stevenstout.biz/?doc=adr-a-hook-on-every-page): the first box the stack page opens with.

## In plain words

The home page carried every row of the stack, what the site runs on, where, at which version and the file that proves it. It is the most checkable table on the site and the longest thing on the home page: on a phone it was most of the scroll between the first screen and the way out. A hiring manager who wants it can open it; one who does not should not have to scroll past it.

## Decision

1. **A view of its own.** `/?view=stack` draws a hook whose one line is the site map's own line for the page ("What it runs on, with the file that proves each line."), the whole Tech stack panel as the home page drew it, and Where next. It is a view like the recommendations page: a `stack` section in the site map's union (`src/lib/siteMapTypes.ts`), one entry under "How it is built" after "Built with AI", and a `MENUS.stack` section whose one link is the page, so the sidebar, the home page's tiles and the address bar read one list (ADR-082).
2. **The home page keeps the header.** Under "Tech stack" the home page draws the gate's three figures, then `TechStackSummary`: the band, its four chips and "The whole stack, with the file that proves each line". No element of the table is in the home page's markup.
3. **The table is unchanged.** It is still generated from the repository (`src/lib/techStack.ts`), and still fails CI when it drifts.

## Consequences

- The home page is about half as tall (ADR-082, the addendum on the home page's order).
- What stops being true: that the home page shows every row of the stack.
- What holds it: `siteMap.test.ts` (the entry and its place), `render.test.ts` (no table in the home page's first load, the link to the page) and `landing.spec.ts` (the summary on home, the whole table at `/?view=stack`, every row with a version and a link to its file).

## Where it sits

The page is a view of the React app, beside the recommendations page: its flag in the address bar's hook (`src/app/hooks/useAddressBar.ts`) and the first address (`src/app/firstAddress.ts`), its component in the landing's own folder, where the table already lived. Nothing on the server changed: the table is the build's.


## Addendum, 2026-11-30 (1.0.5.213): the On AWS column, a mapping and never a claim

**What changed.** The table gains a sixth column, "On AWS", between "Where it runs" and "Version". Every row names its AWS twin: portable code says "Same" or "Same code", an Azure service names the AWS service that would take its place, and a row whose AWS side names a service or a change carries a gold "AWS" pill (14 of 26 rows). The band's line becomes "What we use, where it runs, its AWS twin, the version as built, and the file that proves it." and a gold line under it reads "Cloud patterns, not one vendor: every Azure piece in this stack has a named AWS twin. Mapped, not yet run on AWS."

**Why.** The owner's positioning is cloud patterns, not one vendor: the same onion, the same ports and the same pipeline carry over to AWS, and the table is the most checkable place on the site to show it, row by row, beside the Azure piece that actually runs.

**The honesty line, and what holds it.** Nothing here ran on AWS, and the page says so three ways: the band's "Mapped, not yet run on AWS.", an "On AWS, mapped" label in every AWS cell on a phone (where the header is hidden and the band has scrolled away), and a sentence in the foot. `techStack.test.ts` fails when a twin says a piece runs, ran or was deployed on AWS, says "AWS experience", or names App Runner, and when any row has no twin; every Data and Azure row must carry the pill.

**Where the map lives.** On each row of `src/lib/stackLayers.json`, as `aws: { text, pill }`, beside the row it maps, so a renamed row keeps its twin and a new row without one fails the test. `deriveStack` copies it into `src/generated/stack.json`, so the drift check that already guards the table guards the twins too. No new data file. The eyebrow "Read from the build, never typed by hand" stays true because the foot now says the On AWS column is the one column written by hand, and that a test fails CI when a row has none. An AWS cell has no version and no proof link: it is a mapping, not something built.

**Two twins worth the words.** App Runner is left out: AWS closed it to new customers on 2026-04-30, so a move today could not pick it, and ECS Fargate is named for both containers instead. Cosmos DB's twin is "DynamoDB, a new adapter behind the same port": TheYard reads Cosmos through its NoSQL SDK, so DynamoDB is new code in the Infrastructure ring, not the same code, and the port in Application is what keeps the rest of the onion unchanged.

**The home page changes with it.** The band is shared with the home page's summary, so the new line and the gold note show there too; the home page still carries no element of the table (Decision 2 holds).

**What holds it.** `techStack.test.ts` (a twin on every row, the pill on every Data and Azure row, no claim that AWS was run), `landing.spec.ts` (the On AWS header at 1440, one AWS cell per version, the note on both pages, the phone label at 390 with no sideways scroll) and `axe.spec.ts`, which now scans `/?view=stack` at WCAG 2.1 AA so the pill's dark ink on the gold button face is gated. The column's look is its own sheet, `TechStackAws.module.css`, beside the panel's.

## Files

- [`src/components/landing/StackPage/StackPage.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/StackPage/StackPage.tsx) - the page: the hook, the whole table and Where next
- [`src/components/landing/TechStack/TechStack.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/TechStack/TechStack.tsx) - the panel whole, and `TechStackSummary`, its header and the way to the page
- [`src/lib/siteMapEntries.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/siteMapEntries.ts) and [`src/library/sections.ts`](https://github.com/SteveStout/TheYard/blob/main/src/library/sections.ts) - the entry and its one link
- [`src/app/hooks/useAddressBar.ts`](https://github.com/SteveStout/TheYard/blob/main/src/app/hooks/useAddressBar.ts) and [`src/app/firstAddress.ts`](https://github.com/SteveStout/TheYard/blob/main/src/app/firstAddress.ts) - `?view=stack` opened and kept in the address bar
- [`src/lib/stackLayers.json`](https://github.com/SteveStout/TheYard/blob/main/src/lib/stackLayers.json) - each row's AWS twin, the one field written by hand, beside the row it maps
- [`src/components/landing/TechStack/TechStackAws.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/TechStack/TechStackAws.module.css) - the On AWS column's look: the pill, the muted twin, the gold note and the phone label

## Addendum, 2026-12-22 (1.0.5.389): the shared page head, a numbered section and the close

What stopped being true: that the page opens on a glass hook with a 28 px title and ends on Where next with no close. It now opens with the page head every landing page draws (ADR: One layout on every page): the eyebrow "Steven Stout / How it is built / Tech stack" and the 40 px title on its gold rule, the main column's 810 px; the title is still the hook's own line, word for word, and the head still carries the hook's `data-testid` and `data-hook="stack"` (ADR-132). The table opens with the shared section head, 01 Tech stack, and the page's one close follows it, numbered 02, its Talk about a role opening the booking sheet; Where next stays under it for now. What holds it: `layout.spec.ts` (the eyebrow, the 40 px title 810 px wide, the hook, 01 then the close 02) and `landing.spec.ts`.

## Addendum, 2026-12-22 (1.0.5.392): Keep going in place of Where next

What stopped being true: that the page ends on its close and Where next. After 01 Tech stack stands 02 Keep going (ADR: One layout on every page, decision 6), three doors: Check my work, About Steven and Blog, then the close as 03; Where next is no longer drawn here. What holds it: `layout.spec.ts` (01, 02 and 03 in order, the row between the table and the close) and `next.spec.ts` (no Where next, and a visit's code carried through the row's Blog door).
