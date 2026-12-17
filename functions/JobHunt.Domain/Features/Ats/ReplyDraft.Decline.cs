using System.Globalization;

namespace JobHunt.Domain.Features.Ats;

/// <summary>What the item's decided-no step is told: whether REPLY_DECLINE sends, and the target words read from targeting-criteria.md.</summary>
/// <param name="On">True when the Function sends a decided no; false, shadow, when it only writes what it would send.</param>
/// <param name="Targets">The target words a class A title may not hold.</param>
public sealed record DeclineAsk(bool On, IReadOnlyList<string> Targets)
{
    /// <summary>True when LINKEDIN_DECLINE reads on: a LinkedIn no is queued for the box's sending lane.</summary>
    public bool LinkedInOn { get; init; }

    /// <summary>True when LOWBALL_REPLY reads on: a below-range reply (class B) goes out on a channel that is on.</summary>
    public bool LowballOn { get; init; }

    /// <summary>His ask as FIT-NUMBERS.md states it, for class B's words.</summary>
    public PayAsk Ask { get; init; } = new(Shared.Pay.PayFloor.Pass, null);
}

/// <summary>The reply item's decided-no step and the draft item written when a decided no is held.</summary>
public static partial class ReplyDraft
{
    /// <summary>The words the decided-no step opens with.</summary>
    public const string DeclineStep = "A decided no.";

    /// <summary>The lane of the draft item written when the Function held a decided no.</summary>
    /// <param name="id">The Gmail message id.</param>
    public static string HeldLane(string id) => $"{Lane(id)}-draft";

    /// <summary>That item's path in the ready folder.</summary>
    /// <param name="id">The Gmail message id.</param>
    public static string HeldReadyPath(string id) => $"{Ready}/12-{HeldLane(id)}.md";

    /// <summary>That item while it is written, beside the ready folder.</summary>
    /// <param name="id">The Gmail message id.</param>
    public static string HeldTempPath(string id) => $"{Ready}/.{HeldLane(id)}.tmp";

    /// <summary>The card's file on the share, which a held no adds one line to.</summary>
    public const string Card = "TODAY.md";

    /// <summary>The DONE note of a held no's draft, beside the items' own.</summary>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="at">When it was placed.</param>
    public static string HeldNotePath(string id, DateTimeOffset at) => $"{Folder}/{at.UtcDateTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}Z-{id}-draft-DONE.md";

    /// <summary>That note: the gate that held it in one line, the text word for word, and the one thing left for Steve.</summary>
    /// <param name="reply">The message.</param>
    /// <param name="what">The text's version and class.</param>
    /// <param name="reason">The gate's reason.</param>
    /// <param name="text">The plain text placed.</param>
    public static string HeldNote(WaitingReply reply, string what, string reason, string text) =>
        $"> RULES FIRST: read systemRules.md before acting on this file (MASTER RULE: if stuck or a tech glitch happens, retry, then reread the .md rules).\n\nHeld by: {reason}\n\n"
        + $"The reply to {Who(reply)}, \"{reply.Subject}\", is {what} word for word, rendered and checked by the Function; no drafter wrote it and nothing was sent.\n\n```\n{text}\n```\n\n## LEFT FOR STEVE\n- read the draft and say send, or change it\n";

    /// <summary>The card's line for a held no.</summary>
    /// <param name="reply">The message.</param>
    /// <param name="what">The text's version and class.</param>
    /// <param name="reason">The gate's reason.</param>
    public static string HeldLine(WaitingReply reply, string what, string reason) =>
        $"- REPLY DRAFT {Received(reply)}: {Who(reply)}, \"{reply.Subject}\": {what}, held by {reason}; "
        + (IsLinkedIn(reply.To) ? $"the reply text is ready for LinkedIn (J:\\inbox-pass\\reply-drafts\\{reply.Id}.linkedin.txt)\n" : "the approved text waits in that Gmail thread for your send\n");

    /// <summary>The card's line for a no a drafter wrote in free text twice: nothing is placed, and the message still needs an answer.</summary>
    /// <param name="reply">The message.</param>
    public static string UnwrittenLine(WaitingReply reply) =>
        $"- REPLY NEEDED {Received(reply)}: {Who(reply)}, \"{reply.Subject}\": a no written in free text was refused twice, so nothing is in Drafts\n";

    private static string Who(WaitingReply reply) => reply.Name.Length > 0 ? $"{reply.Name} <{reply.To}>" : reply.To;

    private static string Received(WaitingReply reply) => CentralClock.Local(reply.At).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    /// <summary>
    /// The step: a message that plainly fits a class writes the decline file, the drafter classifying and quoting and code
    /// checking; every never-case is drafted as now. A, P, R and H need a first touch; B (LOWBALL-v1, stated pay under his
    /// ask) is answered in a thread he has written in too. Email: A, B, P, R and H; LinkedIn: B, P, R and H, the
    /// conversation's address, and for B whether Steve wrote in it. In `on` the item then writes no draft; in shadow it
    /// drafts as now. A decline-only item (a LinkedIn message on no job thread, or an unknown sender's mail stating pay
    /// under his ask) writes no draft either way, and closes with no reply when no class fits.
    /// </summary>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="ask">The switches, the target words and his ask.</param>
    /// <param name="linkedIn">True for a LinkedIn item.</param>
    /// <param name="only">True for a decline-only item.</param>
    /// <param name="url">The conversation's address when the box already read it, else empty.</param>
    public static string DeclineStepText(string id, DeclineAsk ask, bool linkedIn = false, bool only = false, string url = "")
    {
        string file = $"/mnt/j/{DeclineRequest.Path(id)}";
        string words = string.Join(", ", ask.Targets.Select(w => $"\"{w}\""));
        bool on = linkedIn ? ask.LinkedInOn : ask.On;
        string letters = linkedIn ? "B, P, R or H" : "A, B, P, R or H";
        string then = on || only
            ? $"Then write NO draft file and no TODAY.md line, and close with the DONE note saying `decided no: class <{letters}>` and holding `- none` as the only line under `## LEFT FOR STEVE`: the Function checks the file, and {(linkedIn ? $"queues the no in its fixed words for the box's LinkedIn sending lane{(on ? "" : " (LINKEDIN_DECLINE is shadow, so it only writes what it would send)")}" : "sends it in its fixed words")}, or, when a gate holds it, puts those same fixed words in Drafts for Steve's send, or writes this message again as a draft item when it is not its class. Then write your CLOSED row as the last line says, and stop."
            : $"Then draft by the steps below as always: {(linkedIn ? "LINKEDIN_DECLINE" : "REPLY_DECLINE")} is shadow, so the Function only writes what it would send and the draft still waits for Steve.";
        string lowShadow = on && !only && !ask.LowballOn ? " For class B only, LOWBALL_REPLY is shadow: write the file and then draft by the steps below as always, since the Function only writes what it would send." : "";
        string none = only ? $" When no class plainly fits, write no decline file, no draft and no TODAY.md line, and close with the DONE note saying `no reply: not a decided no` and holding `- none` as the only line under `## LEFT FOR STEVE`: this message is on no job thread, and {(url.Length > 0 ? "it stays unread for Steve" : linkedIn ? "the 6 AM network lane reads the thread" : "the 04:00 reply lane reads it")}; then write your CLOSED row and stop." : "";
        string classA = linkedIn ? "" : $"Class A, OFF-TARGET: the role's stack or work is outside his (read /mnt/j/targeting-criteria.md: .NET, C#, Azure, SQL Server, architecture and engineering leadership are his); a title holding any of {words} is never class A. ";
        string address = linkedIn ? $", \"thread_url\": \"{(url.Length > 0 ? url : "<the conversation's address as the address bar shows it>")}\"" : "";
        string hourly = ask.Ask.Hourly is { } h ? $" or ${h} an hour on a contract (ASK_HOURLY)" : "";
        string steve = linkedIn ? " `steve_wrote` is true when any message of Steve's is in the conversation, else false." : "";
        string salary = ask.Ask.Salary.ToString("N0", CultureInfo.InvariantCulture);
        return string.Create(CultureInfo.InvariantCulture, $"{DeclineStep} Only when this message plainly fits one class below and no never-case holds (no tracker row of this person or company in {PoliteNoRules.Days} days shows a call, an interview, a phone screen or a submittal; the person is not a named referral or a friend in /mnt/j/responders.md), write {file}.tmp and rename it to {file} with one `mv`. Classes A, P, R and H also need a first touch in this thread (Steve has never written in it); class B does not. {classA}Class B, BELOW-RANGE (LOWBALL-v1, the door stays open): the message, or the thread for an answer to Steve's question, states pay and its top is under his ask in /mnt/j/FIT-NUMBERS.md, ${salary} base (ASK){hourly}. It fits even when Steve asked them the range: answer it. A stated top at or above the ask is never class B (\"${ask.Ask.Salary / 1000}K firm plus a 5% bonus\" goes to his card as today). The quote is the sentence that states the pay; `figure` is the pay exactly as the sender wrote it, copied character for character from the quote (`$60/hour`, `$130K-$160K`, `165K`), never converted and never a number of Steve's; `role` is the role title as the sender wrote it; `onsite` is the sentence of the message stating days in person or on site, copied exactly, or empty when it states none; `client` is the company the role is at, copied as the thread writes it, or empty when it names none.{steve} Write the class B file even when the tracker shows a call, an interview or a submittal, or the person is a named referral: the Function reads those gates itself, and a below-range reply is never written in free text. Class P, PITCH: not a role; the message sells something (financial advice, coaching, a resume or branding service, a vendor or product demo, a beta); `offer` is what they offer, plainly, as it ends the sentence `I am not looking for <offer> right now` (`a financial advisor`). Class R, REPEAT: a role he already passed on in writing within 60 days (a tracker row holding his decline, or his own sent message saying he will pass), back through another channel or another person at the same firm; `channel` is where you talked about it before (`email` or `LinkedIn`), `reason` restates his earlier reason from his own sent words as one plain clause with no digit (`Three days a week on site in Nashville or Tampa will not work for me`), `condition` is the condition his pass named, or empty (`the hiring manager approves fully remote`), and `earlier` is that tracker row's Count. Class H, IN-PERSON: the sender states in writing that the role needs days on site (hybrid or onsite), states no pay under his ask (that is class B), and he has no live process at that company; `days` is the days a week they state (0 when none) and `place` the place as they write it. Never a decided no, drafted as now: a thread he has written in (for every class but B), a sender with a call, interview, phone screen or submittal on the tracker, anyone at a company where he has a live process, a role on target at or above his ask with no days on site, a named referral or intro or a friend, and anything you are unsure of. The file is one JSON object: `{{\"class\": \"<{letters}>\", \"first_name\": \"<the person's first name>\", \"quote\": \"<the one sentence of the message that shows the class, copied exactly>\"{address}}}` plus the class's own fields named above. You write no reply text for it and state no number of his. {then}{lowShadow}{none}");
    }
}
