namespace JobHunt.Domain.Features.Campaign;

/// <summary>One verified outbound touch to a person: its Central day, its channel, and whether it was the Day 7 follow-up.</summary>
/// <param name="Day">The Central day it went.</param>
/// <param name="Channel"><see cref="Sequence.Email"/> or <see cref="Sequence.LinkedIn"/>.</param>
/// <param name="FollowUp">True for the Day 7 follow-up itself.</param>
public sealed record SequenceStep(DateOnly Day, string Channel, bool FollowUp = false)
{
    /// <summary>The tracker Count of a LinkedIn touch's row, or null for an email.</summary>
    public int? TrackerCount { get; init; }

    /// <summary>When it went, when known.</summary>
    public DateTimeOffset? At { get; init; }
}

/// <summary>What is known of one person in the campaign, read from verified tracker rows and the real emails.</summary>
public sealed record SequenceFacts
{
    /// <summary>Every verified outbound touch (a record row never counts, failure-log 7512).</summary>
    public IReadOnlyList<SequenceStep> Touches { get; init; } = [];

    /// <summary>The Central days the person wrote in, on either channel.</summary>
    public IReadOnlyList<DateOnly> Inbound { get; init; } = [];

    /// <summary>True when the first email named a role (Templates A v2, A v3, P v1, P v2), or no email went and the lead is Track A.</summary>
    public bool NamedRole { get; init; }

    /// <summary>The day of the first real email to the person (the Day 2 email), or null when none went.</summary>
    public DateOnly? EmailDay { get; init; }

    /// <summary>True when that email went to a shared box and not to the person.</summary>
    public bool SharedBox { get; init; }

    /// <summary>True when that email's Gmail thread is on record, so a reply can go in it.</summary>
    public bool HasThread { get; init; }

    /// <summary>True when that email bounced: the email leg ends, LinkedIn may still finish.</summary>
    public bool Bounced { get; init; }

    /// <summary>True when the person accepted the LinkedIn invite.</summary>
    public bool Accepted { get; init; }

    /// <summary>Why the sequence ended outside it (the posting closed, a screen booked), or null.</summary>
    public string? Ended { get; init; }
}

/// <summary>Where one person stands: open or closed, the touch due (none, email, linkedin) and on what day, or why none is.</summary>
/// <param name="State"><see cref="Sequence.Open"/> or <see cref="Sequence.Closed"/>.</param>
/// <param name="Due"><see cref="Sequence.None"/>, <see cref="Sequence.Email"/> or <see cref="Sequence.LinkedIn"/>.</param>
/// <param name="DueOn">The day the next touch is due, when one is coming.</param>
/// <param name="Reason">Why none is due today, or null when one is.</param>
public sealed record SequenceAnswer(string State, string Due, DateOnly? DueOn, string? Reason);

/// <summary>
/// The one place that knows where a campaign decision maker stands (RULE 25 as amended 12/5): up to three verified outbound
/// touches in fourteen days, Day 0 on LinkedIn, Day 2 by email, Day 7 the follow-up; any reply ends it; after the last touch,
/// thirty days with nothing. The follow-up is due five Central days after the Day 2 email, as a reply in its thread, or seven
/// days after Day 0 as a LinkedIn message when the person accepted and no email went; it needs a first touch that named a
/// role. The Function is the only caller; the 06:00 program reads its answers from the day's file, never a copy of this.
/// </summary>
public static class Sequence
{
    /// <summary>The most verified outbound touches a person has in any fourteen days.</summary>
    public const int Ceiling = 3;

    /// <summary>The days a sequence runs from Day 0.</summary>
    public const int WindowDays = 14;

    /// <summary>The days after the last touch with nothing to the person.</summary>
    public const int QuietDays = 30;

    /// <summary>Central days from the Day 2 email to the follow-up (Day 7).</summary>
    public const int EmailGap = 5;

    /// <summary>Days from Day 0 to a LinkedIn follow-up (Day 7).</summary>
    public const int LinkedInGap = 7;

    /// <summary>A sequence with a touch still to come.</summary>
    public const string Open = "open";

    /// <summary>A sequence that has ended.</summary>
    public const string Closed = "closed";

    /// <summary>Nothing due.</summary>
    public const string None = "none";

    /// <summary>The email channel.</summary>
    public const string Email = "email";

    /// <summary>The LinkedIn channel.</summary>
    public const string LinkedIn = "linkedin";

    /// <summary>The person wrote in after the first touch.</summary>
    public const string Replied = "replied";

    /// <summary>The person had three verified touches in fourteen days.</summary>
    public const string ThreeTouches = "three touches";

    /// <summary>Day 0 is more than fourteen days ago.</summary>
    public const string WindowPassed = "window passed";

    /// <summary>The first touch named no role.</summary>
    public const string NoRole = "no role";

    /// <summary>The follow-up went: thirty days with nothing.</summary>
    public const string Quiet = "30 days quiet";

    /// <summary>The next touch is not due yet.</summary>
    public const string NotDue = "not due";

    /// <summary>The email went to a shared box and the person never accepted on LinkedIn.</summary>
    public const string SharedBox = "shared mailbox";

    /// <summary>The email's thread is not on record, so there is nothing to reply in.</summary>
    public const string NoThread = "no thread to reply in";

    /// <summary>The email bounced and the person never accepted on LinkedIn.</summary>
    public const string Bounced = "bounced";

    /// <summary>No touch has gone to the person.</summary>
    public const string NoTouch = "no touch";

    /// <summary>The verified touches in the fourteen days ending today.</summary>
    public static int Recent(IReadOnlyList<SequenceStep> touches, DateOnly today) =>
        touches.Count(t => today.DayNumber - t.Day.DayNumber is >= 0 and < WindowDays);

    /// <summary>The next touch due for one person on one Central day, or the reason there is none.</summary>
    public static SequenceAnswer Next(SequenceFacts facts, DateOnly today)
    {
        if (facts.Touches.Count == 0)
        {
            return Stop(NoTouch);
        }
        DateOnly first = facts.Touches.Min(t => t.Day);
        if (facts.Inbound.Any(day => day >= first))
        {
            return Stop(Replied);
        }
        if (facts.Ended is { Length: > 0 } ended)
        {
            return Stop(ended);
        }
        if (!facts.NamedRole)
        {
            return Stop(NoRole);
        }
        if (facts.Touches.Any(t => t.FollowUp))
        {
            return Stop(Quiet);
        }
        if (Recent(facts.Touches, today) >= Ceiling)
        {
            return Stop(ThreeTouches);
        }
        if (today.DayNumber - first.DayNumber > WindowDays)
        {
            return Stop(WindowPassed);
        }
        if (facts.EmailDay is { } emailed && !facts.SharedBox && !facts.Bounced)
        {
            return facts.HasThread ? Due(Email, emailed.AddDays(EmailGap), today) : Stop(NoThread);
        }
        if (facts.Accepted)
        {
            return Due(LinkedIn, first.AddDays(LinkedInGap), today);
        }
        if (facts.EmailDay is not null)
        {
            return Stop(facts.Bounced ? Bounced : SharedBox);
        }
        // Day 0 went and neither the email nor an accept has come: the sequence waits on its Day 2.
        return new SequenceAnswer(Open, None, null, NotDue);
    }

    /// <summary>
    /// The next touch under COLDFOLLOWUP: a cold first message with no reply gets ONE follow-up, 7 to 13
    /// days after it went (ColdFollowUp.FirstDay to LastDay). Any reply ever ends it, a follow-up already sent ends it, three
    /// touches in fourteen days still bind, and a first touch that named no role is no stop (it takes the no-role text).
    /// The clock starts at the first email for the email follow-up and at Day 0 for a LinkedIn one after an accept.
    /// </summary>
    public static SequenceAnswer NextCold(SequenceFacts facts, DateOnly today)
    {
        if (facts.Touches.Count == 0)
        {
            return Stop(NoTouch);
        }
        if (facts.Inbound.Count > 0)
        {
            return Stop(Replied);
        }
        if (facts.Ended is { Length: > 0 } ended)
        {
            return Stop(ended);
        }
        if (facts.Touches.Any(t => t.FollowUp))
        {
            return Stop(Quiet);
        }
        if (Recent(facts.Touches, today) >= Ceiling)
        {
            return Stop(ThreeTouches);
        }
        if (facts.EmailDay is { } emailed && !facts.SharedBox && !facts.Bounced)
        {
            return facts.HasThread ? Window(Email, emailed, today) : Stop(NoThread);
        }
        if (facts.Accepted)
        {
            return Window(LinkedIn, facts.Touches.Min(t => t.Day), today);
        }
        if (facts.EmailDay is not null)
        {
            return Stop(facts.Bounced ? Bounced : SharedBox);
        }
        return new SequenceAnswer(Open, None, null, NotDue);
    }

    private static SequenceAnswer Window(string channel, DateOnly first, DateOnly today) =>
        today.DayNumber - first.DayNumber > ColdFollowUp.LastDay ? Stop(WindowPassed) : Due(channel, first.AddDays(ColdFollowUp.FirstDay), today);

    private static SequenceAnswer Due(string channel, DateOnly on, DateOnly today) =>
        on <= today ? new SequenceAnswer(Open, channel, on, null) : new SequenceAnswer(Open, None, on, NotDue);

    private static SequenceAnswer Stop(string reason) => new(Closed, None, null, reason);
}
