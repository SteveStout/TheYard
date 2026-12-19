using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using TheYard.Api.Features.Docs;

namespace TheYard.Tests;

/// <summary>
/// The documents catalog (ADR-017): every slug serves markdown with its live
/// blocks expanded, an unknown slug is a 404, and the catalog and the sidebar's
/// record name exactly the same slugs.
/// </summary>
public class DocumentationCatalogTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Every_catalog_slug_serves_markdown_with_no_live_fence_left()
    {
        foreach (string slug in DocumentationCatalog.Files.Keys)
        {
            var response = await _client.GetAsync($"/api/docs/{slug}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/markdown", response.Content.Headers.ContentType?.MediaType);
            string body = await response.Content.ReadAsStringAsync();
            Assert.False(string.IsNullOrWhiteSpace(body), $"{slug} served an empty document");
            Assert.DoesNotContain("```live", body);
        }
    }

    // #region document-canonical-tests
    [Fact]
    public async Task Every_markdown_document_names_its_page_as_canonical_and_is_never_kept_from_an_index()
    {
        // The markdown stays served for AI tools and llms.txt; a search engine is pointed at the page the rendering
        // service draws with the document's own head (ADR: Search engines are told about every post, the addendum on
        // the documents). Not noindex: the page it names is what is listed, and the markdown is still read.
        foreach (string slug in DocumentationCatalog.Files.Keys.Append("bicep"))
        {
            var response = await _client.GetAsync($"/api/docs/{slug}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal($"<https://theyard.stevenstout.biz/?doc={slug}>; rel=\"canonical\"", string.Join(",", response.Headers.GetValues("Link")));
            Assert.False(response.Headers.Contains("X-Robots-Tag"), $"{slug} is kept from an index");
        }
        Assert.Equal("<https://theyard.stevenstout.biz/?doc=architecture>; rel=\"canonical\"", DocumentationEndpoints.PageLink("https://theyard.stevenstout.biz", "architecture"));
        // A slug the catalogue does not hold is a 404 that names no page.
        Assert.False((await _client.GetAsync("/api/docs/nope")).Headers.Contains("Link"));
    }
    // #endregion document-canonical-tests

    // #region former-addresses-tests
    [Fact]
    public async Task A_retitled_record_answers_at_its_former_address_and_names_its_page_by_the_new_one()
    {
        // Steve's Thanksgiving post links the root cause record by the address it had before its title changed
        // (ADR: A red that lasts an hour gets a root cause analysis, the addendum on its title).
        var response = await _client.GetAsync("/api/docs/adr-a-red-that-lasts-an-hour-gets-a-postmortem");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        Assert.StartsWith("# ADR: A red that lasts an hour gets a root cause analysis", body, StringComparison.Ordinal);
        Assert.Equal(
            "<https://theyard.stevenstout.biz/?doc=adr-a-red-that-lasts-an-hour-gets-a-root-cause-analysis>; rel=\"canonical\"",
            string.Join(",", response.Headers.GetValues("Link")));
    }

    [Fact]
    public void The_former_addresses_are_one_table_on_both_sides_and_each_moves_to_a_served_document()
    {
        foreach ((string former, string now) in DocumentationCatalog.FormerAddresses)
        {
            Assert.False(DocumentationCatalog.Files.ContainsKey(former), $"{former} is a former address and a slug the catalogue serves");
            Assert.True(DocumentationCatalog.Files.ContainsKey(now), $"{former} moves to {now}, which the catalogue does not serve");
            Assert.Equal(now, DocumentationCatalog.Current(former));
        }
        Assert.Equal("readme", DocumentationCatalog.Current("readme"));

        // src/library/addresses.ts carries the same table, so ?doc= opens what /api/docs/ answers.
        string addresses = File.ReadAllText(Path.Combine(RepoRoot(), "src", "library", "addresses.ts"));
        string table = Regex.Match(addresses, @"FORMER_ADDRESSES[^{]*\{(?<rows>[^}]*)\}").Groups["rows"].Value;
        var inBrowser = Regex.Matches(table, @"'(?<from>[a-z0-9-]+)':\s*'(?<to>[a-z0-9-]+)'")
            .ToDictionary(row => row.Groups["from"].Value, row => row.Groups["to"].Value, StringComparer.Ordinal);
        Assert.Equal(
            DocumentationCatalog.FormerAddresses.OrderBy(row => row.Key, StringComparer.Ordinal),
            inBrowser.OrderBy(row => row.Key, StringComparer.Ordinal));
    }
    // #endregion former-addresses-tests

    [Theory]
    [InlineData("/api/docs/nope")]
    [InlineData("/api/docs/adr-999")]
    [InlineData("/api/docs/decisions/ADR-001-front-door-origin.md")]
    public async Task An_unknown_slug_is_a_404_not_a_file_read(string path)
    {
        var response = await _client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public void The_catalog_and_the_sidebar_record_name_the_same_slugs_and_every_file_exists()
    {
        string root = RepoRoot();
        // The documents are two lists, the decision records and every other page (src/library).
        // The records are joined in records.ts from runs in src/library/decisionRecords, so every
        // run is read, and every run must be one records.ts joins: a run left out of the join
        // would put slugs in this text that the sidebar never shows.
        string library = Path.Combine(root, "src", "library");
        string records = File.ReadAllText(Path.Combine(library, "records.ts"));
        var runs = Directory.EnumerateFiles(Path.Combine(library, "decisionRecords"), "*.ts")
            .Where(path => !path.EndsWith(".test.ts", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();
        Assert.True(runs.Count > 0, "src/library/decisionRecords holds no runs of decision records");
        foreach (string run in runs)
        {
            string name = Path.GetFileNameWithoutExtension(run);
            Assert.True(records.Contains($"from './decisionRecords/{name}'", StringComparison.Ordinal),
                $"records.ts does not join src/library/decisionRecords/{name}.ts");
        }

        string menu = records
            + string.Concat(runs.Select(run => File.ReadAllText(run)))
            + File.ReadAllText(Path.Combine(library, "pages.ts"));
        var inMenu = Regex.Matches(menu, @"url: '/api/docs/([a-z0-9-]+)'")
            .Select(m => m.Groups[1].Value)
            .Where(slug => slug is not "bicep") // the Bicep file has its own route: it is not markdown
            .ToHashSet(StringComparer.Ordinal);
        var inCatalog = DocumentationCatalog.Files.Keys.ToHashSet(StringComparer.Ordinal);

        Assert.True(inMenu.SetEquals(inCatalog),
            "sidebar only: [" + string.Join(", ", inMenu.Except(inCatalog)) +
            "]; catalog only: [" + string.Join(", ", inCatalog.Except(inMenu)) + "]");
        foreach (string file in DocumentationCatalog.Files.Values)
        {
            Assert.True(File.Exists(Path.Combine(root, file)), $"{file} is missing from the checkout");
        }
    }

    /// <summary>
    /// The sidebar's Diagrams section lists every drawing the server can open
    /// on a page, and nothing else (ADR: Every diagram opens on its own page,
    /// the addendum on the section). The same shape as the slugs above: the
    /// server's catalog is the authority, the sidebar's list is read as
    /// source, and the two are held equal so a drawing cannot gain a page
    /// without a row or a row without a page.
    /// </summary>
    // #region docs-images
    /// <summary>
    /// A document's pictures come from this site (1.0.3.5): the raw-host address
    /// every markdown file carries for GitHub's sake is pointed at
    /// /api/docs/images here, and a PNG with an SVG source beside it is served as
    /// the SVG, which is what took the README from 1.4 MB to a tenth of that.
    /// </summary>
    [Fact]
    public void A_documents_pictures_are_pointed_at_this_site_and_a_drawn_png_at_its_svg()
    {
        string root = Repo.Root();
        string markdown = "![The app](https://raw.githubusercontent.com/SteveStout/TheYard/main/docs/images/app-home.jpg) and "
            + "![The drawing](https://raw.githubusercontent.com/SteveStout/TheYard/main/docs/images/infrastructure.png) and "
            + "![A shot](https://raw.githubusercontent.com/SteveStout/TheYard/main/docs/images/toggle-phone.png) and "
            + "[a file](https://raw.githubusercontent.com/SteveStout/TheYard/main/README.md) and "
            + "![elsewhere](https://example.com/docs/images/app-home.jpg)";

        string served = DocImages.Rewrite(markdown, root);

        // Each carries its own size after a hash, read from the file, which the request never sends.
        Assert.Contains("](/api/docs/images/app-home.jpg#1280x800)", served);
        // infrastructure.svg is beside the PNG; toggle-phone has no SVG and stays a PNG.
        Assert.Matches(@"\]\(/api/docs/images/infrastructure\.svg#\d+x\d+\)", served);
        Assert.Matches(@"\]\(/api/docs/images/toggle-phone\.png#\d+x\d+\)", served);
        // A raw-host address that is not a picture, and a picture on another host, are left alone.
        Assert.Contains("(https://raw.githubusercontent.com/SteveStout/TheYard/main/README.md)", served);
        Assert.Contains("(https://example.com/docs/images/app-home.jpg)", served);
    }

    /// <summary>
    /// A picture's size comes from its own header, so the page can hold the room
    /// for it before it arrives (the operator's look: the README's lead picture
    /// pushed a paragraph off the screen after the first paint).
    /// </summary>
    [Fact]
    public void A_pictures_size_is_read_from_its_own_header()
    {
        string images = Path.Combine(Repo.Root(), "docs", "images");

        Assert.Equal((1280, 800), DocImages.SizeOf(Path.Combine(images, "app-home.jpg")));
        Assert.Equal((1400, 1480), DocImages.SizeOf(Path.Combine(images, "infrastructure.svg")));
        Assert.Null(DocImages.SizeOf(Path.Combine(images, "nothing-by-this-name.png")));
    }

    [Fact]
    public async Task Every_picture_a_served_document_names_is_in_the_repository_and_served()
    {
        string root = Repo.Root();
        var named = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string file in DocumentationCatalog.Files.Values.Distinct())
        {
            string served = DocImages.Rewrite(File.ReadAllText(Path.Combine(root, file)), root);
            foreach (Match match in Regex.Matches(served, @"/api/docs/images/([A-Za-z0-9-]+\.(?:png|jpg|jpeg|svg|webp))"))
            {
                named.Add(match.Groups[1].Value);
            }

            Assert.DoesNotContain(DocImages.RawHost, served);
        }

        Assert.True(named.Count >= 20, $"only {named.Count} pictures are named across the served documents");
        var missing = named.Where(name => !File.Exists(Path.Combine(root, "docs", "images", name))).ToList();
        Assert.True(missing.Count == 0, "these pictures are named by a served document and are not in docs/images: " + string.Join(", ", missing));

        // One of each kind answers with its type and a day's cache.
        foreach (string name in new[] { "app-home.jpg", "infrastructure.svg", "toggle-phone.png" })
        {
            var response = await _client.GetAsync("/api/docs/images/" + name);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(DocImages.ContentType(name), response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("public, max-age=86400", response.Headers.CacheControl?.ToString());
        }
    }

    [Fact]
    public async Task The_records_marks_answer_by_number_with_five_minutes_of_cache()
    {
        // The Decision Records index reads these when it is opened (ADR-029, the addendum on the marks); a literal
        // route, so it is never looked up as a document's slug.
        var response = await _client.GetAsync("/api/docs/enforced");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public, max-age=300", response.Headers.CacheControl?.ToString());
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var marks = json.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetInt32());
        Assert.Equal(Directory.GetFiles(Path.Combine(Repo.Root(), "docs", "decisions"), "ADR-*.md").Length, marks.Count);
        Assert.True(marks["075"] > 0);
        Assert.Contains(0, marks.Values);
    }

    [Theory]
    [InlineData("/api/docs/images/nope.png")]
    [InlineData("/api/docs/images/..%2F..%2FREADME.md")]
    [InlineData("/api/docs/images/infrastructure.svg.bak")]
    [InlineData("/api/docs/images/README.md")]
    public async Task A_picture_that_is_not_there_or_not_a_picture_name_is_a_404_not_a_file_read(string path)
    {
        var response = await _client.GetAsync(path);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
    // #endregion docs-images

    [Fact]
    public void The_sidebar_lists_every_diagram_page_and_no_other()
    {
        string root = RepoRoot();
        string menu = File.ReadAllText(Path.Combine(root, "src", "library", "sections.ts"));
        var inMenu = Regex.Matches(menu, @"href: '/api/docs/diagrams/([a-z0-9-]+)'")
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
        var inCatalog = DocumentationCatalog.Diagrams.Keys.ToHashSet(StringComparer.Ordinal);

        Assert.True(inMenu.Count > 0, "the sidebar should list the diagram pages");
        Assert.True(inMenu.SetEquals(inCatalog),
            "sidebar only: [" + string.Join(", ", inMenu.Except(inCatalog)) +
            "]; catalog only: [" + string.Join(", ", inCatalog.Except(inMenu)) + "]");
    }

    /// <summary>
    /// A link into a section of another page lands on a heading the site gives an id to, and that
    /// is the second-level headings only (<c>withHeadingIds</c> in src/lib/markdown.ts). A link to
    /// a third-level heading, or to one that has been renamed, leaves the reader at the top of the
    /// page with no error anywhere, so every anchored link in every document is read back here
    /// against the headings of the page it names.
    /// </summary>
    [Fact]
    public void Every_link_into_a_section_of_another_page_lands_on_a_heading_with_an_id()
    {
        string root = RepoRoot();
        var wrong = new List<string>();

        foreach ((string slug, string file) in DocumentationCatalog.Files)
        {
            foreach (Match link in Regex.Matches(File.ReadAllText(Path.Combine(root, file)), @"\?doc=([a-z0-9-]+)#([a-z0-9-]+)"))
            {
                string target = link.Groups[1].Value;
                string anchor = link.Groups[2].Value;
                if (!DocumentationCatalog.Files.TryGetValue(target, out string? targetFile))
                {
                    wrong.Add($"{slug} links to ?doc={target}, which no document answers");
                    continue;
                }

                if (!SectionIds(Path.Combine(root, targetFile)).Contains(anchor))
                {
                    wrong.Add($"{slug} links to ?doc={target}#{anchor}, and that page has no second-level heading with that id");
                }
            }
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }

    /// <summary>The ids a document's second-level headings get, made the way the site makes them.</summary>
    private static HashSet<string> SectionIds(string path)
    {
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match heading in Regex.Matches(File.ReadAllText(path), @"^## (.+)$", RegexOptions.Multiline))
        {
            // A heading that names its own id at its end ({#the-id}) keeps that id, as withHeadingIds does.
            Match named = Regex.Match(heading.Groups[1].Value.TrimEnd('\r'), @"\{#([a-z0-9-]+)\}$");
            if (named.Success)
            {
                ids.Add(named.Groups[1].Value);
                continue;
            }

            string words = Regex.Replace(heading.Groups[1].Value.TrimEnd('\r'), @"<[^>]+>", string.Empty);
            string wordsOnly = Regex.Replace(words.ToLowerInvariant(), @"[^a-z0-9 -]", string.Empty).Trim();
            string id = Regex.Replace(wordsOnly, @" +", "-");
            if (id.Length == 0)
            {
                id = "section";
            }

            int seen = used.TryGetValue(id, out int before) ? before : 0;
            used[id] = seen + 1;
            ids.Add(seen == 0 ? id : $"{id}-{seen}");
        }

        return ids;
    }

    /// <summary>
    /// The onion practices page is written to be linked a section at a time: the site gives every
    /// second-level heading an id made from its words, and a post or a comment links straight to
    /// one. Renaming a heading would leave those links landing at the top of the page with no
    /// error anywhere, so the headings are held here, in order. A heading that has to change
    /// changes here too, on purpose.
    /// </summary>
    [Fact]
    public void The_onion_page_keeps_the_section_headings_its_links_land_on()
    {
        string page = File.ReadAllText(Path.Combine(RepoRoot(), DocumentationCatalog.Files["onion"]));
        string[] headings = Regex.Matches(page, @"^## (.+)$", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value.TrimEnd('\r'))
            .ToArray();

        string[] expected =
        [
            "In plain words",
            "The rule in one sentence",
            "A request walks the rings",
            "The inner ring owns the interface",
            "The rules take the clock as a value",
            "How many things a class may be handed",
            "A file at the cap is cut by job, before anything is added to it",
            "The build holds the rings",
            "One project, rings as folders",
            "When not to build it this way",
            "References",
        ];
        Assert.Equal(expected, headings);
    }

    /// <summary>
    /// The onion page said "ten tests" for weeks after the eleventh was written (ONIONPAGE1116). Its count of the
    /// onion's tests is read from the test file when the page is opened, and no count of tests or rules is typed
    /// beside it, except the first ten, which the record's table keeps as history.
    /// </summary>
    [Fact]
    public void The_onion_page_reads_its_count_of_tests_from_the_test_file_and_types_none()
    {
        string page = File.ReadAllText(Path.Combine(RepoRoot(), DocumentationCatalog.Files["onion"]));

        Assert.Contains("{{live:facts api/TheYard.Tests/OnionTests.cs}} tests", page, StringComparison.Ordinal);
        string[] typed = [.. Regex.Matches(page, @"\b(\d+|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty) (?:(?:[a-z]+ )?tests|rules)\b", RegexOptions.IgnoreCase)
            .Select(m => m.Value)
            .Where(found => !found.Equals("ten rules", StringComparison.OrdinalIgnoreCase) || !page.Contains("The first ten rules", StringComparison.Ordinal))];
        // A qualified count, "ten architecture tests", is a typed count too (CodeRabbit on 1.0.5.85).
        Assert.Empty(typed);
        Assert.DoesNotContain("IBidStore.SaveAsync", page, StringComparison.Ordinal);
    }

    /// <summary>The folder README.md and src/ sit in, found by walking up from the test binaries.</summary>
    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "README.md")) && Directory.Exists(Path.Combine(dir.FullName, "src")))
            {
                return dir.FullName;
            }
        }
        throw new DirectoryNotFoundException("repo root not found above " + AppContext.BaseDirectory);
    }
}
