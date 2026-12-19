# ADR: The sales pages set the site's look

Status: accepted, 2026-11-20, at 1.0.5.133. The three pages a stranger is sent to, the review page (`/?view=review`), the home page (`/`) and the Quality page opened over the review page (`/?view=review&doc=quality`), are one unit with one look, built from named shared parts. The review page takes them first; the home page and the Quality page take them in the next lane, and the rest of the site after them, in the order below.

## Reading list

1. [ADR: The review route gives a reason before it asks](https://theyard.stevenstout.biz/?doc=adr-the-review-route-gives-a-reason-before-it-asks): the first screen these parts are drawn on, and its addendum of the same day on the case cards and the numbered path.
2. [ADR: Ten minutes, seven stops](https://theyard.stevenstout.biz/?doc=adr-ten-minutes-seven-stops): the reports the route's buttons send, and the action `work` this record adds.
3. [ADR: The landing page and the site map](https://theyard.stevenstout.biz/?doc=adr-landing-page): the home page, which takes these parts next.
4. [ADR: One reading for the first screen](https://theyard.stevenstout.biz/?doc=adr-one-reading-for-the-first-screen): the one read of `/api/pulse` the live panels share with the home page's band.

## In plain words

The review page is the link on my resume. A hiring manager opens it, and the home page and the Quality page are where it leads. Steve, 20 November: "this page ... and https://theyard.stevenstout.biz/ and ...&doc=quality should all have the same look and feel as they're our sales materials what you're doing here will be cascaded through the website ... make sure our ADR reflect these new design choices". So the look is decided once, here, as a set of parts with names and files, and every page that takes the look takes those parts rather than drawing its own.

What that is worth: a reader moving between the three pages sees one product, and a change to a part (the number badge, the dark live panel, a door) is made in one place and lands on every page that uses it.

## Context

On 19 November the review page shipped with every exit criterion true and looked bad under Steve's name, because three mockups were joined in words and never drawn whole (systemRules RULE 82). From 20 November every design is one whole-page picture at 1920, 1568, 1440 and 390, a check spec beside it, and the build is not done until the check prints PASS against the live page. The picture for this record is J:\mentor\fablereview1120\pictures\ (the review page beside the home page and the Quality page, and every motion in place), drawn with the site's own tokens; its sheet is `sales_css.py`, ported here rule by rule.

## Decision

1. **The parts, by name, each in one file.**

| Part | What it is | Where it lives |
|---|---|---|
| `op-num` | The gold number badge before a section's heading, "01" to "06" | `src/styles/sales.css`; drawn by `SectionHead` |
| `SectionHead` | A section's opening: the badge, the heading, where the reader is or a door on the right, one line under | `src/components/shared/SectionHead` (it was `review/ReviewHead`) |
| `op-live-panel` (`op-live-head`, `op-live-row`, `op-live-facts`, `op-live-band`, `op-live-cell`) | The dark live panel: the header's gradient, gold labels, white values, a LIVE tag with its dot; rows, a two-by-two block of facts, or laid on its side as a band | `src/styles/sales.css`; `src/components/shared/NowPanel` (LivePanel is the Admin tab's name) |
| `--color-live-on-dark` | The one new colour: the live green lightened for the dark panel, 5.33 on the deep teal | `src/styles/colors.css`, measured in `colors.test.ts` |
| `usePulse` | The one read of `/api/pulse`, in the background, for the home page's band and the review page's panels | `src/hooks/usePulse.ts`; the rows in `src/lib/nowPanel.ts` |
| `op-case` | A case card: the body on glass, the dark panel beside it 1.65 to 1, under it on a phone | `src/styles/sales.css`; `src/components/review/CaseCard`, words in `src/lib/reviewCases.ts` |
| `op-door`, `op-tile-door` | A door, a link that leads on, teal on a gold underline; a number tile's "See how" | `src/styles/sales.css` |
| `op-roles-row` | The roles line and its three links as one quiet row under the first moves | `src/styles/sales.css` |
| `op-ask` | The closing question and its line on the left, the moves on the right, under it on a phone | `src/styles/sales.css`; `src/components/review/ReviewClose` |
| `op-pathbar`, `op-pathdock` | The numbered path: a bar at the top of a desk window once the first screen has gone, a row over the phone's dock | `src/styles/sales.css`; `src/components/shared/PathBar`, its steps and rules in `src/lib/pathSteps.ts`, loaded after the first screen |
| The motions | `op-shine`, `op-ping`, `op-nudge`, `op-check` and the comet, all started by one hook | `src/styles/sales.css`; `src/hooks/useFirstSeen.ts`; the comet in `src/lib/comet.ts`, loaded when its card is seen |
| The pills | The filled move, the outlined one and the gold resume | `src/styles/pills.css`, as it was |

The dark live panel and the case card are the two panels on the site without the glass's brackets: they wear the gold rule along an edge as the picture draws them (ADR: The glass look, its addendum of this version). Every colour, size and radius in `sales.css` is a token from `src/styles`; a component draws a part by its class and never writes a colour of its own (`StyleRulesTests`). The sheet is registered once in `src/styles/globalStyles.ts`, after `pills.css`.

2. **Never dead.** A live value never read hides its row; a read that fails keeps the last value and says "as of HH:MM"; a panel with no row is not drawn. Never a dash, an empty cell, NaN or 0 ms on a page a stranger opens. The rendering service reads `/api/pulse` for the review page as it does for the home page, so the panels are drawn with figures and nothing moves when the browser takes over.

3. **Numbers.** Every number on a sales page is on the locked resume and LinkedIn, or read live from this site. No budget, no other person's work, no year added.

4. **What moves, on every sales page.** A motion is decorative and never tied to a real run. It plays three times when its holder first comes into view, and again when the reader comes back to it. With `prefers-reduced-motion` nothing moves and the finished state shows; before it is seen, and with JavaScript off, the finished state shows, never an empty one. Never a video, never a recording of Steve. One hook, `useFirstSeen` (an IntersectionObserver at 0.25 that sets and clears one class on the holder), drives every motion. The five on the review page: a gold comet runs the quality line on the first question's chart, 4.5 seconds a run; the six checks on the second fill in order 0.38 seconds apart, each with a gold ring as it lands; the dot on a dark live panel breathes out a ring; the first move's arrow dips, two seconds after the page opens; a number badge takes one pass of light.

5. **The cascade.** After the three sales pages the look goes, one lane at a time, to: the stack page, the blog list and a post's body, About's body, the recommendations page's body, the document sheets (the decision records, Architecture), and the Admin tab last.

## Why

- **One unit is what Steve asked for, twice.** On 19 November ("this whole page should feel like one unit") and on 20 November ("same look and feel ... cascaded through the website"). Parts with names are how a look is kept across pages and lanes: the next lane takes `op-case` rather than drawing a card of its own.
- **A part per file keeps the look checkable.** `StyleRulesTests` already holds every sheet to the tokens; a shared sheet under it means one place to look.
- **Motion that shows the work without pretending.** A manager's eye goes to what moves. The rules keep it honest: it is decoration, it stops, it respects reduced motion, and the page is whole without it.

## Consequences

- The review page is the first to take every part; the home page and the Quality page follow (saleshome1120) and extend this record.
- What stops being true: that a section of the review page opens with `ReviewHead`, and that a page draws its own live readout.
- What holds it: `StyleRulesTests` and `colors.test.ts` (tokens only, the new colour's contrast, gold named as trim), `nowPanel.test.ts` (fresh, stale with "as of", never read), `reviewCases.test.ts` (the cards' words, doors and named voices, the post link both ways), `ReviewFoldingTests` and `review.test.ts` (the action `work` in neither figure), `LinkHandlerTests` (the booking email's three questions), `render.test.ts` (the panels drawn on the server), and `review.spec.ts` (the order, the cards, the close, at 390 and 1440); the whole page against its picture at four widths with `check_mockup.py`.

## Where it sits

The look is the React app's: one sheet under `src/styles`, loaded once beside the pills, and components under `src/components/shared` that any page draws, with the review route's own parts beside the route. The only server change is the booking email's three question lines in `appsettings.json`, read by `GET /api/links/book` and `/api/go/book` as before; the rendering service reads `/api/pulse` for the review route as it does for the home page.

## Files

- [`src/styles/sales.css`](https://github.com/SteveStout/TheYard/blob/main/src/styles/sales.css) - the shared parts, one region each
- [`src/components/shared/SectionHead/SectionHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/SectionHead/SectionHead.tsx) - a section's opening with its number
- [`src/components/shared/NowPanel/NowPanel.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/NowPanel/NowPanel.tsx) - the dark live panel
- [`src/hooks/usePulse.ts`](https://github.com/SteveStout/TheYard/blob/main/src/hooks/usePulse.ts) and [`src/lib/nowPanel.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/nowPanel.ts) - the one read and its rows
- [`src/components/review/CaseCard/CaseCard.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/CaseCard/CaseCard.tsx), [`src/components/review/ReviewWork/ReviewWork.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewWork/ReviewWork.tsx) and [`src/lib/reviewCases.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/reviewCases.ts) - the case cards
- [`src/components/review/ReviewClose/ReviewClose.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewClose/ReviewClose.tsx) - the closing question beside its moves
- [`src/styles/colors.css`](https://github.com/SteveStout/TheYard/blob/main/src/styles/colors.css) - `--color-live-on-dark`

## Addendum, 2026-11-20 (1.0.5.136): the numbered path and the motions are live

The second version of the review page's picture: `PathBar` and the five motions, as the Decision above names them. Three widths were settled against the site's one width scale (`src/lib/breakpoints.ts`, which `StyleRulesTests` holds every media query to): the bar shows every step's name from the wide desk step, 1280, and only the current step's name under it (the picture drew 1100, which is not a step); the bar is drawn from the desk step, 1024, because under it the rail is a drawer behind the sticky header the bar would cover, and the phone's row under the dock is drawn under 640; between 640 and 1024 the page has no path. At the page's foot, where the close can never rise to 45 per cent of the window, the last section in view is the current step, so "06 Talk" is marked when the reader reaches it. With reduced motion the bar and the row appear without sliding. Held by `pathSteps.test.ts`, `useFirstSeen.test.ts`, `comet.test.ts` and `review.spec.ts` (the bar after the first screen at 1440, the row over the dock at 390, nothing moving with reduced motion, the comet and the six checks playing when their card is seen).

## Addendum, 2026-11-20 (1.0.5.140): the home page takes every part

The home page is the second sales page to take the look (saleshome1120, from its whole-page picture), part by name. **`SectionHead`** opens every group, 01 Start here to 07 Who and why, its badge before the words; the pill-shaped heading the home page drew of its own is gone, and the link inside "What colleagues say" keeps its address. A head on the home page is its own holder of the badge's pass of light (`SectionHead`'s `seen`), since its section holds no other motion. **The dark live panel** (`op-live-panel`) is the band of live readings, laid on its side: the head "TheYard, right now" with the LIVE tag over the four instruments, four across at a desk and two by two on a phone; the marks take their colours through the chart tokens set on the band, never a colour of their own. **The close** (`ReviewClose`'s home form) draws the `op-ask` row: the review route's question and line under the 08 badge, its heading for a screen reader still "Next step". **The first row** carries Book 20 minutes as the outlined pill after the gold resume, opening the booking sheet. **The motions**: the live dot breathes, the primary arrow nudges right (`op-nudge-x`; the review route's dips down) and each badge takes its pass of light, all through `useFirstSeen` under the rules above. What it reads does not change. Held by `landingMoves.test.ts`, `landing.spec.ts`, `hooks.spec.ts` (the hook on a phone's first screen at 360 and 390) and `home-look.spec.ts` (the first row and the dark band at 390 and 1440), and `check_mockup.py` against the picture at four widths.

## Addendum, 2026-11-20 (1.0.5.141): the Quality page takes every part

The Quality page is the third sales page to take the look (saleshome1120, V2), part by name. **The dark live panel** (`op-live-panel`) is its four readouts, on its side under the head "The ratchet, right now" with the LIVE tag. **The number badge** (`op-num`) is before every titled card's heading, 01 to 10, the cards hooked as `q-card`; the layout draws it for the wide sheet. **The close** (`op-ask`) is the sheet's last card, `QualityFoot`, with the close's three moves named once in `CLOSE_MOVES` (reviewVerdict.ts) and reported by the same names as on the review route (`reportAction`), and Where next under it. **The motions** play through `watchSeen`, `useFirstSeen`'s form for holders drawn as markup. The three sales pages now read as one: the same head, the same panel, the same badges and the same closing question.

## Addendum, 2026-11-20 (1.0.5.142): the one close, and every page a reader is sent to ends on it

The closing row the review route drew as its "06 Talk" is now the site's one closing row, `AskClose` (`src/components/shared/AskClose`): a glass card with the question "What has to work, where is it today, and what does success look like?", its line "Book 20 minutes opens an email to me with those three questions in it, and I answer with a time.", and three moves, Book 20 minutes (the filled pill, `/api/go/book`, which opens the booking sheet too), the gold Resume (PDF) and Message me on LinkedIn (the outlined pill). Every public page a reader is sent to ends on it: the review route draws it with its 06 badge and its send line, the home page with its 08 badge under the heading a screen reader lands on (Next step), the Quality sheet's foot draws the same three moves from the same list (`CLOSE_MOVES`), a blog post draws it in its own card directly above Where next, and the recommendations page draws it after its last card, That is everyone. /about, which the API draws in C#, draws the same row from `AskCloseHtml.cs` in its own sheet with the site's token values, with one quiet link under the moves, TheYard on GitHub, in place of the row of six links it ended on. The words live in `src/lib/reviewVerdict.ts` (`CLOSE`, `CLOSE_MOVES`); `AskCloseHtmlTests` holds the C# copy equal to them. A post and the recommendations page open the review page's booking sheet; About's Book 20 minutes is the plain link to the counted redirect. Nothing new is counted: each move is the address the rest of the site already counts, and these pages are outside the review route's reach card. Built from the onepath1120 picture; held by `AskClose.test.ts`, `AskCloseHtmlTests` and `next.spec.ts` (a post, About and the recommendations page at 1440 and 390 each end on the question and its three moves, then the right two links).

## Addendum, 2026-11-26 (1.0.5.166): three more places never look dead

What stopped being true, in three places, that a live part of these pages could look dead or wrong for a moment. The home page's stack tiles counted up through figures that were never true ("1 stores", "99 decision records"): their text is now the final figure from the first paint, in the HTML the rendering service sends (it reads the tests summary for the bare address too) and after the browser takes the page over; the count is drawn by a pseudo-element over the finished figure, so it is visual only and a reader who asked for less motion sees none. The review route's live lot drew empty and its button fell back to the inventory until its read answered: the service now draws the page with a lot, a later read replaces it only with a lot, and the route opened again in the same visit starts from the last lot read. The blog's side card said "No reads in the last 30 days yet." while its read was still out: its body is empty in its kept box until the read answers, and says that only when the answer is none. home-look.spec.ts, review.spec.ts and blog.spec.ts hold each one with the API's answer held back.

## Addendum, 2026-11-27 (1.0.5.180): the landing views, one look for every page a recruiter link opens

What stopped being true: that the review route's look stopped at the review route, home and the Quality sheet. Steve, 27 November: "make sure my main/landing links have the same look and feel ... look impressive to a hiring manager and draw in visitors". The six **landing views** are home, the review route, About, the blog (the list and every post) and the recommendations, one list in `src/app/pageOpen.ts` (`LANDING_PAGES`, `landingOf`), and on each of them five things hold, ported rule by rule from the whole-page designs (look1127, reviewed by Fable the same morning):

- **M1, the shell.** The rail opens closed (a visitor's own choice is still kept, ADR-013), the band is the review route's live sentence in place of the SQL / Cosmos DB toggle (the inventory and every other view keep the toggle), and main is the review route's box, `--landing-width` (1234 px), so every page draws 1186 px at a desk, 159 to 1345 at 1440. Main carries `data-landing`; `data-view='review'` stays the review route's own for its paddings.
- **M2, the page head.** The review route's hero grid is `PageHead` (`src/components/shared/PageHead`): a main column and a 344 px side 32 px apart, in three areas so a page says whether its side comes straight after the title on a phone (About's photo) or after the body (the blog's cards). The eyebrow (`Eyebrow`, "Steven Stout / ...") and the 40 px title over the 3 px gold rule are `op-eyebrow` and `op-title` in sales.css; the review route draws through the same component and measures as it did.
- **M3, section heads.** `SectionHead` with its number badge, on the ground above the cards it names; 48 px between sections at a desk.
- **M4, one frame per card.** Steve, 06:42: "do we need the double wrapper". No section wraps its cards in a second glass panel: How I lead's and Away from the keyboard's panels are gone, and home's hero stands on the ground.
- **M5, the close.** Every landing view ends on `AskClose`, the box's full width, numbered next where the page numbers its sections (About 04, the blog 03, a post 02).

**About** is woven, by Steve's three rulings (06:42 to 06:52): "I want the professional mixed in not clustered at the top", "I liked bigger images mixed around when possible, it gave it a more personal feel", and the double wrapper above. The order is one list, `src/lib/aboutOrder.ts`: the head (the photo as the side), 01 How I lead, St. Charles, 02 The work, History, Food, 03 the voices, Games, Modding, the other voices, the coaching card, the house plants, Freya and Vincent, Why I write, the couple's photographs, 04 the close. Each personal row (`AboutRow`) is one card, photographs and words 7 to 5, the photographs taking the 7 column on a photo-left row and the 5 on a photo-right row, left and right in turn, each labelled "Away from the keyboard"; the Pantheon's 678 px file takes a 5 column seat. Each photograph's `sizes` names the seat it now draws in, so the browser loads a cut at least as wide as it is drawn, and the 2x cap of 1.0.5.168 is gone with the small cards it served. **Why I write** is Steve's own line, word for word, in `docs/author/AUTHOR.md` and in `AboutPage.cs` for /about, beside the newest post, which the server's first draw carries. Nothing was removed: every picture, caption, credit and sentence stays; "About Steven" moved into the eyebrow and "Away from the keyboard" into the row labels.

**The blog** opens with `PageHead`: "Blog" and its line, the side the author card (`AuthorCard`: his photo in the gold ring, his role and About's sentence) over the most read and where readers came from; the keywords fold behind one "More keywords (n)" pill whose row stays in the page, hidden; "01 Latest post", "02 Every post", then the close. A post's own title is the page's one h1, its summary the line and its cover under it; "01 The full post" no longer prints the title or the hook. Every byline is his photo, not the initials.

Held by `pageOpen.test.ts`, `aboutOrder.test.ts`, `blogHead.test.ts`, `AuthorCard.test.ts`, `BlogFilters.test.ts`, `render/aboutWeave.test.ts` (Why I write character for character, each photograph's seat), `render/about.test.ts`, `AuthorPageTests` (/about carries the line), `landing-shell.spec.ts` (the shell on all six, a returning visitor's rail, Admin from the closed rail, About's photo on a phone's first screen, the byline photo, a post's long code line at 390 and 1440), and `check_mockup.mjs` against the five designs at 1920, 1568, 1440 and 390.

### Files

- [`src/app/pageOpen.ts`](https://github.com/SteveStout/TheYard/blob/main/src/app/pageOpen.ts) - the landing views, one list
- [`src/components/shared/PageHead/PageHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/PageHead/PageHead.tsx) and [`src/components/shared/Eyebrow/Eyebrow.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/Eyebrow/Eyebrow.tsx) - the page head
- [`src/components/shared/AuthorCard/AuthorCard.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/AuthorCard/AuthorCard.tsx) - the blog's author card
- [`src/lib/aboutOrder.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/aboutOrder.ts) and [`src/components/about/AboutRow/AboutRow.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/about/AboutRow/AboutRow.tsx) - the About weave and its rows
- [`src/components/about/AboutWrite/AboutWrite.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/about/AboutWrite/AboutWrite.tsx) - Why I write
- [`src/styles/sizes.css`](https://github.com/SteveStout/TheYard/blob/main/src/styles/sizes.css) - `--landing-width`

## Addendum, 2026-11-28 (1.0.5.190): home draws through the page head, and Where teams are heading on both sales pages

What stopped being true, in two places. First, that the home page is the one landing view whose head is not `PageHead`: it draws through it now, as the review route, About and the blog do (`testId="landing-head"`, the side after the body on a phone, labelled "Who vouches for him"), and its title, tiles and side take the review route's own rules from `ReviewVerdict.module.css`, as the design drew them; the only new rules are the hello row's (`HelloLine.module.css`), the two tiles side by side from 640 px and the side's newest post at full width (`Landing.module.css`), and the gate card's h2 (`Hook.module.css`). `PageHead` gained a slot for a row in the lede's place and exports `PageLede`, so the hello row is drawn in the lede's own look.

Second, that the sales pages say nothing about where engineering is going. Steve, 28 November: "teams of the future will be heavily AI augmented but that just means I'll be architecture and project management focused". Both sales pages now carry **Where teams are heading**, one component (`src/components/shared/AiTeams`) drawing one op-case card exactly as a case card with a static panel is drawn: his stance (AI writes more of the code; someone still has to own what ships; the senior job moves to architecture and technical ownership), the catch on this site as its proof (the AI's first design held the whole catalogue in memory, caught at 82 per cent of the App Service plan and moved to the store: BUILT-WITH-AI.md, ADR-103, ADR-104), one door to Built with AI under that document's own menu label at an address made from its slug, and the dark "How I run it" panel of four facts. Every word is in `src/lib/aiTeams.ts`. It is 02 on the home page, right after Start here, and 03 on the review route, right after the three questions; the sections after it moved one number on. Its door carries `data-action` `landing.aiteams` or `review.aiteams` and is not one of the review route's counted actions, so "of 3 opened" and "of 7 seen" mean what they meant.

Built from the profileaudit1127 and aiteams1128 designs; held by `aiTeams.test.ts`, `pathSteps.test.ts`, `landingMoves.test.ts`, `landing-shell.spec.ts`, `review.spec.ts` and `check_mockup.mjs` at four widths.

### Files

- [`src/components/shared/AiTeams/AiTeams.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/AiTeams/AiTeams.tsx) - Where teams are heading
- [`src/lib/aiTeams.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/aiTeams.ts) - its words, its door and its four facts
- [`src/components/shared/PageHead/PageHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/PageHead/PageHead.tsx) - the head's slot for a row in the lede's place
- [`src/components/landing/LandingHead/LandingHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/LandingHead/LandingHead.tsx) - the home page's head

## Addendum, 2026-11-29 (1.0.5.200): Verified is a shared section of the sales pages, drawn through one component

Until this version the first section under each sales page's first screen gave a reason (Start here on home, The work on the review route). From this version both open with 01 Verified, drawn by one component, `Verified.tsx`, with its words in `src/lib/verified.ts` and nothing typed in the component. It is one glass card: his photo in a teal ring with a check, one link to his LinkedIn profile, his line "A real person, and the work is mine." under it, and beside it the proof as a list of rows. At launch there are two rows. Identity says "Checked by LinkedIn, not by me." with the sentence LinkedIn's own panel supports, "LinkedIn verified my government ID.". Running system says "You are looking at it." with the live version. The way on is one plain line over the gold rule, never a button, a pill or a badge. The version is the one App.tsx already asks the API for; before it answers, the page prints the build's own top version, so the number is on the first draw and never moves the layout.

Two switches in `data/verified.json` stay off until their proof exists. A Checkr profile address adds a second identity door and makes the heading "Checked by two companies". `commitsSigned` adds a Code row between the two, with a door to main's commits. `verifiedRows` builds every combination, so the tests hold all four states without touching the file. A door that leaves the site opens a new tab and draws ↗; "See the gates" stays on the site and draws →. Each press carries `data-action` `<page>.verified.<door>` and is not one of the review route's counted actions.

A tagged address that names a section now lands on it after a cold load (`useLandOnSection.ts`), for both pages: `/?view=review&r=<code>#verified`, `/?view=review#case-storee` and `/#verified`. Until this version only a document landed on its hash. The hook leaves an address that opens a document to the document.

### Files

- [`src/components/shared/Verified/Verified.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/Verified/Verified.tsx) - the section
- [`src/lib/verified.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/verified.ts) - its words, its rows for any pair of switches, and the version it prints
- [`data/verified.json`](https://github.com/SteveStout/TheYard/blob/main/data/verified.json) - the two switches, both off
- [`src/hooks/useLandOnSection.ts`](https://github.com/SteveStout/TheYard/blob/main/src/hooks/useLandOnSection.ts) - a tagged address lands on the section it names

## Addendum, 2026-12-02 (1.0.5.246): Strengths, the same ten on home, the review route and About

What changed: a recruiter skimming one page sees each strength and its proof. Home and the review route now carry 02 Strengths straight after 01 Verified, and About carries it as 01 straight after its page head, before How I lead; every later number on those pages moves up by one, and the review route's numbered path has nine steps, "02 of 09, Strengths" on a phone. It is one shared component, `Strengths.tsx`, so the words are the same on all three pages: one glass card on Verified's edges, a lede, and ten strengths, each its number, name, one sentence of proof and one door to where the proof lives (a case card, a document, the Admin bill, the recommendations, the blog). The words are the strengths1201 picture's, word for word, in `src/lib/strengths.ts`, and no number is typed: the quality numbers, the releases in a row with none worse and the versions measured come from the build's quality digest the home hook prints, the named recommendations from data/recommendations.json, the decision records from the library, and the posts from the blog list's total, with the sentence said without its number until the blog answers. Five strengths sit across at the wide desk step (1280 and up), two under it and one on a phone, under a 3 px gold rule each. Verified's way on now lands on Strengths on both sales pages, and on the review route a door to a case card on the page scrolls to it in place.

### Files

- [`src/components/shared/Strengths/Strengths.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/shared/Strengths/Strengths.tsx) - the section
- [`src/lib/strengths.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/strengths.ts) - its words and where each number is read from
- [`tests/e2e/strengths.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/strengths.spec.ts) - the section in its place on all three pages, at a desk and on a phone

## Addendum, 2026-12-02 (1.0.5.248): the title matches the resume and LinkedIn

What changed: from 12/1 the site's short title is "Staff .NET engineer", the title on his resume and the first words of his LinkedIn headline, where every page named two levels, Lead and Staff, in one title. The eyebrow on home, the review route and About, About's opening line, the author card, the heads a search engine and a link preview read, the link preview card, the crawler About page and llms.txt all say it; the blog byline carries the resume's whole title. The AI specialty stays out of the short title because the home and review h1 already say it, and the longer form wraps About's line to two lines on a phone. Nothing on the pages moves but the words, and "Lead" stays where it is a fact (the lead who built a team of four, the roles he is open to). `src/lib/oneWording.test.ts` keeps the old title out of every file the site and its card are drawn from.

## Addendum, 2026-12-08 (1.0.5.303): the blog's head is square, and its keywords stand open at a desk

What stopped being true: that the blog's posts sit in the page head's main column beside the side, and that the keywords start folded at every width. From this version the shared page head takes an optional full part (ADR: Square on a desk): from 1280 the blog's filters, or a post's panel, stay beside the side and end on its line, and the posts run the page's full width under both, 48 px down; under 1280 the posts come after the filters and before the side cards, as before. The keywords stand open from 1280 and folded under it until the reader presses "More keywords (n)", which still toggles them at every width; the first paint is the stylesheet's, since the server does not know the width, and `aria-expanded` says what is on screen once the page is live. The row stays in the page at every width, so a crawler still reads every chip. Held by `BlogFilters.test.ts`, `blog-filters.spec.ts` and `square.spec.ts`.

## Addendum, 2026-12-09 (1.0.5.310): the first screen says what level he works at

What stopped being true: that home's first proof is the releases tile, that its head quotes Khushbu Shah first, and that the Strengths open on Keeps production alive. From this version the first screen of home and of the review route says what level he works at before anything else. Both open their tiles with a team tile, "4 engineers hired and led" (Storee Construction, 2024 to 2026: as lead engineer he ran the technical interviews and onboarded each engineer), a door to the Storee case like the others; home's three tiles stand in three columns from 640 and About keeps its three. Both heads now quote Henry Crans first, in the first sentence of his own recommendation, "Steven was the Lead Engineer during my time at Storee Construction.", with Khushbu Shah's line as the voice under it, so no name is said twice on a page. The ten strengths keep every word and door and now run Simplifies messy systems, Builds people up, Owns decisions, Keeps AI-written code honest, Keeps production alive, then the rest, numbered 01 to 10 on all three pages. About says both of his roles were lead roles where it said he was happy in either seat. The words are in `reviewVerdict.ts` (`TEAM_TILE`), `voices.ts` (`hero`, and About's own six in `about`), `strengths.ts` and the recommendations file; `voices.test.ts`, `reviewVerdict.test.ts`, `strengths.test.ts`, `strengths.spec.ts` and `landing-shell.spec.ts` hold them.

### Files

- [`src/lib/reviewVerdict.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/reviewVerdict.ts) - the team tile
- [`src/lib/voices.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/voices.ts) - who speaks where
- [`src/lib/strengths.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/strengths.ts) - the ten, in their order
- [`src/components/landing/LandingHead/LandingHead.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/LandingHead/LandingHead.tsx) - home's head

## Addendum, 2026-12-18 (1.0.5.380): the calls behind the work

What a reader sees: under the three case cards in The work on the review route, on the verdict and the mirror alike, one more card, "Five calls, each one click from its proof". Each call is a decision behind the work, its name, one line and one door to the page that proves it: two at Conway, the Key Vault weekend and the one database, each opening its post; and three on this site, the catalogue the AI's first design held in memory (ADR: The store does the work), blue-green priced and held (ADR: Blue-green on a $13 plan, measured and held) and the file share that billed for looking (INC-001). A door at the card's head opens all the decision records, with the count Strengths prints on the same page, from the same build value. Why: the page showed what shipped and a list of every record, and the calls between them were one bullet in Where teams are heading; nobody opens a list of 159. It is the Strengths module again, one glass card, the gold rule over each item and the same door, composed from its sheet so those rules exist once, five across on a desk, two across under 1280 with the fifth across both, one column on a phone. It is a card inside 03 The work and not a tenth section, because the path bar has no room for a tenth step at 1440: its ninth step ends at 1,104 px and the Resume button starts at 1,140. `/?view=review#calls` lands on it. The picture is `J:\mentor\judgment1218\mock-FULL-review-judgment1218.html`, with its whole-page captures at 390, 1440, 1568 and 1920 beside it, and its look check `spec-judgment1218-review.json`.

### Files

- [`src/lib/reviewCalls.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/reviewCalls.ts) - the card's words and the five doors
- [`src/components/review/CallsCard/CallsCard.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/CallsCard/CallsCard.tsx) - the card
- [`src/components/review/CallsCard/CallsCard.module.css`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/CallsCard/CallsCard.module.css) - its layout, composed from the Strengths sheet
- [`src/components/review/ReviewWork/ReviewWork.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/review/ReviewWork/ReviewWork.tsx) - where it sits, last in The work
- [`src/lib/reviewCalls.test.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/reviewCalls.test.ts) - the words, the doors and each number on the page its door opens
- [`tests/e2e/review.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/review.spec.ts) - the card on the page, its doors and its anchor
