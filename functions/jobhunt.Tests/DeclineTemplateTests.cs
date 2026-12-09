using JobHunt.Domain.Features.Ats;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// DECLINE-v2, byte for byte from golden files (each class, the plain part and the HTML part) and from the approved
/// words themselves; each ReasonLine, no number of his, one question for A and B and none for C; and the Check.
/// </summary>
public sealed class DeclineTemplateTests
{
    /// <summary>The approved text, the link line filled by the shared builder.</summary>
    private const string Approved = "Pat,\n\nThank you for thinking of me for the Senior Rust Engineer role.\n\n{ReasonLine}\n\nI am targeting fully remote Staff, Lead, Principal and engineering management seats on .NET and Azure. Could you put me in touch with the recruiter on your team who handles those roles?\n\nI highly encourage you to check out my portfolio. It shows I can hit the ground running, and it gives you something concrete to put in front of a hiring manager to move me to the top of the pile.\n\nPortfolio\nhttps://theyard.stevenstout.biz/?view=review&r=abc123\n\nHave a wonderful week,\nSteve";

    private const string Intro = "I am targeting fully remote Staff, Lead, Principal and engineering management seats on .NET and Azure. Could you put me in touch with the recruiter on your team who handles those roles?\n\n";

    private static string Golden(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "functions", "jobhunt.Tests", "Fixtures", "decline", name);
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }
        }
        throw new InvalidOperationException($"the golden file {name} is not found");
    }

    [Theory]
    [InlineData(DeclineClass.OffTarget, "a", "My background is .NET and Azure, so this one is not a fit.")]
    [InlineData(DeclineClass.Rate, "b", "The rate is below my range, so I will pass on this one.")]
    [InlineData(DeclineClass.Red, "c", "I will pass on this one.")]
    public void DECLINE_v2_renders_the_approved_words_byte_for_byte(DeclineClass kind, string file, string reason)
    {
        var mail = DeclineTemplate.Render(kind, "Pat", "Senior Rust Engineer", "Rust contract", "abc123");
        string approved = Approved.Replace("{ReasonLine}", reason, StringComparison.Ordinal);
        Assert.Equal(kind == DeclineClass.Red ? approved.Replace(Intro, "", StringComparison.Ordinal) : approved, mail.Text);
        Assert.Equal(Golden(file + ".txt"), mail.Text);
        Assert.Equal(Golden(file + ".html"), mail.Html);
        Assert.Equal("Re: Rust contract", mail.Subject);
        Assert.Empty(DeclineTemplate.Check(mail, kind, "abc123"));
        Assert.Equal("DECLINE-v2", DeclineTemplate.Version);
    }

    [Theory]
    [InlineData(DeclineClass.OffTarget, 1)]
    [InlineData(DeclineClass.Rate, 1)]
    [InlineData(DeclineClass.Red, 0)]
    public void A_and_B_ask_one_question_C_asks_none_and_no_decline_states_a_number(DeclineClass kind, int questions)
    {
        var mail = DeclineTemplate.Render(kind, "Pat", "Data Labeling Specialist", "Re: Labeling work", "abc123");
        string prose = mail.Text.Replace(Portfolio.Link("abc123"), "", StringComparison.Ordinal);
        Assert.Equal(questions, prose.Count(c => c == '?'));
        Assert.DoesNotMatch(@"\d", prose);
        Assert.DoesNotContain("$", mail.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_check_finds_a_blank_a_dash_a_tell_a_wrong_link_and_a_second_question()
    {
        var good = DeclineTemplate.Render(DeclineClass.OffTarget, "Pat", "Java Developer", "Java role", "abc123");
        Assert.Contains("blank", DeclineTemplate.Check(DeclineTemplate.Render(DeclineClass.OffTarget, "", "Java Developer", "Java role", "abc123"), DeclineClass.OffTarget, "abc123"));
        Assert.Contains("blank", DeclineTemplate.Check(DeclineTemplate.Render(DeclineClass.OffTarget, "Pat", "", "Java role", "abc123"), DeclineClass.OffTarget, "abc123"));
        Assert.Contains("dash", DeclineTemplate.Check(DeclineTemplate.Render(DeclineClass.OffTarget, "Pat", "Java \u2014 Developer", "Java role", "abc123"), DeclineClass.OffTarget, "abc123"));
        Assert.Contains("tell", DeclineTemplate.Check(DeclineTemplate.Render(DeclineClass.OffTarget, "Pat", "Robust Java Developer", "Java role", "abc123"), DeclineClass.OffTarget, "abc123"));
        Assert.Contains("links", DeclineTemplate.Check(good, DeclineClass.OffTarget, "zzz999"));
        Assert.Contains("question", DeclineTemplate.Check(good, DeclineClass.Red, "abc123"));
        Assert.Contains("question", DeclineTemplate.Check(DeclineTemplate.Render(DeclineClass.OffTarget, "Pat", "Java Developer?", "Java role", "abc123") with { Text = good.Text + "\nWhy?" }, DeclineClass.OffTarget, "abc123"));
        Assert.Contains("sign-off", DeclineTemplate.Check(good with { Text = good.Text + "\nSent from my phone" }, DeclineClass.OffTarget, "abc123"));
        Assert.Contains("subject", DeclineTemplate.Check(good with { Subject = "Re:" }, DeclineClass.OffTarget, "abc123"));
    }

    [Fact]
    public void The_letters_and_labels_name_each_class()
    {
        Assert.Equal(["A", "B", "C"], [DeclineTemplate.Letter(DeclineClass.OffTarget), DeclineTemplate.Letter(DeclineClass.Rate), DeclineTemplate.Letter(DeclineClass.Red)]);
        Assert.Equal(["OFF-TARGET", "RATE", "RED"], [DeclineTemplate.Label(DeclineClass.OffTarget), DeclineTemplate.Label(DeclineClass.Rate), DeclineTemplate.Label(DeclineClass.Red)]);
    }
}
