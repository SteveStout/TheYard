# ADR: A decided no sends itself

Status: accepted, 2026-12-08, at 1.0.5.304. Ships with REPLY_DECLINE in shadow; a check seven days after the landing reads every would-decline of the week and turns it on when at least five were written, every one passes the gates on a re-read, and none went to a thread Steve later answered with something other than a no.

## Reading list

1. [ADR: The reply pass screens before it drafts](https://theyard.stevenstout.biz/?doc=adr-the-reply-pass-screens-before-it-drafts): the screen whose red verdicts are handed here as class C.
2. [ADR: The network log drafts, Steve sends](https://theyard.stevenstout.biz/?doc=adr-the-network-log-drafts-steve-sends): the reconnect that sends itself in a fixed text, the shape every send here copies: guards, a pending mark, the send, the Sent read-back, the record.
3. [ADR: Automated tests never touch a real database or permanent storage](https://theyard.stevenstout.biz/?doc=adr-automated-tests-never-touch-a-real-database-or-permanent-storage): why every test here runs on a throwaway folder, a fake inbox and a fake sender.

## In plain words

Steve asked for every recruiter he turns down to get a polite answer rather than silence, and said those answers need not wait for him. Until now each one still reached his card as a draft to read and send. Now the plain cases send themselves, in one text he approved word for word: a role whose stack is not his, a rate under his floor stated in the message itself, and a sender the screen already holds as a red flag. Anything else, and anything unsure, is still drafted for his send. The morning card ends with one line naming who was answered.

## Context

The reply pass drafts every person's message for Steve's send, and the model drafting it already reads the role, the stack and the pay. Most of the declines it wrote were the same few sentences: thanks, one plain reason, his remote target, the portfolio, "Have a wonderful week". Each one cost him a read and a "send" for a decision the rules had already made. The reconnect had shown the way a fixed text can send itself safely: every gate in code, a mark before the send, Gmail's Sent as the only proof.

## Decision

1. **One fixed text, DECLINE-v1.** The first name, "Thank you for thinking of me for the <role> role.", one ReasonLine, the ask for the recruiter who handles fully remote Staff, Principal and Engineering Manager seats on .NET and Azure, the portfolio paragraph, the Portfolio line with the one link the shared builder makes under the send's code, and "Have a wonderful week," and "Steve". No number of his is ever stated. It changes only with his yes, and a new version is a new constant.
2. **Three classes, the model classifies and code checks.** A, OFF-TARGET ("My background is .NET and Azure, so this one is not a fit."): the drafter quotes the sentence that shows it, code finds the quote in the message and refuses a title holding any target word targeting-criteria.md names. B, RATE ("The rate is below my range, so I will pass on this one."): code parses the pay from the quoted sentence and compares its top with the floor (FIT-NUMBERS.md's FLOOR, PayFloor.Flag) for a salary, or with the W2 hourly figure banked in standard-answers.md for an hourly rate; with no hourly figure banked an hourly rate is not class B. C, RED ("I will pass on this one.", and no question): a message the reply screen holds by a carried verdict or two first-contact flags, never the blacklist, which gets no reply at all.
3. **The item's step.** A first touch that plainly fits A or B gets a decline file beside its marker (the class, the role as the sender wrote it, the first name and the quoted sentence). A thread Steve has written in, a sender with a call, an interview or a submittal on the tracker, an on-target onsite or hybrid role, an on-target role at or above the floor, a named referral or intro, and anything the drafter is unsure of are drafted as before. A LinkedIn relay is never declined from here.
4. **The gates, in order, each with its logged reason:** a person (ReplySender and the machine-address check), not a LinkedIn relay, not on BLACKLIST.md, no message of Steve's in the thread (read now), no call, interview or submittal on the tracker, no decline to the address ever and none to the company in 30 days, the class check, the render's check (no dash, no tell, no blank, one question for A and B and none for C, the one link with the send's code, "Steve" last), at most five a Central day, and not a no-email day.
5. **The send and its record.** As the reconnect: a pending line in inbox-pass/declines-sent/<day>.tsv, the send into the thread through the campaign's sender behind the no-email-day gate, Gmail's Sent read back, then the sent line, the code's spool row and a tracker-inbox fragment ("SENT by ReplyDecline ... DECLINE-v1 (<class>) ... read back in Sent"). A send not seen is settled the next pass: read back, else sent once more through every gate; a second miss becomes a draft for his send. A held one becomes the same draft item, so nothing is lost.
6. **The switch.** REPLY_DECLINE: on, with POUNCE_RUN live, sends; anything else, unset included, is shadow, which writes each would-send as HTML under inbox-pass/would-declines/<day>/ with a line in that folder's <day>.tsv, and drafts as before. The health route lists it.

## What holds it

`DeclineTemplateTests` (DECLINE-v1 byte for byte from golden files and from the approved words, each ReasonLine, no number, one question or none, the check), `DeclineRulesTests` (the target words, each class's check, the pay parsed by code, the banked hourly figure, the history, the decline file, a RED decline's name and title), `DeclineGateTests` (each gate and its reason, the order, the cap) and `ReplyDeclineTests` (each class through the pass in shadow with one would-decline and the draft, a send in on read back and recorded, a held one drafted, each never-case held, the retry, the no-email day, the card line, the health route); every name in them is invented.

## Consequences

- What reaches Steve is one closing line on the card, Polite nos sent (n): name, company. Nothing asks.
- The reply pass can now send, but only through this class: the draft port keeps its one write, and the sender is a separate port handed over only when the switch says on.
- A RED sender, archived by the screen as before, also gets the short decline, once per company in 30 days; a blast's later copies get nothing.

## What would change it

A would-decline to a thread Steve later answered with something other than a no: the class check that let it through is narrowed before the switch goes on. Steve rewording the text: DECLINE-v2, a new constant beside this one. A cap of five reached most days: the cap is his to raise.

## Where it sits

The text, the class checks, the gates and the ledger are pure Domain code in the Ats slice (`DeclineTemplate`, `DeclineRules`, `DeclineGates`, `DeclineLedger`), with no clock and no I/O, so each is tested on invented rows. The share reads, the send and the record are one Application class beside the reply pass (`ReplyDeclines`, with `DeclineInputs` for the reads); the placer hands it a decline file before any draft, and the pass hands it a red verdict. The card's line is its own Card-slice reader of the sent ledger, so no slice reads another.

## Files

- [`functions/JobHunt.Domain/Features/Ats/DeclineTemplate.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/DeclineTemplate.cs) - DECLINE-v1 and its check
- [`functions/JobHunt.Domain/Features/Ats/DeclineRules.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/DeclineRules.cs) - the class checks and the decline file
- [`functions/JobHunt.Domain/Features/Ats/DeclineLedger.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/DeclineLedger.cs) - the switch, the ledger and the gates
- [`functions/JobHunt.Domain/Features/Ats/ReplyDraft.Decline.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/ReplyDraft.Decline.cs) - the item's step and the held draft item
- [`functions/JobHunt.Application/Features/Ats/ReplyDeclines.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Application/Features/Ats/ReplyDeclines.cs) - the gates read, the send, the read-back and the record
- [`functions/JobHunt.Application/Features/Ats/ReplyDraftPlacer.Declines.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Application/Features/Ats/ReplyDraftPlacer.Declines.cs) - a decline file before any draft, and the settling
- [`functions/JobHunt.Domain/Features/Card/TodayDeclines.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Card/TodayDeclines.cs) - the card's line
- [`functions/jobhunt.Tests/ReplyDeclineTests.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/jobhunt.Tests/ReplyDeclineTests.cs) - the test
- [`functions/JobHunt.Domain/Features/Ats/PoliteNo.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/PoliteNo.cs) - POLITENO-v1 and its check
- [`functions/JobHunt.Domain/Features/Ats/PoliteNoRules.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/PoliteNoRules.cs) - the checks of P, R and H, the live process and the referral
- [`functions/JobHunt.Application/Features/Ats/ReplyDeclines.LinkedIn.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Application/Features/Ats/ReplyDeclines.LinkedIn.cs) - LINKEDIN_DECLINE and the queued no
- [`functions/jobhunt.Tests/PoliteNoTests.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/jobhunt.Tests/PoliteNoTests.cs) - the test

## Addendum, 2026-12-09 (1.0.5.310): DECLINE-v2, the ask names Lead and engineering management

What stopped being true: that the decline asks for the recruiter who handles "fully remote Staff, Principal and Engineering Manager seats". Steve reworded it, so the text is DECLINE-v2, as "What would change it" says: the ask now reads "I am targeting fully remote Staff, Lead, Principal and engineering management seats on .NET and Azure. Could you put me in touch with the recruiter on your team who handles those roles?". Every other word, the classes, the gates and the check are as they were. The new constant replaces the old one in `DeclineTemplate` as RECONNECT-v2 replaced its first version, since only one text is ever sent; a decline already sent keeps its DECLINE-v1 line in the ledger and the tracker, and nothing reads a sent decline's words back (the read-back matches Sent by message id), so an old one still settles. `DeclineTemplateTests` holds the new words byte for byte from the golden files.

## Addendum, 2026-12-10 (1.0.5.319): polite nos like these send themselves, LinkedIn included

What stopped being true: that a decided no is email only, that an on-target onsite or hybrid role waits for Steve's send, and that a LinkedIn relay is never declined. On 12/10 Steve approved two LinkedIn nos by hand (a financial advisor's pitch, and an InMail about a hybrid role he had already passed on by email) and then said "messages like this should automatically be sent out". Three classes join A, B and C, in POLITENO-v1 (`PoliteNo`), his two models' words: P, a pitch, "I am not looking for <what they offer> right now, so I will pass."; R, a role he passed on in writing within 60 days coming back by another channel or person, his earlier reason restated with the door open only for what his pass named; and H, a sender who states days on site, "<days and place> will not work for me, so I will pass on it as it stands. If it can be fully remote, I am glad to talk." On LinkedIn, B takes P's shape. A LinkedIn no carries no link; an email one keeps DECLINE-v2's one Portfolio link. None asks a question and none states a number of his.

The drafter still classifies and code still checks (`PoliteNoRules`): P's quote is in the message and names no role; R's tracker row holds his pass, is under 60 days old and is the same person or company; H's quote states days on site and holds the days and the place. Two gates join the rest for every class: no live process at the company in 60 days, and not a named referral or friend (responders.md). The cap of five a Central day counts email and LinkedIn together, and one no a person ever keys a LinkedIn no by the person's name.

A LinkedIn item now carries the decided-no step, and a connection's message notice ("<name> via LinkedIn", which carries no text) on no job thread becomes a decline-only item: the box's browser reads the thread, and the item writes a decline file or closes with no reply, never a draft. The Function cannot type on LinkedIn, so with LINKEDIN_DECLINE on it writes the no's text and a `queued` ledger line, and the box's chrome item (J:\dispatch\politeno\) types it, sends it, counts it on a reload and writes the `sent` line the card's tally already reads. LINKEDIN_DECLINE has REPLY_DECLINE's shape: unset or anything but "on" is shadow.

## Addendum, 2026-12-16 (1.0.5.349): a below-range reply keeps the door open

What stopped being true: that class B reads the floor, goes only to a first touch, and says "so I will pass on this one". Steve raised the line to his ask ($180,000 base, $100 an hour on a contract) and asked for the door to stay open, so class B now goes out in LOWBALL-v1 on both channels, in a thread he has written in too, one a thread a figure and at most eight a day; [ADR: A below-range reply keeps the door open](https://theyard.stevenstout.biz/?doc=adr-a-below-range-reply-keeps-the-door-open) is the whole of it. DECLINE-v2's RateLine and POLITENO-v1's LinkedIn B no longer send. A closed item no longer takes a second message from the same person: before this, a reply that came after the first item closed was joined to it and never read.
