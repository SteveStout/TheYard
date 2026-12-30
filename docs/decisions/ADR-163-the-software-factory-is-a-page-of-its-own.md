# ADR: The software factory is a page of its own

Status: accepted, 2026-12-29, at 1.0.5.429. Steve asked for it on 29 December 2026 ("I want this like the inventory/bid I want this to be brodcasted that ai made my own software factory", and "it should pull from live data and allow you to view history lanes") and approved the drafts that day at 15:23 CST ("Code this now and I'll review when done, this is a good first step and is enough for now"). The rule it is built under, ADR: A lane is private until it is marked public, landed one version before it.

## Reading list

Read on 29 December 2026.

1. [ADR: Coding lanes run in a sandbox on WickedAwsome](https://theyard.stevenstout.biz/?doc=adr-coding-lanes-run-in-a-sandbox-on-wickedawsome): where a lane runs, and the header the dispatcher reads.
2. [ADR: One traffic cop for main](https://theyard.stevenstout.biz/?doc=adr-one-traffic-cop-for-main): how a version is numbered, and the `cop` status the gate stage is read from.
3. [ADR: The box reports itself](https://theyard.stevenstout.biz/?doc=adr-the-box-reports-itself): the agent on the home server that posts the reading.
4. [ADR: One layout on every page](https://theyard.stevenstout.biz/?doc=adr-one-layout-on-every-page): the column, the page head and the close this page follows.
5. [ADR: A lane is private until it is marked public](https://theyard.stevenstout.biz/?doc=adr-a-lane-is-private-until-it-is-marked-public): what a visitor may read.

## In plain words

Claude writes most of this site's code, in lanes a dispatcher starts on one machine at home. A lane is one job given to Claude, taken from prompt to live. A visitor could read about that but could not watch it. This record gives the factory its own page, drawn like the auction: a card a version, the way there is a card a car, and a page a lane, the way there is a bidding page.

## Decision

1. **A view at `?view=factory`**, with its own item in the rail above Inventory, which is also the phone menu's. The headline is "My software factory, built by AI", and the line under it "I designed it and set the rules. AI built it, and it builds this site. A lane is one job given to Claude, taken from prompt to live." Two tabs, Live and History, are links in the address.
2. **The running lane first.** A full-width band under the headline holds up to two running public lanes, newest first, each linking to its page; with none it says "Idle", names the last listed version and counts the unlisted lanes at work. Under it one line says how a lane runs, with links to the sandbox record and the traffic cop record.
3. **Four figures.** Versions shipped today, versions in seven days, tests passing in the newest run that has a count, and gate runs stopped in seven days. Days are Central calendar days, counted by when a version landed.
4. **The inventory's layout for what shipped.** Its card grid and its filter bar's controls: a search over title and version, then status, area, review and sort in one row. Status is Any, Shipped, Building or Stopped; Any shows the shipped versions, because a running lane is already in the band. The Live tab shows six cards, and a line under them counts what shipped today and is not listed. On a phone the cards follow the band and the filters wait behind one "Filter and sort" button.
5. **A page a lane, laid out like the vehicle page**, its panel first on a phone. A running lane shows its stage, how long it has run and Claude's plan step. A shipped one shows what changed in its listed sentence, its before and after bars when the checked-in file holds them, its stages, its review, its push to live time and a link to its commit, which carries Claude's co-author line. A version from before this page opens by its version number. A key nobody listed says "This lane is not listed."
6. **Stages, not percentages.** Queued, Building, In the gate, Live, each marked done, now, stopped or still to come. No percent and no countdown anywhere on the page, because both would be a guess. "Step 2 of 6" is shown as Claude's own plan, and is left out when the lane has not written one.
7. **A review is named as it happened.** Every version shows "CodeRabbit reviewed", "Rate limited" or "Not reviewed", from the review log the site already keeps. The page never says CodeRabbit passed a version it did not review.
8. **One strip on home, always there.** While a listed lane is building on a reading under three minutes old it says "It is building this site right now" and "Watch"; otherwise it names the last listed version and when it shipped. It sits under the three moves on a desk and above "Check my work" on a phone, which stays on the first screen. The headline and the site's one ask keep their places.
9. **Named states.** Idle; server quiet (no reading for three minutes, from the server's flag or the reading's own age: the belt and the running clock stop at the last reading, and a line says when that was); in the gate; stopped by the gate, with the failed jobs named and the lane back to Building for its fix; a second attempt, marked on the band and the lane page; a review missed.
10. **History.** A card a Central day, newest first, over 7 days, 30 days or all. Each row is a listed version and opens its page; a red row is a stopped run of a public lane. Unlisted versions and unlisted stops are one count line a day, with no time and no title.
11. **The belt stands still** for a visitor who asks for reduced motion.
12. **The page reads the API every 30 seconds while its tab is in view**, never while it is hidden, and once more as it comes back. The home strip reads once. The rendering service draws the first paint from the same answer, so no card is empty, and no figure reads a dash or NaN, before the first read.

## Where the figures come from

- **Running lanes:** the box agent posts to `POST /api/factory/snapshot` with the operator's key every minute, beside and separate from the box card's snapshot, so a bad lane field cannot cost that card its reading. The API admits each lane by `FactoryRules` and answers with how many it kept and dropped and the first reason.
- **Kept state:** one document per public lane attempt, and the newest reading, in the existing `plan` container under the partition `factory`, each with a one year lifetime. No new container and no new Azure resource. The keeper reads them back once at start, so a release does not blank the page, and holds the newest copy after, so a visitor's read never reaches the store. Where there is no document store this process's memory stands in.
- **Short lanes are not lost:** the agent also sends the last 20 finished public lanes each time, each under an opaque run key, the first twelve hex digits of a hash of the operator's key, the lane and its start.
- **The version list** comes from `data/coderabbit-findings.json`, which holds every ship since the gate began reviewing. `data/test-results.json` keeps only its last runs, so an older version has no test count, lines or push to live time and its card says only that it passed. A version whose count is not written yet says "just landed".
- **Landed time** is the test run's `ranAt`, or the review row's `at` for older versions.
- **Stopped runs** come from `data/gate-reds.json` and the test record's reds, one per run id. Those files name the branch, so a stop is a row only when a public lane's own gate runs hold its run id; every other stop is counted. The words are the failed jobs' names.
- **The past:** titles for versions shipped before this page come from one checked-in file, `data/factory-public.json`. A version not listed there, or by a stored public lane, is counted and never titled.
- **Claude's plan step:** the agent reads only `step N of M` from the lane's progress line.
- **In the gate:** read, not guessed. The agent lists the lane's `ready/` branches and reads the `cop` status GitHub keeps on each commit, at most once a minute and cached on the box: a ready branch with no word yet is In the gate, "red gate" or "skipped" is Stopped, and "landed as" gives the version and the commit. So the page draws all four stages.
- **A file of the wrong shape**, or a field of the wrong type in it, reads as empty, so a broken file costs the page that file's rows and never the page.

```text
dispatcher ----> box agent (allow list) ----> POST /api/factory/snapshot
                     |                               |
             cop status on GitHub                    v
data/*.json -------------------------------> API (keeper) ----> GET /api/factory ----> ?view=factory
                                                     |
                                               plan container
```

## Not chosen

- **A card inside Admin only.** A hiring manager does not go looking there.
- **A percent ring with a countdown.** It would jump, or reach zero while the lane was still working.
- **A banner above the headline.** It pushed "Check my work" off the first phone screen.
- **Video or a recording.** A live page proves it; a recording does not.
- **The filter bar's own status words.** Live, Upcoming and Ended are an auction's; a lane is shipped, building or stopped.

## Consequences

- The page claims AI built the factory, so it has to be true every minute. It says when it does not know: a quiet server, a review that did not happen, a plan not reported yet.
- The page shows its misses: unreviewed versions and stopped runs.
- A visitor can tell when the home server is not reporting.
- A lane is on the page only once somebody writes its `Public:` line, so the page undercounts by design; the unlisted lines say by how much.

## Holds it

`FactoryBoardTests`, `FactoryHandlerTests` and `FactoryLedgerTests` hold the rules, the two handlers with no host, the board's windows and Central days, and the gate's files read without a lane's name; `FactoryRoutesTests` the two routes and the key; `FactoryAgentTests` and `BoxAgentTests` the agent's allow list. In the browser, `tests/e2e/factory.spec.ts`, `factory-states.spec.ts` and `factory-poll.spec.ts` draw every state from made-up readings, read the real answer, poll on Playwright's clock and check the Live tab against WCAG 2.1 AA. `src/lib/factory.test.ts`, `factoryWords.test.ts`, `factoryFilter.test.ts` and `factoryStates.test.ts` hold the address, the words and the filter. Every name in them is made up.

## Where it sits

A vertical slice of its own, `Factory`, by ADR: The onion cut into vertical slices. The Domain holds the rules a posted lane is admitted by and the board that builds the page from lanes, ships, stops and the checked-in list; the Application holds one command handler, which keeps a reading, and one query handler, which reads it, by ADR: A request is a query or a command, behind the `IFactoryLog` and `IFactoryLedger` ports and a reading interface the query is given; the document store's adapter is in Infrastructure.Cosmos; the Api reads the gate's files and maps the two routes. The page is a late view under `src/components/factory/`, and borrows the inventory card, the filter bar, the vehicle page, the bid panel and the countdown chip's own sheets rather than copying them.

## Files

- [`api/TheYard.Domain/Features/Factory/`](https://github.com/SteveStout/TheYard/tree/main/api/TheYard.Domain/Features/Factory): `FactoryRules`, `FactoryBoard`, the lane and the view.
- [`api/TheYard.Application/Features/Factory/`](https://github.com/SteveStout/TheYard/tree/main/api/TheYard.Application/Features/Factory): the ports, the keeper and the two handlers.
- [`api/TheYard.Infrastructure.Cosmos/Features/Factory/CosmosFactoryLog.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Infrastructure.Cosmos/Features/Factory/CosmosFactoryLog.cs): the documents in the `plan` container.
- [`api/TheYard.Api/Features/Factory/`](https://github.com/SteveStout/TheYard/tree/main/api/TheYard.Api/Features/Factory): the routes, the module and the gate files' reader.
- [`data/factory-public.json`](https://github.com/SteveStout/TheYard/blob/main/data/factory-public.json): the versions from before this page that carry a title.
- [`scripts/box-agent/theyard_box_agent.py`](https://github.com/SteveStout/TheYard/blob/main/scripts/box-agent/theyard_box_agent.py): the allow list and the gate state.
- [`src/components/factory/`](https://github.com/SteveStout/TheYard/tree/main/src/components/factory): the page, its tabs, band, cards, filters, history and lane page.
- [`src/components/landing/FactoryStrip/FactoryStrip.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/landing/FactoryStrip/FactoryStrip.tsx): the home strip.
- [`src/lib/factory.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/factory.ts), [`src/lib/factoryWords.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/factoryWords.ts), [`src/lib/factoryFilter.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/factoryFilter.ts) and [`src/hooks/useFactory.ts`](https://github.com/SteveStout/TheYard/blob/main/src/hooks/useFactory.ts): the address, the words, the filter and the 30 second read.
- [`tests/e2e/factory.spec.ts`](https://github.com/SteveStout/TheYard/blob/main/tests/e2e/factory.spec.ts): what holds it in the browser.

## Addendum, 2026-12-29 (1.0.5.431): a lane that lands twice

A lane's document holds one version, the newest its ready branches landed, so a lane that lands more than one version lists only its newest; each earlier one becomes a count in its day until `data/factory-public.json` lists it. The lane that built this page landed three, and its first two are listed there now. A lane that lists every version it landed would send a list of versions in place of one, which is a change to the fields ADR: A lane is private until it is marked public allows, and is not made here. `FactoryLedgerTests` holds it.

## Addendum, 2026-12-29 (1.0.5.433): every version a lane ships, a version's own title, and what a reading may still say

The addendum above, that a lane lists only its newest version, stopped being true with this version. A lane keeps every version it landed with its commit, at most twenty, and each is a card; the store keeps the list in the lane's own document, and a document kept before the list reads as its one version. A version's own entry in `data/factory-public.json` names its card, title, area, sentence and figures, even when a lane shipped it, so four versions of one lane are four names; the lane gives the card the page it opens and its commit. The reading of a lane's page lists every version it shipped, newest first, each under its own title. A version already kept is never replaced by null when a later reading has not learned it yet, and a finished lane with a version reads live, never "Nothing shipped".

A stored lane still marked at work that the newest reading, under three minutes old, no longer lists has ended (or shipped, with its versions), with no running clock; a reading older than that leaves it as it was. The box agent asks the cop about one commit a minute, the unanswered one asked longest ago, so a commit the cop never answers no longer holds up every lane after it, and it takes a ready branch as a lane's only when it is exactly `ready/<lane>-<the first eight of its own commit>`. The reading carries `theyard_running`, the lanes building this site at work, public or private (ADR: A lane is private until it is marked public, the addendum on every version), and the page's reading gives it as 0 when the server is quiet. `FactoryVersionsTests` and `FactoryAgentTests` hold it.

## Addendum, 2026-12-30 (1.0.5.434): In progress beside every door to the factory

Every link to the factory carries an In progress tag, with the live dot the lane page's chip uses: on the home strip, at the Factory row's end in the rail and the phone menu, and on a collapsed rail as the dot alone on its icon, with "In progress" in the row's name and tooltip. It means one thing: a lane building this site is at work now, public or private, and the reading is under three minutes old. It reads only `theyard_running`, so the box's media and job-hunt work never light it, and it is off when the answer fails or is stale. The strip keeps the tag's space whether or not it shows, so nothing already drawn moves; the server's draw and the browser's first draw show no tag, and it arrives after. One read of `/api/factory` a minute while the tab is in view is shared by every tag and the home strip, and a read the factory page makes for itself stands in for it; a reader who asked for less motion gets a still dot.

The page judges a reading's age, and counts every running time, on the server's clock: the answer's `as_of` plus the time since it arrived, never the visitor's wall clock, so a visitor whose clock is four minutes fast no longer sees a stopped belt. Any status now lists the public lanes running beside the listed versions, and an empty Stopped by the gate says where stopped runs are counted. The idle band's unlisted lanes at work are the same count less the listed lanes running. A lane's page lists every version it shipped under its own title, and a lane that ended shows how long it ran, not a clock still running. `factory-busy.spec`, `factory-poll.spec`, `factory-states.spec` and the factory, factoryFilter and factoryStates unit tests hold it.

## Addendum, 2026-12-30 (1.0.5.435): the strip under 480 wide, and the tag's read carries no history

The tag's kept space was measured at 390, and at 360 it pushed "AI built my software factory" onto a second line, so the strip grew and the landing's main button ended past the first 844 pixels. Under 480 wide, the smallest step of the one width scale (src/lib/breakpoints.ts, which StyleRulesTests holds every media query to), the tag takes no room while it is off, and while it shows the gold link keeps only its arrow, so the strip is one line both ways and as tall either way. From 480 up nothing changed; between 390 and 480 the strip now also keeps only the arrow while the tag shows, one step wider than the 390 the measurement asked for, because a width off the scale is refused. `factory-busy.spec` holds the strip at 360 with the tag off and on, and `hooks.spec` holds the main button on the first screen there.

The tag's read is made on every page, and it carried the whole history, every kept version's card and every day, about 8 KB that only the factory page draws; with each shipped version it grew, and it took the blog's first screen past its 300 KB. It now asks `/api/factory?window=7d&part=busy`, which answers the same reading, its count, its clock and the strip's words, with no cards and no days (under 1 KB). The factory page's own read is unchanged and still stands in for the tag's. `FactoryVersionsTests` and the factory unit tests hold the part, and `blog-budgets.spec` the first screen.

## Addendum, 2026-12-30 (1.0.5.441): the page leads with the gates

Decision 1's headline and line, "My software factory, built by AI" and the line under it, stopped being true on the Live tab with this version: ADR: The factory page leads with the gates puts "AI writes it. My gates decide what ships." there with a gate line under it, and History keeps "What shipped". Decision 8's strip says "My gates decide what ships" on a phone and "AI writes it. My gates decide what ships." wider, and no longer "It is building this site right now"; idle it names the last version shipped. Decision 10's unlisted stopped runs, one count a day with no time, are joined by every release's and every stop's version, time and results, which that record makes public.
