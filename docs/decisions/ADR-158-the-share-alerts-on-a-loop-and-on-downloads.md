# ADR: The share alerts on a loop and on downloads

Status: accepted, 2026-12-12, at 1.0.5.342. Step 6 of the share fix Steve approved on 12 December 2026 ("I approve all"), after a review of the share's bill that read every number below from Azure Monitor and Cost Management.

## Reading list

1. [ADR: The tracker merger runs in Azure](https://theyard.stevenstout.biz/?doc=adr-the-tracker-merger-runs-in-azure): where the transactions alert and its 20,000 line came from, as "about four times a quiet hour".
2. [INC-001: The share that billed for looking](https://theyard.stevenstout.biz/?doc=inc-001-the-share-that-billed-for-looking): the October walk the first alert was written for.
3. [ADR: One frame for every resource](https://theyard.stevenstout.biz/?doc=adr-one-frame-for-every-resource): the share card, whose transactions dial reads the alert's line from Azure and is never typed.

## In plain words

The job-hunt share's alert emailed past 20,000 calls an hour. An ordinary hour of lanes now makes 30,000 to 37,000 calls and costs under 3 cents, so the line was passed all day and stopped meaning anything. It moves to 150,000, four times a busy hour and above every hour seen. The thing that did cost money in November was not calls but downloads: the house read gigabytes an hour through its mount, past the month's free 100 GB. A second alert now emails when more than 5 GB leaves the share by SAS in one hour.

## Context

- **The calls.** The 20,000 line was written in October, when a quiet hour was about 5,000 calls. On Friday 11 December the share took 708,288 calls, its most in a day, for $0.57 all in. The busiest single hour in the 24 hours read on 12 December was 121,710 calls, and it cost under 20 cents. The share card read the last sixty minutes at 162 % of the line on an ordinary Saturday morning.
- **The money.** The subscription ran about $1.92 a day until 16 November and about $26 more over the next fifteen days. The storage account carried it, and the meter was the house's downloads by SAS past the free 100 GB, at $0.087 a GB. In the week read on 17 November five single hours carried 11.19 to 15.80 GB each; the next largest hour was 1.66 GB. A few thousand reads of megabytes each is a search or a copy reading the share's archives through the mount.
- **What an alert costs.** A metric alert rule is about $0.10 a month for each series it watches.

## Decision

1. **The calls line is 150,000 an hour** (`transactionsPerHour` in `infra/jobhunt-alerts.bicep`). An hour at the line costs at most $0.23 with every call priced as a write, so it fires on a loop that does not stop, not on a burst. The rule, its window (one hour), its frequency (every fifteen minutes) and its action group are unchanged.
2. **A second rule, `alert-jobhunt-share-egress`,** on the same file service: the metric `Egress`, total over one hour, every fifteen minutes, filtered to the `Authentication` dimension `SAS`, over `sasEgressBytesPerHour` (5,000,000,000 bytes). It catches each of November's five hours and none of the rest of that week. Account-key egress (the Function and the nightly runs, inside Azure, 7 to 18 GB a day) is left out on purpose: it did not move the bill.
3. **No page changes.** The share card reads the calls line from the rule in Azure, so its dial reads against 150,000 after the deploy by itself.
4. **Deployed by hand,** as the template always has been: Incremental into RG-JOBHUNT-SS, with the address passed at deploy time and never written here.

`TemplateTests` holds the default of 150,000, the new rule with its metric, its SAS dimension, its window and frequency and its action group, and the template's list of resources.

## Consequences

- The transactions email now means a loop. A busy day of lanes no longer trips it.
- A search or a copy that reads the whole share through the mount emails at the first fifteen-minute check after its last sixty minutes pass 5 GB, the same hour, not the bill a day later.
- About $0.10 a month more for the new rule.
- Undo: redeploy the template with `transactionsPerHour=20000` to put the old line back, and delete `alert-jobhunt-share-egress` to remove the new rule.

## Where it sits

Outside the rings: two metric alert rules in Azure Monitor on the job-hunt storage account's file service, in a template of their own that is deployed by hand. No code in the API, the Function or the page changes, and nothing is stored.

## Files

- [`infra/jobhunt-alerts.bicep`](https://github.com/SteveStout/TheYard/blob/main/infra/jobhunt-alerts.bicep): the calls line and the SAS egress rule.
- [`functions/jobhunt.Tests/TemplateTests.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/jobhunt.Tests/TemplateTests.cs): what holds them.
- [`docs/hosting/WHAT-IS-WATCHED.md`](https://github.com/SteveStout/TheYard/blob/main/docs/hosting/WHAT-IS-WATCHED.md): the table of what emails, with both lines.
