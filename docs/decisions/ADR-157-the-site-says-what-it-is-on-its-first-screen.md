# ADR: The site says what it is on its first screen

Status: accepted, 2026-12-10, at 1.0.5.327. Steve's words, 10 December 2026, 08:26 to 09:56 CST, after a senior engineer read the home page as a car auction business: "make it much more obvious what this site is", "bullet points and square", "it's also a blog", "I want the about me on the verified section", "both of these pages are sharing modules, so lets make sure we're using react modules", and "make sure all numbers are updated in real time". The block lands in this version; Who I am in Verified, the booking move's new name and the page's own description land in the versions after it, one each.

## Reading list

Read on 10 December 2026.

1. [ADR: The sales pages set the site's look](https://theyard.stevenstout.biz/?doc=adr-the-sales-pages-set-the-sites-look): the shared page head both pages open with, and its Verified card, which this record gives a row.
2. [ADR: The review route's first screen holds every door](https://theyard.stevenstout.biz/?doc=adr-the-review-routes-first-screen-holds-every-door): the roles card's five doors, which is why the review route draws the lead alone, and the phone's first screen this record keeps.
3. [ADR: Square on a desk](https://theyard.stevenstout.biz/?doc=adr-square-on-a-desk): the side that ends on the moves' bottom line, where the newest post takes the height the block adds.

## In plain words

A reader could not tell a portfolio from a product: the first screen said "Inventory", "Sign in" and "100,000 vehicles", and nothing said the cars were not for sale. Now both sales pages say it in one sentence under the hello or the lede: "What this is: my portfolio. The Yard is a demo car auction I built and run on Azure to show how I work. The vehicles are sample data and nothing here is for sale." On the home page six doors sit under it, a square of three by two: the resume and recommendations, the blog, the code, the car auction demo, the Azure management demo and how it is built, each with one short line whose numbers are read live.

## Context

- **What the reader saw.** The live home page on 10 December led with the claim, the hello and three proof tiles; the words "portfolio", "demo" and "sample" were nowhere on its first screen.
- **The first design cost the next step.** Drawn at 277 px with long lines, the block pushed the four first moves off a 1440 by 900 screen. The Fable review's redraw measured 166 px on a desk and 241 px on a phone, with every move still on the first screen.
- **Typed counts go stale.** The first words carried "29 posts", "13 named recommendations" and "156 decision records". Each is already read somewhere on the page, so each is read here too.

## Decision

1. **One module, two pages.** The words live in `src/lib/whatThisIs.ts` with no React; `WhatThisIs` draws them; `PageHead` gains one slot, `framing`, drawn right after the lede or the greeting, so both pages place it by construction. Neither page holds a word of it.
2. **The home page draws the six doors; the review route draws the lead alone.** Its roles card under the moves already holds Recommendations, About Steven, GitHub, LinkedIn and the blog, and the doors there would say them twice.
3. **Every number is live.** The recommendations from the page's one recommendations answer, the posts from the blog list's total the page reads once, the records from the library the build carries, the vehicles from the review route's live lot, kept fifteen seconds and shared by every visitor. Before an answer lands the line reads without its number, never a 0, a dash or a gap.
4. **A square on a desk, labels on a phone.** Three columns from 1024 px, two below; under 640 px the lines under the labels are not drawn, because drawn they push the primary move past an 844 px screen, and the tile is a step tighter, so the review route's six doors stay on a 390 by 844 screen as its record asks.
5. **The newest post takes the height.** From 1280 px the home page's side ends on the moves' bottom line, so the newest post card draws its own summary, clamped at eight lines, and "Read the post" at its foot, from the same posts answer. A post with no summary draws its title and the door.
6. **Who I am joins Verified, after the running system**: "Staff .NET engineer, twelve years, seven of them remote.", the line on where he lives and what he does outside work, and one door, About Steven, that stays on the site. Both pages draw the card, so one row serves both.
7. **The booking move is named for what it does.** It opens an email that asks the visitor for a time, the role and three answers, so it reads "Talk about a role"; "Ask me 3 questions" said the opposite. The words stay written once in `reviewVerdict.ts`, and the About page's server-drawn close says the same. The fourth move reads "Open the auction demo".
8. **The page's own description says it too**: the static description, the link preview and the structured data in `index.html` call the site his portfolio with a demo car auction, which is what a crawler or an AI tool reads first.

## Consequences

- What stops being true: that the first screen leaves a reader to guess what the site is, that the newest post card on a desk is one line in a tall box, that 01 Verified holds only proof, and that the booking move is named for its 20 minutes.
- What holds it: `whatThisIs.test.ts` (the words, the six doors, no typed count, every count withheld in turn), `render.test.ts` (the server draws the lead and the six labels on home and the lead alone on the review route), `home-look.spec.ts`, `landing-shell.spec.ts` and `review.spec.ts` (the moves and the roles row on a 900 px first screen, the six doors on a phone's), and the design check spec beside the redraw, run against the live pages at 390, 1440, 1568 and 1920.
- The nav still reads Inventory, Sign in and Admin, and the phone's top bar still lacks "by Steven Stout". Both are left to a lane of their own.

## Where it sits

The presentation only: one words file in `src/lib`, one shared component, one slot in the page head and one small hook that reads the lot the review route already reads. No ring of the API is touched, nothing is stored, and nothing new runs in Azure.

## Files

- [`src/lib/whatThisIs.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/whatThisIs.ts): the lead, the six doors and the fill.
- [`src/components/shared/WhatThisIs/WhatThisIs.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/WhatThisIs/WhatThisIs.tsx) and [`WhatThisIs.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/WhatThisIs/WhatThisIs.module.css): the block.
- [`src/components/shared/PageHead/PageHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/PageHead/PageHead.tsx): the framing slot.
- [`src/components/landing/LandingHead/LandingHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/LandingHead/LandingHead.tsx) and [`src/hooks/useStoreTotal.ts`](https://github.com/SteveStout/TheYard/blob/main/src/hooks/useStoreTotal.ts): the home page's block and its counts.
- [`src/components/landing/NewestPost/NewestPost.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/NewestPost/NewestPost.tsx): the summary and the door.
- [`src/components/review/ReviewVerdict/ReviewVerdict.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewVerdict/ReviewVerdict.tsx): the lead alone.
- [`render/render.test.ts`](https://github.com/SteveStout/TheYard/blob/main/render/render.test.ts) and [`src/lib/whatThisIs.test.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/whatThisIs.test.ts): what holds it.

## Addendum, 2026-12-10 (1.0.5.328): the other three parts land together

The status line above said Who I am, the booking move's new name and the page's own description would land one version each. They land as one: the first of them alone changed 97 lines, and the gate's size floor (`scripts/pr_size.sh`, 100 lines) sends a version that small to ride with the lane's next one. Nothing in the decision changed. What holds the three: `verified.test.ts` (Who I am last in all four switch states, its door inside the site), `verified.spec.ts` (the row, its inside arrow and its press on both pages), `reviewVerdict.test.ts`, `landingMoves.test.ts` and `reviewBook.test.ts` (the label written once in `reviewVerdict.ts` and read by the first move, the sheet and the close's line), `AskCloseHtmlTests` (the About page's close says the same words), and the browser specs that press the booking move by its name.

## Addendum, 2026-12-11 (1.0.5.331): the squares move, and the phone's first screen makes room

Two things above stopped being true on this date. The gold square before each door was a still mark drawn by the item's `::before`; it is now an element of its own, hidden from a screen reader, and the six do a slow wave that never ends: one after another, 450 ms apart, each turns a quarter, grows to 1.25 and flashes `--color-gold-light` inside the first 14 per cent of a six-second loop, then rests. The motion is there to draw the eye from the lead to the doors under it; the words never move, and a reader who asks the browser for less motion sees the squares stand still (the module carries its own `prefers-reduced-motion` rule, as `PulseBand.module.css` does). A real element, because the browser's own count of running animations, which the design check and `home-look.spec.ts` read, does not see a pseudo-element.

On a phone (under 640 px) the first screen read tight, so it makes room. The card is a step tighter again. The first moves are two rows instead of four: the primary move the row's width, the resume and Talk about a role side by side under it, each on one line. Open the auction demo is not drawn there, because the card's Car auction demo door, one thumb away, goes to the same page; it stays in the page, its words stay in `landingMoves.ts`, it is hidden by a class of its own and never by its place in the row, and from 640 px up all four moves stand as they did. A proof tile's figure column narrows from 104 to 76 px, so the label sits next to its number; the tile is shared, so home, the review route and About change together, and the widest figure, 200+, measures 71 px. At 390 by 844 the moves fall from 228 px to 104 and the first proof tile starts on the first screen. What holds it: `render.test.ts` (six squares, each hidden from a screen reader with its place in the wave), `home-look.spec.ts` (the squares running six seconds a loop forever and still under reduced motion, the phone's two rows and hidden auction move, the first proof tile above 844, both half-width pills on one line at 360) and the design check spec beside the picture, run against the live page at 390, 1440, 1568 and 1920.

## Addendum, 2026-12-22 (1.0.5.388): the side ends on the tiles' bottom line

Decision 5 said that from 1280 px the home page's side ends on the moves' bottom line. From this version the moves stand right under the block that says what the site is and the three proof tiles under them (ADR: One layout on every page, decision 1), so the side ends on the tiles' bottom line, and the tiles take what height the column has over. The newest post still takes the side's. What holds it: `home-look.spec.ts`.

## Addendum, 2026-12-22 (1.0.5.389): the inventory's head says the cars are sample data

What stopped being true: that only the two sales pages say what the cars are. The inventory now opens with the page head every landing page draws (ADR: One layout on every page), the eyebrow "Steven Stout / Car auction demo / Sample data", the title Inventory and one line under it: "The vehicles are sample data and nothing here is for sale." The sentence is written once, in `src/lib/whatThisIs.ts`, where the What this is line already ends on it, so the two can never say different things. What holds it: `layout.spec.ts` (the inventory's eyebrow, title and line).

## Addendum, 2026-12-23 (1.0.5.399): the newest post no longer takes the side's height

What stopped being true: decision 5's "The newest post takes the height" and the 1.0.5.388 addendum's "The newest post still takes the side's". On a desk the newest post card stood 398 px tall with 180 px of bare ground between its summary and "Read the post", which Steve circled on 23 December 2026 ("any way to fix this space?"). From this version the lead quote and the voice above it take the side's spare height and fill it with the rest of each colleague's own recommendation (ADR: Square on a desk, the addendum of this version), and the newest post is as tall as its own words: its summary, clamped at eight lines as before, and the door straight under it. It takes the height only when neither card has more to say, the recommendations answer out or holding no rest, so the side still ends on the tiles' bottom line. What holds it: `tests/e2e/side-fill.spec.ts`, beside `home-look.spec.ts`.
