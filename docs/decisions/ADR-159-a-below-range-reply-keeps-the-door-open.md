# ADR: A below-range reply keeps the door open

Status: accepted, 2026-12-16, at 1.0.5.349. Ships with LOWBALL_REPLY in shadow in the template; the lane that landed it set it on, on Steve's words of 12/16 15:58 CST.

## Reading list

1. [ADR: A decided no sends itself](https://theyard.stevenstout.biz/?doc=adr-a-decided-no-sends-itself): the gates, the ledger, the send and its record that this reply reuses, and class B, which this replaces.
2. [ADR: The reply pass screens before it drafts](https://theyard.stevenstout.biz/?doc=adr-the-reply-pass-screens-before-it-drafts): the screen whose red verdict still holds a reply back.

## In plain words

When a recruiter states pay under Steve's ask, he answers it himself today, even though the answer is always the same: thank you, the figure is below my range, here is what I am looking for. He asked for those replies to go out by themselves, with the door kept open instead of "I will pass". Now a message whose stated pay tops out under his ask ($180,000 base, or $100 an hour on a contract, both read from FIT-NUMBERS.md) gets one fixed reply on email or LinkedIn, in a thread he has written in too: their figure as they wrote it, his targets, his portfolio and resume, and one question that asks to be kept in mind. A top at or above the ask still reaches his card.

## Context

Class B of the decided nos read the floor ($170,000), went only to a first touch, and said "so I will pass on this one". On 12/16 three below-range answers still waited on Steve: a LinkedIn contract rate that came in after he asked the range, a range an agency sent back after he asked, and a first email from an agency no tracker row knew. He had raised his line to the ask and wanted the door left open, and he wanted the sweeps running six to eight times a day (they run every five minutes on email and hourly on LinkedIn).

## Decision

1. **One fixed text, LOWBALL-v1, on both channels.** The first name; "Thank you for getting the details so quickly." in a thread he has written in, else "Thank you for thinking of me for the <role> role."; "The <their figure> sits below my range.", the figure exactly as the sender wrote it and never a number of his; "I am targeting remote Staff and Lead roles, and I am also open to engineering management."; the portfolio line in bold (Unicode sans-serif bold on LinkedIn, a b tag in email) with the one review link under the send's code; "Is it a bad idea to keep me in mind when one of those crosses your desk?"; "Have a wonderful week," and "Steve". When the message states days in person, "How much flexibility is there to make this one fully remote?" follows the figure line and the keep-in-mind question goes, so the reply asks one question. It never says "pass".
2. **The drafter classifies, code checks.** The item writes the class, the quote, the figure, the role, the in-person sentence and, on LinkedIn, whether Steve wrote in the conversation. Code finds the quote in the message and the figure in the quote, parses the figure itself (`$60/hour`, `$130K-$160K`, `165K`), and refuses it unless its top and every pay figure the quote states sit under the ask for their unit. The item's pay screen no longer closes a stated-pay PAY SKIP as screened: it goes on to this class.
3. **What still holds it for his send:** a call, interview or submittal with the sender on the tracker; a live process at the company in 60 days (a call, interview, phone or scheduled screen, or submittal); a named referral or friend; a red screen. BLACKLIST.md gets no reply at all.
4. **Limits.** One reply a thread a figure: the same figure, or a lower one, gets nothing at all (no draft either), and a new, higher figure still under the ask gets one more. At most eight a Central day across both channels, counted apart from the other polite nos. Every send is verified (Sent for email; a fresh reload and a copy count for LinkedIn), with a tracker row the same minute, and the card's tally line is "Below-range replies sent (n): name, company".
5. **Mail from an unknown address** that states pay and every figure in it under the ask gets a decline-only item instead of a skip; anything else from an unknown address is skipped as before.
6. **The switch.** LOWBALL_REPLY: on sends on a channel whose own switch (REPLY_DECLINE, LINKEDIN_DECLINE) is on; anything else is shadow, which writes the would-send and drafts as before. The health route lists it.

## What holds it

`LowballTests`: a LinkedIn rate with days on site after Steve wrote is queued with the flexibility line; an email range after Steve asked is sent and read back; a first touch at $170K thanks them for the role; a top at or above the ask (180K plus a bonus, $185,000, $100/hr) is never class B; an interview at the company 20 days ago holds it; the same figure in the same thread gets nothing and a higher one gets one more; the ninth of a day is held; every rendered text has no dash, no number of his, no "pass", one question, the portfolio line and the link; the ask is read from FIT-NUMBERS.md; the card line; a closed item takes no second message; an unknown sender stating pay under the ask gets an item. Every name in them is invented.

## Consequences

- Steve no longer reads a reply whose only content is "that is below my range". What reaches him is one card line.
- A recruiter who comes back with a higher figure still under the ask is answered again, so a negotiation can move without him until it reaches his number, and then it is his.

## What would change it

Steve rewording the text: LOWBALL-v2, a new constant. His ask moving: FIT-NUMBERS.md and PayFloor change together, and this reads the file. Eight reached most days: the cap is his to raise.

## Where it sits

The text, the figure parse and the gates are pure Domain code in the Ats slice (`Lowball`, `LowballRules`, `DeclineGates`), the reads and the send stay in `ReplyDeclines`, and the box's LinkedIn sender (J:\dispatch\politeno) types the queued text as before.

## Files

- [`functions/JobHunt.Domain/Features/Ats/Lowball.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/Lowball.cs) - LOWBALL-v1 and its check
- [`functions/JobHunt.Domain/Features/Ats/LowballRules.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/LowballRules.cs) - the ask, the figure parse and the class check
- [`functions/JobHunt.Domain/Features/Ats/DeclineLedger.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Domain/Features/Ats/DeclineLedger.cs) - the figure on the ledger and the gates
- [`functions/JobHunt.Application/Features/Ats/ReplyDeclines.LinkedIn.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Application/Features/Ats/ReplyDeclines.LinkedIn.cs) - LOWBALL_REPLY and the render
- [`functions/JobHunt.Application/Features/Ats/OpenReplies.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/JobHunt.Application/Features/Ats/OpenReplies.cs) - a closed item takes no second message
- [`functions/jobhunt.Tests/LowballTests.cs`](https://github.com/SteveStout/TheYard/blob/main/functions/jobhunt.Tests/LowballTests.cs) - the test

## Addendum, 2026-12-17 (1.0.5.352): a decided no never reaches Steve in free words

What stopped being true: that a held reply falls back to a draft a model writes. On 12/17 a recruiter stated an hourly rate under the ask with four days on site. The live-process gate held the reply on two November rows in which a call was proposed and never booked, and the drafter wrote its own no, with "pass", a yes or no question and no portfolio line. Steve answered it in his own words, and those words are now the email text.

1. **LOWBALL-v2 on email.** The first name; "Good morning!" or "Good afternoon!" by the Central hour; one paragraph that thanks them for getting the rate and being straight, says "You remember correctly;" only when they guessed it was too low, names their figure as below his range and, when the message states days on site, counts the days and names the client (else the role) as not the right fit; "I would still like to keep working with you." with his targets; "Would it be a bad idea to send the next fully remote one my way when it comes with a higher approved range?"; the bold portfolio line directly above the one review link; the sign-off. A first touch is thanked for the role instead. LinkedIn keeps LOWBALL-v1. Every check of v1 stays, and two join it: no question that can be answered yes or no, and the portfolio line directly above its link.
2. **A live process is a real step.** A row counts only when it says a call, interview or phone screen was held or booked, or a submittal was made. A call proposed and never booked, a question about their interview process, "Steve's call" and "the hiring call" do not count, and neither does a row about the thread being answered. Another role at the same company with a real step still holds the reply. A display name written "Last, First" now reads as the person in the referral and cross-channel gates.
3. **A held no is the class's own text.** When a gate holds a decided no, the Function renders and checks the same text it would have sent, puts that in the Gmail thread as the draft, and writes the gate that held it in one line of the item's note. A free-written draft that declines is refused, and its item is told to write the decision file instead; a second refusal leaves one line on the card.
4. **Marks after a verified send.** With MARK_READ_ON_DECLINE on, an email no that is read back in Sent marks the message it answers read and puts the label "Polite no sent" on its thread. Nothing is archived or deleted, a failed mark is logged and never sends again, and a held no marks nothing. The switch has REPLY_DECLINE's shape and is on the health route; the template keeps it in shadow. On LinkedIn opening the conversation marks it read, and the box's sender notes what the reload showed.

Held by `LowballEmailTests`, `DeclineHeldTests`, and the cases added to `PoliteNoTests`, `LowballTests` and `ReplyDeclineTests`.

## Addendum, 2026-12-17 (1.0.5.353): a step that happened counts in any words

The review of the version before this one, and a read of every tracker row, found steps the new reading missed: "had a quick call yesterday", "phone screening happened", "after the interview process", "interview rounds booked for Tuesday". Nobody on the tracker had lost a hold to it, and each now counts, as does any call whose sentence says it was had, joined or spoken on. Three smaller things moved with it: a held no whose draft Gmail refuses is tried again the next pass instead of being marked done, a send missed twice is recorded as missed only once its text for Steve is built, and "remote 2 days a week and onsite 3 days a week" reads as three days on site. With LOWBALL_REPLY in shadow a drafter may still call a figure below his range, as shadow promises. Held by the cases added to `PoliteNoTests`, `DeclineHeldTests` and `LowballEmailTests`.

## Addendum, 2026-12-17 (1.0.5.354): LinkedIn's unread conversations are read at the source

What stopped being true: that LinkedIn's notice mail is enough to know who wrote. On 12/17 an InMail stated an hourly rate under the ask with days on site and Steve had to answer it himself. LinkedIn sends every first InMail's mail from `inmail-hit-reply@linkedin.com`, which the pass drops as a machine's address, and it mails nothing at all for a message he opens on his phone before the batch goes, so no first InMail had ever become an item.

1. **The box reads, the Function decides.** Once an hour the box opens the unread conversations in its own Chrome, at most ten, and writes one file each to `inbox-pass/linkedin-inbox`. It picks no class and sends nothing. Each pass settles every file once: a file that does not read, a blacklisted person or firm, a person whose message an item already covers, pay at or above the ask, and a sender the reply screen holds get one log line and no item.
2. **Decline-only, the same path.** What is left becomes the decline-only item a notice would have made, except that its text is already in the marker, so the item opens no browser. The class checks, the gates, the caps, the ledger and the box's sender are the ones above, unchanged.
3. **Not a no means unread.** The box sets a conversation it opened back to unread. Nothing about one marks it read but a sent no, and a no that a gate or a class check holds leaves one log line and no draft, because the conversation itself is still waiting for him in LinkedIn.
4. **LINKEDIN_INBOX_READ** is on or shadow, and the health route reads it. Shadow lists what it would queue in `inbox-pass/would-inbox` and sets the file aside, so turning the switch on can read it again. The template keeps it in shadow.
5. **A pair of rates is one figure.** "$42 per hour on W2 or $53 per hour on C2C" ran past the figure's forty characters, so that no would have been held; a figure is now up to sixty, and one written in capitals reads in lower case in the reply.

Held by `LinkedInInboxTests`.

## Addendum, 2026-12-17 (1.0.5.355): what the read of the unread conversations settles

The review of the version before this one found five gaps, each closed before the switch was turned on. A number of ten digits or more was read as pay and overflowed, which stopped the whole reply pass for email too; a bare number of a million or more is now no pay figure, and one with a dollar sign is above the ask. A pass that stopped after the marker and before the item is finished by the next. What shadow set aside is read again, by the same rules, by the first pass with the switch on, and a message older than two days is left for Steve. A long conversation is cut at its start, so its newest words are always in the marker, and newest words too long for it are left for Steve. The run's count says `inbox_queued` only when the pass is live.

A sixth turned up on a read of the live table: its thread column holds Gmail's 32 characters and a conversation's id has about sixty, so the first real conversation would have failed its SQL write and its no would have waited for nothing. The row leaves the thread empty and the marker keeps it.

One wording above was too wide: the screen this source runs is BLACKLIST.md's, as it is for LinkedIn's notices. A carried red verdict and the red flag score are the item's own first step, the fit line and the red flag line, which close it as screened.

Held by the cases added to `LinkedInInboxTests`.
