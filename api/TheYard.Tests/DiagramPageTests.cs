using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using TheYard.Api.Features.Docs;

namespace TheYard.Tests;

/// <summary>
/// Diagram pages (ADR-020): every drawing in the catalog opens as an HTML page
/// with its SVG inlined and its title in the tab; an unknown name is a 404.
/// </summary>
public class DiagramPageTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    // #region page-tests
    [Fact]
    public async Task Every_diagram_in_the_catalog_opens_as_a_page_with_its_svg_inlined()
    {
        Assert.NotEmpty(DocumentationCatalog.Diagrams);
        foreach (var (name, diagram) in DocumentationCatalog.Diagrams)
        {
            var response = await _client.GetAsync($"/api/docs/diagrams/{name}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
            string body = await response.Content.ReadAsStringAsync();
            // The title goes through HtmlEncode on the way into the tab, so this
            // asks for the encoded form. Asserting the raw string only ever passed
            // because the first two diagram titles had nothing in them to encode:
            // the ERD arrived with an apostrophe and the assertion fell over.
            Assert.Contains($"<title>{WebUtility.HtmlEncode(diagram.Title)}</title>", body);
            Assert.Contains("name=\"viewport\"", body);
            // A search result's line under the title, and the page naming itself (ADR: Search engines are told about
            // every post, the addendum on the documents): the diagram pages stay in the sitemap as they are.
            Assert.Contains($"<meta name=\"description\" content=\"{WebUtility.HtmlEncode(DiagramPage.Description(diagram.Title))}\">", body);
            Assert.InRange(DiagramPage.Description(diagram.Title).Length, 40, 159);
            Assert.Contains($"<link rel=\"canonical\" href=\"https://theyard.stevenstout.biz/api/docs/diagrams/{name}\">", body);
            Assert.Contains("<svg", body);
            Assert.Contains("</svg>", body);
            Assert.DoesNotContain("<?xml", body);
        }
    }

    [Theory]
    [InlineData("/api/docs/diagrams/nope")]
    [InlineData("/api/docs/diagrams/infrastructure.svg")]
    [InlineData("/api/docs/diagrams")]
    public async Task An_unknown_diagram_is_a_404_not_a_file_read(string path)
    {
        var response = await _client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public void The_page_drops_an_xml_prolog_and_keeps_the_svg()
    {
        string page = DiagramPage.Render("A & B", "<?xml version=\"1.0\"?>\n<svg xmlns=\"http://www.w3.org/2000/svg\"><title>t</title></svg>", "docs/images/x.svg");

        Assert.Contains("<title>A &amp; B</title>", page);
        Assert.DoesNotContain("<?xml", page);
        Assert.Contains("<svg xmlns=\"http://www.w3.org/2000/svg\"><title>t</title></svg>", page);
        Assert.Contains("blob/main/docs/images/x.svg", page);
        // The site's own icon, so no browser asks for /favicon.ico and logs a 404.
        Assert.Contains($"<link rel=\"icon\" href=\"{ApiDocument.Favicon}\">", page);
    }

    [Fact]
    public void An_apostrophe_in_a_title_reaches_the_tab_encoded()
    {
        string page = DiagramPage.Render("TheYard's database", "<svg></svg>", "docs/images/erd.svg");

        Assert.Contains("<title>TheYard&#39;s database</title>", page);
        Assert.DoesNotContain("<title>TheYard's database</title>", page);
    }

    // #region about-page
    /// <summary>
    /// /about, the page a search for his name should find (AboutPage.cs), on this
    /// class's pattern: one small document, served by the API, its own head for a
    /// search engine and an unfurler, and a Person in its structured data that says
    /// his name, his title, his two profiles and his city, and nothing more.
    /// </summary>
    [Fact]
    public async Task The_about_page_is_served_with_its_own_head_and_a_person_that_says_no_more_than_it_should()
    {
        var response = await _client.GetAsync("/about");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        string body = await response.Content.ReadAsStringAsync();

        Assert.Contains($"<title>{WebUtility.HtmlEncode(AboutPage.Title)}</title>", body);
        Assert.Contains("<h1>Steven Stout</h1>", body);
        Assert.Contains("name=\"viewport\"", body);
        // The test host has no Site:Url, so the page names itself from the request.
        Assert.Matches("<link rel=\"canonical\" href=\"https?://[^\"]+/about\">", body);
        foreach (string property in new[] { "og:url", "og:title", "og:description", "og:image" })
        {
            Assert.Contains($"property=\"{property}\"", body);
        }
        // What a search result shows: a title it does not cut, and a description of 120 to 160 characters.
        Assert.InRange(AboutPage.Title.Length, 1, 65);
        Assert.InRange(AboutPage.Description.Length, 120, 160);
        Assert.Contains($"href=\"{AskCloseHtml.ResumeAddress}\"", body);
        foreach (string profile in AboutPage.Profiles)
        {
            Assert.Contains($"href=\"{profile}\"", body);
        }

        // Nothing fetched from another host: no stylesheet, script or font from anywhere else.
        Assert.DoesNotMatch("<link[^>]+rel=\"stylesheet\"", body);
        Assert.DoesNotMatch("<script[^>]+src=", body);
        Assert.DoesNotContain("fonts.g", body, StringComparison.Ordinal);
        Assert.DoesNotContain("\u2014", body, StringComparison.Ordinal);

        // The person: name, title, the two profiles, the city. No street, no postcode, no
        // email and no phone number, in the data or on the page.
        Match data = Regex.Match(body, "<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline);
        Assert.True(data.Success, "/about should carry its structured data");
        using var person = JsonDocument.Parse(data.Groups[1].Value);
        JsonElement root = person.RootElement;
        Assert.Equal("Person", root.GetProperty("@type").GetString());
        Assert.Equal("Steven Stout", root.GetProperty("name").GetString());
        Assert.Equal(AboutPage.JobTitle, root.GetProperty("jobTitle").GetString());
        // The profiles the page links, and his GitHub profile itself, so a search engine joins the person and not only the repository.
        Assert.Equal(AboutPage.SameAs, root.GetProperty("sameAs").EnumerateArray().Select(item => item.GetString()!).ToArray());
        Assert.Equal([.. AboutPage.Profiles, "https://github.com/SteveStout"], AboutPage.SameAs);
        // What he knows and where he studied, both on his resume (ADR: Search engines are told about every post).
        Assert.Equal(AboutPerson.KnowsAbout, root.GetProperty("knowsAbout").EnumerateArray().Select(item => item.GetString()!).ToArray());
        Assert.Equal("CollegeOrUniversity", root.GetProperty("alumniOf").GetProperty("@type").GetString());
        Assert.Equal(AboutPerson.AlumniOf, root.GetProperty("alumniOf").GetProperty("name").GetString());
        JsonElement address = root.GetProperty("address");
        Assert.Equal("Saint Charles", address.GetProperty("addressLocality").GetString());
        Assert.Equal(new[] { "@type", "addressLocality", "addressRegion", "addressCountry" }, address.EnumerateObject().Select(field => field.Name).ToArray());
        Assert.False(root.TryGetProperty("email", out _) || root.TryGetProperty("telephone", out _) || root.TryGetProperty("birthDate", out _));
        string text = Regex.Replace(body, "\"@(context|type|id)\"", "");
        Assert.DoesNotMatch(@"[\w.+-]+@[\w-]+\.[\w.]+", text);
        Assert.DoesNotMatch(@"\(?\b\d{3}\)?[ .-]\d{3}[ .-]\d{4}\b", body);
    }

    /// <summary>
    /// The two facts lines under the title line on /about, as the seo1210 mock draws them: the roles and the stack and
    /// place, once, each fact its own list item on a line of its own so a crawler reads phrases, and the dot between two
    /// facts drawn by the stylesheet, never typed.
    /// </summary>
    [Fact]
    public void The_about_page_draws_the_roles_and_the_stack_once_under_the_title_line()
    {
        string body = AboutPage.Render("https://theyard.stevenstout.biz");

        Assert.Single(Regex.Matches(body, "data-mock=\"about-facts\""));
        Assert.Equal(["Staff Software Engineer and software architect", "Lead Software Engineer at Storee Construction"], AboutPage.Roles);
        Assert.Equal(["C#, ASP.NET Core, Azure, SQL Server, Cosmos DB, React, TypeScript", "St. Louis area, fully remote"], AboutPage.Stack);
        foreach ((string mock, string[] lines) in new[] { ("about-roles", AboutPage.Roles), ("about-stack", AboutPage.Stack) })
        {
            Match list = Regex.Match(body, $"<ul[^>]*data-mock=\"{mock}\">(.*?)</ul>", RegexOptions.Singleline);
            Assert.True(list.Success, $"/about should draw {mock}");
            Assert.Equal(lines.Select(WebUtility.HtmlEncode), Regex.Matches(list.Groups[1].Value, "<li>(.*?)</li>").Select(item => item.Groups[1].Value));
            Assert.Contains("</li>\n<li>", list.Groups[1].Value, StringComparison.Ordinal);
        }
        int title = body.IndexOf("data-mock=\"about-title\"", StringComparison.Ordinal);
        int facts = body.IndexOf("data-mock=\"about-facts\"", StringComparison.Ordinal);
        int hook = body.IndexOf("<p>A Staff .NET engineer", StringComparison.Ordinal);
        Assert.True(title > 0 && facts > title && hook > facts, $"title at {title}, facts at {facts}, the opening paragraph at {hook}");
        Assert.DoesNotContain("\u00b7</li>", body, StringComparison.Ordinal);
    }

    /// <summary>
    /// The About page and the diagram pages wear the site's face from the site's own file
    /// (1.0.3.148): SiteFace finds the hashed woff2 under wwwroot/assets and the pages carry
    /// its declaration; with no built site beside the process they carry none and the
    /// fallback face in their own rule stands.
    /// </summary>
    [Fact]
    public void The_pages_the_api_draws_wear_the_site_face_from_its_own_file()
    {
        string assets = Path.Combine(Path.GetTempPath(), "theyard-siteface-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(assets);
        try
        {
            Assert.Equal(string.Empty, SiteFace.Find(assets));
            File.WriteAllBytes(Path.Combine(assets, "ibm-plex-sans-latin-BgnScaL7.woff2"), [0]);
            string face = SiteFace.Find(assets);
            Assert.Contains("url('/assets/ibm-plex-sans-latin-BgnScaL7.woff2') format('woff2')", face);
            Assert.Contains("font-family: 'IBM Plex Sans'", face);
            Assert.Contains(face, AboutPage.Render("https://theyard.stevenstout.biz/", AboutPage.LeadImage, face));
            Assert.Contains(face, DiagramPage.Render("A drawing", "<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>", "docs/images/a.svg", face));
        }
        finally
        {
            Directory.Delete(assets, true);
        }
        Assert.Equal(string.Empty, SiteFace.Find(Path.Combine(assets, "gone")));
        Assert.DoesNotContain("fonts.googleapis.com", DiagramPage.Render("A drawing", "<svg></svg>", "docs/images/a.svg"));
        Assert.DoesNotContain("@font-face", AboutPage.Render("https://theyard.stevenstout.biz/"));
    }

    [Fact]
    public void Each_site_names_itself_on_the_about_page()
    {
        string page = AboutPage.Render("https://theyard-cosmos.stevenstout.biz/");

        Assert.Contains("<link rel=\"canonical\" href=\"https://theyard-cosmos.stevenstout.biz/about\">", page);
        Assert.Contains("property=\"og:url\" content=\"https://theyard-cosmos.stevenstout.biz/about\"", page);
        Assert.Contains("\"url\":\"https://theyard-cosmos.stevenstout.biz/\"", page);
    }

    /// <summary>
    /// How I lead, the section in his own words: four habits, each with a link to
    /// the place on the site or in the repository that shows it, and the picture
    /// beside it drawn with its size, or not at all when none is named.
    /// </summary>
    [Fact]
    public void The_about_page_says_how_he_leads_and_links_each_habit_to_its_proof()
    {
        string page = AboutPage.Render("https://theyard.stevenstout.biz/");

        Assert.Contains("<h2 id=\"how-i-lead\">How I lead</h2>", page);
        foreach (string habit in new[] { "Decisions written down.", "Tests that guard the business.", "Tradeoffs in the open.", "Coaching inside the system." })
        {
            Assert.Contains($"<strong>{habit}</strong>", page);
        }
        Assert.Contains("href=\"https://github.com/SteveStout/TheYard/tree/main/docs\"", page);
        Assert.Contains("href=\"https://github.com/SteveStout/TheYard/blob/main/data/test-results.json\"", page);
        Assert.Contains("href=\"https://github.com/SteveStout/TheYard/blob/main/docs/decisions/ADR-059-a-second-store-priced.md\"", page);

        // The picture is drawn with its words and its size, so it holds its room before it arrives;
        // with none named there is no empty frame.
        Assert.Contains($"<img src=\"{AboutPage.LeadImage}\"", page);
        Assert.Contains("width=\"960\" height=\"540\"", page);
        Assert.DoesNotContain("<figure class=\"lead-image\"", AboutPage.Render("https://theyard.stevenstout.biz/", null));
        string pictured = AboutPage.Render("https://theyard.stevenstout.biz/", "/about-lead.webp");
        Assert.Contains($"<figure class=\"lead-image\"><img src=\"/about-lead.webp\" alt=\"{AboutPage.LeadImageAlt}\"", pictured);

        // The workshop: his approved words exactly as written, the birdhouse beside them with its
        // words and its size, and no age or count of years in those words.
        Assert.Contains("<h2 id=\"the-workshop\">The workshop</h2>", page);
        Assert.Contains($"<p>{System.Net.WebUtility.HtmlEncode(AboutPage.Workshop)}</p>", page);
        Assert.Contains($"<img src=\"{AboutPage.WorkshopImage}\" alt=\"Wooden birdhouse with a teal roof\" width=\"600\" height=\"600\"", page);
        Assert.True(File.Exists(Path.Combine(Repo.Root(), "public", AboutPage.WorkshopImage.TrimStart('/'))), "the birdhouse drawing should be in public/");
        Assert.DoesNotMatch(@"(?i)\b(age \d|aged \d|\d+ years? old|since \d{4}|\d+ years of woodworking)", AboutPage.Workshop);
    }
    // #endregion about-page
    // #endregion page-tests

    // #region as-drawn
    /// <summary>
    /// A drawing's source is what its author drew and nothing else (ADR-006,
    /// the addendum on the provenance stamp). One of the tools that carries a
    /// file from the assistant's workspace to the developer's machine writes a
    /// signed content credential into every image it touches: a base64
    /// manifest in a metadata element and a namespace on the root. In a
    /// photograph that is a few kilobytes nobody sees; in an SVG it was half
    /// the file, and the diagram page inlines the whole file into its HTML on
    /// every visit. Every SVG the repository keeps is read for it here, so the
    /// next stamped copy is caught by the gate and not by a file size that
    /// looked wrong.
    /// </summary>
    [Fact]
    public void Every_drawing_is_the_source_as_drawn_with_no_stamp_written_into_it()
    {
        string images = Path.Combine(Repo.Root(), "docs", "images");
        var drawings = Directory.EnumerateFiles(images, "*.svg").OrderBy(path => path).ToList();
        Assert.NotEmpty(drawings);

        var stamped = drawings
            .Where(path =>
            {
                string source = File.ReadAllText(path);
                return source.Contains("<metadata", StringComparison.Ordinal)
                    || source.Contains("c2pa", StringComparison.OrdinalIgnoreCase);
            })
            .Select(Path.GetFileName)
            .ToList();

        Assert.True(
            stamped.Count == 0,
            $"stamped on the way in, strip and re-copy: {string.Join(", ", stamped)}");
    }

    /// <summary>
    /// The same rule for the photographs (ADR-006, the second addendum on the
    /// provenance stamp). The SVG check above shipped on 9 September and the
    /// eighteen PNG and JPEG screenshots that had arrived by the same route
    /// were noted and left, on the argument that a credential in a photograph
    /// changes nothing on the page. The owner's answer was that a signed
    /// machine-provenance credential on his images is exactly the signal he
    /// asked to have removed, so they were stripped on 13 September and this
    /// keeps them that way. In a PNG the manifest is a JUMBF box in a caBX
    /// chunk; in a JPEG it is a JUMBF box across APP11 segments. Both carry the
    /// same marks, so one scan reads every raster image for them.
    /// </summary>
    [Fact]
    public void Every_photograph_is_the_capture_as_taken_with_no_stamp_written_into_it()
    {
        string images = Path.Combine(Repo.Root(), "docs", "images");
        var photographs = Directory.EnumerateFiles(images)
            .Where(path => Path.GetExtension(path).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg")
            .OrderBy(path => path)
            .ToList();
        Assert.NotEmpty(photographs);

        var stamped = photographs
            .Where(path => CarriesAStamp(File.ReadAllBytes(path)))
            .Select(Path.GetFileName)
            .ToList();

        Assert.True(
            stamped.Count == 0,
            $"stamped on the way in, strip through the repository's own shell: {string.Join(", ", stamped)}");
    }

    /// <summary>
    /// The marks a content credential leaves in a raster file: the JUMBF box
    /// types, the C2PA manifest label and the PNG chunk that carries them.
    /// Bytes rather than text, because a JPEG is not text and a credential's
    /// label is ASCII either way.
    /// </summary>
    private static bool CarriesAStamp(byte[] bytes)
    {
        ReadOnlySpan<byte> span = bytes;
        foreach (string mark in new[] { "c2pa", "jumb", "jumd", "caBX", "urn:c2pa" })
        {
            if (span.IndexOf(System.Text.Encoding.ASCII.GetBytes(mark)) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The scan has to be able to fail, or a clean folder proves nothing.</summary>
    [Theory]
    [InlineData("....caBX....")]
    [InlineData("jumb")]
    [InlineData("urn:c2pa:manifest")]
    public void The_stamp_scan_catches_a_file_that_carries_one(string text) =>
        Assert.True(CarriesAStamp(System.Text.Encoding.ASCII.GetBytes(text)));

    [Fact]
    public void The_stamp_scan_passes_a_plain_png_header()
    {
        byte[] header =
        [
            0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A,
            0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R',
        ];

        Assert.False(CarriesAStamp(header));
    }
    // #endregion as-drawn
}
