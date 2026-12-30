# ADR: Square on a desk

Status: accepted, 2026-12-08, at 1.0.5.303. Steve's words, 8 December 2026, on a blog post at 07:56 CST: "this looks off"; at 08:02, of the post's cover on a phone: "you dn't need that on mobile"; at 08:04: "when ever possible we want to keep things square on desktop, do we have a ADR for that?"; at 08:08: "we want a a whole site rule"; at 08:51, on a scan of every page: "3, 5, 7, 8 are false as they're lists"; and at 08:51 and 08:52, on the blog list: "I'd love to use the full width when possible", "so compress then go full".

## Reading list

Read on 8 December 2026.

1. [ADR: The sales pages set the site's look](https://theyard.stevenstout.biz/?doc=adr-the-sales-pages-set-the-sites-look): the shared page head, its main column and its 344 px side, which this record squares.
2. [ADR: Every LinkedIn post is also a blog post](https://theyard.stevenstout.biz/?doc=adr-every-linkedin-post-is-also-a-blog-post): the blog list and the post page this record changes first.
3. [ADR: A hook on every page](https://theyard.stevenstout.biz/?doc=adr-a-hook-on-every-page): a post's first screen on a phone, which loses its cover here.

## In plain words

At a desk, from 1280 px wide, the top of every page is square: the main column and the cards beside it end on one line, the shorter one growing to meet the other. Once the side's cards end, the page goes full width when it can, and no single card leaves a hole beside it. A list, a long article, a menu that follows the reader and a card that grows with live data are left to their own length.

## Context

- **Measured on the live pages that morning.** A post's cover was 360 px wide in an 810 px column, with 450 px of bare ground beside it; All posts sat 0 px under it, because one rule of the page's sheet beat the spacing rule meant for it; the 320 px file was drawn at 342; the cover did nothing when pressed. The blog list's side ended at 737 px and its posts ran on to 3,269 px beside bare ground. About's photo ended at 515 px and the column beside it at 539.
- **One rule, not a fix a page.** Steve asked for a whole site rule, then ruled on the scan of every page: the home tiles, the Admin tiles, the inventory and the document tiles are lists, and a list may end on a short row.

## Decision

1. **The rule, from 1280 px up, on every page.** The top of a page is square: the main column and the side cards beside it end on one line, and the shorter one grows. Once the side cards end, the page goes full width when it can. No single card leaves a hole beside it.
2. **Exempt, by his ruling.** A list (tiles, swatches, cars, posts) may end on a short row, because a list's length is its content. A long article keeps its reading width, because a line as wide as the page is hard to read. A menu or panel that follows the reader may be shorter than what is beside it, because it moves. A card whose height follows live data may differ, because squaring it would mean measuring it after every read.
3. **The shared page head carries it.** `PageHead` gains one optional part, `full`, drawn after the body: from 1280 its areas are the head and the body beside the side, then the full part across both, 48 px down; the body and the side stretch to one line and the side's last card takes the spare height. Under 1280 the full part comes after the body and before the side, so a phone still reads the posts before the side cards. No script measures anything.
4. **The blog list.** The filters stay beside the side and take its height; the posts move into the full part, one card across the page. The keywords stand open from 1280 and folded under it until the reader presses the pill; the first paint is the stylesheet's, since the server does not know the width, and after a press the reader's choice wins at every width. Most read this week keeps room for three two-line rows before its read answers, so the full part never moves.
5. **A post.** One glass panel the main column's width: the cover at 320 px on the left, a button that opens the slides, and "In this post" on the right, the post's own sections read from its body, References left out, eight and "and n more in the post" when there are more than nine; a post with fewer than three lists "In the slides" instead. View the n slides and All posts sit on its bottom line. A section's row scrolls to its heading and gives it the focus; the address does not change. The full post keeps its reading width. On a phone there is no panel and the cover is never fetched: the title, the line and All posts the row's width, then the post.
6. **About.** The photo's card grows to the left column's end and the photo fills it, cropped a little at the sides and never stretched; a photo taller than the column keeps its own shape.
7. **What does not change.** The home page and the review route pass no full part and measure as they did, already square. The home tiles, the Admin tab, the inventory, the document tiles, the recommendations and a vehicle's page are lists or follow live data. ADR-013's rule on a lone home tile stays the home page's own.

## Consequences

- What stops being true: that a page's side and main column end where their content does, that the blog's posts run beside the side's empty ground, that a post's cover sits alone under its line, and that a post's phone screen shows its cover.
- What holds it: `tests/e2e/square.spec.ts` at 1280, 1440 and 1920 (home, the review route, About, the blog list, and posts with a one-line title, a three-line title and no sections, each ending its two columns within 2 px read from the page head itself; the panel on the title's edges; the list's full part on the page's edges; nothing scrolling sideways; a row reaching its heading and a slide), `StyleRulesTests` (the page head's sheet keeps the rule), `SquareOnADeskTests` (every component that draws the page head has its page opened by the browser check), `postSections.test.ts` (0, 2, 7 and 17 headings, an entity, References), and `hooks.spec.ts` (a post on a phone: the title, the line and All posts on the first screen, no cover).
- A new page drawn through `PageHead` fails `SquareOnADeskTests` until its address is in the browser check.

## Where it sits

The presentation only: the page head's grid in its own sheet, the section reader in `src/lib` with no React, so the server draws the same list, and the panel in a component of its own. No ring of the API is touched, nothing is stored, and nothing new runs in Azure.

## Files

- [`src/components/shared/PageHead/PageHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/PageHead/PageHead.tsx) and [`PageHead.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/PageHead/PageHead.module.css): the full part and the square top.
- [`src/components/blog/PostPanel/PostPanel.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/PostPanel/PostPanel.tsx): a post's panel.
- [`src/lib/postSections.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/postSections.ts): what the panel lists.
- [`src/components/blog/BlogPage/BlogPage.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogPage/BlogPage.tsx), [`BlogFilters.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogFilters/BlogFilters.tsx) and [`BlogSide.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogSide/BlogSide.tsx): the blog's full part, its keywords and its side.
- [`src/components/about/AboutPage/AboutPage.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/about/AboutPage/AboutPage.module.css): About's photo.
- [`tests/e2e/square.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/square.spec.ts) [`api/TheYard.Tests/SquareOnADeskTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/SquareOnADeskTests.cs) and [`api/TheYard.Tests/StyleRulesTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/StyleRulesTests.cs): what holds it.

## Addendum, 2026-12-18 (1.0.5.369): a post runs the page's full width

Steve, 18 December 2026 from 08:52 CST, sent a screenshot of the live post "AI made the learning curve shorter" with an arrow at the bare ground to the right of "01 The full post", and asked what the space should hold, answered: "it should fill the whole width due to ADR and site rules". He chose this over a side column and over centring the card.

What stopped being true: decision 2's exemption for a long article, as the blog post used it, and decision 5's "The full post keeps its reading width". A post's full part, "01 The full post" with its heading row, the post card, its slides and its references, now runs the page's full width under both columns as the blog list's posts do, so decision 1 holds for a post too: once the side cards end, nothing leaves a hole beside it. Measured on the live post before the change, the full part was 810 of the 1186 px content area at 1568 and 792 of 1168 at 1280, with 376 px of bare ground to its right; after it, the full part is the content area's width at both. The panel ("In this post" beside the cover) stays in the main column beside the side cards, the pair spanning the page as the square top always did. Under 1280 nothing changes: one column, as before.

No inner clamp brings a narrow measure back: Steve asked for the whole width, and a paragraph at 1568 runs about 165 characters a line, against 111 before. The page head's `fullClass`, which only the post used to carry the cap, is gone with it.

What holds it: `blog.spec.ts` at 1568 and 1280 (the full part, its heading row, the post card, the slide strip and Related by topic end at the content area's right edge within the card's padding and are at least 98 per cent of its width; "In this post" stands beside the side, which ends on the right edge) and at 1024 and 390 (one column, the post card spanning it, nothing scrolling sideways); `square.spec.ts` (a post's full part on the blog page's edges at 1280, 1440 and 1920); and `StyleRulesTests` (the blog page's sheet caps nothing but its own box at the landing width, and the page head's full part caps nothing).

```live path=tests/e2e/blog.spec.ts region=blog-post-width
```

### Files

- [`src/components/blog/BlogPage/BlogPage.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogPage/BlogPage.module.css) and [`BlogPage.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogPage/BlogPage.tsx) - the reading width taken off a post's full part
- [`src/components/shared/PageHead/PageHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/PageHead/PageHead.tsx) - the full part with no class of the page's own
- [`tests/e2e/blog.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/blog.spec.ts), [`tests/e2e/square.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/square.spec.ts) and [`api/TheYard.Tests/StyleRulesTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/StyleRulesTests.cs) - what holds it

## Addendum, 2026-12-23 (1.0.5.399): the side's spare height, filled with the recommendations' own words

Steve, 23 December 2026 at 13:37 CST, circled the empty ground in the first screen's side cards on home and the review route: "any way to fix this space?", then, of the picture that filled it, at 14:11: "That looks much better get that coding and make sure ADRs cover this fix".

What stopped being true: decision 3's "the side's last card takes the spare height", as home and the review route drew it. Both pages square their head through their own sheets (decision 7), and there the spare height went to one card that had nothing more to show: on home the newest post, 180 px open between its summary and "Read the post" at every desk width, because the side is 344 px wide from 1280 to 2560; on the review route the lead quote and the voice under it in equal shares, 101 px open in each (111 at 1280).

From this version, from 1280 up, the two quote cards in the head's side take the spare height on both pages, the lead quote and the voice under it, and fill it with the rest of each colleague's own recommendation, the words around the pull. The two share the height by how much each has left to say: each card carries the length of its rest as `--side-fill`, and the sheet gives it that share. The rest is found by `restOf` in `src/lib/voices.ts`: the paragraphs joined by one space with the pull taken off, only when the pull opens or ends that text, so what is added is one unbroken run of the writer's words, in quotation marks as the pull is, never reworded or shortened; a pull in the middle, or no rest, adds nothing. Only the stylesheet cuts what is shown: the words sit in a box with no height of its own (`sales.css`, `op-side-fill`), so they never make a card, the side or the page taller, and the box is cut to a whole number of lines with the last one fading to the right, so no line of letters is ever cut through. CSS only, as decision 3 ends: no script measures anything. Under 1280, or in a browser without `round()`, `cqh` and `lh`, the added words are not drawn and the page is the one before this version. Home's newest post keeps a share of one, so beside the two cards it is as tall as its own words; with no rest to draw (the recommendations answer out, or no card with more to say) it takes the height again and the columns still end on one line. On the review route a card with no rest keeps a share of one, so with neither the two share equally as before.

Why fill rather than shrink: cards as tall as their words would leave a band of bare ground under the shorter column, which decision 3 removed on purpose. Why the recommendations and not the post's opening: the whole recommendation is already in the page's one `/api/recommendations` answer, so nothing on the server changes and no request is added; of the newest six posts, three name another person in their first paragraph and the newest repeats its own summary; and a named colleague's specifics are what a reader skims a first screen for. Nobody's words are new on the site: both recommendations stand whole on the recommendations page.

Measured on the mockup with production's data, menu closed: home at 1280 to 1920 shows five of the lead quote's six added lines, cut with the fade, and two of the voice's three, and the newest post is 219 px tall (398 before); the review route at 1440 to 1920 shows both recommendations whole. The side still ends on the proof tiles' bottom line and the page's height does not move at any width. With the menu opened by hand on a window from 1280 to 1439 px the body is squeezed and some room stays open in each card; that squeeze is its own problem and is not changed here.

What holds it: `tests/e2e/side-fill.spec.ts` (on both pages at 1280, 1440, 1568 and 1920 the added text's box is a whole number of lines, a run cut short leaves under one line plus the card's gap before the next part, and the side ends within 1 px of the tiles; at 390, 768 and 1024 and the four desk widths taking the added words out of the page moves its height by 0 px, under 1280 they are not drawn, and nothing scrolls sideways) and `voices.test.ts` (`restOf` for a pull at the start, at the end, in the middle and not found, and for the head's two names the pull and the rest together are the whole text, character for character).

```live path=tests/e2e/side-fill.spec.ts region=side-fill
```

### Files

- [`src/lib/voices.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/voices.ts) - `restOf`, the rest of a recommendation beside its pull
- [`src/components/review/ReviewLeadQuote/ReviewLeadQuote.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewLeadQuote/ReviewLeadQuote.tsx) and [`src/components/shared/Voice/Voice.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/Voice/Voice.tsx) - the added words, drawn only in the head's side (`sideFill`)
- [`src/styles/sales.css`](https://github.com/SteveStout/TheYard/blob/main/src/styles/sales.css) - `op-side-fill`, the box and its whole lines
- [`src/components/landing/Landing/Landing.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/Landing/Landing.module.css) and [`src/components/review/ReviewVerdict/ReviewVerdict.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewVerdict/ReviewVerdict.module.css) - each page's share of the spare height
- [`tests/e2e/side-fill.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/side-fill.spec.ts) and [`src/lib/voices.test.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/voices.test.ts) - what holds it

## Addendum, 2026-12-24 (1.0.5.404): the blog's Every post is a grid

Steve, 23 December 2026 at 18:07 CST, of the mockup that draws the blog's Every post as a grid of cards whose slides move: "this looks great code!"

What stopped being true: decision 4's "the posts move into the full part, one card across the page". From this version the posts after the latest are a grid in the full part, laid out by the width of the box they are in, as the Inventory grid is: one card across under 560 px, two from 560, three from 860, 20 px apart (`--space-5`), so a 1024 window draws three across in both. Each card is the post's whole slide across its top at the slide's own shape (1600 to 2002), a progress line, the title, the summary in two lines, and the date, reading time, slide count, reads from 100 up and Read the post on the card's bottom line. A grid card draws no tags: the filter bar and the latest post keep them. While a search is on the summary is whole, the search's words are marked in the title and the summary, and the line saying what matched stays under it. A post with no cover is a card of words alone.

Decision 2's exemption holds: a list may end on a short row, so a filter that leaves two posts in Every post leaves one card with two open columns beside it. The grid still runs the full part's edges, so the Latest post section and the grid share their left and right lines at every width. The latest post, the related posts under a post and the home page's band keep the short card (`BlogMini`) as it was.

What holds it: `blog-grid.spec.ts` (three across at 1440 and 1024, two at 768, one at 390, each picture 1600 to 2002, no tags, a search keeping what matched and the whole summary, two lines without one), `square.spec.ts` (the full part's edges), `blog-filters.spec.ts` (the cards counted by their `blog-mini` hook) and `axe.spec.ts` (the grid at 1440 and 390).

```live path=tests/e2e/blog-grid.spec.ts region=blog-grid
```

### Files

- [`src/components/blog/BlogEveryPost/BlogEveryPost.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogEveryPost/BlogEveryPost.tsx) and [`BlogEveryPost.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogEveryPost/BlogEveryPost.module.css) - the section, its button and the grid's two container steps
- [`src/components/blog/BlogSlideCard/BlogSlideCard.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogSlideCard/BlogSlideCard.tsx) and [`BlogSlideCard.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogSlideCard/BlogSlideCard.module.css) - one card
- [`tests/e2e/blog-grid.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/blog-grid.spec.ts) - what holds it

## Addendum, 2026-12-29 (1.0.5.420): the keywords fold at every width, and the filter box's count sits on its bottom line

What stopped being true: decision 4's "The keywords stand open from 1280 and folded under it until the reader presses the pill", the same rule ADR-142's addendum of 2026-12-08 set, and its "Most read this week keeps room for three two-line rows". On Steve's ask of 28 December 2026, "Shrink the desktop filter box. Fold the keywords closed so the latest post shows sooner".

From this version the keywords stand folded at every width: the row is drawn with the `hidden` attribute until the reader presses "More keywords (n)", or open from the first draw when the address presses one of them, and it opens when a keyword is chosen from a post's tags. The row stays in the page, so a crawler still reads every link. The width rule and its stylesheet class are gone, and `BlogFilters` no longer asks the width. At 1280 to 1920 the filter box is 324 px tall where it was 479, and the latest post's head is about 155 px higher.

The square stands: from 1280 the body and the side still end on one line, and the filter box is still the body's stretched card. The side now holds the author card over Start here (ADR: Every LinkedIn post is also a blog post, the addendum on the five blog changes), which keeps no room and, on a post, takes the side's spare height with its three picks sharing it. What the stretch adds to the filter box, about 48 px, stands between the controls and the count: from 1280 the count line takes `margin-top: auto`, so it sits on the box's bottom line, as a grid card's foot does, and no empty band is left under the last line. Opening the keywords at a desk grows the box by the reader's own press, and the side's last card takes the difference.

What holds it: `BlogFilters.test.ts` (folded and hidden with no keyword, every chip still in the markup; open with one), `square.spec.ts` (folded at 1280, 1440 and 1920 and opened by a press, the count within 20 px of the box's bottom, the two columns on one line on the list and on all three posts) and `blog-filters.spec.ts` (`showKeywords` opens a folded row).

## Addendum, 2026-12-30 (1.0.5.437): the stretch is shared between the rows, in the filter box and in a post's panel

What stopped being true: the addendum of 2026-12-29's "What the stretch adds to the filter box, about 48 px, stands between the controls and the count: from 1280 the count line takes `margin-top: auto`". Measured at 1440 to 1920 it stood as one 61 px hole over the count, under rows 12 px apart. And decision 5's "In this post" rows, one line each at the top of the panel's right column, left 168 px of bare glass over View the n slides when a post listed five, since the panel takes the side's height from 1280.

From this version the count still sits on the filter box's bottom line, but what the stretch adds is shared between the rows: from 1280 the box spreads its rows (`justify-content: space-between`), so the search row, the topics, More keywords and the count stand the same distance apart and no one hole opens over the count. A post's "In this post" rows, or "In the slides", share the column's height the same way, each row's words in the middle of its share with its rule above it, and the pills stand 16 px under the last row, the panel's own padding. A row still holds one line, ending in an ellipsis; only the room between the rules grows. Under 1280 neither box is stretched, so both read as before.

What holds it: `square.spec.ts` (at 1280, 1440 and 1920 the filter box's gaps within 2 px of each other, and a post's panel with four rows reaching its pills within 17 px, the rows within 2 px of one height), beside its checks of the count on the box's bottom line and the two columns on one line.

## Addendum, 2026-12-30 (1.0.5.439): a readable post, its slides beside the text

Steve, 30 December 2026, of the mockup that draws the post "AI is no magic bullet" with its text in a column on a soft white backing and its slides in a panel beside it: he wants lines a reader can follow without the bare gap the old reading width left.

What stopped being true: the addendum of 2026-12-18's "No inner clamp brings a narrow measure back" and its "a paragraph at 1568 runs about 165 characters a line". Before this version a line of the live post ran about 175 characters at a desk.

The card still fills the width: a post's full part, its heading row and the post card end on the content area's edges as that addendum set, and nothing caps the card. What changes is inside it. From 1280, when the body is drawn in full and the post has slides, the text and the slides stand in a grid (`--measure-read`, 600 px, then the rest): the text column, its body and "see more", is at most 600 px, about 68 characters a line, and the slides take the space beside it as a panel of their own, their thumbnails a grid (`repeat(auto-fill, minmax(200px, 1fr))`) that never scrolls sideways, each drawn up to 262 px wide so the browser asks for a cut that sharp. At every width the text stands on a soft white backing (white at 50 per cent, a 12 px corner, 18 px by 22 px inside) at 16 px with a 1.65 line, in `--color-text-read`, 14.40 on white. Under 1280, on the list's clamped card ("...see more") and on a post with no slides, the text spans the card and the slides stay a strip under it, as before. The author row, the tags, the reads line, the actions, "In this post" and the panel at the top are as they were. The slides are their own component now (`PostSlides`), since the card and its sheet were at the 300-line line.

What holds it: `blog.spec.ts` (at 1568 and 1280 the card, the text and slides together and Related by topic on the content area's edges, the text column at most 600 px with the slides beside it ending at the card's padding and no sideways strip; at 1024 and 390 the text spanning the card with the slides under it; at 1568 a post with no slides and the list's clamped card one column, the text on its backing), `square.spec.ts` (at 1280, 1440 and 1920 the card on the blog page's edges, the text 600 px from the card's edge and the slides beside it on the text's line), `StyleRulesTests` (from 1280 the card's grid holds its first column to `--measure-read`, 600 px, the card itself caps nothing, and the slides beside it are a grid that does not scroll) and `BlogPostCard.test.ts` (the wide cut asked for only when the slides stand beside the text).

### Files

- [`src/components/blog/BlogPostCard/BlogPostCard.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogPostCard/BlogPostCard.tsx) and [`BlogPostCard.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/BlogPostCard/BlogPostCard.module.css) - the text column on its backing and the grid beside the slides
- [`src/components/blog/PostSlides/PostSlides.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/PostSlides/PostSlides.tsx) and [`PostSlides.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/blog/PostSlides/PostSlides.module.css) - the slides, a strip or the panel beside the text
- [`src/styles/sizes.css`](https://github.com/SteveStout/TheYard/blob/main/src/styles/sizes.css), [`typography.css`](https://github.com/SteveStout/TheYard/blob/main/src/styles/typography.css) and [`colors.css`](https://github.com/SteveStout/TheYard/blob/main/src/styles/colors.css) - `--measure-read`, `--radius-lg`, `--text-read` and `--color-text-read`
- [`tests/e2e/blog.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/blog.spec.ts), [`tests/e2e/square.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/square.spec.ts) and [`api/TheYard.Tests/StyleRulesTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/StyleRulesTests.cs) - what holds it
