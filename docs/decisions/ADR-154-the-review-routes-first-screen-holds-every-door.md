# ADR: The review route's first screen holds every door

Status: accepted, 2026-12-07, at 1.0.5.298. Steve's words, 5 December 2026, 17:19 and 17:25 CST: "all of our links we send should be frictionless ... without removing content so that way I become a easy yes", then "No pdf attached that is the right amount of friction" and "I am okay with no extra links, but the other pages should be obvious once they land they shouldn't have to dig for those links".

## Reading list

Read on 7 December 2026.

1. [ADR: The review route gives a reason before it asks](https://theyard.stevenstout.biz/?doc=adr-the-review-route-gives-a-reason-before-it-asks): the first screen this record adds doors to, and the 15 November count behind it.
2. [ADR: The sales pages set the site's look](https://theyard.stevenstout.biz/?doc=adr-the-sales-pages-set-the-sites-look): the pills, the glass card and the 640 px step every rule below reuses.

## In plain words

Every message Steve sends now carries one link, to this page. So this page's first screen has to open every other one: the gold Resume (PDF) button, and under it, in the card that says which roles he is open to, five doors with an icon each: Recommendations, About Steven, GitHub, LinkedIn and the blog. On a phone all six fit on the first screen; nobody has to scroll or open the menu to find them.

## Context

- **Measured.** In the week to 15 November, 32 people opened the page through a tagged link and none went past its first stop. A reader who leaves from the first screen leaves from what it shows.
- **The messages carried the doors before.** A reply carried seven links under the signature, and the cold note six beside its Site line. Moving to one link takes those doors out of the message, so the page has to hold them.
- **The roles card already held three pills** (LinkedIn, GitHub, About Steven) beside its sentence. Recommendations and the blog were one scroll and one menu away.

## Decision

1. **Five doors in the roles card**, in this order: Recommendations, About Steven, GitHub, LinkedIn, Blog, each an icon and its name, each reporting the action it already reported, so the visitor's code travels with the press as before. The sentence over them is unchanged.
2. **The gold Resume (PDF) is door one** and stays where it was, in the first moves.
3. **On a phone** the card comes straight after the first moves, above the proof tiles; See the work spans its row and Resume and Book share the next; the doors sit two over three. All six are inside a 390 by 844 screen, and inside 1440 by 900 at a desk.
4. **The choice not made:** a panel of six cards, one per page. It pushed the three buttons below a phone's first screen, which is the thing the 15 November count says not to do.

## Consequences

- What stops being true: that the roles card holds three pills and comes last in the first screen's column on a phone. What holds it: ReviewVerdict.test.ts (the five doors, their order, addresses, icons and actions) and review.spec.ts (all six doors inside the first screen at 390 by 844 and 1440 by 900, each press reporting).
- About's own roles row and the ?for=ai first screen keep their three pills until a mock is drawn for them.

## Where it sits

The page only: one list in `src/lib/reviewVerdict.ts`, the markup and its icons beside the first screen's component, and the card's rules in its own sheet, which override the roles row sales.css shares with About without changing it. No ring of the API is touched, nothing is stored, and nothing new runs in Azure.

## Files

- [`src/lib/reviewVerdict.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/reviewVerdict.ts): the five doors, their addresses and actions.
- [`src/components/review/ReviewVerdict/ReviewVerdict.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewVerdict/ReviewVerdict.tsx): the doors in the roles card.
- [`src/components/review/ReviewVerdict/DoorIcon.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewVerdict/DoorIcon.tsx): their icons.
- [`src/components/review/ReviewVerdict/ReviewVerdict.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewVerdict/ReviewVerdict.module.css): the card's row and the phone's layout.
- [`tests/e2e/review.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/review.spec.ts): the first screen at both sizes.

## Addendum, 2026-12-22 (1.0.5.388): the phone's order from 640 px

Decision 3's order, the first moves, then the roles card, then the proof tiles, was the phone's alone; at a desk the tiles stood over the moves. From this version it is the order from 640 px up too, and it is the document's own order, so a keyboard meets the moves first (ADR: One layout on every page, decision 1). At 1280 by 800, a laptop's window, See the work had ended at 805 px, under the fold; it now ends inside it with the five doors. What stopped being true: that the tiles come first at a desk. What holds it: `ReviewVerdict.test.ts` (the order in the document) and `review.spec.ts`, which now reads the first screen at 1280 by 800 beside 1440 by 900 and 390 by 844.
