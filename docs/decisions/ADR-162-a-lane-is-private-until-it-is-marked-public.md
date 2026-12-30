# ADR: A lane is private until it is marked public

Status: accepted, 2026-12-29, at 1.0.5.427. Steve approved the software factory page on 29 December 2026, 15:23 CST ("Code this now and I'll review when done, this is a good first step and is enough for now"), and this record is the rule that page is built under. It lands first, alone, so nothing about a lane is public before the rule is.

## Reading list

Read on 29 December 2026.

1. [ADR: Every Claude lane reports its usage](https://theyard.stevenstout.biz/?doc=adr-every-claude-lane-reports-its-usage): the usage documents and the public card this record changes.
2. [ADR: Coding lanes run in a sandbox on WickedAwsome](https://theyard.stevenstout.biz/?doc=adr-coding-lanes-run-in-a-sandbox-on-wickedawsome): where a lane runs, and the header block the dispatcher reads.
3. [ADR: The box reports itself](https://theyard.stevenstout.biz/?doc=adr-the-box-reports-itself): the agent on the home server that will carry the public lanes to the site.

## In plain words

The dispatcher on the home server runs more than this site's code. The same machine runs work whose lane names name employers, recruiters and people. A page about the factory must add nothing private to what is public already, including from a lane somebody forgot to think about. So a lane is private unless its header says otherwise, and the one public card that already named every lane stops doing so.

## Context

- **The usage card named every lane.** The dispatcher posts each run's usage with the lane `dispatch` and the lane's own name, lower-cased with its digits taken out, as the run's mode. The public Claude usage card printed that mode in its runs table and in its last-run line, at every window (read live on 29 December 2026: 24 hours, 7 days and 30 days). Its slot column is the run's time of day, HH:MM, and names nothing; the run column is a session id.
- **A list of names to scrub is never finished.** The next lane brings the next name.

## Decision

1. **Opt in, never opt out.** A lane appears on a public page only when its header carries a `Public:` line with a title written for a visitor. `Public_area:` picks its drawing and `Public_note:` may add one sentence. Without `Public:` the lane is private. The words are joined with an underscore, never a hyphen, because the dispatcher's header reader stops a key at a hyphen.

   ```text
   Lane: example1230
   Public: Search indexing
   Public_area: Search
   ```

2. **A private lane sends nothing about itself.** No title, time, slot, model, minutes or version leaves the home server for it; only how many private lanes are running. Its stopped runs and versions show as one count a day, with no time.
3. **A fixed list of fields leaves the box for a public lane.** An opaque run key, the public title, area and note, the model, state, queued, started and finished times, the step and steps of its plan, the attempt, the version, the landed commit and its gate run ids (so a stopped run can be matched without the lane's name). Never the lane's name, prompt, approval line, notes, progress sentences or log.
4. **Checked twice.** The box agent builds the list; the API accepts only those fields, limits each one's length, and drops the rest.
5. **The box agent writes each title it sends to its own journal**, so what left the box can be read back.
6. **Past versions** show a title only when `data/factory-public.json` lists them, and that file is reviewed like code.
7. **The usage card follows the same rule, from this version.** The card's source reads every `dispatch` document back with its mode as "not listed" (a dry run as "not listed (dry run)"), in the one place the card's documents come from, so no window of the card's JSON carries a lane's name. Every other lane's mode is its own word and is unchanged.

Decision 7 lands in this version. Decisions 2 to 6 are held by the box agent and the factory API, which arrive with the factory page's own record; until then nothing reads a `Public:` line and nothing about a lane is sent.

## A shipped page

A lane page prints its own plain sentence. It never links into the changelog, which holds entries for unlisted work.

## Not chosen

- **Scrubbing names out of free text.** A block list misses the next new name.
- **Publishing by a lane's `scope` header.** A missing or wrong header would publish by accident.
- **Showing private versions as cards.** The version number leads to a public commit that says what it was.
- **Hiding the slot column instead of the mode.** The slot is a time of day; the mode is where the name was.

## Consequences

- A new lane is invisible until someone writes its title. That is the intended failure.
- The usage card's runs table still lists every dispatch run, its tokens, time and cost; only its mode reads "not listed".
- This rule covers what the site serves. It does not change what the public repository and its changelog already say.

## Holds it

`ClaudeCardPrivacyTests` posts dispatch runs whose modes carry a made-up company name and reads the card's JSON at 24 hours, 7 days and 30 days: the name is in none of them, the mode reads "not listed", a dry run keeps its mark, and another lane's mode is untouched. The box agent's test and the factory API's test land with the factory page.

## Where it sits

The Api ring's Claude usage card reads its documents through one source, and the rule sits there, as a projection of each document before any view draws it: Single Responsibility, one place decides what the card may show. No port, no store and no document changes; what is kept is what the dispatcher posted. A lane the operator wants shown is given a `Public:` line; nothing here changes for it.

## Files

- [`api/TheYard.Api/Features/Admin/Cloud/ClaudeSource.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Admin/Cloud/ClaudeSource.cs): `Listed`, the dispatch run's mode read back as "not listed".
- [`api/TheYard.Tests/ClaudeCardPrivacyTests.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Tests/ClaudeCardPrivacyTests.cs): what holds it.
- [`CLAUDE.md`](https://github.com/SteveStout/TheYard/blob/main/CLAUDE.md): the header lines a lane carries to be public.

## Addendum, 2026-12-29 (1.0.5.429): decisions 2 to 6 land with the factory page

The sentence above that "until then nothing reads a `Public:` line and nothing about a lane is sent" stopped being true with this version, when ADR: The software factory is a page of its own landed. From it the box agent reads each running and finished lane's `Public:`, `Public_area:` and `Public_note:` lines; a lane without `Public:` is counted in `private_running` and nothing else of it is read (decision 2). It sends the fixed list of decision 3, under an opaque run key, and the API's `FactoryRules` admits only those fields, each held to its length and its characters, and drops the rest (decision 4). The agent prints each new public title it sends to its journal (decision 5). `data/factory-public.json` titles the versions from before the page (decision 6). The gate's reds file names the branch it ran on; the API reads only the run id, the time and the failed jobs from it, so a stopped run is a row only when a public lane's own gate runs hold its id. `FactoryAgentTests`, `BoxAgentTests`, `FactoryHandlerTests` and `FactoryLedgerTests` hold it, with made-up names.

## Addendum, 2026-12-29 (1.0.5.433): every version with its commit, one count, and the header on every site lane

Decision 3's list gains one field for a public lane: `versions`, every version its ready branches landed in this run, each with its landed commit, oldest first and at most twenty; `version` and `commit` stay as the newest of them. A run is the lane and the time it started, so a rerun of a lane starts with none of the old run's versions. The reading gains one count and nothing else: `theyard_running`, how many running lanes have `Scope: theyard` in their header, public or private. `private_running` now counts only the private lanes among those, so a job-hunt or media lane is in neither number. No name, title or other field of a private lane is added. `FactoryRules` admits each version as the changelog writes one and each commit as seven to forty hex digits, and drops the rest.

From this version every `Scope: theyard` queue item carries `Public:`, `Public_area:` and `Public_note:`, with no person, employer or company named in them. A lane without them stays private, and a title is never made from a lane's name. `FactoryAgentTests` and `FactoryVersionsTests` hold it, with made-up names.

## Addendum, 2026-12-30 (1.0.5.434): the In progress tag reads the count alone

The In progress tag beside every link to the factory (ADR: The software factory is a page of its own, the addendum on In progress) reads `theyard_running` and nothing else, so a private lane building this site lights it as a public one does, and says no more about itself than the count already does.

## Addendum, 2026-12-30 (1.0.5.436): a run's commits are the ones the cop answered after it started

"A run is the lane and the time it started" was not enough by itself. The agent lists a lane's ready refs while it runs, and a ref an earlier try of the same lane left behind (a red one is never deleted) was taken as the rerun's own, so a rerun read stopped on a gate it never ran. From this version a ready commit belongs to a run only when the cop's newest status on it was written at or after the run started; one the cop has not answered yet counts as waiting at the gate until it does. Agent 9. `FactoryAgentTests` holds it, with made-up names.

## Addendum, 2026-12-30 (1.0.5.441): a release's version, time and results are public

Decision 2's "its stopped runs and versions show as one count a day, with no time" stopped being true for releases and stops with this version. ADR: The factory page leads with the gates makes the version, the time, the check results and the gate run id public for every release and every stopped run, private lanes' included, because proof of each release is the point of that page. A private lane's name, title and note stay private, and nothing else about it leaves the box. New rows of data/gate-reds.json and the reds of data/test-results.json name no lane from this version; older rows keep what they hold. `FactoryReleasesTests`, `GateCardsTests`, `GateRedsTests` and `TestResultsWriterTests` hold it.
