using System.Globalization;

namespace JobHunt.Domain.Features.Ats;

/// <summary>What the item's decided-no step is told: whether REPLY_DECLINE sends, and the target words read from targeting-criteria.md.</summary>
/// <param name="On">True when the Function sends a decided no; false, shadow, when it only writes what it would send.</param>
/// <param name="Targets">The target words a class A title may not hold.</param>
public sealed record DeclineAsk(bool On, IReadOnlyList<string> Targets);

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
    /// The step: only a first touch that is plainly class A or B writes the decline file, the drafter classifying and quoting
    /// and code checking; every never-case is drafted as now. In `on` the item then writes no draft; in shadow it drafts as now.
    /// </summary>
    /// <param name="id">The Gmail message id.</param>
    /// <param name="ask">The switch and the target words.</param>
    public static string DeclineStepText(string id, DeclineAsk ask)
    {
        string file = $"/mnt/j/{DeclineRequest.Path(id)}";
        string words = string.Join(", ", ask.Targets.Select(w => $"\"{w}\""));
        string then = ask.On
            ? "Then write NO draft file and no TODAY.md line, and close with the DONE note saying `decided no: class <A or B>` and holding `- none` as the only line under `## LEFT FOR STEVE`: the Function checks the file, and sends DECLINE-v2 in its fixed words or writes this message again as a draft item when a check holds it. Then write your CLOSED row as the last line says, and stop."
            : "Then draft by the steps below as always: REPLY_DECLINE is shadow, so the Function only writes what it would send and the draft still waits for Steve.";
        return string.Create(CultureInfo.InvariantCulture, $"{DeclineStep} Only when this message is a first touch (Steve has never written in this thread, and no tracker row of this person shows a call, an interview or a submittal) and it plainly fits class A or class B, write {file}.tmp and rename it to {file} with one `mv`. Class A, OFF-TARGET: the role's stack or work is outside his (read /mnt/j/targeting-criteria.md: .NET, C#, Azure, SQL Server, architecture and engineering leadership are his); a title holding any of {words} is never class A. Class B, RATE: the message itself states pay and its top is under his floor (a salary under FLOOR in /mnt/j/FIT-NUMBERS.md, or an hourly rate under the W2 hourly figure in /mnt/j/standard-answers.md), and the quote is the sentence that states the pay. Never a decided no, drafted as now: a thread he has written in, a sender with a call, interview or submittal on the tracker, an onsite or hybrid role that is on target, a role on target at or above the floor, a named referral or intro, and anything you are unsure of. The file is one JSON object: `{{\"class\": \"A\" or \"B\", \"role\": \"<the role title as the sender wrote it>\", \"first_name\": \"<the person's first name>\", \"quote\": \"<the one sentence of the message that shows the class, copied exactly>\"}}`. You write no reply text for it and state no number of his. {then}");
    }
}
