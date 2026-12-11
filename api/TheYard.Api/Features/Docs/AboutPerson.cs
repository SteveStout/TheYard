using System.Text.Json;

namespace TheYard.Api.Features.Docs;

/// <summary>
/// The Person /about's structured data names, and the home page's (index.html) names the same, field for field: who he
/// is to a search engine, in words drawn from the served resume. Every term in <see cref="KnowsAbout"/> is in the
/// resume's text, and a test reads the PDF to hold it there (ADR: The resume has an address).
/// </summary>
public static class AboutPerson
{
    // #region person-words
    /// <summary>The other names he is found under: his GitHub and LinkedIn names.</summary>
    public static readonly string[] AlternateNames = ["Steve Stout", "Steven W. Stout"];

    /// <summary>The hello photo the site already serves, as a path on the site's own address.</summary>
    public const string ImagePath = "/api/images/badges/steve-264.webp";

    /// <summary>Who he is in two sentences, each title beside where he held it, as the resume states them.</summary>
    public const string Description =
        "Staff .NET engineer and software architect in the St. Louis area. Lead Software Engineer at Storee Construction (2024 to 2026) and Staff Software Engineer on TheYard, his own platform. C#, ASP.NET Core, Azure, SQL Server, React and TypeScript.";

    /// <summary>Where he lives, as the metro area a recruiter searches; the address beside it stops at his city.</summary>
    public const string HomeLocation = "St. Louis metropolitan area, Missouri, US";

    /// <summary>What he knows, as the structured data's knowsAbout states it: each term in the served resume's text.</summary>
    public static readonly string[] KnowsAbout =
    [
        ".NET", "C#", "ASP.NET Core", "REST API design", "OpenAPI", "Entity Framework Core", "SQL Server", "Azure SQL Database",
        "Azure Cosmos DB", "Azure", "Azure App Service", "Azure Front Door", "Bicep", "Docker", "CI/CD", "React", "TypeScript",
        "Clean Architecture", "Strangler Fig migration", "Dependency injection", "Test-driven development", "Playwright", "xUnit",
        "Microsoft Entra ID", "Auth0", "Redis", "Blue-green deployment", "Software architecture", "Technical leadership", "Mentoring",
        "AI-assisted development", "Claude Code", "CodeRabbit", "Quality gates",
        "Azure Functions", "Application Insights", "Azure Key Vault", "GitHub Actions", "Linux", "CQRS",
    ];

    /// <summary>Where he studied, as the structured data's alumniOf names it: on his resume and his profile.</summary>
    public const string AlumniOf = "University of Missouri";
    // #endregion person-words

    // #region person-json-ld
    /// <summary>
    /// The Person as JSON-LD for the site at <paramref name="site"/> (no trailing slash), with <paramref name="canonical"/>
    /// as the page it is the subject of. The address stops at his city; never a street, a postcode, an email or a phone.
    /// </summary>
    public static string Json(string site, string canonical) => JsonSerializer.Serialize(new Dictionary<string, object>
    {
        ["@context"] = "https://schema.org",
        ["@type"] = "Person",
        ["@id"] = canonical + "#steven-stout",
        ["name"] = "Steven Stout",
        ["alternateName"] = AlternateNames,
        ["jobTitle"] = AboutPage.JobTitle,
        ["description"] = Description,
        ["image"] = site + ImagePath,
        ["url"] = site + "/",
        ["sameAs"] = AboutPage.SameAs,
        ["address"] = new Dictionary<string, string>
        {
            ["@type"] = "PostalAddress",
            ["addressLocality"] = "Saint Charles",
            ["addressRegion"] = "Missouri",
            ["addressCountry"] = "US",
        },
        ["homeLocation"] = new Dictionary<string, string> { ["@type"] = "Place", ["name"] = HomeLocation },
        ["knowsAbout"] = KnowsAbout,
        ["alumniOf"] = new Dictionary<string, string> { ["@type"] = "CollegeOrUniversity", ["name"] = AlumniOf },
    });
    // #endregion person-json-ld
}
