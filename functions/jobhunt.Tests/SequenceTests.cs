using JobHunt.Domain.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The campaign's sequence (RULE 25 as amended 12/5): every answer Sequence.Next can give, from a person's verified touches
/// and inbound days. Day 0 is Tuesday 12/1 on LinkedIn, Day 2 the email on 12/3, Day 7 the follow-up on 12/8.
/// </summary>
public sealed class SequenceTests
{
    private static readonly DateOnly DayZero = new(2026, 12, 1);

    private static SequenceFacts Facts(Func<SequenceFacts, SequenceFacts>? edit = null)
    {
        var facts = new SequenceFacts
        {
            Touches = [new SequenceStep(DayZero, Sequence.LinkedIn), new SequenceStep(DayZero.AddDays(2), Sequence.Email)],
            NamedRole = true,
            EmailDay = DayZero.AddDays(2),
            HasThread = true,
        };
        return edit is null ? facts : edit(facts);
    }

    [Fact]
    public void The_follow_up_is_due_by_email_five_central_days_after_the_day_2_email()
    {
        var answer = Sequence.Next(Facts(), DayZero.AddDays(7));

        Assert.Equal(new SequenceAnswer(Sequence.Open, Sequence.Email, DayZero.AddDays(7), null), answer);
    }

    [Fact]
    public void The_day_before_it_is_not_due()
    {
        Assert.Equal(new SequenceAnswer(Sequence.Open, Sequence.None, DayZero.AddDays(7), Sequence.NotDue), Sequence.Next(Facts(), DayZero.AddDays(6)));
    }

    [Fact]
    public void A_no_email_day_on_day_7_leaves_it_due_on_the_next_sending_day()
    {
        Assert.Equal(Sequence.Email, Sequence.Next(Facts(), DayZero.AddDays(8)).Due);
    }

    [Fact]
    public void Any_reply_after_the_first_touch_ends_it()
    {
        Assert.Equal(Sequence.Replied, Sequence.Next(Facts(f => f with { Inbound = [DayZero.AddDays(4)] }), DayZero.AddDays(7)).Reason);
        Assert.Equal(Sequence.Closed, Sequence.Next(Facts(f => f with { Inbound = [DayZero] }), DayZero.AddDays(7)).State);
    }

    [Fact]
    public void A_message_from_them_before_the_first_touch_is_not_a_reply_to_it()
    {
        Assert.Equal(Sequence.Email, Sequence.Next(Facts(f => f with { Inbound = [DayZero.AddDays(-20)] }), DayZero.AddDays(7)).Due);
    }

    [Fact]
    public void A_first_touch_with_no_role_gets_no_follow_up()
    {
        Assert.Equal(Sequence.NoRole, Sequence.Next(Facts(f => f with { NamedRole = false }), DayZero.AddDays(7)).Reason);
    }

    [Fact]
    public void Three_verified_touches_in_fourteen_days_is_the_ceiling()
    {
        var answer = Sequence.Next(Facts(f => f with { Touches = [.. f.Touches, new SequenceStep(DayZero.AddDays(1), Sequence.LinkedIn)] }), DayZero.AddDays(7));

        Assert.Equal((Sequence.Closed, Sequence.ThreeTouches), (answer.State, answer.Reason));
    }

    [Fact]
    public void After_the_follow_up_thirty_quiet_days()
    {
        var answer = Sequence.Next(Facts(f => f with { Touches = [.. f.Touches, new SequenceStep(DayZero.AddDays(7), Sequence.Email, FollowUp: true)] }), DayZero.AddDays(9));

        Assert.Equal((Sequence.Closed, Sequence.None, Sequence.Quiet), (answer.State, answer.Due, answer.Reason));
    }

    [Fact]
    public void Day_0_more_than_fourteen_days_ago_is_a_window_passed()
    {
        Assert.Equal(Sequence.WindowPassed, Sequence.Next(Facts(), DayZero.AddDays(15)).Reason);
        Assert.Equal(Sequence.Email, Sequence.Next(Facts(), DayZero.AddDays(14)).Due);
    }

    [Fact]
    public void An_email_with_no_thread_on_record_has_nothing_to_reply_in()
    {
        Assert.Equal(Sequence.NoThread, Sequence.Next(Facts(f => f with { HasThread = false }), DayZero.AddDays(7)).Reason);
    }

    [Fact]
    public void Accepted_with_no_email_is_a_linkedin_message_on_day_7()
    {
        var facts = Facts(f => f with { Touches = [f.Touches[0]], EmailDay = null, HasThread = false, Accepted = true });

        Assert.Equal(new SequenceAnswer(Sequence.Open, Sequence.LinkedIn, DayZero.AddDays(7), null), Sequence.Next(facts, DayZero.AddDays(7)));
        Assert.Equal(Sequence.NotDue, Sequence.Next(facts, DayZero.AddDays(6)).Reason);
    }

    [Fact]
    public void A_bounce_ends_the_email_leg_and_linkedin_may_still_finish()
    {
        Assert.Equal(Sequence.LinkedIn, Sequence.Next(Facts(f => f with { Bounced = true, Accepted = true }), DayZero.AddDays(7)).Due);
        Assert.Equal(Sequence.Bounced, Sequence.Next(Facts(f => f with { Bounced = true }), DayZero.AddDays(7)).Reason);
    }

    [Fact]
    public void A_shared_box_email_gets_no_follow_up_unless_they_accepted()
    {
        Assert.Equal(Sequence.SharedBox, Sequence.Next(Facts(f => f with { SharedBox = true }), DayZero.AddDays(7)).Reason);
        Assert.Equal(Sequence.LinkedIn, Sequence.Next(Facts(f => f with { SharedBox = true, Accepted = true }), DayZero.AddDays(7)).Due);
    }

    [Fact]
    public void A_closed_posting_or_a_screen_booked_ends_it()
    {
        Assert.Equal("posting closed", Sequence.Next(Facts(f => f with { Ended = "posting closed" }), DayZero.AddDays(7)).Reason);
    }

    [Fact]
    public void Day_0_alone_waits_on_its_day_2()
    {
        var answer = Sequence.Next(Facts(f => f with { Touches = [f.Touches[0]], EmailDay = null, HasThread = false }), DayZero.AddDays(1));

        Assert.Equal(new SequenceAnswer(Sequence.Open, Sequence.None, null, Sequence.NotDue), answer);
    }

    [Fact]
    public void No_touch_is_no_sequence()
    {
        Assert.Equal(Sequence.NoTouch, Sequence.Next(new SequenceFacts { NamedRole = true }, DayZero).Reason);
    }

    [Fact]
    public void Recent_counts_the_fourteen_days_ending_today()
    {
        IReadOnlyList<SequenceStep> touches = [new(DayZero, Sequence.LinkedIn), new(DayZero.AddDays(5), Sequence.Email)];

        Assert.Equal(2, Sequence.Recent(touches, DayZero.AddDays(13)));
        Assert.Equal(1, Sequence.Recent(touches, DayZero.AddDays(14)));
        Assert.Equal(1, Sequence.Recent(touches, DayZero.AddDays(4)));
    }
}
