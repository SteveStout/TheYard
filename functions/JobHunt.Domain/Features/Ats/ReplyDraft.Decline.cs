using System.Globalization;

namespace JobHunt.Domain.Features.Ats;

/// <summary>What the item's decided-no step is told: whether REPLY_DECLINE sends, and the target words read from targeting-criteria.md.</summary>
/// <param name="On">True when the Function sends a decided no; false, shadow, when it only writes what it would send.</param>
/// <param name="Targets">The target words a class A title may not hold.</param>
public sealed record DeclineAsk(bool On, IReadOnlyList<string> Targets)
{
    /// <summary>True when LINKEDIN_DECLINE reads on: a LinkedIn no is queued for the box's sending lane.</summary>
    public bool LinkedInOn { get; init; }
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

    /// <summary>
    /// The step: only a first touch that plainly fits a class writes the decline file, the drafter classifying and quoting
    /// and code checking; every never-case is drafted as now. Email: A, B, P, R and H; LinkedIn: B, P, R and H, and the
    /// conversation's address. In `on` the item then writes no draft; in shadow it drafts as now. A decline-only item (a
    /// LinkedIn message on no job thread) writes no draft either way, and closes with no reply when no class fits.
    /// </summary>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="ask">The switches and the target words.</param>
    /// <param name="linkedIn">True for a LinkedIn item.</param>
    /// <param name="only">True for a decline-only item.</param>
    public static string DeclineStepText(string id, DeclineAsk ask, bool linkedIn = false, bool only = false)
    {
        string file = $"/mnt/j/{DeclineRequest.Path(id)}";
        string words = string.Join(", ", ask.Targets.Select(w => $"\"{w}\""));
        bool on = linkedIn ? ask.LinkedInOn : ask.On;
        string letters = linkedIn ? "B, P, R or H" : "A, B, P, R or H";
        string then = on || only
            ? $"Then write NO draft file and no TODAY.md line, and close with the DONE note saying `decided no: class <{letters}>` and holding `- none` as the only line under `## LEFT FOR STEVE`: the Function checks the file, and {(linkedIn ? $"queues the no in its fixed words for the box's LinkedIn sending lane{(on ? "" : " (LINKEDIN_DECLINE is shadow, so it only writes what it would send)")}" : "sends it in its fixed words")}, or writes this message again as a draft item when a check holds it. Then write your CLOSED row as the last line says, and stop."
            : $"Then draft by the steps below as always: {(linkedIn ? "LINKEDIN_DECLINE" : "REPLY_DECLINE")} is shadow, so the Function only writes what it would send and the draft still waits for Steve.";
        string none = only ? " When no class plainly fits, write no decline file, no draft and no TODAY.md line, and close with the DONE note saying `no reply: not a decided no` and holding `- none` as the only line under `## LEFT FOR STEVE`: this message is on no job thread, and the 6 AM network lane reads the thread; then write your CLOSED row and stop." : "";
        string classA = linkedIn ? "" : $"Class A, OFF-TARGET: the role's stack or work is outside his (read /mnt/j/targeting-criteria.md: .NET, C#, Azure, SQL Server, architecture and engineering leadership are his); a title holding any of {words} is never class A. ";
        string url = linkedIn ? ", \"thread_url\": \"<the conversation's address as the address bar shows it>\"" : "";
        return string.Create(CultureInfo.InvariantCulture, $"{DeclineStep} Only when this message is a first touch in this thread (Steve has never written in it, and no tracker row of this person or company in 60 days shows a call, an interview, a phone screen or a submittal), the person is not a named referral or a friend (/mnt/j/responders.md), and it plainly fits one class below, write {file}.tmp and rename it to {file} with one `mv`. {classA}Class B, RATE: the message itself states pay and its top is under his floor (a salary under FLOOR in /mnt/j/FIT-NUMBERS.md, or an hourly rate under the W2 hourly figure in /mnt/j/standard-answers.md), and the quote is the sentence that states the pay; `role` is the role title as the sender wrote it. Class P, PITCH: not a role; the message sells something (financial advice, coaching, a resume or branding service, a vendor or product demo, a beta); `offer` is what they offer, plainly, as it ends the sentence `I am not looking for <offer> right now` (`a financial advisor`). Class R, REPEAT: a role he already passed on in writing within 60 days (a tracker row holding his decline, or his own sent message saying he will pass), back through another channel or another person at the same firm; `channel` is where you talked about it before (`email` or `LinkedIn`), `reason` restates his earlier reason from his own sent words as one plain clause with no digit (`Three days a week on site in Nashville or Tampa will not work for me`), `condition` is the condition his pass named, or empty (`the hiring manager approves fully remote`), and `earlier` is that tracker row's Count. Class H, IN-PERSON: the sender states in writing that the role needs days on site (hybrid or onsite) and he has no live process at that company; `days` is the days a week they state (0 when none) and `place` the place as they write it. Never a decided no, drafted as now: a thread he has written in, a sender with a call, interview, phone screen or submittal on the tracker, anyone at a company where he has a live process, a role on target at or above the floor with no days on site, a named referral or intro or a friend, and anything you are unsure of. The file is one JSON object: `{{\"class\": \"<{letters}>\", \"first_name\": \"<the person's first name>\", \"quote\": \"<the one sentence of the message that shows the class, copied exactly>\"{url}}}` plus the class's own fields named above. You write no reply text for it and state no number of his. {then}{none}");
    }
}
