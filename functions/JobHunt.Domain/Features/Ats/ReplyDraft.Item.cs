using System.Globalization;
using System.Text;

namespace JobHunt.Domain.Features.Ats;

/// <summary>The reply pass's dispatcher item, the steps a Sonnet lane follows to write one draft.</summary>
public static partial class ReplyDraft
{
    /// <summary>
    /// The item: a header the dispatcher reads, then the steps a Sonnet lane follows. It sends nothing. A LinkedIn item holds
    /// chrome and linkedin and reads the live thread first, read only, because a notice in Gmail says nothing of Steve's own
    /// sends; one that cannot read the thread writes no draft. Every item reads the person's newest tracker rows and the
    /// thread first and closes as answered when Steve's own send is newer, writes prose only (the Function adds the links),
    /// keeps every question for Steve out of the draft, and runs check_draft.py before the card names it. An item written
    /// again for a refused draft carries the reason as its first line, in a header field the dispatcher keeps.
    /// </summary>
    /// <param name="reply">The message.</param>
    /// <param name="live">True when the Function will put the draft into Gmail; false writes it to the DONE note only.</param>
    /// <param name="at">When the pass found it.</param>
    /// <param name="fix">The reason the placer refused the first draft, for the item written again; null for the first item.</param>
    public static string Item(WaitingReply reply, bool live, DateTimeOffset at, string? fix = null)
    {
        string lane = fix is null ? Lane(reply.Id) : FixLane(reply.Id);
        string stamp = at.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "Z";
        string done = $@"J:\inbox-pass\reply-drafts\{stamp}-{reply.Id}{(fix is null ? "" : "-fix")}-DONE.md";
        string draft = $"/mnt/j/{DraftPath(reply.Id)}";
        string who = reply.Name.Length > 0 ? $"{reply.Name} <{reply.To}>" : reply.To;
        string received = CentralClock.Local(reply.At).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        bool linkedIn = IsLinkedIn(reply.To);
        string thread = $"/mnt/j/{ThreadTexts}/{reply.ThreadId}.txt";
        var item = new StringBuilder();
        if (fix is not null)
        {
            item.Append($"Fix: needs fix: {fix}\n");
        }
        item.Append($"Lane: {lane}\nModel: claude-sonnet-5-5\nEffort: medium\nHolds:{(linkedIn ? " chrome, linkedin" : string.Empty)}\nNeeds: jdrive\nStall_minutes: 20\nMax_hours: 1\nScope: jobhunt\n");
        item.Append($"Entered_by: the Function's reply pass, which read message {reply.Id} at {CentralClock.Local(at):yyyy-MM-dd HH:mm} Central\n");
        item.Append($"Approved_by: the pounce plan, a reply reaches Steve with a draft ({(live ? "live: the Function puts the draft in Gmail, nothing sends" : "dry run: the draft stays in the DONE note")})\n");
        item.Append($"Done_note: {done}\n\n");
        item.Append($"# {lane}: a draft for one reply from a person\n\n");
        item.Append("> RULES FIRST: read systemRules.md before acting on this file (MASTER RULE: if stuck or a tech glitch happens, retry, then reread the .md rules).\n\n");
        if (fix is not null)
        {
            item.Append("## Needs fix\n\n");
            item.Append($"The Function did not place the draft this message's first item wrote: `needs fix: {fix}`. That draft is kept at /mnt/j/{RefusedPath(reply.Id)}. Write the draft again by the steps below with that fixed, to the same draft path. This item is written once: a second refusal closes the message `not placed` and nothing reaches the card.\n\n");
        }
        item.Append("## The message\n\n");
        item.Append($"From {who}, received {received} Central, subject \"{reply.Subject}\", {(linkedIn ? "a LinkedIn message relayed by mail" : "Gmail")} thread {reply.ThreadId}. Its text is in /mnt/j/{Marker(reply.Id)}, under the line of three dashes, as the Function read it. A later message from the same person within a day is added under it, after a line that names it: answer them together in one draft.\n\n");
        item.Append("## What you are\n\n");
        item.Append(linkedIn
            ? $"A drafter. You open the WickedAwsome Chrome once, read only, for this one thread, and no mailbox; you send nothing, type nothing on LinkedIn and draft nothing in Gmail. You write only {thread}, {draft}, one line on /mnt/j/TODAY.md, your DONE note and your CLOSED row. Nothing here is ever sent: the draft waits for Steve to say send.\n\n"
            : $"A drafter. You open no browser and no mailbox, send nothing and draft nothing in Gmail. You write only {draft}, one line on /mnt/j/TODAY.md, your DONE note and your CLOSED row. Nothing here is ever sent: the draft waits for Steve to say send.\n\n");
        item.Append("## Steps (on this box J:\\ is /mnt/j)\n\n");
        var steps = new List<string>();
        if (linkedIn)
        {
            steps.Add($"Read the live LinkedIn thread first, read only, in the WickedAwsome Chrome: list_connected_browsers, select the one Linux browser, open the conversation with {who}, read every message in it, click nothing that sends and type nothing. Save the thread's text to {thread}, the path the network lane saves thread text to. If the browser cannot be reached (no claude-in-chrome tools, or no Linux browser listed), write the one line `not run: no browser` to /mnt/j/dispatch/running/{lane}/NOT-RUN and stop: no DONE note, no draft, no TODAY.md line and no CLOSED row, so the dispatcher puts this item back in ready for a later start. If the browser answers and the thread does not read, write no draft and no TODAY.md line, and close with the DONE note saying `thread not read`: never a guess from the notice.");
        }
        steps.Add("Read /mnt/j/writing-samples.md and /mnt/j/standard-answers.md for his voice and his settled answers.");
        steps.Add($"Read the CONVENTIONS.md fragments {string.Join(", ", Fragments.Take(Fragments.Count - 1))} and {Fragments[^1]} before drafting (`grep -n` each one in /mnt/j/CONVENTIONS.md and read it whole).");
        steps.Add("No contractions anywhere in the draft.");
        steps.Add($"Read the person's newest tracker rows and the thread ({(linkedIn ? thread : "the marker's text")}) before drafting. When Steve's own send in the thread is newer than this message, write no draft and no TODAY.md line, and close the item as answered: the DONE note says `answered`, with the time of his send.");
        steps.Add("When the honest reply is no reply (a machine sender, nothing to answer), write NO draft file and no TODAY.md line, and close with the DONE note saying `no reply: <reason>`.");
        steps.Add("Never ask a question the thread already answered.");
        steps.Add("When the other person offered an intro, a referral or a named person, draft \"Could you put me in touch with ...\" now, and never hold the reply behind an application.");
        steps.Add("Never a note to Steve in the draft: no `[Note to Steve: ...]`, no `[Steve: ...]`, no internal line below the greeting. A question the banks do not answer is left OUT of the reply: write the best reply the banks support, and put the question as one line under `## LEFT FOR STEVE` in your DONE note with the default you took (`default: sent without a rate line`). The Function refuses a draft that holds a note.");
        steps.Add("The reply's shape: a bare first-name line (`Name,`); the line after it is the greeting his models use, `Good morning!` or `Good afternoon!` by the Central hour, and on a Monday `I hope you had a wonderful weekend.` after it; the role is named once, led by Remote (`the Remote Staff Software Engineer role`); a reply that is not a plain decline holds exactly one question, on its own line, that asks for the next door (fragments 20261124-134700Z and 20261124-142100Z); no sentence that only says he understands.");
        steps.Add("No link and no link line: write prose only. When the Function places the draft it adds the Portfolio block, seven bold links carrying one code, between your last paragraph and the sign-off. A draft that types a stevenstout.biz, linkedin.com/in/stevenwstout or google.com/url address is refused.");
        steps.Add("Sign every email `Thanks,` and then `Steve` on the next line, with nothing after it.");
        steps.Add($"Write the draft to {draft}.tmp, then rename it to {draft} with one `mv`, so the Function never reads half a draft. Above the greeting go the header lines, which are read and never sent: the `OBJECTIVE:` line check_draft.py asks for, and a `NO-LINKS:` line only for the 10/29 logistics carve-out. Under them the reply: plain text, his voice, at most 120 words, no em dash, no link to the Admin tab, every claim from the banks.");
        steps.Add($"Run `python3 /mnt/j/check_draft.py {draft}` and fix every finding before the draft is named on the card; run it again until it exits 0.");
        steps.Add(fix is not null
            ? "Append no TODAY.md line: the first item's line stands."
            : $"Append one line to /mnt/j/TODAY.md: `- REPLY DRAFT {received}: {who}, \"{reply.Subject}\": {(!live ? "dry run, the draft is in the DONE note" : linkedIn ? $"the reply text is ready for LinkedIn (J:\\inbox-pass\\reply-drafts\\{reply.Id}.linkedin.txt)" : "a draft waits in that Gmail thread for your send")}`.");
        steps.Add($"Write the DONE note at {done}, the RULES FIRST line on top: the draft word for word, its word count, check_draft.py's last result, and `## LEFT FOR STEVE` with `- read the draft and say send, or change it` and each question the banks did not answer, one line with its default.");
        for (int n = 0; n < steps.Count; n++)
        {
            item.Append(CultureInfo.InvariantCulture, $"{n + 1}. {steps[n]}\n");
        }
        item.Append($"Last, write your CLOSED row through the state.md spool: a new file /mnt/j/inbox/append-inbox/state.md/<UTC yyyyMMdd-HHmmss>Z-{lane}-close.md holding one line that begins `## LANE: {lane} CLOSED <HH:MM> CST`, says `Holds: none` and the DONE note's path, and ends ` | CLOSED |`. Then stop.\n");
        return item.ToString();
    }
}
