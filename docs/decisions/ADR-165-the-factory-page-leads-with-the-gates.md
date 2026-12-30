# ADR: The factory page leads with the gates

Status: accepted, 2026-12-30, at 1.0.5.441. Steve asked on 29 December 2026 for proof of each release; the design was drawn and reviewed twice on 30 December 2026 and queued for building that day.

## Reading list

Read on 30 December 2026.

1. [ADR: The software factory is a page of its own](https://theyard.stevenstout.biz/?doc=adr-the-software-factory-is-a-page-of-its-own): the page this record changes.
2. [ADR: A lane is private until it is marked public](https://theyard.stevenstout.biz/?doc=adr-a-lane-is-private-until-it-is-marked-public): what a visitor may read, which decision 8 below widens for releases.
3. [ADR: One traffic cop for main](https://theyard.stevenstout.biz/?doc=adr-one-traffic-cop-for-main): how a version is numbered and tested.
4. [ADR: CodeRabbit, one rung at a time](https://theyard.stevenstout.biz/?doc=adr-coderabbit-one-rung-at-a-time): what holds a version and what only advises.
5. [ADR: The numbers that may only fall](https://theyard.stevenstout.biz/?doc=adr-the-numbers-that-may-only-fall) and [ADR: The gate runs where the memory is](https://theyard.stevenstout.biz/?doc=adr-the-gate-runs-where-the-memory-is): the ratchet, the coverage floor after landing, and promote.
6. [ADR: A public signed proof for each release](https://theyard.stevenstout.biz/?doc=adr-a-public-signed-proof-for-each-release): the signature CI on main makes of each record from 1.0.5.440, which the report card's third proof reads.

## In plain words

The factory page showed that AI builds this site. It now opens with what decides whether that work ships: every gate between a written prompt and the live site, what each one said about the last version, and the last time one stopped a run. Every release since 1.0.3.64 gets a report card read from its own test record, and a stopped run gets a page of its own, so a visitor can check the claim rather than take it.

## Decision

1. **The headline is "AI writes it. My gates decide what ships."** on the Live and Gates tabs, with the line "I design it and set the rules. Claude writes the code. A version reaches this site only when the gate passes it." under the gate line on Live. History keeps "What shipped" and gains the third tab.
2. **A gate line under the headline.** One station a gate, in the order data/gates.json gives: AI writes, Traffic cop, .NET, Cosmos DB, Front end, Browser, Quality ratchet, CodeRabbit, Site check, each with what it said about the last version through. Under them the last stop ("Nothing shipped") and the proof line. The stations tick in once when the page opens, and stand still for a visitor who asks for less motion. Side by side on a desk, one under the other on a phone.
3. **No station is green without a reading.** A gate with nothing to read for a release is drawn blank and dashed and says "no reading". A result carried from an earlier release is never counted as run: "ran" and "carried from <version>" are said apart, and a station or a line that only carried is dashed. Failures, stops, rate limits and missed reviews are drawn as they were.
4. **The gates are one list, data/gates.json.** A row names the gate, one line on what it checks, where its result comes from (the gate.yml jobs and verdict keys it owns, "after landing" or "not logged"), its place on the station line and on the Gates tab, its decision record, the first version that had it where the repository proves one, the version it retired, and the lines it owns on a report card. The station line, the Gates tab and the report card are drawn from the file. Adding a gate is its check in gate.yml, one row and its decision record. A release older than a gate's first version says "Not in place yet", dashed; a retired gate keeps its row.
5. **A card for every release, data/gate-cards.json.** One row a release from 1.0.3.64, read from that release's own test record: its gate run, when the record was written and the gate's seconds, each check and suite with its seconds and the release it was carried from, the record's sha256, CodeRabbit's word, the ratchet's numbers held against the reading before and coverage after landing. Releases are found by each change to data/test-results.json, never by a commit subject, and 1.0.3.65, which has none of its own, is drawn so. A release cannot name its own commit, so the next release's promote fills it; the live release reads its commit from the build.
6. **Promote writes the card** (`scripts/gate_cards.py append`, beside the record, the quality history and CodeRabbit's row), and a release that landed between a commit and its promote is read from its own record, so none is left out. `attested` is true only when GitHub answered for a signed proof of the record; it is false where the release's CI made none and empty while no answer has come. The server never calls GitHub.
7. **A Gates tab, `?view=factory&tab=gates`.** Four figures (the runs the gate stopped and since when, the releases and how many carry their own record, the releases in a row with no quality number worse, and the tests the latest release ran), a row a gate with what it checks, how many runs it stopped (a browser half counted once a run under the Browser gate) and what it said about the latest release, a square a release with its legend, the newest eight releases with twenty older on request, the stopped runs and CodeRabbit week by week with its misses in the same bar, the fifteen numbers since 1.0.4.115, and the six newest stopped runs.
8. **A page a release and a page a stopped run.** `?release=<version>` and `?run=<id>` are laid out as a lane's page is. A release's page holds its report card, a line a report item in data/gates.json's order, and Check it yourself: the record inside the release's commit, its gate run on GitHub (deleted after 90 days at most) and the signed proof, said as made, not read yet or not made for it. A stopped run's page names what its log names as failed, the rest as not named, promote as never run or refused, and the traffic cop dashed for a run from before it came; it says Nothing shipped, and What happened next only when a later release took its number. A run the list does not hold gets the page an unlisted lane gets. A shipped public lane's page opens with the report card of the version it is titled for. The gate line's caption opens the release's page, its last stop the run's page, and Check the proof the Gates tab.
9. **The releases route, `GET /api/factory/releases`, is read once a visit**, never on the factory's 30 second poll: the counts, a square a release, the newest eight cards with twenty older on request, a release by `?release=`, a stopped run by `?run=`, the stops week by week, CodeRabbit's misses beside its reviews and the ratchet's fifteen numbers since 1.0.4.115.
10. **The home strip says "My gates decide what ships"** on a phone and "AI writes it. My gates decide what ships." wider. While a lane builds the In progress tag and "Watch" stay as they are; idle, it names the last version shipped and when, with "See it".

## What is public about a release

ADR: A lane is private until it is marked public gave a private lane's versions and stopped runs no time and no version. Proof of each release is the point of this page, so from this version the version, the time, the check results and the gate run id are public for every release and every stopped run. A lane's name, its title and its note stay private, and no company or person appears. The reds `scripts/gate_reds.mjs` keeps and the record `scripts/test_results.mjs` writes stop naming the lane from this version; rows written before keep what they hold, because no history is rewritten.

## What proves a release

The record inside the release's own commit, which is the pipeline's own word and cannot change without the commit changing, and GitHub's page for its gate run, which anyone can open signed out and which GitHub deletes within 90 days. From 1.0.5.440 CI on main also signs the record it tested, and GitHub keeps the signature in a log nobody here can edit (ADR: A public signed proof for each release); it proves CI on main passed for that commit and that this is the record in it, never that the tests are good tests, and it is never a gate. No older release can be signed. The page reads the signature only from `attested` in data/gate-cards.json, which the next release's promote asks GitHub for.

## Not chosen

- **A second quality page.** The Quality page keeps its charts; the Gates tab links to it.
- **Signed commits on the page.** GitHub marks them Unverified today, so a reader who checked would find the opposite of the claim.
- **Signing from the gate.** A ready branch supplies its own gate workflow, and its name would go into the public log for good.
- **Finding releases by commit subject.** 1.0.5.291's subject has no "TheYard", and it would have been missed.

## What it costs

No new Azure resource. Two new files: data/gate-cards.json, written at every promote, and data/gates.json, edited by hand.

## What it does not claim

CodeRabbit holds a version only on a Critical finding, and no logged version had one. The coverage floor runs in CI on main after a version lands, not in the gate. A stopped run may be a defect, a flaky test or a runner fault; the log does not say which, and 44 of the first 121 stops name no check at all. Preflight is not logged, so it has no reading.

## Holds it

`GatesFileTests` holds data/gates.json to gate.yml, naming the job or key no row owns and the row that names what gate.yml does not run. `GateCardsTests` holds data/gate-cards.json: a card a release with no gap, 1.0.3.65 without a record, 1.0.4.122's failed test, 1.0.5.291 in, and no lane's name. `GateBoardTests` holds the board and the handler with no host; `GateLedgerFileTests` the five files as they are read, a stop's lane and commit never read; `FactoryReleasesTests` the route on the real host, and that no answer names a lane; `PromoteScriptTests` the card a promote writes; `GateRedsTests` and `TestResultsWriterTests` that a new red names no lane. In the browser, `tests/e2e/factory-gates.spec.ts` draws the gate line and the Gates tab at 390 and 1440 with one extra gate in the list and a release older than its first version, holds every section of the tab on one edge, the four figures one height and the two charts one height at 1440, a square for every release, the release and stopped pages and the states the states sheet draws, with no sideways scroll; `src/lib/gateStations.test.ts` and `src/lib/reportWords.test.ts` hold that a record with a failure is never drawn green and a carried pass never ticked.

## Where it sits

In the `Factory` slice, by ADR: The onion cut into vertical slices. The Domain holds the board (`GateBoard`) and the records it reads; the Application one query handler, `ReadReleasesHandler`, behind the `IGateLedger` and `IPageCheck` ports; the Api reads the five files and maps the route. The page's parts are under `src/components/factory/`; the station judge, the tab's words, the report card's and a stop's in `src/lib/`.

## Files

- [`data/gates.json`](https://github.com/SteveStout/TheYard/blob/main/data/gates.json): the gates.
- [`data/gate-cards.json`](https://github.com/SteveStout/TheYard/blob/main/data/gate-cards.json) and [`scripts/gate_cards.py`](https://github.com/SteveStout/TheYard/blob/main/scripts/gate_cards.py): every release's card and its writer.
- [`api/TheYard.Domain/Features/Factory/GateBoard.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Domain/Features/Factory/GateBoard.cs): the board.
- [`api/TheYard.Api/Features/Factory/GateLedgerFile.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Factory/GateLedgerFile.cs): the files' reader.
- [`src/lib/gates.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/gates.ts) and [`src/lib/gateStations.ts`](https://github.com/SteveStout/TheYard/blob/main/src/lib/gateStations.ts): the read and the station judge.
- [`src/components/factory/GateLine/GateLine.tsx`](https://github.com/SteveStout/TheYard/blob/main/src/components/factory/GateLine/GateLine.tsx): the gate line.
- [`src/components/factory/FactoryGates/`](https://github.com/SteveStout/TheYard/tree/main/src/components/factory/FactoryGates), [`FactoryRelease/`](https://github.com/SteveStout/TheYard/tree/main/src/components/factory/FactoryRelease) and [`FactoryStopped/`](https://github.com/SteveStout/TheYard/tree/main/src/components/factory/FactoryStopped): the Gates tab, a release's page and a stopped run's page, with the report card, its proof and the tab's parts beside them.
