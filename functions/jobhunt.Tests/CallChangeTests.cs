using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The call watch's rule (CallChange): a message from someone on a booked call, or a calendar change on a job thread,
/// that holds a change word is a cancelled or a moved call; a booking invite's own Cancel and Reschedule links, an
/// ordinary reply and a newsletter are not. People and companies are invented, at example.com.
/// </summary>
public sealed class CallChangeTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 30, 19, 50, 49, TimeSpan.Zero);

    private static readonly BookedCall Screen = new(new DateTime(2026, 12, 1, 11, 30, 0), "Pat Lane and Steven Stout", ["pat@example.com"]);

    private const string Invite = "Event Name Recruiter Video Interview: Example Need to make changes to this event? Cancel<https://calendly.com/cancellations/a1> Reschedule<https://calendly.com/reschedulings/a1> Powered by Calendly<https://calendly.com/booking-badge> Microsoft Teams meeting Join: https://teams.microsoft.com/meet/1";

    /// <summary>The table: sender, subject, text, job thread, and the class it reads (null: no call change).</summary>
    public static TheoryData<string, string, string, bool, string?> Table() => new()
    {
        { "pat@example.com", "Re: Pat Lane and Steven Stout", "Steven, Unfortunately we filled this role now internally. As a result, I plan to cancel our interview planned tomorrow.", true, CallChange.Cancelled },
        { "pat@example.com", "Canceled: Pat Lane and Steven Stout", "Unfortunately we filled this role now internally as a Principal Software Engineer.", true, CallChange.Cancelled },
        { "pat@example.com", "Re: next steps", "The position has been filled, so we will not need tomorrow's time.", true, CallChange.Cancelled },
        { "pat@example.com", "Re: next steps", "Something came up on my side. Could we move our call to Thursday at 2?", true, CallChange.Moved },
        { "pat@example.com", "Re: next steps", "I need to reschedule, would Friday work?", true, CallChange.Moved },
        { "pat@example.com", "Re: next steps", "Looking forward to speaking tomorrow. I will send the agenda tonight.", true, null },
        { "pat@example.com", "Steven Stout and Pat Lane", Invite, true, null },
        { "news@example.com", "This week in hiring", "Readers can cancel their subscription at any time.", false, null },
        { "lee@example.com", "Canceled: Dentist", "This event has been cancelled.", false, null },
        { "lee@example.com", "Canceled: Coffee with Lee", "This event has been cancelled.", true, CallChange.Cancelled },
        { "lee@example.com", "Cancelled event: Pat Lane and Steven Stout @ Tue Dec 1", "This event has been cancelled.", false, CallChange.Cancelled },
        { "pat@example.com", "Re: next steps", "We are no longer moving forward with the role.", true, CallChange.Cancelled },
        { "pat@example.com", "Re: next steps", "The search is on hold until January.", true, CallChange.Moved },
    };

    [Theory]
    [MemberData(nameof(Table))]
    public void The_table_reads_as_it_says(string from, string subject, string text, bool job, string? expected)
    {
        var verdict = CallChange.Classify(from, subject, text, At, [Screen], job);
        Assert.Equal(expected, verdict?.Class);
    }

    [Fact]
    public void A_sender_on_the_call_names_the_call_as_the_calendar_had_it()
    {
        var verdict = CallChange.Classify("PAT@example.com", "Re: x", "I have to cancel.", At, [Screen], false);
        Assert.Same(Screen, verdict!.Call);
        Assert.Equal("Tue 12/1 11:30 AM", CallChange.When(verdict.Call));
        Assert.Equal("2026-12-01T11:30 Pat Lane and Steven Stout", CallChange.Key(verdict, "pat@example.com"));
        Assert.Equal("no call on the calendar matched", CallChange.When(null));
    }

    [Fact]
    public void A_call_more_than_seven_days_out_or_already_past_is_not_matched()
    {
        var far = Screen with { At = new DateTime(2026, 12, 9, 11, 30, 0) };
        var past = Screen with { At = new DateTime(2026, 11, 29, 11, 30, 0) };
        Assert.Null(CallChange.Classify("pat@example.com", "Re: x", "I have to cancel.", At, [far, past], false));
    }

    [Fact]
    public void A_change_word_past_the_first_600_characters_does_not_count()
    {
        string text = new string('a', 300) + " " + new string('b', 300) + " we must cancel";
        Assert.Null(CallChange.Classify("pat@example.com", "Re: x", text, At, [Screen], true));
    }

    [Fact]
    public void Sentences_are_the_first_two_before_the_quoted_history()
    {
        string text = "Steven, Unfortunately we filled this role. I plan to cancel our interview. Best, Pat ________________ From: Pat Sent: Monday";
        Assert.Equal("Steven, Unfortunately we filled this role. I plan to cancel our interview.", CallChange.Sentences(text));
    }

    [Theory]
    [InlineData("on", "on")]
    [InlineData(" ON ", "on")]
    [InlineData("shadow", "shadow")]
    [InlineData(null, "shadow")]
    [InlineData("off", "shadow")]
    public void The_switch_reads_on_or_shadow(string? value, string mode) => Assert.Equal(mode, CallChange.Mode(value));
}
