using System.Text.RegularExpressions;
using TheYard.Api.Features.Docs;

namespace TheYard.Tests;

/// <summary>
/// What the Person says he knows is on the resume the site serves (ADR: The resume has an address): every
/// <see cref="AboutPerson.KnowsAbout"/> term is in the served PDF's text, as written or through the one alias the
/// resume uses for it, and nothing off his record is ever claimed. A term a new resume drops fails here before a
/// search engine reads it.
/// </summary>
public class KnowsAboutResumeTests
{
    /// <summary>A term the structured data names, and the phrase the resume writes it as.</summary>
    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
    {
        ["Entity Framework Core"] = "EF Core",
        ["Azure SQL Database"] = "Azure SQL",
        ["Test-driven development"] = "TDD",
        ["Blue-green deployment"] = "blue-green releases",
    };

    /// <summary>What is not on his record, so the Person never claims it.</summary>
    private static readonly string[] Never = ["AWS", "GitHub Copilot", "Microservices", "Domain-driven design", "Kubernetes", "MCP"];

    private static string Squeezed(string text) => Regex.Replace(text, @"\s+", "");

    private static string ResumeText() =>
        Squeezed(PdfText.Of(File.ReadAllBytes(Path.Combine(Repo.Root(), "api", "TheYard.Api", "wwwroot", "docs", "resume.pdf"))));

    [Fact]
    public void Every_term_the_Person_knows_is_in_the_served_resume_s_text()
    {
        string resume = ResumeText();
        Assert.True(resume.Length > 3000, $"read {resume.Length} characters of the resume");

        string[] missing = AboutPerson.KnowsAbout
            .Where(term => !resume.Contains(Squeezed(Aliases.GetValueOrDefault(term, term)), StringComparison.OrdinalIgnoreCase))
            .ToArray();

        Assert.True(missing.Length == 0, $"not in the served resume: {string.Join(", ", missing)}");
    }

    [Fact]
    public void The_Person_never_claims_what_is_off_his_record_and_names_each_term_once()
    {
        foreach (string term in Never)
        {
            Assert.DoesNotContain(AboutPerson.KnowsAbout, known => known.Equals(term, StringComparison.OrdinalIgnoreCase));
        }
        Assert.Equal(AboutPerson.KnowsAbout.Length, AboutPerson.KnowsAbout.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        // Every alias is for a term the Person names, so the table never grows past what the list needs.
        Assert.All(Aliases.Keys, term => Assert.Contains(term, AboutPerson.KnowsAbout));
    }
}
