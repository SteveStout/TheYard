# ADR: The reply pass screens before it drafts

Status: accepted, 2026-12-01, at 1.0.5.218. Ships with REPLY_SCREEN in shadow; a check three days after the landing turns it on when no sender with a call, an interview or a submittal is among what it would have screened.

## Reading list

1. [ADR: The network log drafts, Steve sends](https://theyard.stevenstout.biz/?doc=adr-the-network-log-drafts-steve-sends): the reply pass this screen stands in front of, and why nothing on it sends.
2. [ADR: The tracker merger runs in Azure](https://theyard.stevenstout.biz/?doc=adr-the-tracker-merger-runs-in-azure): the tracker the verdicts are read from, and the spool a screened message's row is dropped in.
3. [ADR: Automated tests never touch a real database or permanent storage](https://theyard.stevenstout.biz/?doc=adr-automated-tests-never-touch-a-real-database-or-permanent-storage): why every test here runs on a throwaway folder and a fake inbox.

## In plain words

Every five minutes the job hunt's Function reads the inbox for a person writing on a job thread and queues a model to draft Steve's reply. The checks for a scam already existed: a blacklist he keeps, a red flag verdict lanes write into the tracker, a fit line a script prints. None of them stood in front of that path, so a sender the tracker had already marked red still got a reply drafted, sometimes four times. Now the pass asks first. A message that a check holds gets no draft, no line on his card and no question; it is written down with its one reason, and once the switch is on it also leaves his inbox the way the sweep archives mail, never deleted. The morning card ends with one line naming what was held back, so he can ask for anyone back in one word.

## Context

The verdicts were reached and then not used. The dispatcher's fit gate read the lane's note after the draft was already in Gmail; the reply item's steps never ran the fit line; the Function's blacklist reader was used by the pounce, the network log and the leads harvest, and not by the reply pass. Scams in this market also arrive as first contacts the tracker has never seen: gig-work blasts at an hourly rate well under a salary, an identity check asked for before any role is named, the same subject three times in two weeks.

## Decision

1. **One function, ordered checks, one reason.** ReplyScreen.Judge runs before a marker or an item is written; the first check that holds is the reason logged.
   - Check 1, the blacklist, on every person's message: BLACKLIST.md names the sender's address (or a company row's "any @domain"), the sender's name, or the company the tracker gives the address or its work domain.
   - Check 2, a verdict already reached, on a job thread: a tracker row of the last 180 days that holds the address, or whose Company is the sender's, carries RED FLAG: RED, F3 DECLINED or CANDIDATE-PAID; a SCREEN-ALLOW row for the address as new or newer lifts it. Reason: red: carried from Count n.
   - Check 3, first contact, only on a job thread Steve has never written in: F1 a personal mail domain on a message whose subject or signature names a firm; F2 Gmail filed it in Spam; F5 an identity detail, a fee, a resume rewrite or a benchmark asked for with no role or requisition named; G1 gig work (an AI trainer, data annotation or labeling, voice recording, an hourly figure under 30 dollars, a referral link); G2 the same subject from the same company a third time in 14 days. One point each; two screen it; one rides in the marker as flags= for the drafter.
2. **What a screened message leaves.** With REPLY_SCREEN on: no marker, no item, no draft and no card line; one row in the tracker's spool (once a company in 30 days, so a blast's later copies get the log line only), one line in inbox-pass/screened/<day>.tsv, and the INBOX label removed and read back. Any other value, unset included, is shadow: one line in inbox-pass/would-screen/<day>.tsv, and the pass does exactly what it did before.
3. **The item's first step.** Before any reading for voice the drafter runs fit_line.py and scores the red flag line, and puts both lines first in its note. Exit 2 or RED writes no draft and one screened file, which the placing pass reads and records as the screen records any message. YELLOW or a flag drafts as before, the two lines first in what it leaves for Steve.
4. **An identity ask before a named role** is not red by itself from a firm the tracker knows. The drafter is told his standing answer: identity details and references wait until a specific role is on the table; the draft asks which role and what range and never states an identity detail.
5. **The port.** The reply pass is handed the archive alone (IMessageArchive, which IInbox now extends), so it still cannot send, draft outside a thread, trash or delete.

## What holds it

`ReplyScreenTests` (each check and its reason, the 180-day window, an allow row, a relay read by the person's name, each first-contact flag alone and two together, a thread Steve wrote in, the switch, the card's tally) and `ReplyScreenPassTests` (on and shadow through the whole pass on a throwaway folder and a fake inbox: a blacklisted sender, a carried verdict on two copies with one row, a flag in the marker, an identity ask drafted, the item's screened close, the item's first step), with `MergerHealthTests` and `TemplateTests` for the switch; every name in them is invented.

## Consequences

- What reaches Steve is one closing line on the card, Screened out (n): company reason, read from yesterday's and today's files. Nothing is pushed and nothing asks.
- The blacklist reader now also reads the addresses its rows write out; the gates that already used it are unchanged, since they call Hit, not HitAddress.
- The seen file (inbox-pass/screen-seen.tsv) grows by one line a first contact on a job thread; it is the blast count's memory.
- A polite no to a red sender (a later lane's class C) is not sent from here; until it exists a red message is logged and archived only.

## What would change it

A sender with a call, an interview or a submittal on the tracker appearing in the would-screen files: the check that let it through is narrowed before the switch goes on. A drafted reply to a sender the tracker had already marked red after the switch is on: the check that missed it is widened. A polite-no lane landing: a red message is handed to it instead of only archived.

## Where it sits

The checks are pure Domain code in the Ats slice (`ReplyScreen`, `FirstContact`), with no clock and no I/O, so each is tested on invented rows; the share reads and writes are one Application class beside the reply pass (`ReplyScreenPass`), and the Gmail archive is a port of one method that the inbox adapter already had. The card's tally is its own Card-slice reader of the screened files, so no slice reads another. It serves single responsibility (Judge decides, the pass records, the card shows) and keeps the reply pass's one-write port: it still cannot send.

## Files

- [`functions/JobHunt.Domain/Features/Ats/ReplyScreen.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/ReplyScreen.cs) - the checks in order, the switch, the row and the line
- [`functions/JobHunt.Domain/Features/Ats/FirstContact.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/FirstContact.cs) - the first-contact flags and the blast count
- [`functions/JobHunt.Application/Features/Ats/ReplyScreenPass.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Application/Features/Ats/ReplyScreenPass.cs) - the share reads, the records and the archive
- [`functions/JobHunt.Application/Features/Ats/ReplyDrafts.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Application/Features/Ats/ReplyDrafts.cs) - where the screen runs, before any marker
- [`functions/JobHunt.Application/Features/Ats/ReplyDraftPlacer.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Application/Features/Ats/ReplyDraftPlacer.cs) - an item's screened close
- [`functions/JobHunt.Domain/Features/Ats/ReplyDraft.Item.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/ReplyDraft.Item.cs) - the item's first step and the identity answer
- [`functions/JobHunt.Domain/Shared/Companies/Blacklist.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Shared/Companies/Blacklist.cs) - the addresses and domains a row writes out
- [`functions/JobHunt.Domain/Features/Card/TodayScreened.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Card/TodayScreened.cs) - the card's closing tally
- [`functions/jobhunt.Tests/ReplyScreenTests.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/jobhunt.Tests/ReplyScreenTests.cs) - the test

## Addendum, 2026-12-08 (1.0.5.304): a red sender gets the short decline

What stopped being true: that a red message is only logged and archived until a polite-no lane exists (Consequences, the fourth line). With REPLY_SCREEN on, a message held by a carried verdict or two first-contact flags is also handed to the decided nos as class C (ADR: A decided no sends itself): one DECLINE-v1 with the RED reason line and no question, after every gate, once per company in 30 days, so a blast's later copies get nothing. A blacklisted sender still gets no reply at all. In shadow it is written as the would-send only. ReplyDeclineTests holds it.

## Addendum, 2026-12-08 (1.0.5.305): a lower level is answered with the role he applied for

What stopped being true: that the item has no word on a role below the one he applied for. On 12/8 a recruiter answered his team lead application with a senior developer title whose top sat under the posted top, said location sets the number and asked his target; the draft accepted the call and the lower role and gave a number of his, and its DONE note took "no role correction" as the default. From this version every item, email and LinkedIn, carries a step after the tracker rows and the thread and before an offered intro, opening with `ReplyDraft.LevelStep`: when the message's title is lower, or its top is under the top of the role he went for, the draft names the role he applied for as the level he is targeting, accepts neither the lower role nor a call about it, gives no number of his own and asks its one question back toward that role; asked his target with a range on the table, it points to the posted range of his role by its top; with the role right and no Missouri range given, it asks the range for someone in Missouri. His standing rulings (no salary expectations in a reply, pay under his range called below it with no number) keep the "$180,000 or higher" line of his answers file out of every reply. A step that fires opens the DONE note's `## LEFT FOR STEVE` with `LEVEL DROP: applied for <role, range>; they came back with <role, range>`. The same title or a higher one changes nothing. `ReplyDraftTests` holds the step's place and words in both kinds of item.
