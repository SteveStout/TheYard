using JobHunt.Domain.Shared.Companies;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// RULE 89 (Steve 12/17 19:04, "like Ben, you should follow up every message and email that is a week old"): WeekRule
/// finds a thread quiet seven days, in both shapes, and never a follow-up to a follow-up; WeekGate keeps the closed and
/// the excluded out; WeekTemplate is FOLLOWUP7-v1 to the letter.
/// </summary>
public sealed class WeekFollowUpTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);

    private static ThreadMessage Them(int daysAgo, string words = "Thanks, I will pass this along.") =>
        new("Ben Nagrani <ben.nagrani@meridianlink.com>", Now.AddDays(-daysAgo), false, false, words, "stevenstout11@gmail.com", $"<b{daysAgo}@x>");

    private static ThreadMessage Us(int daysAgo, string words = "Ben, here is the updated plan.") =>
        new("Steven Stout <stevenstout11@gmail.com>", Now.AddDays(-daysAgo), true, false, words, "ben.nagrani@meridianlink.com", $"<s{daysAgo}@x>");

    [Fact]
    public void A_thread_where_we_wrote_last_seven_days_ago_is_due()
    {
        var read = WeekRule.Read([Them(9), Us(7)], Now);
        Assert.Equal(WeekVerdict.Due, read.Verdict);
        Assert.Equal("ours", read.Shape);
    }

    [Fact]
    public void A_thread_quiet_six_days_is_not_yet_due()
    {
        Assert.Equal(WeekVerdict.NotYet, WeekRule.Read([Them(9), Us(6)], Now).Verdict);
        Assert.Equal(WeekVerdict.NotYet, WeekRule.Read([Us(9), Them(6)], Now).Verdict);
    }

    [Fact]
    public void Ben_shape_their_last_message_asks_nothing_and_a_week_passed_is_due()
    {
        var read = WeekRule.Read([Us(8), Them(7, "I will be sure to share these verbatim with Orlando for his evaluation and consideration.")], Now);
        Assert.Equal(WeekVerdict.Due, read.Verdict);
        Assert.Equal("theirs", read.Shape);
    }

    [Fact]
    public void A_thread_with_their_question_unanswered_is_a_reply_owed_not_a_follow_up()
    {
        Assert.Equal(WeekVerdict.ReplyOwed, WeekRule.Read([Us(9), Them(8, "What is your base target?")], Now).Verdict);
    }

    [Fact]
    public void A_reply_from_them_resets_the_clock()
    {
        Assert.Equal(WeekVerdict.NotYet, WeekRule.Read([Us(20), Them(2, "Sounds good, talk soon.")], Now).Verdict);
    }

    [Fact]
    public void Last_two_outbound_with_no_reply_between_them_is_done()
    {
        var read = WeekRule.Read([Them(20), Us(15), Us(8)], Now);
        Assert.Equal(WeekVerdict.FollowedUp, read.Verdict);
        Assert.Equal("quiet after follow-up, no more touches", WeekRule.Reason(read.Verdict));
    }

    [Theory]
    [InlineData("Ben,\nIt has been a week since we talked about the team lead role.")]
    [InlineData("Trevor, following up on the Staff role. Have you already filled it?")]
    [InlineData("Ben, Have you given up on the written conditions?")]
    public void A_newest_message_of_ours_that_is_already_a_follow_up_is_never_followed_up(string words)
    {
        Assert.Equal(WeekVerdict.FollowedUp, WeekRule.Read([Them(15), Us(8, words)], Now).Verdict);
    }

    [Fact]
    public void A_thread_the_person_never_answered_belongs_to_the_campaign()
    {
        Assert.Equal(WeekVerdict.NeverAnswered, WeekRule.Read([Us(8)], Now).Verdict);
    }

    [Fact]
    public void A_rejection_and_a_thank_you_after_it_are_closed()
    {
        Assert.Equal(WeekVerdict.Rejected, WeekRule.Read([Us(12), Them(9, "We have decided to move forward with other candidates.")], Now).Verdict);
        Assert.Equal(WeekVerdict.Closed, WeekRule.Read([Them(9, "We decided to move forward with other candidates."), Us(8, "Thank you for letting me know, Trevor.")], Now).Verdict);
    }

    [Fact]
    public void A_polite_no_of_ours_is_closed()
    {
        Assert.Equal(WeekVerdict.Closed, WeekRule.Read([Them(9, "Onsite role in Austin, interested"), Us(8, "Thanks, but I am only interested in fully remote roles.")], Now).Verdict);
    }

    [Fact]
    public void Three_unanswered_touches_in_fourteen_days_is_the_ceiling_and_an_answered_exchange_is_not()
    {
        Assert.Equal(WeekVerdict.Ceiling, WeekRule.Read([Them(20, "ok"), Us(13, "a"), Us(11, "b"), Us(8, "c")], Now).Verdict);
        Assert.Equal(WeekVerdict.Due, WeekRule.Read([Us(13, "a"), Them(12, "ok"), Us(11, "b"), Them(10, "ok"), Us(8, "c")], Now).Verdict);
        Assert.Equal(WeekVerdict.Due, WeekRule.Read([Us(10, "a"), Us(9, "b"), Us(8, "c"), Them(7, "I will share these with Orlando.")], Now).Verdict);
    }

    [Fact]
    public void Template_is_followup7_v1_to_the_letter()
    {
        var mail = WeekTemplate.Render("Ben", "the Remote Sr Software Engineer - Team lead role.", "Follow up from MeridianLink", "abc123");
        Assert.Equal("Re: Follow up from MeridianLink", mail.Subject);
        Assert.Equal(
            "Ben,\n\nIt has been a week since we talked about the Remote Sr Software Engineer - Team lead role.\n\nIs it a bad idea to stay in contact?\n\nDo you have any status?\n\n"
            + "https://theyard.stevenstout.biz/?view=review&r=abc123\n\nThanks,\nSteve",
            mail.Text);
        Assert.Contains("<a href=\"https://theyard.stevenstout.biz/?view=review&amp;r=abc123\">", mail.Html, StringComparison.Ordinal);
        Assert.Empty(WeekTemplate.Check(mail, "Ben", "the Remote Sr Software Engineer - Team lead role.", "abc123"));
        Assert.DoesNotContain('\u2014', mail.Text);
    }

    [Fact]
    public void Template_check_catches_a_dash_a_contraction_a_blank_and_an_untagged_link()
    {
        string code = "abc123";
        Assert.Contains("dash", WeekTemplate.Check(WeekTemplate.Render("Ben", "the role \u2014 and the team", "s", code), "Ben", "the role \u2014 and the team", code));
        Assert.Contains("contraction", WeekTemplate.Check(WeekTemplate.Render("Ben", "the role that's open", "s", code), "Ben", "the role that's open", code));
        Assert.Contains("blank", WeekTemplate.Check(WeekTemplate.Render("", "the role", "s", code), "", "the role", code));
        Assert.Contains("links", WeekTemplate.Check(WeekTemplate.Render("Ben", "the role", "s", code), "Ben", "the role", "zzz999"));
        var edited = WeekTemplate.Render("Ben", "the role", "s", code);
        Assert.Contains("template", WeekTemplate.Check(edited with { Text = edited.Text.Replace("a week", "two weeks", StringComparison.Ordinal) }, "Ben", "the role", code));
    }

    private static Conversation Row(string email, string company, string name = "Pat Lee") => new()
    {
        Id = 1, PersonKey = email, FirstName = name.Split(' ')[0], FullName = name, Company = company, CompanyKey = Mail.Domain(email), Email = email,
        Source = "gmail", ThreadIds = ["t1"], LastChannel = Channel.Email, LastSubject = "Re: role", FirstTwoWayAt = Now.AddDays(-30),
        LastInboundAt = Now.AddDays(-9), LastOutboundAt = Now.AddDays(-8),
    };

    private static WeekContext Context(IReadOnlyList<NeverRow>? never = null, IReadOnlyList<string[]>? tracker = null, string blacklist = "") =>
        new(new ThreadSummary("t1", "Re: role", [Them(9), Us(8)]), never ?? WeekGate.ReadNever(Never), Blacklist.Read(blacklist), tracker ?? [], Now);

    private const string Never = "# kind\tvalue\tsource\ncompany\tWork Truck Solutions\tSteve 12/17: rejection, no further replies\ncompany\tRethinkFirst\tSteve: make him chase me\nperson\tBrandon Runkel\tSteve: make him chase me\ncompany\tMagna Legal Services\tSteve 11/23\n";

    [Fact]
    public void A_work_truck_solutions_rejection_thread_never_gets_a_follow_up()
    {
        var reasons = WeekGate.All(Row("trevor.miller@worktrucksolutions.com", "worktrucksolutions"), Context());
        Assert.Contains(reasons, r => r.StartsWith("never.tsv: Work Truck Solutions", StringComparison.Ordinal));
    }

    [Fact]
    public void A_rethinkfirst_thread_never_gets_a_follow_up()
    {
        Assert.NotEmpty(WeekGate.All(Row("brandon.runkel@rethinkfirst.com", "rethinkfirst", "Brandon Runkel"), Context()));
        Assert.NotEmpty(WeekGate.All(Row("someone@other.com", "Other", "Brandon Runkel"), Context()));
    }

    [Fact]
    public void Magna_blacklist_ats_no_reply_and_personal_addresses_are_excluded()
    {
        Assert.NotEmpty(WeekGate.All(Row("jennifer.george@magnals.com", "Magna Legal Services"), Context()));
        Assert.Contains("relay or no-reply", WeekGate.All(Row("no-reply@greenhouse.io", "Acme"), Context()));
        Assert.Contains("shared inbox", WeekGate.All(Row("scheduling@ats.rippling.com", "rippling"), Context()));
        Assert.Contains("personal address", WeekGate.All(Row("friend@gmail.com", ""), Context()));
        string blacklist = "| Added | Person | Address | Company | Steve's words | Why |\n|---|---|---|---|---|---|\n| 2026-09-29 | Vikas Yadav | vikas.y@apetan.com | Apetan Consulting LLC | \"blacklist\" | x |\n";
        Assert.Contains("blacklist", WeekGate.All(Row("vikas.y@apetan.com", "Apetan Consulting LLC", "Vikas Yadav"), Context(blacklist: blacklist)));
    }

    [Fact]
    public void A_rejection_on_the_tracker_since_the_person_last_wrote_closes_it_and_an_older_one_does_not()
    {
        string[] newer = ["5000", "Ben Nagrani", "MeridianLink", "Email", "12/15/2026", "", "REJECTION after the screen"];
        string[] older = ["1825", "Ben Nagrani", "MeridianLink", "Email", "8/4/2026", "", "BACKFILL. Rejection after the interview process"];
        var row = Row("ben.nagrani@meridianlink.com", "meridianlink", "Ben Nagrani");
        Assert.Contains(WeekGate.All(row, Context(tracker: [newer])), r => r.StartsWith("closed on the tracker", StringComparison.Ordinal));
        Assert.Empty(WeekGate.All(row, Context(tracker: [older])));
    }

    [Fact]
    public void A_waiting_network_log_follow_up_is_not_stacked()
    {
        var row = Row("ben.nagrani@meridianlink.com", "meridianlink", "Ben Nagrani") with { State = ConversationState.Drafted, DraftedAt = Now.AddDays(-2) };
        Assert.Contains(WeekGate.All(row, Context()), r => r.StartsWith("a network log follow-up", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("", WeekMode.On)]
    [InlineData("- FOLLOWUP7: shadow (dry run)", WeekMode.Shadow)]
    [InlineData("FOLLOWUP7: on", WeekMode.On)]
    [InlineData("FOLLOWUP7: off", WeekMode.Off)]
    public void The_switch_reads_from_the_switches_file_and_a_missing_line_reads_on(string text, WeekMode mode)
    {
        Assert.Equal(mode, WeekFiles.Mode("# SWITCHES\n" + text + "\n"));
    }

    [Fact]
    public void The_card_line_names_the_count_and_the_top_three_live_first()
    {
        var lines = new[]
        {
            new WeekLine("drafted", "Ana Diaz", "Acme", "Email", 9, "r-1", "l1"),
            new WeekLine("drafted", "Ben Nagrani", "meridianlink", "Email", 7, "r-2", "l2", Live: true),
            new WeekLine("skipped", "Trevor Miller", "worktrucksolutions", "Email", 8, "never.tsv", "l3"),
            new WeekLine("drafted", "Cy Ng", "Beta", "Email", 8, "r-3", "l4"),
            new WeekLine("drafted", "Di Ro", "Gamma", "Email", 12, "r-4", "l5"),
        };
        var parsed = WeekFiles.Parse(WeekFiles.ListText(lines));
        Assert.Equal("FOLLOW-UPS WAITING: 4 (top 3: Ben Nagrani (meridianlink), Cy Ng (Beta), Ana Diaz (Acme))", WeekFiles.CardLine(parsed));
        string section = WeekCard.Section(WeekFiles.ListText(lines));
        Assert.StartsWith(WeekCard.Heading, section, StringComparison.Ordinal);
        Assert.DoesNotContain("Trevor", section, StringComparison.Ordinal);
        Assert.Equal(string.Empty, WeekCard.Section(WeekFiles.ListText([lines[2]])));
    }

    [Theory]
    [InlineData("Thanks!\n\nOn Tue, Dec 8, 2026 at 4:00 PM Steven Stout wrote:\n> would Tuesday work?", false)]
    [InlineData("Sounds good. The posting is at https://jobs.example.com/?id=4 for reference.", false)]
    [InlineData("Thanks! -----Original Message----- From: Steven Would Tuesday work?", false)]
    [InlineData("What is your base target?", true)]
    public void Only_the_persons_own_words_can_ask(string snippet, bool asks)
    {
        Assert.Equal(asks, WeekRule.Asks(snippet));
    }

    [Theory]
    [InlineData("`FOLLOWUP7: off`", WeekMode.Off)]
    [InlineData("FOLLOWUP7=off", WeekMode.Off)]
    [InlineData("- FOLLOWUP7: the week's follow-up, read by the pass.\nFOLLOWUP7: off", WeekMode.Off)]
    [InlineData("- FOLLOWUP7 (RULE 89): a sentence about it", WeekMode.On)]
    public void The_switch_line_is_found_past_sentences_about_it(string text, WeekMode mode)
    {
        Assert.Equal(mode, WeekFiles.Mode(text));
    }
}
