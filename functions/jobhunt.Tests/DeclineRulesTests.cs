using JobHunt.Domain.Features.Ats;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The class checks code runs on the drafter's file: A's quote and target words, B's pay parsed by code against the floor
/// and the banked W2 hourly figure, C's screen verdict; the tracker history; the decline file; a RED decline's name and title.
/// </summary>
public sealed class DeclineRulesTests
{
    private const string Targeting = "Senior .NET and C# roles on Azure, SQL Server, architect seats, Engineering Manager, Director, VP and AI titles.";

    private const string Answers = "- Contract floor and the $100/hr W2 rate are unchanged.";

    private static readonly IReadOnlyList<string> Targets = DeclineRules.TargetWords(Targeting);

    [Fact]
    public void Target_words_are_the_candidates_the_targeting_file_names()
    {
        Assert.Contains(".NET", Targets);
        Assert.Contains("Azure", Targets);
        Assert.DoesNotContain("Head of", Targets);
        Assert.Empty(DeclineRules.TargetWords(""));
    }

    [Theory]
    [InlineData("Senior Rust Engineer", false)]
    [InlineData("GPU Kernel Developer", false)]
    [InlineData("Java Backend Engineer (Onsite)", false)]
    [InlineData("Senior .NET Developer", true)]
    [InlineData("C# Engineer", true)]
    [InlineData("Engineering Manager, Payments", true)]
    [InlineData("Azure Cloud Engineer", true)]
    [InlineData("AI Engineer", true)]
    [InlineData("Maintenance Technician", false)]
    public void A_title_is_on_target_when_it_holds_a_target_word(string title, bool on) => Assert.Equal(on, DeclineRules.OnTarget(title, Targets));

    [Fact]
    public void Class_A_needs_the_quote_in_the_message_and_a_title_with_no_target_word()
    {
        const string text = "Hi Pat,\nWe have a 6 month contract for a Senior Rust Engineer to work on GPU kernels.  Are you open to it?";
        var a = new DeclineRequest(DeclineClass.OffTarget, "Senior Rust Engineer", "Pat", "We have a 6 month contract for a Senior Rust Engineer to work on GPU kernels.");
        Assert.Null(DeclineRules.OffTarget(a, text, Targets));
        Assert.Equal("class A: the quote is not in the message", DeclineRules.OffTarget(a with { Quote = "We want a Rust person for GPU work." }, text, Targets));
        Assert.Equal("class A: the title holds a target word", DeclineRules.OffTarget(a with { Role = "Senior .NET Engineer" }, text, Targets));
        Assert.Equal("class A: no target words read", DeclineRules.OffTarget(a, text, []));
    }

    [Theory]
    [InlineData("The rate is $65 an hour c2c.", true)]
    [InlineData("Pay is $60-$70/hr on W2.", true)]
    [InlineData("The rate is $100/hr W2.", false)]
    [InlineData("The base salary is $120,000 to $140,000.", true)]
    [InlineData("The band is $150k-$175k.", false)]
    [InlineData("Compensation is $185,000 a year.", false)]
    [InlineData("We pay well and the team is great.", false)]
    public void Class_B_reads_the_pay_from_the_quote_and_compares_its_top(string quote, bool rate)
    {
        var b = new DeclineRequest(DeclineClass.Rate, "Java Developer", "Pat", quote);
        Assert.Equal(rate, DeclineRules.Rate(b, "Hello.\n" + quote + "\nThanks.", DeclineRules.Hourly(Answers)) is null);
    }

    [Theory]
    [InlineData("$65 an hour", 65, true)]
    [InlineData("$60-$70/hr", 70, true)]
    [InlineData("$120k to $140k", 140000, false)]
    [InlineData("$95,000 per year", 95000, false)]
    [InlineData("$150,000", 150000, false)]
    public void Pay_reads_the_top_and_the_unit_of_a_figure(string sentence, int top, bool hourly)
    {
        var pay = Assert.Single(DeclineRules.Pay(sentence));
        Assert.Equal((top, hourly), (pay.Top, pay.Hourly));
    }

    [Fact]
    public void A_small_figure_with_no_unit_and_no_hour_word_is_left_out()
    {
        Assert.Empty(DeclineRules.Pay("A $50 gift card for your time."));
        Assert.Single(DeclineRules.Pay("Paid at $50, hourly."));
    }

    [Fact]
    public void An_hourly_rate_is_no_class_B_when_no_W2_figure_is_banked()
    {
        Assert.Equal(100, DeclineRules.Hourly(Answers));
        Assert.Null(DeclineRules.Hourly("No rates here."));
        var b = new DeclineRequest(DeclineClass.Rate, "Java Developer", "Pat", "The rate is $65 an hour c2c.");
        Assert.Equal("class B: no W2 hourly figure is banked", DeclineRules.Rate(b, "The rate is $65 an hour c2c.", null));
    }

    [Fact]
    public void Class_C_is_a_carried_verdict_or_first_contact_never_the_blacklist()
    {
        Assert.Null(DeclineRules.Red("carried"));
        Assert.Null(DeclineRules.Red("first contact"));
        Assert.NotNull(DeclineRules.Red("blacklist"));
        Assert.NotNull(DeclineRules.Red(null));
    }

    [Fact]
    public void A_call_an_interview_or_a_submittal_on_the_tracker_is_history()
    {
        string[][] tracker = [["3901", "Pat Doe", "Quarry Hire", "Email", "11/1/2026", "pat@quarryhire.example", "Phone screen booked 11/3"],
            ["3902", "Sam Roe", "Quarry Hire", "Email", "11/1/2026", "sam@quarryhire.example", "INBOUND, no reply"]];
        Assert.True(DeclineRules.History("pat@quarryhire.example", "Pat Doe", tracker));
        Assert.False(DeclineRules.History("sam@quarryhire.example", "Sam Roe", tracker));
    }

    [Fact]
    public void The_decline_file_reads_a_drafter_s_A_or_B_and_only_the_pass_s_own_C()
    {
        var a = DeclineRequest.Read("{\"class\":\"A\",\"role\":\"Rust Engineer\",\"first_name\":\"Pat\",\"quote\":\"We need Rust.\"}");
        Assert.Equal(new DeclineRequest(DeclineClass.OffTarget, "Rust Engineer", "Pat", "We need Rust."), a);
        Assert.Null(DeclineRequest.Read("{\"class\":\"C\",\"role\":\"Rust Engineer\",\"first_name\":\"Pat\",\"quote\":\"red\"}"));
        Assert.Null(DeclineRequest.Read("{\"class\":\"A\",\"role\":\"\",\"first_name\":\"Pat\",\"quote\":\"x\"}"));
        Assert.Null(DeclineRequest.Read("not json"));
        var c = new DeclineRequest(DeclineClass.Red, "Java Developer", "Pat", "red: first contact G1 G2") { Thread = "t1", To = "pat@quarryhire.example", Subject = "Re: Java Developer" };
        Assert.Equal(c, DeclineRequest.Read(c.Json(), drafter: false));
    }

    [Theory]
    [InlineData("Re: Senior Java Developer role", "Senior Java Developer")]
    [InlineData("Fwd: Data Engineer opportunity", "Data Engineer")]
    [InlineData("Earn money from home", null)]
    [InlineData("Java Developer - Remote | W2", null)]
    public void A_RED_decline_takes_its_title_from_a_plain_subject_only(string subject, string? role) => Assert.Equal(role, DeclineRules.RoleOf(subject));

    [Theory]
    [InlineData("Pat Doe", "Pat")]
    [InlineData("pat", null)]
    [InlineData("TEAM HIRING", null)]
    [InlineData("", null)]
    public void A_RED_decline_takes_its_first_name_from_a_plain_display_name_only(string name, string? first) => Assert.Equal(first, DeclineRules.FirstNameOf(name));
}
