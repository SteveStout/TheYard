using System.Text.RegularExpressions;
using TheYard.Api.Features.Blog;
using TheYard.Api.Features.Docs;

namespace TheYard.Tests;

/// <summary>
/// What this project says about itself to a reader who has not opened it, and
/// to a reader that is not a person (ADR: The public face).
///
/// Two kinds of claim are checked here. Counts, because a number in prose goes
/// stale silently and a stale number is the cheapest possible way to look
/// careless: the README said twenty-nine decision records for sixteen records
/// longer than it was true. And the head of the page, because a crawler, an
/// unfurler and an applicant tracking system read that and nothing else.
/// </summary>
public class PublicFaceTests
{
    // #region counts
    /// <summary>How many records the site serves, which is the only number any
    /// of these claims is allowed to be.</summary>
    private static int Records() =>
        DocumentationCatalog.Files.Keys.Count(slug => slug.StartsWith("adr-", StringComparison.Ordinal));

    /// <summary>
    /// The documents that describe this project as it is now. Records and the
    /// changelog are left out on purpose: both are dated, both quote counts
    /// that were true on the day they were written, and a document that says
    /// what it says forever is the whole point of a decision record.
    /// </summary>
    private static IEnumerable<string> LivingDocuments() =>
        DocumentationCatalog.Files
            .Where(entry => !entry.Key.StartsWith("adr-", StringComparison.Ordinal))
            .Where(entry => entry.Key != "changelog")
            .Select(entry => entry.Value)
            // The head of the page is a living document too, and the one this
            // scan missed the longest: index.html said forty-five decision
            // records from 1.0.0.58 to 1.0.0.113, twenty-five records stale by
            // the end, because it is not in the catalog and nothing read it.
            // It carries no count now, and if one is ever typed back in, it is
            // held here (ADR: The public face, the addendum on the head).
            .Append("index.html");

    [Fact]
    public void Every_living_document_counts_the_records_correctly()
    {
        string root = Repo.Root();
        int records = Records();
        var wrong = new List<string>();
        int counted = 0;

        foreach (string relative in LivingDocuments())
        {
            // Whitespace collapsed first. This test read the file as written
            // until 1.0.0.73, and an editor had wrapped one of the README's two
            // claims so that a newline fell between the number and the noun.
            // The check never saw that claim, and passed the whole time on the
            // other one.
            string document = Regex.Replace(
                File.ReadAllText(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar))),
                @"\s+",
                " ");

            foreach (Match match in Regex.Matches(document, @"((?:[A-Za-z][a-z]+ hundred and )?[A-Za-z][a-z]+(?:-[a-z]+)?) decision record"))
            {
                int? claimed = Words.Value(match.Groups[1].Value);
                if (claimed is null)
                {
                    // "the decision records" and "and decision records" are
                    // prose, not claims.
                    continue;
                }

                counted++;
                if (claimed != records)
                {
                    wrong.Add($"{relative} says '{match.Groups[1].Value} decision records' and there are {records}");
                }
            }
        }

        // The README states it twice and How this was built once. A scan that
        // reads nothing passes, which is the failure this test exists to catch
        // in the documents, so it is worth catching here too.
        Assert.True(counted >= 3, $"only {counted} counted claims were found across the living documents");
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion counts

    /// <summary>
    /// The README states how many xUnit tests there are, and every place it says so is one number:
    /// the xunit-sqlite suite of the gate's own results file for the version it names (as
    /// ReadmeResultsTests holds the rest of the figures). It used to be the Facts and InlineData rows
    /// counted here, which missed every MemberData row and said 1209 eight lines above a run of 1291
    /// (ADR: The rules a change has to pass). The ship writes it after the gate, from the file it
    /// folds into the same commit.
    /// </summary>
    [Fact]
    public void The_test_count_in_the_readme_is_the_gate_s_count()
    {
        string results = Repo.DataFile("test-results.json");
        if (!File.Exists(results))
        {
            return;
        }
        using var file = System.Text.Json.JsonDocument.Parse(File.ReadAllText(results));
        var sqlite = file.RootElement.GetProperty("suites").EnumerateArray().Single(suite => suite.GetProperty("id").GetString() == "xunit-sqlite");
        int ran = sqlite.GetProperty("passed").GetInt32() + sqlite.GetProperty("failed").GetInt32();

        foreach (string document in new[] { "README.md", Path.Combine("docs", "built-with-ai", "BUILT-WITH-AI.md") })
        {
            string text = File.ReadAllText(Path.Combine(Repo.Root(), document));
            var claims = Regex.Matches(text, @"(\d+) xUnit tests|\| API \| xUnit \| (\d+)").Select(match => match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value).ToList();
            Assert.True(claims.Count > 0, $"{document} should say how many xUnit tests there are");
            Assert.All(claims, claim => Assert.True(int.Parse(claim, System.Globalization.CultureInfo.InvariantCulture) == ran, $"{document} says {claim} xUnit tests and the gate's results file ran {ran}"));
        }
    }

    /// <summary>
    /// The README states how many browser tests there are, and that one is
    /// countable: every spec declares its tests with `test(` at the start of a
    /// line, and Playwright has no row-expanding form in this repository.
    ///
    /// <para>Its sibling number is not. The Vitest count includes two
    /// `it.each(grounds)` rows whose length is only known when the file runs,
    /// so that one is written with the version it was true at, the way the
    /// coverage figures are, rather than pinned to a number this test would
    /// have to guess.</para>
    /// </summary>
    [Fact]
    public void The_browser_test_count_in_the_readme_is_the_browser_test_count()
    {
        string root = Repo.Root();
        int declared = Directory
            .EnumerateFiles(Path.Combine(root, "tests", "e2e"), "*.spec.ts")
            .SelectMany(File.ReadAllLines)
            .Count(line => Regex.IsMatch(line, @"^\s*test\("));

        foreach (string document in new[] { "README.md", Path.Combine("docs", "built-with-ai", "BUILT-WITH-AI.md") })
        {
            string text = File.ReadAllText(Path.Combine(root, document));
            var claim = Regex.Match(text, @"(\d+) Playwright tests");

            Assert.True(claim.Success, $"{document} should say how many Playwright tests there are");
            Assert.True(
                int.Parse(claim.Groups[1].Value) == declared,
                $"{document} says {claim.Groups[1].Value} Playwright tests and the specs declare {declared}");
        }
    }

    /// <summary>
    /// The card leads with the person and makes three claims, and each is the number the site already shows
    /// in that place: the two record tiles of the review route (src/lib/reviewVerdict.ts) and the count of
    /// data/recommendations.json. It used to carry the version it was drawn for and the record count, and two
    /// tests held those; the card dropped both when it became the person's (ADR: The public face, the addendum
    /// on the person-first card), and the reason those tests existed is still true: a generated number is
    /// worth nothing without a test. The card is drawn at every landing (scripts/fill_version.sh), so a figure
    /// that moves in its source and not on the card fails here first.
    /// </summary>
    [Theory]
    [InlineData("releases")]
    [InlineData("cycle")]
    public void The_preview_card_shows_the_review_route_s_figures(string key)
    {
        string card = File.ReadAllText(Path.Combine(Repo.Root(), "docs", "images", "og.svg"));
        string verdict = File.ReadAllText(Path.Combine(Repo.Root(), "src", "lib", "reviewVerdict.ts"));

        var source = Regex.Match(verdict, $@"key: '{key}',\s*figure: '([^']+)'");
        var shown = Regex.Match(card, $@"<text id=""figure-{key}""[^>]*>([^<]+)</text>");

        Assert.True(source.Success, $"src/lib/reviewVerdict.ts should carry the {key} tile's figure");
        Assert.True(shown.Success, $"the preview card should show the {key} figure");
        Assert.Equal(source.Groups[1].Value, shown.Groups[1].Value.Replace("&amp;", "&", StringComparison.Ordinal));
    }

    [Fact]
    public void The_preview_card_counts_the_recommendations_the_page_shows()
    {
        string card = File.ReadAllText(Path.Combine(Repo.Root(), "docs", "images", "og.svg"));
        var file = System.Text.Json.JsonSerializer.Deserialize<RecommendationsReply>(
            File.ReadAllText(Repo.DataFile("recommendations.json")), RecommendationsFile.Format)!;

        var shown = Regex.Match(card, @"<text id=""figure-recommendations""[^>]*>(\d+)</text>");
        Assert.True(shown.Success, "the preview card should count the named recommendations");
        Assert.Equal(file.Recommendations.Count, int.Parse(shown.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Fact]
    public void The_preview_card_names_the_person_and_its_picture_is_beside_it()
    {
        string card = File.ReadAllText(Path.Combine(Repo.Root(), "docs", "images", "og.svg"));
        Assert.Contains(">Steven Stout</text>", card, StringComparison.Ordinal);
        Assert.Contains("Staff .NET engineer", card, StringComparison.Ordinal);
        Assert.DoesNotContain("Lead / Staff", card, StringComparison.Ordinal);
        Assert.Contains("data:image/webp;base64,", card, StringComparison.Ordinal);

        // And the picture an unfurler actually fetches exists beside it. One
        // command writes both, for the reason in docs/images/og.mjs: when they
        // were two commands they drifted on the first change that moved a count.
        var png = new FileInfo(Path.Combine(Repo.Root(), "public", "og.png"));
        Assert.True(png.Exists, "public/og.png should be generated alongside the drawing");
        Assert.True(png.Length > 10_000, "a card that small has not rendered its text");
    }

    // #region head
    [Theory]
    // The description is what a search result and an applicant tracking system show.
    [InlineData("name=\"description\"")]
    // Absolute, because a relative og:image is silently dropped by most unfurlers.
    [InlineData("content=\"https://theyard.stevenstout.biz/og.png\"")]
    [InlineData("property=\"og:title\"")]
    [InlineData("property=\"og:description\"")]
    [InlineData("property=\"og:image\"")]
    [InlineData("name=\"twitter:card\"")]
    [InlineData("rel=\"canonical\"")]
    [InlineData("application/ld+json")]
    // The author as a Person of his own, the same node /about carries (AboutPage.cs), and
    // the slot the Dockerfile writes Search Console's tag into when the variable is set.
    [InlineData("\"@type\": \"Person\"")]
    [InlineData("<!-- google-site-verification -->")]
    public void The_page_head_says_what_this_is(string expected) =>
        Assert.Contains(expected, File.ReadAllText(Path.Combine(Repo.Root(), "index.html")), StringComparison.Ordinal);

    [Fact]
    public void The_description_fits_where_it_will_be_shown()
    {
        string head = File.ReadAllText(Path.Combine(Repo.Root(), "index.html"));
        var description = Regex.Match(head, @"name=""description""\s*\n?\s*content=""([^""]+)""");

        Assert.True(description.Success, "index.html should carry a meta description");
        // Search results truncate near 160 characters. A description that is cut
        // off mid-sentence reads worse than a shorter one that ends.
        Assert.InRange(description.Groups[1].Value.Length, 50, 160);
    }

    [Fact]
    public void The_crawler_files_are_where_a_crawler_looks_for_them()
    {
        string root = Repo.Root();
        // public/ is copied verbatim into the built site, so these land at the
        // root of the domain, which is the only place either one is read from.
        string robots = File.ReadAllText(Path.Combine(root, "public", "robots.txt"));
        string sitemap = File.ReadAllText(Path.Combine(root, "public", "sitemap.xml"));

        Assert.Contains("Sitemap: https://theyard.stevenstout.biz/sitemap.xml", robots, StringComparison.Ordinal);
        // The blog's own sitemap, written from the store, so every post is listed (ADR: Search engines are told about every post).
        Assert.Contains("\nSitemap: https://theyard.stevenstout.biz/sitemap-blog.xml\n", robots, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(robots, @"^Sitemap: ", RegexOptions.Multiline).Count);
        // The endpoint that throws on purpose is not for crawlers: hitting it
        // makes real 500s and real Application Insights exceptions for nothing.
        Assert.Contains("Disallow: /api/admin/selftest/", robots, StringComparison.Ordinal);
        Assert.Contains("<loc>https://theyard.stevenstout.biz/</loc>", sitemap, StringComparison.Ordinal);
        Assert.DoesNotContain("selftest", sitemap, StringComparison.Ordinal);
    }
    [Fact]
    public void The_sitemap_lists_the_page_about_him_with_the_day_the_image_was_built()
    {
        string sitemap = File.ReadAllText(Path.Combine(Repo.Root(), "public", "sitemap.xml"));
        Match about = Regex.Match(sitemap, @"<url>\s*<loc>https://theyard\.stevenstout\.biz/about</loc>(.*?)</url>", RegexOptions.Singleline);

        Assert.True(about.Success, "public/sitemap.xml should list /about");
        // The placeholder is the build's: the Dockerfile writes the day in its place (DockerBuildInputsTests).
        Assert.Contains("<lastmod>__BUILD_DATE__</lastmod>", about.Groups[1].Value, StringComparison.Ordinal);
        Assert.Contains("<priority>0.9</priority>", about.Groups[1].Value, StringComparison.Ordinal);
        // The JSON-LD in the head names no street and no postcode, like the page it points at.
        string head = File.ReadAllText(Path.Combine(Repo.Root(), "index.html"));
        Assert.Contains("\"addressLocality\": \"Saint Charles\"", head, StringComparison.Ordinal);
        Assert.DoesNotContain("streetAddress", head, StringComparison.Ordinal);
        // The home page's Person says what /about's says about what he knows and where he studied.
        Match graph = Regex.Match(head, "<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline);
        using var data = System.Text.Json.JsonDocument.Parse(graph.Groups[1].Value);
        var person = data.RootElement.GetProperty("@graph").EnumerateArray().Single(node => node.GetProperty("@type").GetString() == "Person");
        Assert.Equal(TheYard.Api.Features.Docs.AboutPerson.KnowsAbout, person.GetProperty("knowsAbout").EnumerateArray().Select(item => item.GetString()!).ToArray());
        Assert.Equal(TheYard.Api.Features.Docs.AboutPerson.AlumniOf, person.GetProperty("alumniOf").GetProperty("name").GetString());
        // One Person on two pages: the other names, the picture, the two sentences and the metro area are /about's, field for field.
        string aboutPage = TheYard.Api.Features.Docs.AboutPage.Render("https://theyard.stevenstout.biz");
        using var aboutData = System.Text.Json.JsonDocument.Parse(Regex.Match(aboutPage, "<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline).Groups[1].Value);
        var aboutPerson = aboutData.RootElement;
        Assert.Equal(TheYard.Api.Features.Docs.AboutPerson.AlternateNames, person.GetProperty("alternateName").EnumerateArray().Select(item => item.GetString()!).ToArray());
        Assert.Equal(aboutPerson.GetProperty("alternateName").EnumerateArray().Select(item => item.GetString()), person.GetProperty("alternateName").EnumerateArray().Select(item => item.GetString()));
        foreach (string field in new[] { "image", "description", "jobTitle" })
        {
            Assert.Equal(aboutPerson.GetProperty(field).GetString(), person.GetProperty(field).GetString());
        }
        Assert.Equal(aboutPerson.GetProperty("homeLocation").GetProperty("name").GetString(), person.GetProperty("homeLocation").GetProperty("name").GetString());
        Assert.Equal("Place", person.GetProperty("homeLocation").GetProperty("@type").GetString());
        Assert.DoesNotContain("postalCode", head, StringComparison.Ordinal);
    }

    [Fact]
    public void Home_s_Person_names_his_GitHub_profile_and_the_summary_for_a_reader_without_JavaScript_holds_no_h1()
    {
        // The same three /about's Person names, so a search engine joins the person and not only the repository (ADR:
        // Search engines are told about every post, the addendum on the documents).
        string head = File.ReadAllText(Path.Combine(Repo.Root(), "index.html"));
        Match graph = Regex.Match(head, "<script type=\"application/ld\\+json\">(.*?)</script>", RegexOptions.Singleline);
        using var data = System.Text.Json.JsonDocument.Parse(graph.Groups[1].Value);
        var person = data.RootElement.GetProperty("@graph").EnumerateArray().Single(node => node.GetProperty("@type").GetString() == "Person");
        Assert.Equal(TheYard.Api.Features.Docs.AboutPage.SameAs, person.GetProperty("sameAs").EnumerateArray().Select(item => item.GetString()!).ToArray());
        Assert.Contains("https://github.com/SteveStout", TheYard.Api.Features.Docs.AboutPage.SameAs);
        // The page's own title is its one h1; the name line in the summary is a paragraph at an h1's size.
        string summary = Regex.Match(head, "<noscript>(.*?)</noscript>", RegexOptions.Singleline).Groups[1].Value;
        Assert.Contains("TheYard, by Steven Stout</p>", summary, StringComparison.Ordinal);
        Assert.DoesNotMatch("<h1\\b", summary);
    }
    // #region sitemap-both-ways
    [Fact]
    public void The_sitemap_lists_every_document_the_site_serves_at_its_page_and_nothing_it_does_not()
    {
        string sitemap = File.ReadAllText(Path.Combine(Repo.Root(), "public", "sitemap.xml"));
        // Each document at its page, /?doc= and its name, which the rendering service draws with the document's own
        // head (ADR: Search engines are told about every post, the addendum on the documents). The author's page, About
        // Steven, is not listed: /about is the page about him, and two pages under two titles is one too many (the
        // addendum on one address for one page).
        var listed = Regex.Matches(sitemap, @"<loc>https://theyard\.stevenstout\.biz/\?doc=([a-z0-9-]+)</loc>")
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain("<loc>https://theyard.stevenstout.biz/?view=about</loc>", sitemap, StringComparison.Ordinal);
        Assert.DoesNotContain("author", listed);

        // Both directions, so a document cannot be added without being listed or listed after it is gone.
        string[] unlisted = DocumentationCatalog.Files.Keys.Where(slug => slug != "author" && !listed.Contains(slug)).ToArray();
        string[] gone = listed.Where(slug => !DocumentationCatalog.Files.ContainsKey(slug)).ToArray();
        Assert.True(unlisted.Length == 0, $"public/sitemap.xml does not list {string.Join(", ", unlisted)}");
        Assert.True(gone.Length == 0, $"public/sitemap.xml lists {string.Join(", ", gone)}, which the site no longer serves");
    }

    [Fact]
    public void The_sitemap_lists_no_markdown_address_but_the_diagrams_pages_and_never_Admin()
    {
        string sitemap = File.ReadAllText(Path.Combine(Repo.Root(), "public", "sitemap.xml"));
        var locs = Regex.Matches(sitemap, @"<loc>([^<]*)</loc>").Select(match => match.Groups[1].Value).ToList();

        // The markdown stays served for AI tools and names its page as canonical; only a diagram's own page is listed under /api/docs.
        string[] markdown = locs.Where(loc => loc.Contains("/api/docs/", StringComparison.Ordinal) && !loc.Contains("/api/docs/diagrams/", StringComparison.Ordinal)).ToArray();
        Assert.True(markdown.Length == 0, $"public/sitemap.xml lists markdown addresses: {string.Join(", ", markdown)}");
        string[] diagrams = locs
            .Where(loc => loc.Contains("/api/docs/diagrams/", StringComparison.Ordinal))
            .Select(loc => loc[(loc.LastIndexOf('/') + 1)..])
            .ToArray();
        Assert.NotEmpty(diagrams);
        Assert.All(diagrams, name => Assert.True(DocumentationCatalog.Diagrams.ContainsKey(name), $"public/sitemap.xml lists the diagram {name}, which the catalogue does not draw"));
        // The pages a reader is sent to, and the resume at the address the home page links.
        foreach (string page in new[] { "/?view=recommendations", "/?view=stack", "/?view=review", "/resume?pdf=1", "/api/reference/" })
        {
            Assert.Contains($"https://theyard.stevenstout.biz{page}", locs);
        }
        // Every address answers 200 with no redirect: the reference at the address /api/reference sends to.
        Assert.DoesNotContain("https://theyard.stevenstout.biz/api/reference", locs);
        // Admin's canonical is home and it is the operator's: never listed.
        Assert.DoesNotContain(locs, loc => loc.Contains("view=admin", StringComparison.Ordinal));
        Assert.Equal(locs.Count, locs.Distinct(StringComparer.Ordinal).Count());
    }
    // #endregion sitemap-both-ways

    [Fact]
    public void Llms_txt_names_the_author_and_links_only_to_what_the_site_serves()
    {
        // The site's own words, which /llms.txt serves with every post under them (LlmsText, BlogSitemapTests).
        string llms = File.ReadAllText(Path.Combine(Repo.Root(), "data", "llms.txt"));

        // The shape the format asks for: a title, then a one-paragraph summary as a quote.
        Assert.StartsWith("# TheYard, by Steven Stout", llms, StringComparison.Ordinal);
        Assert.Contains("\n> ", llms, StringComparison.Ordinal);
        Assert.Contains("https://theyard.stevenstout.biz/about", llms, StringComparison.Ordinal);
        foreach (Match link in Regex.Matches(llms, @"https://theyard\.stevenstout\.biz/api/docs/([a-z0-9-]+)\)"))
        {
            string slug = link.Groups[1].Value;
            Assert.True(slug == "resume" || DocumentationCatalog.Files.ContainsKey(slug), $"data/llms.txt links /api/docs/{slug}, which the site does not serve");
        }
        Assert.DoesNotContain("\u2014", llms, StringComparison.Ordinal);
        // The Blog section is the API's, read from the store; a hand-written one would go stale with the next post.
        Assert.DoesNotContain(LlmsText.BlogHeading, llms, StringComparison.Ordinal);
    }

    [Fact]
    public void The_indexnow_key_file_holds_the_key_and_the_blog_workflow_pings_with_it()
    {
        string key = ServedAddresses.IndexNowKey;
        Assert.Matches("^[0-9a-f]{32}$", key);
        Assert.Equal(key, File.ReadAllText(Path.Combine(Repo.Root(), "public", $"{key}.txt")));
        string workflow = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "blog-post.yml"));
        Assert.Contains($"INDEXNOW_KEY: {key}", workflow, StringComparison.Ordinal);
        Assert.Contains("https://api.indexnow.org/indexnow", workflow, StringComparison.Ordinal);
        // The post and the blog by the addresses they live at, as IndexNowPing names them (ADR: Posts live at /blog/slug).
        Assert.Contains("\"urlList\":[\"%s/blog/%s\",\"%s/blog\"]", workflow, StringComparison.Ordinal);
        Assert.DoesNotContain("view=blog", workflow, StringComparison.Ordinal);
    }
    // #endregion head

    /// <summary>Number words, as far as this README needs to count.</summary>
    private static class Words
    {
        private static readonly string[] Units =
        [
            "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine",
            "ten", "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen",
            "seventeen", "eighteen", "nineteen",
        ];

        private static readonly string[] Tens =
        [
            "", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety",
        ];

        public static int? Value(string word)
        {
            string lower = word.ToLowerInvariant();
            // The records passed a hundred on 17 October. "One hundred decision records" is read
            // by its last word, which is the value; "one hundred and one" is read as its hundreds
            // and the rest, each a number this reader already knows.
            if (lower == "hundred")
            {
                return 100;
            }

            int and = lower.IndexOf(" hundred and ", StringComparison.Ordinal);
            if (and > 0)
            {
                return Value(lower[..and]) is { } hundreds && Value(lower[(and + 13)..]) is { } rest ? hundreds * 100 + rest : null;
            }

            int index = Array.IndexOf(Units, lower);
            if (index >= 0)
            {
                return index;
            }

            string[] parts = lower.Split('-');
            int tens = Array.IndexOf(Tens, parts[0]);
            if (tens < 2)
            {
                return null;
            }

            if (parts.Length == 1)
            {
                return tens * 10;
            }

            int units = Array.IndexOf(Units, parts[1]);
            return units is > 0 and < 10 ? (tens * 10) + units : null;
        }
    }
}
