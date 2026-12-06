namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// What a lead that already had its first email may get. Never the same first email again: the open leads stay open after a
/// send, so once the 30-day hold lapses the pass would otherwise mail them the identical note. The one next email is the
/// Day 7 follow-up (DaySeven, Template F v1, RULE 25 as amended 12/5), when <see cref="Sequence"/> says it is due by email;
/// every other emailed lead is held here with the reason, and each reason has its own word on the pass line, so the
/// 07:10 read never shows a pile that looks sendable and is not.
/// </summary>
public static class SecondTouch
{
    /// <summary>The hold for a lead whose emails reached the most it may have.</summary>
    public const string NoThird = "followed up already: never a third email";

    /// <summary>The hold for a follow-up whose address is a shared box.</summary>
    public const string NoSharedBox = "follow-up: never to a shared mailbox";

    /// <summary>The hold for a lead whose first email named no role (Template B, the cold note): it gets no follow-up.</summary>
    public const string NoRole = "follow-up: the first email named no role";

    /// <summary>The hold for a follow-up whose day has not come.</summary>
    public const string NotDue = "follow-up: not due";

    /// <summary>The hold for a follow-up with no Gmail thread on record to reply in.</summary>
    public const string NoThread = "follow-up: no thread to reply in";

    /// <summary>The hold for a lead whose first email is older than the window the pass reads: Day 0 is past fourteen days.</summary>
    public const string WindowPassed = "follow-up: window passed";

    /// <summary>The prefix every other follow-up hold carries before the sequence's own reason.</summary>
    public const string Prefix = "follow-up: ";

    /// <summary>
    /// Why the lead may not have the follow-up, or null when it has had no email (the first email's rules decide) or the
    /// follow-up is due by email today.
    /// </summary>
    /// <param name="lead">The lead with its count of real emails.</param>
    /// <param name="answer">Where its person stands, or null when its first email is not in the window the pass read.</param>
    public static string? Hold(LeadRecord lead, SequenceAnswer? answer)
    {
        if (lead.Touches <= 0)
        {
            return null;
        }
        if (lead.Touches >= 2)
        {
            return NoThird;
        }
        if (TrackAFeed.IsGeneralMailbox(lead.ContactEmail))
        {
            return NoSharedBox;
        }
        if (lead.Track != 'A')
        {
            return NoRole;
        }
        if (answer is null)
        {
            return WindowPassed;
        }
        return answer.Due == Sequence.Email ? null : answer.Reason switch
        {
            Sequence.NoRole => NoRole,
            Sequence.SharedBox => NoSharedBox,
            Sequence.NotDue => NotDue,
            Sequence.NoThread => NoThread,
            Sequence.WindowPassed => WindowPassed,
            null => Prefix + "due on LinkedIn",
            var reason => Prefix + reason,
        };
    }

    /// <summary>
    /// A hold's word on the pass line: "no role", "shared mailbox", "not due" and the sequence's own reasons for a follow-up,
    /// and the words before the first colon for every other hold.
    /// </summary>
    public static string Key(string reason) => reason switch
    {
        NoRole => "no role",
        NoSharedBox => "shared mailbox",
        NotDue => "not due",
        _ when reason.StartsWith(Prefix, StringComparison.Ordinal) => reason[Prefix.Length..],
        _ => reason.Split(':')[0],
    };
}
