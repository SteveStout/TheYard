using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// LOWBALL-v2, the below-range reply on email, in the words Steve approved: the greeting by the Central hour, "You remember
/// correctly;" only for a recruiter who guessed the figure was too low, the figure and the days on site in one line, the
/// line that keeps a recruiter he has written to before, the ask a "no" answers well, the bold portfolio line directly
/// above the one link. LinkedIn keeps LOWBALL-v1. People, companies and addresses are invented (RULE 79).
/// </summary>
public sealed class LowballEmailTests
{
    private static readonly DateTimeOffset Morning = new(2026, 12, 17, 15, 45, 0, TimeSpan.Zero);

    private const string Quote = "I got the rate this morning and its $70/hr. Im guessing that is too low from what I remember!";

    private const string Onsite = "This role is set to be an on-site role (4days on-site ;1 day remote) and not open to remote right now";

    private static DeclineRequest Wes() =>
        new(DeclineClass.Rate, "Software Engineer", "Wes", Quote) { Figure = "$70/hr", Onsite = Onsite, Client = "Fenn/Morrow" };

    [Fact]
    public void His_approved_text_comes_out_word_for_word()
    {
        var mail = Lowball.Email(Wes(), steveWrote: true, "New Local Role", "abc123", Morning);
        Assert.Equal("Wes,\n\nGood morning!\n\nThank you for getting the rate and for being straight with me. You remember correctly; $70/hr sits below my range, and with 4 days on-site, Fenn/Morrow is not the right fit for me.\n\n"
            + "I would still like to keep working with you. I am targeting fully remote Staff and Lead roles in .NET and Azure, and I am open to engineering management as well.\n\n"
            + "Would it be a bad idea to send the next fully remote one my way when it comes with a higher approved range?\n\n"
            + "My portfolio and resume are here.\nhttps://theyard.stevenstout.biz/?view=review&r=abc123\n\nHave a wonderful week,\nSteve", mail.Text);
        Assert.Contains("<div><b>My portfolio and resume are here.</b></div>", mail.Html, StringComparison.Ordinal);
        Assert.Empty(Lowball.Check(mail.Text, Wes(), "abc123"));
    }

    [Fact]
    public void A_first_touch_with_no_guess_and_no_days_thanks_them_for_the_role_and_claims_no_history()
    {
        var request = new DeclineRequest(DeclineClass.Rate, "Senior Software Engineer", "Ravi", "The client has budgeted $130K-$160K for this one.") { Figure = "$130K-$160K" };
        string text = Lowball.Email(request, steveWrote: false, "Role", "abc123", Morning.AddHours(4)).Text;
        Assert.StartsWith("Ravi,\n\nGood afternoon!\n\nThank you for thinking of me for the Senior Software Engineer role. $130K-$160K sits below my range.\n\nI am targeting fully remote", text, StringComparison.Ordinal);
        Assert.DoesNotContain("You remember", text, StringComparison.Ordinal);
        Assert.DoesNotContain("still like", text, StringComparison.Ordinal);
        Assert.Empty(Lowball.Check(text, request, "abc123"));
    }

    [Fact]
    public void A_salary_in_a_thread_he_wrote_in_thanks_them_for_the_range()
    {
        var request = new DeclineRequest(DeclineClass.Rate, "Staff Engineer", "Ravi", "It tops out at $150K.") { Figure = "$150K" };
        Assert.Contains("Thank you for getting the range and for being straight with me. $150K sits below my range.\n", Lowball.Email(request, true, "Role", "abc123", Morning).Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("This role is 4days on-site ;1 day remote", "with 4 days on-site")]
    [InlineData("It is hybrid, three days a week in the office.", "with 3 days on-site")]
    [InlineData("Hybrid, 1 day remote and 4 days onsite", "with 4 days on-site")]
    [InlineData("Hybrid: remote 2 days a week and onsite 3 days a week.", "with 3 days on-site")]
    [InlineData("You can work from home 2 days a week, the office needs you 3 days a week.", "with 3 days on-site")]
    [InlineData("Two days a month on site in Millbrook.", "with 2 days a month on-site")]
    [InlineData("This one is fully onsite in Millbrook.", "with the on-site days")]
    public void The_days_are_read_from_the_sentence_by_code(string onsite, string words)
    {
        var request = Wes() with { Onsite = onsite, Client = "" };
        string text = Lowball.Email(request, true, "Role", "abc123", Morning).Text;
        Assert.Contains($"$70/hr sits below my range, and {words}, the Software Engineer role is not the right fit for me.", text, StringComparison.Ordinal);
        Assert.Empty(Lowball.Check(text, request, "abc123"));
    }

    [Fact]
    public void Another_number_of_days_a_second_question_a_pass_or_a_gap_above_the_link_fails_the_check()
    {
        string good = Lowball.Email(Wes(), true, "Role", "abc123", Morning).Text;
        Assert.Contains("number", Lowball.Check(good.Replace("4 days", "5 days", StringComparison.Ordinal), Wes(), "abc123"));
        Assert.Contains("question", Lowball.Check(good.Replace("as well.", "as well?", StringComparison.Ordinal), Wes(), "abc123"));
        Assert.Contains("pass", Lowball.Check(good.Replace("is not the right fit for me.", "is one I am going to pass on.", StringComparison.Ordinal), Wes(), "abc123"));
        Assert.Contains("links", Lowball.Check(good.Replace("are here.\n", "are here.\n\n", StringComparison.Ordinal), Wes(), "abc123"));
        Assert.Contains("question", Lowball.Check(good.Replace(Lowball.NextOne, "Do you have any remote roles open now?", StringComparison.Ordinal), Wes(), "abc123"));
    }

    [Fact]
    public void The_decline_file_reads_the_client()
    {
        var r = DeclineRequest.Read("{\"class\":\"B\",\"role\":\"Software Engineer\",\"first_name\":\"Wes\",\"quote\":\"q $70/hr\",\"figure\":\"$70/hr\",\"client\":\"Fenn/Morrow\"}");
        Assert.Equal("Fenn/Morrow", r!.Client);
    }
}
