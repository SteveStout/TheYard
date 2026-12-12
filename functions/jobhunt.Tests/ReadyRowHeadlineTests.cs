using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The resume headline band: build_tailored_resume.py's own cleaning of a posting title and its 48-character limit, so a
/// READY row whose headline will not build goes to NEEDS STEVE at pick time with "headline: N characters". The titles
/// and their cleaned headlines are the builder's own answers to --clean. The builder's level floor: a headline below Staff
/// or Lead is not printed (the headline of record stays), so only an empty one holds it.
/// </summary>
public sealed class ReadyRowHeadlineTests
{
    [Theory]
    [InlineData("Senior Engineering Manager (Patient New Verticals)", "SENIOR ENGINEERING MANAGER (PATIENT NEW VERTICALS)")]
    [InlineData("Staff / Principal Software Engineer – Cloud Platform & SaaS", "STAFF / PRINCIPAL SOFTWARE ENGINEER")]
    [InlineData("Senior Software Engineer, Java | SaaS Backup", "SENIOR SOFTWARE ENGINEER")]
    [InlineData("Staff Engineer (Remote)", "STAFF ENGINEER")]
    [InlineData("Technical Lead Manager", "TECHNICAL LEAD MANAGER")]
    [InlineData("Principal Software Engineer (Remote - US)", "PRINCIPAL SOFTWARE ENGINEER")]
    [InlineData("Staff Software Engineer, Platform, St. Louis, MO", "STAFF SOFTWARE ENGINEER")]
    [InlineData("Lead .NET Engineer - R12345", "LEAD .NET ENGINEER")]
    [InlineData("REQ-2231 - Principal Engineer", "PRINCIPAL ENGINEER")]
    [InlineData("Engineering Manager [Hybrid]", "ENGINEERING MANAGER")]
    [InlineData("Software Architect (C#/.NET) #4471", "SOFTWARE ARCHITECT (C#/.NET)")]
    [InlineData("Director of Engineering; Payments", "DIRECTOR OF ENGINEERING")]
    [InlineData("Staff Engineer · Remote", "STAFF ENGINEER")]
    [InlineData("Principal Architect (Azure Integration Services and Developer Experience)", "PRINCIPAL ARCHITECT (AZURE INTEGRATION SERVICES AND DEVELOPER EXPERIENCE)")]
    [InlineData("Sr. Manager, Software Engineering", "SR. MANAGER")]
    [InlineData("Lead Engineer (L5)", "LEAD ENGINEER")]
    [InlineData("Principal Engineer, Data (Hybrid, NYC)", "PRINCIPAL ENGINEER")]
    [InlineData("Staff Product Engineer (Full Stack)", "STAFF PRODUCT ENGINEER (FULL STACK)")]
    [InlineData("Senior Software Engineer II - Backend, Payments (US Remote)", "SENIOR SOFTWARE ENGINEER II")]
    public void A_title_cleans_to_the_headline_the_builder_prints(string title, string headline) =>
        Assert.Equal(headline, ResumeHeadline.Clean(title));

    [Fact]
    public void A_headline_past_the_builder_s_48_characters_is_held_with_its_length_and_one_that_fits_is_not()
    {
        Assert.Equal(48, ResumeHeadline.MaxChars);
        Assert.Equal("headline: 50 characters", ResumeHeadline.Hold("Senior Engineering Manager (Patient New Verticals)"));
        Assert.Equal("headline: 73 characters", ResumeHeadline.Hold("Principal Architect (Azure Integration Services and Developer Experience)"));
        Assert.Null(ResumeHeadline.Hold("Staff / Principal Software Engineer – Cloud Platform & SaaS"));
        Assert.Null(ResumeHeadline.Hold(new string('A', 48)));
        Assert.Null(ResumeHeadline.Hold("STAFF " + new string('A', 42)));
        Assert.Equal("headline: 49 characters", ResumeHeadline.Hold("STAFF " + new string('A', 43)));
        Assert.Equal("headline: a character outside ASCII", ResumeHeadline.Hold("Ingénieur logiciel principal"));
        Assert.Equal("headline: nothing left once the codes and locations are out", ResumeHeadline.Hold("(Remote)"));
    }

    [Fact]
    public void A_headline_below_the_level_floor_is_not_printed_so_only_an_empty_one_is_held()
    {
        Assert.Null(ResumeHeadline.Hold("Senior Software Engineer, Payments Platform Reliability and Scale"));
        Assert.Equal(69, ResumeHeadline.Clean("Senior Software Engineer (Distributed Systems and Developer Platform)").Length);
        Assert.Null(ResumeHeadline.Hold("Senior Software Engineer (Distributed Systems and Developer Platform)"));
        Assert.Null(ResumeHeadline.Hold(new string('A', 49)));
        Assert.Null(ResumeHeadline.Hold("Ingénieur logiciel senior"));
        Assert.Null(ResumeHeadline.Hold("Leadership Engineer for Distributed Payments Platform Reliability"));
        Assert.Null(ResumeHeadline.Hold("Senior Software Engineer - Team lead"));
        Assert.Equal("headline: nothing left once the codes and locations are out", ResumeHeadline.Hold("(Remote)"));
    }

    [Fact]
    public void Member_of_Technical_Staff_names_no_level_so_its_long_title_is_not_held_unless_it_names_one()
    {
        Assert.Equal(69, ResumeHeadline.Clean("Member of Technical Staff Machine Learning Infrastructure Reliability").Length);
        Assert.Null(ResumeHeadline.Hold("Member of Technical Staff Machine Learning Infrastructure Reliability"));
        Assert.Null(ResumeHeadline.Hold("Member of the Technical Staff Machine Learning Infrastructure Platform"));
        Assert.Equal("headline: 62 characters", ResumeHeadline.Hold("Member of Technical Staff Lead Machine Learning Infrastructure"));
        Assert.Equal("headline: 57 characters", ResumeHeadline.Hold("Staff Member of Technical Staff Machine Learning Platform"));
    }

    [Theory]
    [InlineData("Staff")]
    [InlineData("Lead")]
    [InlineData("Principal")]
    [InlineData("Distinguished")]
    [InlineData("Fellow")]
    [InlineData("Architect")]
    [InlineData("Manager")]
    [InlineData("Mgr")]
    [InlineData("Director")]
    [InlineData("Head")]
    [InlineData("VP")]
    [InlineData("AVP")]
    [InlineData("SVP")]
    [InlineData("President")]
    [InlineData("Chief")]
    [InlineData("CTO")]
    [InlineData("CIO")]
    public void Each_level_word_of_the_builder_keeps_a_long_headline_held_for_its_length(string level)
    {
        string title = level + " of Engineering for Distributed Payments Platform Reliability";
        string headline = ResumeHeadline.Clean(title);
        Assert.True(headline.Length > ResumeHeadline.MaxChars);
        Assert.Equal($"headline: {headline.Length} characters", ResumeHeadline.Hold(title));
        Assert.Equal("headline: a character outside ASCII", ResumeHeadline.Hold(level + " Ingénieur"));
    }

    [Fact]
    public void Headway_s_saved_posting_is_held_off_READY_with_its_headline_length_in_the_candidates_file()
    {
        var board = Assert.Single(PublicBoardReader.Read("ashby", File.ReadAllText(ReadyRowFixtures.Path("ashby_headway_9ef73ae3.json"))));
        var headway = new Candidate("feed:ashby", "Headway", board.Title, board.Url, "ashby", board.Posted, board.Location,
            PostingRules.Stance(board.Workplace, board.Location, board.IsRemote), board.CompMax, "feed", board.Text + " C# on Azure");
        var passed = JobsGates.Judge(headway, [], [], new DateOnly(2026, 11, 9));
        var fits = JobsGates.Judge(headway with { Title = "Engineering Manager" }, [], [], new DateOnly(2026, 11, 9));

        Assert.Null(passed.Failed);
        Assert.Equal(50, board.Title.Length);
        Assert.Equal("headline: 50 characters", passed.Hold);
        Assert.Equal("", fits.Hold);
        string[] lines = JobsFiles.Write("s", [passed], []).Split('\n');
        int hold = JobsFiles.Columns.ToList().IndexOf("Hold");
        Assert.Equal("headline: 50 characters", lines[2].Split('\t')[hold]);
    }
}
