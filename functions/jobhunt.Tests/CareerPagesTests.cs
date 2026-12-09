using System.Net;
using System.Text;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The employer pages a recruiter named: careerpages.tsv read as the reply lane writes it, a board's address told from
/// a company's own page, a page with one engineering h1 read as one role and a list of openings counted and not
/// guessed, the night's scan keeping the roles as employer-page postings under the company's name and closing one gone
/// from its page, a schema whose Source check does not take the kind blocking the scan, a page row reaching the picker
/// as Confirmed page with the gates applied, and the page reader taking HTML only. Invented pages and boards; no
/// network, no database.
/// </summary>
public sealed class CareerPagesTests
{
    private static readonly DateTimeOffset Night = new(2026, 12, 3, 7, 0, 0, TimeSpan.Zero);

    private const string File = """
        company	page	added_by	added_on
        Beemo Automation	https://beemoautomation.com/principal-engineer.html	jhcode1112 (seed, Count 3599)	2026-11-12
        SpaceX	https://boards.greenhouse.io/spacex	reply1128-0400 (source gap)	2026-11-28
        ViewNexa	https://viewnexa.com/careers	reply1118-0400 (source gap)	2026-11-18
        No Address	not a page	reply1120-0400	2026-11-20
        """;

    private const string BeemoPage = """
        <html><head><title>Principal Engineer (Azure / AI) - Beemo</title><style>h1 { color: red }</style></head>
        <body><nav>Home</nav><h1 class="jd-title">Principal Engineer (Azure / AI)</h1>
        <p class="meta">Remote (US) &middot; Chicago preferred</p><script>var apply = "x";</script>
        <h2>About the Role</h2><p>Lead our Azure platform and AI agents in C# and .NET.</p>
        <h2>Compensation and Benefits</h2><p>$180-220K + bonus + equity.</p><a href="https://forms.gle/x">Apply Now</a></body></html>
        """;

    private const string ListPage = """
        <html><body><h1>Careers</h1><ul><li><a href="/jobs/1">L6 Senior Staff Engineer</a></li><li><a href="/jobs/2">Account Executive</a></li></ul></body></html>
        """;

    [Fact]
    public void The_file_reads_as_the_reply_lane_writes_it_and_a_row_with_no_web_address_is_counted()
    {
        var (rows, unread) = CareerPages.Parse(File.Replace("\n", "\r\n", StringComparison.Ordinal));

        Assert.Equal(["Beemo Automation", "SpaceX", "ViewNexa"], rows.Select(r => r.Company));
        Assert.Equal("https://beemoautomation.com/principal-engineer.html", rows[0].Page.AbsoluteUri);
        Assert.Equal(1, unread);
    }

    [Theory]
    [InlineData("https://boards.greenhouse.io/spacex", "greenhouse", "spacex")]
    [InlineData("https://job-boards.greenhouse.io/gitlab/jobs/8638232002", "greenhouse", "gitlab")]
    [InlineData("https://jobs.lever.co/magnals", "lever", "magnals")]
    [InlineData("https://jobs.ashbyhq.com/ramp", "ashby", "ramp")]
    [InlineData("https://ats.rippling.com/work-truck-solutions/jobs", null, null)]
    [InlineData("https://boeing.wd1.myworkdayjobs.com/EXTERNAL_CAREERS", null, null)]
    [InlineData("https://boards.greenhouse.io/", null, null)]
    public void A_board_s_address_reads_as_its_kind_and_token_and_any_other_page_as_none(string address, string? kind, string? token)
    {
        var board = CareerPages.Board(new Uri(address));

        Assert.Equal(kind, board?.Kind);
        Assert.Equal(token, board?.Token);
    }

    [Fact]
    public void A_page_with_one_engineering_h1_is_one_role_with_its_words_and_no_script()
    {
        var page = new Uri("https://beemoautomation.com/principal-engineer.html");

        var role = CareerPages.Role(BeemoPage, page);

        Assert.NotNull(role);
        Assert.Equal("Principal Engineer (Azure / AI)", role.Title);
        Assert.Equal(page.AbsoluteUri, role.Url);
        Assert.Contains("Remote (US) · Chicago preferred", role.Text, StringComparison.Ordinal);
        Assert.Contains("$180-220K + bonus + equity.", role.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("var apply", role.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("color: red", role.Text, StringComparison.Ordinal);
        Assert.Equal(CareerPages.Id(new Uri("https://BeemoAutomation.com/principal-engineer.html?utm_source=x#apply")), role.Id);
        Assert.Matches("^page-[0-9a-f]{16}$", role.Id);
    }

    [Theory]
    [InlineData("<h1>Careers</h1><a href='/jobs/1'>Staff Engineer</a>")]
    [InlineData("<h1>Staff Engineer</h1><h1>Lead Engineer</h1>")]
    [InlineData("<h1>Account Executive</h1>")]
    [InlineData("<h1>Build the platform that runs live and 24-hour streaming channels.</h1>")]
    [InlineData("<h1>Platform</h1>")]
    [InlineData("<p>No heading at all</p>")]
    [InlineData("")]
    public void A_page_that_is_not_one_engineering_role_is_none(string html) =>
        Assert.Null(CareerPages.Role(html, new Uri("https://example.com/careers")));

    [Fact]
    public async Task The_scan_keeps_each_page_s_roles_as_employer_page_postings_under_the_company_s_name()
    {
        var book = new PostingsTests.Postings();
        var boards = new Boards { ["greenhouse/spacex"] = [Listed("8555708002", "Lead Software Engineer (Full Stack)"), Listed("77", "Technical Recruiter")] };
        var pages = new Pages { ["https://beemoautomation.com/principal-engineer.html"] = BeemoPage, ["https://viewnexa.com/careers"] = ListPage };

        string line = await Scan(book, boards, pages).RunAsync(CancellationToken.None);

        Assert.Equal(
            [("employer-page", "Beemo Automation", CareerPages.Id(new Uri("https://beemoautomation.com/principal-engineer.html")), "Principal Engineer (Azure / AI)"), ("employer-page", "SpaceX", "greenhouse-8555708002", "Lead Software Engineer (Full Stack)")],
            book.Rows.Select(r => (r.Posting.Source, r.Posting.BoardToken, r.Posting.PostingId, r.Posting.Title)));
        Assert.All(book.Rows, r => Assert.Null(r.CompanyKey));
        Assert.Equal(2, book.Described.Count);
        Assert.StartsWith("pages: 3 pages, 2 roles, 1 not one role, 1 unread rows, postings_new 2, postings_changed 0, postings_closed 0, pages_failed 0", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_role_gone_from_its_page_is_closed_and_a_page_that_did_not_answer_leaves_its_company_as_it_was()
    {
        var book = new PostingsTests.Postings();
        var boards = new Boards { ["greenhouse/spacex"] = [Listed("8555708002", "Lead Software Engineer (Full Stack)")] };
        var pages = new Pages { ["https://beemoautomation.com/principal-engineer.html"] = BeemoPage, ["https://viewnexa.com/careers"] = ListPage };
        await Scan(book, boards, pages).RunAsync(CancellationToken.None);

        pages["https://beemoautomation.com/principal-engineer.html"] = ListPage;
        boards.Remove("greenhouse/spacex");
        string line = await Scan(book, boards, pages, Night.AddDays(1)).RunAsync(CancellationToken.None);

        Assert.NotNull(book.Rows.Single(r => r.Posting.BoardToken == "Beemo Automation").Closed);
        Assert.Null(book.Rows.Single(r => r.Posting.BoardToken == "SpaceX").Closed);
        Assert.Contains("postings_closed 1, pages_failed 1", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_company_whose_writes_time_out_three_times_is_skipped_and_named_and_the_next_is_kept()
    {
        var book = new PostingsTests.Postings { Stalls = call => call <= 3 };
        var boards = new Boards { ["greenhouse/spacex"] = [Listed("8555708002", "Lead Software Engineer (Full Stack)")] };
        var pages = new Pages { ["https://beemoautomation.com/principal-engineer.html"] = BeemoPage, ["https://viewnexa.com/careers"] = ListPage };
        var waited = new List<TimeSpan>();

        string line = await new CareerPageScan(new MemoryShare().Put(CareerPages.File, File), pages, boards, book, new Fixed(Night)) { Wait = PostingsTests.Waited(waited) }.RunAsync(CancellationToken.None);

        Assert.StartsWith("pages: 3 pages, 2 roles, 1 not one role, 1 unread rows, postings_new 1,", line, StringComparison.Ordinal);
        Assert.EndsWith("skipped 1: Beemo Automation (TimeoutException, 3 tries)", line, StringComparison.Ordinal);
        Assert.Equal(BoardScan.Waits, waited);
        Assert.Equal("SpaceX", book.Rows.Single(r => r.Key == book.Described.Single().Key).Posting.BoardToken);
    }

    [Fact]
    public async Task Nothing_is_read_until_the_table_takes_the_kind_and_no_file_says_so()
    {
        var book = new PostingsTests.Postings { Takes = ["greenhouse", "lever", "ashby"] };
        var pages = new Pages();

        Assert.Equal("pages blocked: no_kind", await Scan(book, new Boards(), pages).RunAsync(CancellationToken.None));
        Assert.Equal("pages: no file", await new CareerPageScan(new MemoryShare(), pages, new Boards(), book, new Fixed(Night)).RunAsync(CancellationToken.None));
        Assert.Empty(book.Rows);
        Assert.Empty(pages.Asked);
    }

    [Fact]
    public void A_page_row_reaches_the_picker_as_confirmed_page_and_the_gates_judge_it_like_any_role()
    {
        var role = CareerPages.Role(BeemoPage, new Uri("https://beemoautomation.com/principal-engineer.html"))!;
        var candidate = new Candidate("page:employer-page", "Beemo Automation", role.Title, role.Url, CareerPages.Kind, new DateOnly(2026, 12, 3), "", "Unknown", null, "page", role.Text);

        var verdict = JobsGates.Judge(candidate, [], [], new DateOnly(2026, 12, 3));
        var held = JobsGates.Judge(candidate, [], [], new DateOnly(2026, 12, 3), Blacklist.Read(HeldFile));

        Assert.Null(verdict.Failed);
        Assert.Equal("employer-page", DiscoverySources.Of(candidate, new Dictionary<(string, string), string>()));
        Assert.NotNull(held.Failed);
    }

    private const string HeldFile = """
        | Added | Person | Address | Company | Steve's words | Why |
        |---|---|---|---|---|---|
        | 2026-12-03 08:00 CST | ALL OF BEEMO AUTOMATION (company-wide, invented for this test) | any @beemoautomation.com address | Beemo Automation | "invented" | Invented row. |
        """;

    [Theory]
    [InlineData(HttpStatusCode.OK, "text/html", "<h1>Staff Engineer</h1>", "<h1>Staff Engineer</h1>")]
    [InlineData(HttpStatusCode.OK, "application/json", "{}", null)]
    [InlineData(HttpStatusCode.NotFound, "text/html", "<h1>Gone</h1>", null)]
    public async Task The_page_reader_answers_an_html_page_and_null_for_anything_else(HttpStatusCode status, string type, string body, string? expected)
    {
        var reader = new PublicPageReader(new OneAnswer(status, type, body));

        Assert.Equal(expected, await reader.ReadAsync(new Uri("https://example.com/careers/staff-engineer"), CancellationToken.None));
    }

    private static CareerPageScan Scan(PostingsTests.Postings book, Boards boards, Pages pages, DateTimeOffset? at = null) =>
        new(new MemoryShare().Put(CareerPages.File, File), pages, boards, book, new Fixed(at ?? Night));

    private static BoardPosting Listed(string id, string title) => new(title, "text of " + title, new DateOnly(2026, 11, 20)) { Id = id, Url = "https://boards.greenhouse.io/spacex/jobs/" + id, Location = "Hawthorne, CA" };

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Boards : Dictionary<string, IReadOnlyList<BoardPosting>>, IBoardReader
    {
        public Task<IReadOnlyList<BoardPosting>?> PostingsAsync(string kind, string token, CancellationToken ct) =>
            Task.FromResult(TryGetValue(kind + "/" + token, out var postings) ? postings : null);
    }

    private sealed class OneAnswer(HttpStatusCode status, string type, string body) : HttpMessageHandler, IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, type) });
    }

    private sealed class Pages : Dictionary<string, string>, IPageReader
    {
        public List<string> Asked { get; } = [];

        public Task<string?> ReadAsync(Uri page, CancellationToken ct)
        {
            Asked.Add(page.AbsoluteUri);
            return Task.FromResult(TryGetValue(page.AbsoluteUri, out var html) ? html : null);
        }
    }
}
