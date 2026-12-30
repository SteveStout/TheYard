# ADR: The box reports itself

Status: accepted, 2026-11-07, at 1.0.4.156. WickedAwsome, the Linux box that runs the job hunt's morning program and the Claude sessions that build this site, gets a card under Cloud infrastructure. Its own agent posts a snapshot once a minute and a live sample every two seconds to the site, behind the operator's key; the site holds them in memory and keeps one minute a snapshot in the plan container.

## Reading list

1. [ADR: One frame for every resource](https://theyard.stevenstout.biz/?doc=adr-one-frame-for-every-resource): the frame the card is drawn in, its dials, its rows and its readout.
2. [ADR: The Nightly Function on the Admin tab](https://theyard.stevenstout.biz/?doc=adr-the-nightly-function-on-the-admin-tab): the first card fed by a push with the operator's key, whose route this one copies.
3. [ADR: Every Claude lane reports its usage](https://theyard.stevenstout.biz/?doc=adr-every-claude-lane-reports-its-usage): a document held in this process and kept in the plan container under kinds of its own.
4. [ADR: Site activity, and the line an address does not cross](https://theyard.stevenstout.biz/?doc=adr-activity): why the box's posts stay out of the activity card, and why no address reaches the wire.

## In plain words

The job hunt does not only run in Azure. Every morning at six a program on a Linux box at home drafts and files, and the sessions that write this site run there too. Until now the Admin tab watched every Azure resource and said nothing about the machine the work actually runs on. Now the box sends the site what Linux's own System Monitor shows (each core, the memory and swap, the network, every disk and the array under them, both GPUs, every temperature and the services the job hunt needs) and the card draws it in the same frame as every other resource. If the box goes quiet for three minutes, its row turns red.

What that is worth: the one machine the job hunt cannot run without is watched the way the cloud is, and a failed disk in its array, a stopped service or a box that stopped reporting shows on the same tab, in the same colour, as a throttled database.

## Context

On 4 November Steve asked for "a module similar to this for wicked awsomse for our server because it dose support the yard's job hunt", then "also I want all information on the resources" and "any way we can make the monitors live like on linux resources", with a picture of System Monitor's Resources tab. The box is an i3-8350K with four cores, 32 GB, two RTX 2080s and a RAID0 of six SSDs with no redundancy (J:\server\DONE-2026-10-26.md): any one failing loses the system.

## Decision

1. **Push, not pull.** The box posts to the site; the site never reaches into a home network. One user unit, `theyard-box-agent.service`, runs a Python script with the standard library only, reading /proc, /sys, `df`, `nvidia-smi` and `systemctl`, with no package installed and no sudo.
2. **Two cadences, one connection.** Every two seconds a small live sample (each core, memory, swap, each interface's rates, each GPU's load) goes to `POST /api/admin/cloud/box/live` and lands in a ring of sixty in this process's memory; every thirtieth tick the full snapshot goes to `POST /api/admin/cloud/box/snapshot`. Both are behind the operator's key in `X-Admin-Key`, read from a file of mode 600 in the box owner's home, never in the repository, never logged. The agent posts to the web app's own name, not through the edge, so the stream costs no edge credits.
3. **Held in memory, kept a minute at a time.** The newest snapshot and the ring live in this process, which serves both names. The recorder keeps one minute per snapshot as `box-minute` and the snapshot's slow facts as `box-hour` in the plan container, which expires every document after thirty-one days, so there is no new container and no new kind of expiry.
4. **The red rule, with its guard.** No snapshot for three minutes turns the row "Is the box reporting?" red, which turns the card and its rail dot red. The silence is measured from the later of the newest snapshot (held or kept) and this process's start, so a roll, two to five minutes with nothing listening, never reads as the box being down. A live sample older than ten seconds reads blue on the live panels only.
5. **The thresholds are the box's own.** All cores amber at 70 % and red at 90 %, held fifteen minutes (the local gate takes the i3 to 100 % for about eight); memory 85 and 95; any file system 80 and 90; each GPU's memory 85 and 95; every temperature amber ten degrees under its sensor's own high mark and red at it, the marks read from the sensors and `nvidia-smi`, never typed; the array red at once when a member is missing or failed; a service that must run (the remote-control session, the J: mount, Tailscale, ssh and the 6 AM timer) red at once when it is not running, and amber when the morning run's last result failed. Sunshine is known to be off and reads as information.
6. **The box's posts are not visitors.** An accepted post under `/api/admin/cloud/box/` stays out of the request ring, the activity card and the kept log; a refused one stays in, because the operator's key was tried. Every request under that prefix is left out of Application Insights' request telemetry, so forty-three thousand posts a day spend nothing of its 0.1 GB daily cap.
7. **No address and no port on the wire.** The snapshot may carry where the box sits on a network; the card names interfaces by name only, and every word from the box passes one scrub (`BoxWords.Scrub`) that replaces any address and any port before it reaches a public page.

What was considered: Azure Arc (a sign-in on the box, more on the box, and Log Analytics ingestion billed), streaming the samples (the edge buffers a streamed answer, the option ADR-100 rejected) and a Cosmos DB kind of its own (the plan container already expires at thirty-one days).

## What holds it

`BoxSnapshotRulesTests` holds every rule's sentence, the list limits and the three handlers over the in-memory ports; `BoxCardTests` the eight rows waiting before a snapshot, the three minutes and the guard, each red case and the scrub; `BoxRoutesTests` the two posts' 401, 400 and 200, the anonymous live read, and both exclusions; `cloud.spec.ts` the card's eight rows in the one frame.

## Where it sits

The records and the rules beside them in the Domain's Admin feature, the ports and handlers in the Application's Cloud feature, and the source, the card, its rows, its words and its routes in the host's Cloud slice beside the network log's. The agent and its unit are in `scripts/box-agent/`.

```live path=api/TheYard.Api/Features/Admin/Cloud/BoxRows.cs region=box-rows
```

## Files

- [`api/TheYard.Domain/Features/Admin/BoxSnapshot.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Domain/Features/Admin/BoxSnapshot.cs) - what the box posts
- [`api/TheYard.Domain/Features/Admin/BoxSnapshotRules.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Domain/Features/Admin/BoxSnapshotRules.cs) - what it may hold
- [`api/TheYard.Application/Features/Admin/Cloud/BoxPorts.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Application/Features/Admin/Cloud/BoxPorts.cs) and [`BoxHandlers.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Application/Features/Admin/Cloud/BoxHandlers.cs) - the ring, the snapshots and the three handlers
- [`api/TheYard.Api/Features/Admin/Cloud/BoxCard.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Admin/Cloud/BoxCard.cs), [`BoxRows.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Admin/Cloud/BoxRows.cs), [`BoxSource.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Admin/Cloud/BoxSource.cs), [`BoxDrives.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Admin/Cloud/BoxDrives.cs) and [`BoxRoutes.cs`](https://github.com/SteveStout/TheYard/blob/main/api/TheYard.Api/Features/Admin/Cloud/BoxRoutes.cs) - the card and its routes
- [`scripts/box-agent/`](https://github.com/SteveStout/TheYard/tree/main/scripts/box-agent) - the agent, its unit and its installer

## Addendum, 2026-11-07 (1.0.4.157): the live panels

The card draws four live panels above its chart, as System Monitor's Resources tab draws them: each core, the memory and swap, the network and the GPUs, sixty seconds wide with now at the right, the cores, memory and GPUs as shares and the network scaled to the window's peak with the loopback left out. They read `GET /api/admin/cloud/box/live` every two seconds while the card is open and the tab is in view, and never while the tab is hidden; past ten seconds without a sample they say "no live sample" in blue. The poll's cost: an answer of about 2 KB every two seconds, about 3.5 MB an hour while the card is open, a few hundredths of the edge's hourly credits, and nothing while it is closed. The layout is `src/lib/box/boxLive.ts`, held by its Vitest file; `box.spec.ts` holds the four panels, the blue state where no agent posts, two to four reads in six seconds, and none while hidden.

## Addendum, 2026-11-19 (1.0.5.106): the swap is judged by paging, not by how full it is

In plain words: the box's swap row now goes amber when memory is actually under strain, not just because old pages are parked in swap.

On 19 November the row "Is the memory and swap fine?" read amber with 1.9 of 2.0 GiB in swap. The box had been up six days, with nothing swapping in or out, a memory pressure of 0 and 22 GiB available. No unit or container had a memory limit. The swap held idle pages: a 45-hour-old build node, the desktop apps and the browser. The row measured how full swap was, which says nothing about whether the box is short of memory. That was the wrong thing to measure (ADR-102, the addendum on the honesty rule).

From agent version 2 each snapshot carries:

- the bytes a second swapped in and out, averaged over five minutes;
- the kernel's memory pressure, as the share of the last five minutes some task waited on memory;
- the memory the kernel could hand out without swapping.

The row is amber when 1 MiB a second moves through swap, when pressure reaches 10 %, or when swap is 90 % full and less memory is available than it holds. Otherwise parked pages read green.

A snapshot from an older agent keeps the occupancy line and says it reads no paging yet. Swappiness and emptying swap need sudo, which the lanes do not have, so they are Steve's to run. `BoxRowsTests`, `BoxSnapshotRulesTests` and `CloudThresholdTests` hold it.

## Addendum, 2026-12-10 (1.0.5.324): the GPUs, read every ten seconds and named by card

In plain words: the box's GPU row and its "GPUs, live" panel now show what the two cards are doing, name each card by the job it has, and say when the cards were read.

What stopped being true: decision 2's "each GPU's load" every two seconds, decision 5's GPU temperature line ten degrees under the driver's slowdown mark, and the kept readings `gpu0` and `gpu1`. On 10 December at 11:09 CST the row read "fine" with GPU 0 at 0 %, 41 °C, 53 W of 215 W and GPU 1 at 1 %, 37 °C, 52 W of 245 W, while the box's guard log had the cards at 57 % and 81 %, 52 °C and 60 °C, 188 W and 153 W. The agent was posting on time; its GPU reading was not. It read the cards every `gpu_every` ticks with `tick % gpu_every == 1`, and set `gpu_every` to 1 when nvidia-smi answered in under 100 ms. Any number modulo 1 is 0, so after its first tick the agent never read the cards again. Every snapshot from 8 December's boot on carried the idle cards of that boot, before the caps were set, and 215 W and 245 W were the factory ceilings.

From agent version 3:

1. **Every five ticks, timed.** The agent reads the cards on the first tick and every fifth after it, every ten seconds, as often as the guard polls. Each card carries the moment it was read (`read_at`), so a reading that stops moving shows its age instead of passing for live.
2. **Named by UUID.** nvidia-smi's index order is not stable on this box: the cards changed slots on 8 December. The agent sends each card's UUID, and the site names it by role: `GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91` is "hot (bottom)" (factory 245 W) and `GPU-c4c738be-b518-0d74-66d4-73ac84e906e9` is "steady (top)" (factory 215 W, the desktop and Sunshine). The index is shown only as a detail. These two UUIDs are written in `BoxGpuRules`, the one place a fact of this box is typed, because a card's role is the owner's choice and the driver cannot report it.
3. **The cap, then the ceiling.** Power reads as the draw against `power.limit`, the cap the driver enforces now ("188 W of 220 W cap"), with `power.max_limit` after it as "factory 245 W". The caps helper moves the cap, so the cap is always read and never typed. The encoder's load (`utilization.encoder`) has its own column, because the re-encode service shows mostly there.
4. **Stale is said.** The row's answer and the live panel both say when the cards were read: "as of 11:09:33, 12 s ago", Central time. Past two minutes they read "stale" in amber, never fine. A snapshot from an agent before version 3 carries no read time, so its GPU row reads stale and says to install the new agent.
5. **The box's own lines.** A card is amber at 75 °C, the caps crawl's limit, or 85 % of its memory, and red at 80 °C, where the guard trips, or 95 %. A stale card that last read red stays red.
6. **History by role.** The kept minute holds `gpu_hot` and `gpu_steady`, each card's load found by UUID and only when it was read within two minutes of the snapshot. The card's sparks show both for the last hour, and its chart adds each card's load to the processor and memory for 24 hours, 7 days and 30 days. Minutes kept before version 3 hold no GPU history, because what they held was the boot's frozen reading.

The site judges what it is sent, so the page turned honest the moment this version rolled: agent 2's snapshots read stale. The figures turn live when `bash scripts/box-agent/install.sh` is run on the box, which needs the box owner's session; the installer now restarts the unit, because `enable --now` leaves a running agent on its old script. `BoxGpuTests` holds the names, the cap and the ceiling, the stale line, the thresholds and today's snapshot reading stale; `BoxAgentTests` runs the agent against an nvidia-smi on the path that answers at once, and holds the parse of a busy minute and a reading that moves; `boxLive.test.ts` holds the panel's names, its line that follows a UUID across an index change, and its as-of line.

## Addendum, 2026-12-11 (1.0.5.332): factory is the default limit, max is the highest cap

In plain words: the GPU row's POWER cell called the wrong figure "factory". It now shows the card's factory limit and, after it, the highest cap the driver accepts, each named for what it is.

What stopped being true: decision 3 of the addendum on the GPUs, which showed `power.max_limit` after the cap as "factory 245 W". `power.max_limit` is the highest cap the driver accepts, not the factory limit. On the box it reads 300 W for the hot card and 240 W for the steady one, so from 10 December the row read "226 W of 230 W cap · factory 300 W" and "153 W of 155 W cap · factory 240 W". The cards' factory limits, nvidia-smi's "Default Power Limit", are 245 W (hot) and 215 W (steady). The 245 W and 215 W in decision 2 and in `BoxGpuRules` were always the factory limits.

From agent version 4:

1. **The factory limit is read.** The agent adds `power.default_limit` as the last field of its nvidia-smi query and sends it as `power_default_limit_w`. It reads that figure from the end of the line and joins what is left as the card's name, so a comma in a name cannot shift a figure and a line without the field, or with "[N/A]" in it, still parses with the figure null.
2. **Each figure by its name.** The POWER cell reads the draw against the cap, then the factory limit, then the highest cap: "226 W of 230 W cap · factory 245 W · max 300 W". A figure the agent did not send is left out, so agent 3's snapshots read "226 W of 230 W cap · max 300 W" and the max is never called factory. The rule line under the answer ends "power is the draw against the cap the driver enforces, the factory limit and the highest cap the driver accepts beside it". Caps, factory limits and maximums are always read and never typed.
3. **A fresh reading says its seconds.** The row's answer said a reading 60 to 119 s old as "1 min ago", because the shared span words drop the seconds past a minute. A reading that is not stale now says its age in whole seconds, as the live panel does: "as of 19:41:10, 119 s ago". The stale line is unchanged: past two minutes it reads "stale, as of 19:41:10, 2 min ago" in amber.

Nothing is kept: the factory limit lives in the newest snapshot only, like the cap, so the kept minute, the 31-day history and both stores are unchanged. `BoxAgentTests` holds the thirteen-field parse, a twelve-field line and a name with a comma in it; `BoxGpuTests` holds each shape of the cell, the rule line and the as-of line at 119, 120 and 122 s; `BoxRoutesTests` posts the two figures and reads them back in the cell.

## Addendum, 2026-12-18 (1.0.5.374): agent version 5 carries the space keeper

In plain words: the box's snapshot now says what the space keeper knows, so the card grades the main disk on the keeper's own lines (ADR-102, the addendum "a red is earned", on the box's disk).

From agent version 5 each snapshot carries `space_keeper`: the keeper's `low_gb`, `high_gb` and `stop_gb`, read from the `LOW_GB, HIGH_GB, STOP_GB` line of the script its unit (spacekeeper.service) runs, so a change to the keeper's lines reaches the card without a change here; `space_low`, whether ~/media-work/status/SPACE-LOW exists; `unit_state`, the unit's ActiveState; and `free_b`, the free bytes on "/" by statvfs's f_bavail, the figure the keeper counts. A box with no keeper unit sends null, and so does every agent before version 5; the card then grades "/" on the file system lines and says the keeper's state is not read. The kept minute adds `root_free_gb` from the same figure. The figures turn live when `bash scripts/box-agent/install.sh` is run on the box. `BoxAgentTests` and `BoxRowsTests` hold it.

## Addendum, 2026-12-22 (1.0.5.385): the disks at the front, agent version 6 reads the media drive

In plain words: the box's second drive, the 20 TB media drive plugged in on 20 December, now has a reading of its own, so the card can show both drives' space first (Steve, 22 December: "we want to bring hardrive space to the front").

From agent version 6 each snapshot carries `media`: `mount`, `size_b`, `used_b` and `free_b`, df's own size, used and avail for the file system whose mount point is `/mnt/mediastore` (MEDIA_MOUNT in the agent, `BoxDrives.MediaMount` on the site). The agent asks df for that mount and keeps the line only when its target is the mount itself, so a drive that is not mounted reports null rather than the file system above it, and the device name is never what it looks for, because a device can move between boots. Every agent before version 6 sends no `media`. The kept minute adds `disk_media`, the media drive's share used, beside `disk_root`, so its history starts the minute agent 6 reports and nothing earlier is invented.

`BoxDrives` reads each drive once, its share, its sizes, its free space (the keeper's count on "/", df's avail on the media drive), its tone and its words, and every part that speaks of a drive reads it from there: "/" on the keeper's lines (the addendum of version 5), the media drive on the file system lines, amber from 80 % and red at 90 %. Until agent 6 reports, the media drive reads information, "not read", and never fine. The figures turn live when `bash scripts/box-agent/install.sh` is run on the box. `BoxAgentTests`, `BoxDrivesTests` and `BoxSnapshotRulesTests` hold it.

## Addendum, 2026-12-22 (1.0.5.386): the disks at the front of the card

In plain words: the WickedAwsome card now opens on its two drives' space, ahead of the processor, and the rail reads both (Steve, 22 December: "also for the two drives I want to see their % of space", "we want to bring hardrive space to the front").

The card's answer gains four parts no other card sends. `lead_dials`: a dial a drive, "/" then the media drive, drawn by CardShell in a row of their own above the two dials, each a copy of the Memory dial's panel (name, ring, its lines, big figure, used of size, the hold line and an evidence line), with no sparkline. "/" carries one amber tick, "low N %", where the space keeper's low line of free space sits on that disk: 100 less the keeper's LOW as a share of the disk's size, both read from the snapshot. The media drive carries the file system lines, amber 80 % and red 90 %. Each lead dial carries its evidence at every tone, green included: what is free and why it is fine, or what it needs, then its line from the rules table (CardEvidence). `day_tile`: "Disks, live, the last 24 hours", drawn among the live panels right after the memory, each drive's share over the last day of kept five-minute buckets on 0 to 100 %, its figures the dials' own readings to one place; a drive not reported draws no line and its legend says why. `rail_figures` and `rail_title`: a card may now declare more than one figure for the rail (ADR-102's frame, CardFrame.Complete); the box declares its two disk dials' figures, "37 % · 8 %", and its title names both drives. Every other card still prints its first dial's figure, and the dot is still the worst part on the card.

One reading a drive (BoxDrives): the dial, the disks row's tone and detail, the media drive's line in its table (its share and its State cell, "mounted at /mnt/mediastore, about N GB free"), the tile's figures and the rail all print it, and `BoxDisksTests` feeds a df line that disagrees with agent 6's reading and holds every part to agent 6's. No tone got kinder: before agent 6 reports, a media drive past its line in df's list still turns the row. The rules table gains an entry for each new graded part, and a level "none" for a part with no line of its own (the tile, the State cell); `CardRulesTests` and `CardContractTests` hold them.

## Addendum, 2026-12-22 (1.0.5.387): the two disk charts

In plain words: the card's history charts gain a chart a drive, so how full "/" and the media drive have been reads over the same window as the processor and the memory (Steve, 22 December: "also for the two drives I want to see their % of space").

`BoxDisks.History` makes each drive's series from the kept minutes, `disk_root` and `disk_media`, through the same window and buckets as every other series on the card (ResourceView.Series), as a panel of its own after the GPUs. A series may now say it carries no lines of its own (`marks: false`), its colour, the hook the mock names it by, and what its panel says when it has nothing yet (`empty`): the disk charts draw no amber or red line, no deploy shading and no roll or Azure markers, because a deploy does not move a drive's space and a drive's line is its dial's and the rail's, and the media drive's chart reads "history starts when agent 6 reports" until a kept minute carries `disk_media`, so nothing earlier is invented. The rules table names each chart with the level "none"; `BoxDisksTests` and `CardContractTests` hold them.

## Addendum, 2026-12-23 (1.0.5.395): the rail back on the processor, the drives' sizes, and one colour a drive

In plain words: the WickedAwsome rail line reads the processor again, every place the card names a drive prints how big it is, and each drive keeps one colour wherever it is drawn (Steve, 23 December: "I wanted that CPu", "I wanted one of these for size", "I can't tell whitch is whitch drive", "you should know how big the array is", "that way we know total size and for graphs we know how full each drive is % wise").

The rail: the box no longer declares `rail_figures`, so CardFrame prints its first dial's figure, the processor's, as on every other card; its `rail_title` names the processor and both drives with their sizes ("WickedAwsome: processor 81 %; disks: / 42 % of 2.7 TiB, media drive 9 % of 18.2 TiB"). The disk dials are still first on the card, and a card may still declare rail figures: none does. The figure and the dot now agree whenever the processor sets the card's tone.

The labels: each drive's one reading (BoxDrives) carries a long label built from the snapshot, "/ (RAID 0, 6 disks, 2.7 TiB)" and "media drive (18.2 TiB, sold as 20 TB)": the level from the array's state, the disks from its members, the size from df in TiB to one place, and "sold as" from the size over 10^12 bytes. A part the snapshot does not carry is left out, never typed, and "SSD array" is gone because nothing in the snapshot says SSD. The array's size is its file system's as df reports it; the raw array size needs sudo and is not read. The dials ("Disk /, RAID 0, 6 disks, 2.7 TiB", "Media drive, 18.2 TiB (sold as 20 TB)"), the day tile's key, the two history panels and the disks row print it; the dial's name still opens "Disk /," and "Media drive," so the evidence and the chips find the same part.

No size tile. The prompt this was built from drew a sixth live tile, each drive's space used of its total on one scale; Steve, 23 December, before it shipped: "Merge". The totals live in the labels instead, so the percent tile's key, the dials, the two history panels, the disks row and the rail's title each say how big a drive is beside how full it is, and the live tiles stay five. The graphs stay in percent.

One colour a drive: "/" is teal and the media drive gold, the live tiles' own series tokens, in the percent tile and both history panels, read from one list on the page (src/lib/box/boxDisks.ts) by the drive's key, which each history series now carries (`drive`) in place of the shared colour index both used to be drawn in. The dials' arcs are tones and do not move. Every tile's key and figures are the one series key (ADR-080's addendum on it), each chip the colour its line is drawn in, and the chart's legend no longer names a series by a colour.

## Addendum, 2026-12-29 (1.0.5.432): the temperatures on dials and in the chart

In plain words: the WickedAwsome card shows how hot the processor and each GPU are, on three dials with their max and their 30-day high, and in three chart panels kept for 30 days (Steve, 29 December: "On this page how hard would it be to add CPU and gpu temps with charts", "I would want to keep 30 day history of both", "Yep and dials, as we should have max temp for all 3").

Two new readings in every kept box-minute, `temp_gpu_hot` and `temp_gpu_steady`: each card's temperature found by its UUID role (BoxGpuRules.Hot, BoxGpuRules.Steady), never by nvidia-smi's index, and null when the card's reading is stale, exactly as each card's load is kept. The processor's `temp_cpu` was already kept. Nothing is back-filled, so the GPUs' history starts with the first minute this version keeps. No new container, route or write: two more numbers in the minute already written, under the container's own thirty-one days. The box agent is not changed; the snapshot already carried every figure.

The dials (BoxTemps): `temp_dials`, a third list of dials beside `dials` and `lead_dials`, drawn by CardShell in a row of their own after the Processor and Memory row: "CPU temperature", "Hot GPU (bottom)" and "Steady GPU (top)". Each reads the newest snapshot, in degrees on a 0 to 100 °C ring. The processor's max is its package sensor's own high mark and its amber line ten degrees under it (CloudThresholds.BoxTemperatureUnder), read from the snapshot and never typed; a sensor with no high mark draws no marks and is never lit. A GPU's lines are the guard's, amber 75 °C and max 80 °C (BoxGpuRules.Temperature), not the sensor's own 97 °C. The line in the ring is the 30-day high, the month's peak or the reading now when that is higher, and the dot sits at it, past the max tick when that is true. The colour is held fifteen minutes on the kept minutes like every minute dial, and a dial with a reading but under fifteen kept minutes is gray. The sentence under each says where its lines come from ("Amber and max come from the sensor's own high mark.", "Max is where the GPU guard trips."); lit, it is the rules table's action and line. The temperature dials colour the card the way the drive dials do, and add no rail figure, sparkline or threshold chip.

A unit: a dial and a series may carry `unit`, "°C" on these six parts and absent everywhere else, where it means percent. With it the dial names its lines "amber 76°" and "max 86°", its high dot's title reads "30-day high: 91 °C", and a panel prints "0 °C", "now 67 °C" and "max 80" on the same 0 to 100 scale.

The panels: "CPU temperature", "GPU hot (bottom) temperature" and "GPU steady (top) temperature", after the two GPU loads and before the drives, each against its dial's lines, with no rolls and no events (a roll does not move the box's heat), each in its part's load colour (`shade`). The chart's title names the temperatures and its legend says what the scale and max are. Two line labels closer than they print (the GPUs' 75 and 80) move apart; the lines do not. Before a reading the panel's head says when its history starts ("history starts with the box's first snapshot", "history starts with the next kept minute"); while the history is younger than the window, the panel says inside its frame on which day it starts ("history starts Tue 29"), the media drive's panel included. Every panel's newest figure stays on one line on a phone.

Before the first snapshot every new part says what it waits for: a dial reads "not read" in gray, keeps its 30-day high when one is kept, and says "Not read: waiting for the box's first snapshot"; a stale card says its reading is over two minutes old, and a snapshot with no package sensor says "no sensor read". The rules table gains an entry for each new graded part and each panel; `BoxTempsTests`, `CardRulesTests`, `CardContractTests` and box.spec hold them.

## Addendum, @DATE@ (@VER@): the processor's max is its critical mark, a GPU's is NVIDIA's limit

In plain words: the temperature dials ran too low. The processor's max read 86 °C and each GPU's 80 °C; the processor is built for 100 °C and each card for 88 °C, so the card turned amber at 76 °C with nothing wrong (Steve, 29 December: "One thing I thought CPU max was higher check intel soecs", then "Fix the dials and make note if we adjust we have to change the page").

What stopped being true: the addendum above, "the temperatures on dials and in the chart", says the processor's max is its package sensor's own high mark, a GPU's lines are the guard's 75 °C and 80 °C, the sentences under the dials read "Amber and max come from the sensor's own high mark." and "Max is where the GPU guard trips.", and a dial names its lines "amber 76°" and "max 86°". All of that stopped being true with this version.

What was read: on the box, /proc/cpuinfo names an Intel Core i9-9900K and coretemp states high 86 °C and critical 100 °C on the package and all eight cores; Intel's page for the part states TJUNCTION 100°C. 86 is the sensor's warning level, not its limit. nvidia-smi -q on both cards states "GPU Max Operating Temp: 88 C", "GPU Slowdown Temp: 97 C" and "GPU Shutdown Temp: 100 C", and NVIDIA's compare page gives the RTX 2080's Maximum GPU Temperature as 88.

Now: the processor's max is its package sensor's own critical mark, its amber 10 °C under it (CloudThresholds.BoxTemperatureUnder), 100 and 90 today, read from the snapshot and never typed; a sensor that states no critical mark falls back to its high mark, and one with neither draws no marks and is never lit, as before. The sentence under it reads "Max is the sensor's own critical mark; amber is 10 °C under it." A GPU's max is the maker's limit for the card, BoxGpuRules.Limit, 88 °C for a card whose name holds "RTX 2080" with both sources in its comment, and the driver's own slowdown mark for any other card; its amber stays the caps crawl's 75 °C. The agent sends the slowdown and shutdown marks, not the 88, and is not changed. A GPU dial whose card is not read draws no lines, since no card names its limit. The sentence reads "Max is NVIDIA's 88 °C limit for the card; the GPU guard steps in at 80 °C." The guard's 80 is not the dial's max: it is where the box stops the upscaling to keep the card well under its limit, and the "What are the GPUs doing?" row and the guard keep 75 and 80.

The chart panels draw each dial's lines, so the processor's panel reads amber 90 and max 100 and each GPU's amber 75 and max 88. The "How hot is it?" row reads every coretemp or other sensor amber 10 °C under its critical mark and red at it (its high mark when it states none), and a GPU sensor ("GPU 0", matched to the snapshot's card by its index) amber at 75 °C and red at the card's limit; a GPU's marks cell reads "limit 88 °C, slows at 97 °C, shuts off at 100 °C". The legend, the rules table's four temperature entries and the tests that quoted the old figures say the same in the same version, which is the rule this addendum records: a dial's number, line or colour never changes alone, and every sentence, row, rules entry, chart label, test and record that quotes it changes with it. BoxTempsTests, BoxRowsTests and BoxCardTests hold it.
