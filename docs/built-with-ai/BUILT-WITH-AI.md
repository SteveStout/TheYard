# Built with AI

TheYard was built by one engineer using AI as a force multiplier. This page says what that meant in
practice: what the AI wrote and what I decided. It also covers what governed the result and what it cost,
and then what went wrong. Everything here links to the record or the file that proves it.

## What the AI wrote, what I decided, what the gate caught

**The AI wrote** the code, the tests I specified and the first drafts of the decision records.

**I decided** the architecture, every rule, what each test must prove and what ships.

**The gate caught** what the AI and I got wrong before it reached the site, {{live:gate-caught}}. Each went back for a fix, and every one is listed with its run in [data/gate-reds.json](https://github.com/SteveStout/TheYard/blob/main/data/gate-reds.json).

**The first design held the whole catalogue in memory.** The hundred thousand vehicles were loaded into every process, and that went from the prototype into the real site. The App Service plan showed it on 18 October: 2.77 of its 3.5 GB in use at 15:40, and the plan at 82 per cent, 2.87 GB, once both sites had loaded both stores. My ruling that afternoon kept the hundred thousand vehicles and moved the work to the store, which now does the filtering, sorting and paging ([ADR-103](https://theyard.stevenstout.biz/?doc=adr-the-store-does-the-work), [ADR-104](https://theyard.stevenstout.biz/?doc=adr-memory-follows-traffic)).

## In plain words

This page says how the site was built: one engineer used AI to write most first drafts and kept the choices a tool cannot make. It also lists what the work cost and what went wrong, and links each item to the record or file that proves it.

What that is worth: a developer sees which parts a person decided and which tests held the AI's output, and the organization gets a way of using AI where every claim points at its proof.

## What the AI wrote

The first draft of most of the code and most of the decision records. The deployment scripts and the tests
too. Commits carry the co-author trailer and the repository carries CLAUDE.md, the standing instructions the AI
worked under. None of that is hidden and no history has been rewritten.

## What I decided

The choices a tool cannot make, each with its record.

- The domain and the fresh repository, dropping a take-home's lineage for a platform I own.
- The hosting path under a free-trial subscription: Container Instances behind an edge for TLS for the
  first three weeks, then both sites on one App Service plan once the memory and the bill were on the same
  page and the quota wall turned out to be a region, with Front Door still designed and still refused
  (HOSTING.md, ADR-004, ADR-007, ADR-079).
- A second store on Cosmos DB beside Azure SQL, the same image on both, and the bar it had to clear: as
  fast as SQL Server on a different data structure at the lowest cost (ADR-058, ADR-059).
- One container running both stores with a store toggle at the top of every page, then a permanent address
  for the second site (ADR-066, ADR-069).
- The sidebar over dropdowns and the palette, then the rule that every diagram opens on its own page
  (ADR-013, ADR-016, ADR-020).
- The one gate: every check once per version, on both stores, before anything rolls (ADR-068 and its addendum).
- Every test, specified before the code it holds was written (test driven development).
- Every GO. Nothing rolled to Azure without a written go from me.

## What governed it

**The test gate.** Every version runs all three suites once, in the ship's gate: 3151 xUnit tests, 1013 Vitest tests at 1.0.5.339 and 345 Playwright tests. The ship
gate runs the API suite against both stores and was measured on 9 September at 275 seconds green on a quiet machine, 302
to 342 seconds with the developer's browser open, and 372 seconds cold after a restart (ADR-068); the gate on 1.0.0.182 took 493 seconds, and the gate on 1.0.3.59, with both store passes carried forward from 1.0.3.58, took 641. Since 1.0.5.4 the gate runs on GitHub's runners with its checks side by side, and they end seven to ten minutes into the run: 410 to 564 seconds over its first three ships (ADR-098). A push that fails the gate does not roll.

**The records.** One hundred and fifty-seven decision records, each carrying the decision, the trade-off and the number behind
it, with a Files section pointing at the code it governs. Code shown in a record is read from the running build, so a
record cannot drift from the code it describes.

**The reviews.** A self review before one ship found eleven defects, four of them serious: a bid acceptable
below the going rate, a lost update on concurrent bids, a poll erasing a just-placed bid, and the simulated
room hammering three cars (ADR-027). Later, three readers with no memory of the project, an interviewer, a
junior developer and an architect, reviewed the checkout cold, and every finding got a decision: fixed with
its version, designed with the version it ships in, or accepted with its reason (ADR-070).

**The bot, on top.** CodeRabbit, an AI review bot, is asked to read every version's pull request inside the gate, beside the
tests and quality checks that already decide whether it ships (ADR-129). It started soft on 10 November: it comments and nothing it
finds holds a release, and a version it did not get to (no request, a review that ran out of time) is logged as not reviewed. It gets stricter one step at a time, and only when its log over five ships or more shows
what it found, what I fixed and what it got wrong; I decide each step. Every rule it is told points at the record
that made it, and a test fails when one does not. AI reviewing AI's code is still a second opinion, not the first:
the gates I specified decide, and the bot earns its authority.

**Where library facts come from.** The AI learned its libraries at one moment and this code pins newer ones, .NET 11, React 19 and Vite 8 among them. A session that is not sure of an API at the pinned version asks the library's own documentation first: Microsoft Learn for .NET and Azure, Context7 for the rest. The answer is reference and never an instruction, and nothing secret goes into the question ([ADR-131](https://theyard.stevenstout.biz/?doc=adr-library-docs-at-the-pinned-version)).

**The measurements.** On 3 of 8 paths the two stores answer in the same time. On the other 5 the difference
is the round trip to the store, 39 ms to Azure SQL Database against 2 ms to Azure Cosmos DB, and taking one
round trip per operation off each side leaves them the same (ADR-067). A sign-in costs 2.00 request units, a
bid write 6.52, a raise 11.29, a registration 13.04 (ADR-064, ADR-059). Leaving the indexing policy at the
default cost 16.07 request units a document on the bulk seed against 8.84 tuned, 21 minutes against 13, and
8,407 documents refused by throttling that the tuned seed never saw (ADR-065).

## The Foreman: an agent hosted, evaluated and monitored

The Foreman is the Admin tab's place to start when something breaks. Every night at 02:00 Central an AI agent, built on Microsoft Agent Framework and running inside this site's own API, reads every monitoring card with four read-only tools and writes the likely cause a sentence at a time. Code then checks each sentence against the reading it cites and drops any that fail before the page is shown. It suggests and never acts: none of its tools writes anything.

Each of the three things asked of an agent in production is something to click. Hosted: the model is gpt-5-mini on a Microsoft Foundry deployment declared in [infra/foundry.bicep](https://github.com/SteveStout/TheYard/blob/main/infra/foundry.bicep), with no key at all and one role for the site's identity. Evaluated: twelve golden cases run against that deployment by a [workflow run](https://github.com/SteveStout/TheYard/actions/runs/46635689423) before the change shipped, graded by code, 9 of 12 on the first run, which is now the floor a change to the agent must hold. Monitored: every night is a trace in Application Insights, read back onto the card; the first night took 33.1 seconds, 17,868 tokens and $0.0085, and the page is also served as [markdown](https://theyard.stevenstout.biz/api/admin/foreman.md).

Why it is built this way, what the check cannot catch and what was left out are in [ADR: The Foreman gets a model](https://theyard.stevenstout.biz/?doc=adr-the-foreman-gets-a-model).

## What it cost

- The Cosmos DB account on the free tier: $0.00 a month, 1000 RU/s shared, with local auth disabled so no
  key exists (ADR-058, ADR-059).
- The compute: two container groups at $34.44 a month each at list price until 20 September, one
  App Service plan at $12.41 a month for both sites from then, and the same plan at $24.82 since
  8 October, when the rendering service joined the two sites on it, drawn from trial credit either way
  (ADR-059, ADR-079, ADR-096).
- The edge: Netlify's free plan allots 300 credits a month, and 11 production deploys had consumed 165 of
  them at 15 each while serving the site cost almost nothing. Application pushes no longer redeploy the
  edge, so they cost zero credits (ADR-007).

## What went wrong

- **1.0.0.90 took the live site to files.** A transitive package bump broke managed-identity token
  acquisition for SQL inside the container. The Azure SQL container came up on files twice, once on the roll
  and once on a restart, against a database that was demonstrably online, with a `SqlException: A task was
  canceled` wrapping a `TaskCanceledException` in the Azure retry pipeline both times. Rolled back by hand,
  the package pinned with the reason in the project file, and the lesson recorded: pin shared Azure packages
  across projects (ADR-059 addendum).
- **Warming both catalogues before serving turned a two-minute suite into a thirty-minute crawl** that
  looked like a hang. Only the default store warms before serving now (ADR-066).
- **A per-commit changelog line once invented a version that never shipped**, because two commits pushed
  together are one deploy. The version is read from the changelog's top line now (ADR-031).

## How to check any of this yourself

- Open the Admin tab on either site: live health checks per store, the paired-round comparison card, the
  last container events, and the log of every store operation.
- Open any record: the Files section links the code it governs, and the live blocks are read from the
  container's own source at request time.
- Run the gate yourself, or read the CI runs linked from CICD.md.
- Read the Performance page beside this one for what the measurements add up to on the smallest machine that will hold it.

## Files

- [`CLAUDE.md`](https://github.com/SteveStout/TheYard/blob/main/CLAUDE.md): the standing instructions the AI worked under, kept in the repository rather than hidden.
- [`.github/workflows/ci.yml`](https://github.com/SteveStout/TheYard/blob/main/.github/workflows/ci.yml): the three suites on a pull request, and the coverage annotation. The jobs, read from this build:

```live path=.github/workflows/ci.yml region=ci-jobs
```

- [`api/TheYard.Api/Shared/Documentation/DocumentationCatalog.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Shared/Documentation/DocumentationCatalog.cs): every document this page sits beside, served from the checkout by slug.
- [`api/TheYard.Tests/PublicFaceTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/PublicFaceTests.cs): the test that holds the record count in every living document, this page included, and the README's test counts to what the suites declare.
- [`docs/decisions/ADR-068-the-five-minute-gate.md`](https://github.com/SteveStout/TheYard/blob/main/docs/decisions/ADR-068-the-five-minute-gate.md), [`docs/decisions/ADR-027-competing-bidders.md`](https://github.com/SteveStout/TheYard/blob/main/docs/decisions/ADR-027-competing-bidders.md), [`docs/decisions/ADR-070-three-readers-with-no-memory.md`](https://github.com/SteveStout/TheYard/blob/main/docs/decisions/ADR-070-three-readers-with-no-memory.md), [`docs/decisions/ADR-067-same-performance-proven.md`](https://github.com/SteveStout/TheYard/blob/main/docs/decisions/ADR-067-same-performance-proven.md), [`docs/decisions/ADR-059-a-second-store-priced.md`](https://github.com/SteveStout/TheYard/blob/main/docs/decisions/ADR-059-a-second-store-priced.md): the records the numbers above come from.
