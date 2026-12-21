using System.Net;
using System.Text;
using JobHunt.Application.Features.Campaign;
using JobHunt.Application.Shared.Walls;
using JobHunt.Domain.Features.Campaign;
using JobHunt.Infrastructure.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// Filling the day's cap (ADR-118, the addendum on the fit line; Steve 12/9 11:23, "it should always be sending to cold
/// contacts as well if it doesn't have enough and utilizing Hunter.io"): after the send, the room left under the cap asks
/// Hunter's domain search to name a leader, up to four searches for each place and no more once the room is full, the
/// week's applications with no named person first, then the companies with a fresh .NET posting, then the book's companies with no person's address. A search
/// counts against the same month's cap as the email finder and stops at the same wall. Every person, company and address
/// here is made up.
/// </summary>
public sealed class LeaderSearchTests
{
    // 8:00 CST on Wednesday 9 December 2026.
    private static readonly DateTimeOffset Eight = new(2026, 12, 9, 14, 0, 5, TimeSpan.Zero);

    private const string Domain = """
        {"data":{"domain":"northwind.com","emails":[
          {"value":"hr.lead@northwind.com","type":"personal","confidence":97,"first_name":"Hana","last_name":"Talent","position":"Head of Talent","department":"hr","verification":{"status":"valid"},"sources":[{"uri":"https://northwind.com/about"}]},
          {"value":"eng.manager@northwind.com","type":"personal","confidence":95,"first_name":"Eli","last_name":"Manager","position":"Engineering Manager","department":"it","verification":{"status":"valid"},"sources":[{"uri":"https://northwind.com/team"}]},
          {"value":"cto@northwind.com","type":"personal","confidence":60,"first_name":"Cy","last_name":"Low","position":"CTO","department":"executive","verification":{"status":"valid"},"sources":[]},
          {"value":"dana@northwind.com","type":"personal","confidence":91,"first_name":"Dana","last_name":"Ruiz","position":"Director of Engineering","department":"it","verification":{"status":"valid"},"sources":[{"uri":"https://northwind.com/blog/dana"}]},
          {"value":"vp@northwind.com","type":"personal","confidence":99,"first_name":"Vic","last_name":"Pending","position":"VP of Engineering","department":"it","verification":{"status":"accept_all"},"sources":[]}
        ]},"meta":{"results":5}}
        """;

    [Fact]
    public void Hunter_s_answer_keeps_the_first_leader_by_the_pattern_s_order_scored_and_valid()
    {
        var leader = HunterFinder.ReadLeaders(Domain);

        // The VP is unverified and the CTO under 70, so the Director of Engineering ranks first; the HR leader never.
        Assert.Equal(new FoundLeader("Dana", "Ruiz", "Director of Engineering", "dana@northwind.com", "https://northwind.com/blog/dana", "northwind.com"), leader);
        Assert.Null(HunterFinder.ReadLeaders("""{"data":{"domain":null,"emails":[]},"meta":{"results":0}}"""));
    }

    [Theory]
    [InlineData("VP of Engineering", 0)]
    [InlineData("Head of Engineering", 0)]
    [InlineData("CTO", 1)]
    [InlineData("Chief Technology Officer", 1)]
    [InlineData("Director of Engineering", 2)]
    [InlineData("Senior Engineering Manager", 3)]
    [InlineData("Engineering Manager", 4)]
    [InlineData("Head of Talent", -1)]
    [InlineData("Software Engineer", -1)]
    [InlineData("VP of Platform Engineering", 0)]
    public void The_leader_pattern_ranks_titles_in_the_lanes_order(string position, int rank) => Assert.Equal(rank, LeaderTitles.Rank(position));

    [Fact]
    public void The_domain_search_never_keeps_a_CTO_or_CEO_because_it_knows_no_company_size()
    {
        Assert.False(LeaderTitles.Usable("Chief Technology Officer"));
        Assert.False(LeaderTitles.Usable("CTO"));
        Assert.False(LeaderTitles.Usable("Co-Founder & CEO"));
        // A co-founder who leads engineering is an engineering leader; only the CEO half of a title makes it a chief.
        Assert.True(LeaderTitles.Usable("Co-Founder & VP of Engineering"));
        Assert.False(LeaderTitles.Usable("Engineering Manager"));
        Assert.True(LeaderTitles.Usable("Senior Engineering Manager"));
        Assert.False(LeaderTitles.IsChief("Co-founder, Head of Engineering"));
        Assert.True(LeaderTitles.IsChief("Founder and CEO"));
        Assert.True(LeaderTitles.Usable("VP of Engineering"));
        Assert.True(LeaderTitles.Usable("Director of Engineering"));
        string onlyChief = """
            {"data":{"domain":"northwind.com","emails":[
              {"value":"cto@northwind.com","type":"personal","confidence":99,"first_name":"Cy","last_name":"Toh","position":"Chief Technology Officer","department":"executive","verification":{"status":"valid"},"sources":[{"uri":"https://northwind.com/team"}]}
            ]},"meta":{"results":1}}
            """;
        Assert.Null(HunterFinder.ReadLeaders(onlyChief));
        Assert.True(LeaderTitles.IsDomainSearchRow("hunter"));
        Assert.True(LeaderTitles.IsDomainSearchRow("track-a/leaders-hunter"));
        Assert.False(LeaderTitles.IsDomainSearchRow("leads-2026-11-25-2250"));
        Assert.False(LeaderTitles.IsDomainSearchRow(null));
    }

    [Theory]
    [InlineData("Vice President, Platform Partners")]
    [InlineData("Director of Solutions Engineering")]
    [InlineData("Field Engineering Manager")]
    [InlineData("Sales Engineering Manager")]
    [InlineData("VP, Customer Engineering")]
    [InlineData("Director of Pre-Sales Engineering")]
    [InlineData("Head of Technology Alliances")]
    [InlineData("Engineering Manager, Customer Support")]
    [InlineData("Director of Security Engineering")]
    [InlineData("Senior Director, Systems Engineering")]
    [InlineData("VP of Information Technology")]
    [InlineData("VP, IT")]
    public void A_customer_facing_title_is_not_an_engineering_leader_under_RULE_73(string position) => Assert.Equal(-1, LeaderTitles.Rank(position));

    [Fact]
    public async Task The_domain_search_asks_hunter_for_personal_senior_leaders_in_it_and_executive()
    {
        var http = new Calls(HttpStatusCode.OK, Domain);
        var hunter = new HunterFinder(http, "key");

        var answer = await hunter.LeadersAsync(new LeaderQuery("northwind.com", null), CancellationToken.None);

        string url = Assert.Single(http.Urls);
        Assert.StartsWith("https://api.hunter.io/v2/domain-search?domain=northwind.com&type=personal&seniority=senior%2Cexecutive&department=it%2Cexecutive&limit=10&api_key=", url, StringComparison.Ordinal);
        Assert.Equal(("Dana Ruiz", 1), (answer.Leader!.FirstName + " " + answer.Leader.LastName, answer.Charged));
    }

    [Fact]
    public async Task An_answer_with_no_address_is_not_charged()
    {
        var hunter = new HunterFinder(new Calls(HttpStatusCode.OK, """{"data":{"domain":null,"emails":[]},"meta":{"results":0}}"""), "key");

        Assert.Equal(0, (await hunter.LeadersAsync(new LeaderQuery(null, "Northwind"), CancellationToken.None)).Charged);
    }

    [Fact]
    public async Task Searches_go_in_order_until_the_room_is_full_and_each_found_leader_becomes_its_kind_of_row()
    {
        var targets = new Targets(
            new LeaderTarget(LeaderKind.Applied, "Northwind", null, "Staff Software Engineer", null, Eight.AddDays(-2)),
            new LeaderTarget(LeaderKind.Posted, "Contoso", "contoso.com", "Senior .NET Engineer", "https://boards.example.com/contoso/7", null),
            new LeaderTarget(LeaderKind.Cold, "Fabrikam", "fabrikam.com", null, null, null),
            new LeaderTarget(LeaderKind.Cold, "Tailspin", "tailspin.com", null, null, null));
        var finder = new Leaders();
        var (search, book, root) = Search(targets, finder, 1500);

        string line = await search.RunAsync(3, CancellationToken.None);

        Assert.Equal(["Northwind", "contoso.com", "fabrikam.com"], finder.Asked);
        Assert.Equal("domain search: 3 asked for 3 room, 3 found (1 Track A, 1 posted, 1 cold), 0 dropped, 3 of 1500 this month", line);
        var a = book.Leads.Single(l => l.Lead.Track == "A" && l.Lead.AppliedAt is not null);
        Assert.Equal(("track-a/leaders-hunter", "Staff Software Engineer", "https://boards.example.com/northwind/staff"), (a.Run, a.Lead.RoleTitle, a.Lead.PostingUrl));
        var p = book.Leads.Single(l => l.Lead.Track == "A" && l.Lead.AppliedAt is null);
        Assert.Equal(("posted/leaders-hunter/email", "https://boards.example.com/contoso/7"), (p.Run, p.Lead.PostingUrl));
        var b = book.Leads.Single(l => l.Lead.Track == "B");
        Assert.Equal(("hunter", ""), (b.Run, b.Lead.WhatTheyDo));
        Assert.All(book.Leads, l => Assert.Matches("^[a-z0-9]{6}$", l.Lead.RefCode!));
        Assert.All(book.Leads, l => Assert.EndsWith("r=" + l.Lead.RefCode, l.Lead.Links!.Site, StringComparison.Ordinal));
        Assert.Equal("3", File.ReadAllText(Path.Combine(root, "campaign", "finder", "hunter-2026-12.txt")));
        Assert.Equal(3, Directory.GetFiles(Path.Combine(root, "inbox", "link-tokens")).Length);
        Assert.Null(LeadSpool.Refuse(a.Lead, new HashSet<string>(["northwind.com"])));
    }

    [Fact]
    public async Task The_research_list_is_asked_only_when_the_book_leaves_the_room_short()
    {
        const string List = "Company\tDomain\tSize\tEvidenceUrl\tEvidenceDate\tWhy\n"
            + "Alder Health\talderhealth.com\t150\thttps://jobs.lever.co/alder/1\t2026-11-20\tremote .NET engineer, US remote\n"
            + "Contoso\tcontoso.com\t900\thttps://jobs.lever.co/contoso/2\t2026-11-21\tremote C# engineer, US remote\n"
            + "Conway Investment Research\tconwayis.com\t50\thttps://jobs.lever.co/conway/3\t2026-11-22\tremote .NET engineer\n"
            + "Stale Co\tstale.com\t50\thttps://jobs.lever.co/stale/4\t2026-07-01\tremote .NET engineer\n";
        var full = new Leaders();
        var (enough, _, enoughRoot) = Search(new Targets(
            new LeaderTarget(LeaderKind.Posted, "Contoso", "contoso.com", "Senior .NET Engineer", "https://boards.example.com/contoso/7", null),
            new LeaderTarget(LeaderKind.Cold, "Fabrikam", "fabrikam.com", null, null, null),
            new LeaderTarget(LeaderKind.Cold, "Tailspin", "tailspin.com", null, null, null)), full, 1500);
        Directory.CreateDirectory(Path.Combine(enoughRoot, "leaders"));
        File.WriteAllText(Path.Combine(enoughRoot, "leaders", "remote-dotnet-companies.tsv"), List);

        await enough.RunAsync(2, CancellationToken.None);
        Assert.Equal(["contoso.com", "fabrikam.com"], full.Asked);

        var shortOf = new Leaders();
        var (search, book, root) = Search(new Targets(new LeaderTarget(LeaderKind.Posted, "Contoso", "contoso.com", "Senior .NET Engineer", "https://boards.example.com/contoso/7", null)), shortOf, 1500);
        Directory.CreateDirectory(Path.Combine(root, "leaders"));
        File.WriteAllText(Path.Combine(root, "leaders", "remote-dotnet-companies.tsv"), List);

        string line = await search.RunAsync(2, CancellationToken.None);

        Assert.Equal(["contoso.com", "alderhealth.com"], shortOf.Asked);
        Assert.Equal("domain search: 2 asked for 2 room, 2 found (0 Track A, 1 posted, 1 cold), 0 dropped, 2 of 1500 this month, 1 from the research list", line);
        Assert.Equal(("B", "Alder Health", null), (book.Leads[1].Lead.Track, book.Leads[1].Lead.Company, book.Leads[1].Lead.RoleTitle));

        var capped = new Leaders();
        var (atCap, _, capRoot) = Search(new Targets(), capped, 0);
        Directory.CreateDirectory(Path.Combine(capRoot, "leaders"));
        File.WriteAllText(Path.Combine(capRoot, "leaders", "remote-dotnet-companies.tsv"), List);
        await atCap.RunAsync(2, CancellationToken.None);
        Assert.Empty(capped.Asked);
    }

    [Fact]
    public async Task A_thin_day_asks_four_times_the_room()
    {
        var finder = new Leaders { Every = 4 };
        var (search, book, _) = Search(Cold(40), finder, 1500);

        string line = await search.RunAsync(7, CancellationToken.None);

        Assert.Equal(28, finder.Asked.Count);
        Assert.Equal(7, book.Leads.Count);
        Assert.Equal("domain search: 28 asked for 7 room, 7 found (0 Track A, 0 posted, 7 cold), 0 dropped, 7 of 1500 this month", line);
    }

    [Fact]
    public async Task The_pass_stops_asking_once_the_room_is_full()
    {
        var finder = new Leaders();
        var (search, book, _) = Search(Cold(40), finder, 1500);

        string line = await search.RunAsync(7, CancellationToken.None);

        Assert.Equal(7, finder.Asked.Count);
        Assert.Equal(7, book.Leads.Count);
        Assert.StartsWith("domain search: 7 asked for 7 room, 7 found", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Four_times_the_room_still_stops_at_the_month_s_cap()
    {
        var finder = new Leaders();
        var (search, _, root) = Search(Cold(40), finder, 10);
        Directory.CreateDirectory(Path.Combine(root, "campaign", "finder"));
        File.WriteAllText(Path.Combine(root, "campaign", "finder", "hunter-2026-12.txt"), "8");

        string line = await search.RunAsync(7, CancellationToken.None);

        Assert.Equal(2, finder.Asked.Count);
        Assert.StartsWith("domain search: 2 asked for 7 room,", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_refusal_on_the_third_ask_stops_the_pass_and_says_why()
    {
        var finder = new Leaders { Every = 4, RefuseOn = 3 };
        var (search, _, _) = Search(Cold(40), finder, 1500);

        string line = await search.RunAsync(7, CancellationToken.None);

        Assert.Equal(3, finder.Asked.Count);
        Assert.Equal("domain search: 2 asked for 7 room, 0 found (0 Track A, 0 posted, 0 cold), 0 dropped, 0 of 1500 this month, stopped: restricted_account", line);
    }

    [Fact]
    public async Task No_room_asks_nothing()
    {
        var finder = new Leaders();
        var (search, _, _) = Search(new Targets(new LeaderTarget(LeaderKind.Cold, "Fabrikam", "fabrikam.com", null, null, null)), finder, 1500);

        Assert.Equal("domain search: no room", await search.RunAsync(0, CancellationToken.None));
        Assert.Empty(finder.Asked);
    }

    [Fact]
    public async Task The_month_s_cap_is_the_email_finder_s_and_stops_the_search()
    {
        var targets = new Targets(new LeaderTarget(LeaderKind.Cold, "Fabrikam", "fabrikam.com", null, null, null), new LeaderTarget(LeaderKind.Cold, "Tailspin", "tailspin.com", null, null, null));
        var finder = new Leaders();
        var (search, _, root) = Search(targets, finder, 50);
        Directory.CreateDirectory(Path.Combine(root, "campaign", "finder"));
        File.WriteAllText(Path.Combine(root, "campaign", "finder", "hunter-2026-12.txt"), "49");

        string line = await search.RunAsync(4, CancellationToken.None);

        Assert.Equal(["fabrikam.com"], finder.Asked);
        Assert.EndsWith("50 of 50 this month", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_domain_searched_this_month_is_not_searched_again()
    {
        var targets = new Targets(new LeaderTarget(LeaderKind.Cold, "Fabrikam", "fabrikam.com", null, null, null));
        var finder = new Leaders { Empty = true };
        var (search, _, _) = Search(targets, finder, 1500);

        await search.RunAsync(1, CancellationToken.None);
        await search.RunAsync(1, CancellationToken.None);

        Assert.Single(finder.Asked);
    }

    [Fact]
    public async Task A_leader_whose_domain_takes_no_mail_is_dropped()
    {
        var finder = new Leaders();
        var (search, book, _) = Search(new Targets(new LeaderTarget(LeaderKind.Cold, "Fabrikam", "fabrikam.com", null, null, null)), finder, 1500, mx: false);

        Assert.Contains("0 found (0 Track A, 0 posted, 0 cold), 1 dropped", await search.RunAsync(1, CancellationToken.None), StringComparison.Ordinal);
        Assert.Empty(book.Leads);
    }

    [Fact]
    public async Task The_wall_stops_the_domain_search_as_it_stops_the_email_finder()
    {
        string root = Root();
        var refusing = new HunterFinder(new Calls(HttpStatusCode.TooManyRequests, """{"errors":[{"id":"restricted_account"}]}"""), "key");
        var walled = new WalledFinder(refusing, new FolderMergeStore(root), new Fixed(Eight), HunterFinder.Control);

        await Assert.ThrowsAsync<FinderRefusedException>(() => walled.LeadersAsync(new LeaderQuery("fabrikam.com", null), CancellationToken.None));
        var again = await Assert.ThrowsAsync<FinderRefusedException>(() => walled.LeadersAsync(new LeaderQuery("tailspin.com", null), CancellationToken.None));
        Assert.False(again.Called);

        var targets = new Targets(new LeaderTarget(LeaderKind.Cold, "Tailspin", "tailspin.com", null, null, null));
        var search = new LeaderSearch(targets, walled, new Mx(true), new FolderMergeStore(root), new Fixed(Eight)) { MonthCap = 1500 };
        Assert.Contains("stopped: walled until", await search.RunAsync(1, CancellationToken.None), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Fill_to_cap_sends_cold_leads_into_the_room_left_and_never_past_the_cap()
    {
        var leads = new List<LeadRecord>
        {
            CampaignSendTests.Lead('A', "Northwind", "northwind.com"),
            CampaignSendTests.Lead('A', "Contoso", "contoso.com"),
        };
        leads.AddRange(Enumerable.Range(1, 12).Select(i => CampaignSendTests.Lead('B', $"Cold {i}", $"cold{i}.com")));
        string root = Root();
        File.WriteAllText(Path.Combine(root, MergePaths.Master), "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        var db = new CampaignSendTests.MemoryCampaign(leads);
        var at = new DateTimeOffset(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);
        var send = new CampaignSend(db, db, new CampaignSendTests.CountingSender(), new FolderMergeStore(root), new Fixed(at)) { Spacing = TimeSpan.Zero };

        var result = await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);

        Assert.Equal(CampaignRules.DailyCap, result.Written);
        Assert.Equal(0, result.Room);
        Assert.Equal(2, db.Emails.Count(e => e.TemplateId == "A"));
        // The cold eight split by company key between B v2 and C v1 (AuditTemplateTests); the split never changes how many go.
        Assert.Equal(8, db.Emails.Count(e => e.TemplateId + "-" + e.TemplateVersion is "B-v2" or "C-v1"));
        var again = await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);
        Assert.Equal(0, again.Written);
    }

    private static Targets Cold(int count) =>
        new([.. Enumerable.Range(1, count).Select(i => new LeaderTarget(LeaderKind.Cold, $"Cold {i}", $"cold{i}.com", null, null, null))]);

    private static string Root()
    {
        string root = Path.Combine(Path.GetTempPath(), "leadersearch-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static (LeaderSearch Search, Targets Book, string Root) Search(Targets targets, ILeaderSearch finder, int cap, bool mx = true)
    {
        string root = Root();
        return (new LeaderSearch(targets, finder, new Mx(mx), new FolderMergeStore(root), new Fixed(Eight)) { MonthCap = cap }, targets, root);
    }

    private sealed class Targets(params LeaderTarget[] targets) : ILeaderBook
    {
        public List<(SpoolLead Lead, string Run)> Leads { get; } = [];

        public Task<IReadOnlyList<string>> TrackAKeysAsync(DateTimeOffset since, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);

        public Task<IReadOnlyList<string>> PostedKeysAsync(DateTimeOffset since, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);

        public Task<int> CompanyIdAsync(SpoolCompany company, string run, DateTimeOffset at, CancellationToken ct) => Task.FromResult(company.Key.Length);

        public Task SaveLeadAsync(int companyId, SpoolLead lead, bool? mx, int strength, string inputsHash, string run, DateTimeOffset at, CancellationToken ct)
        {
            Leads.Add((lead, run));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<LeaderTarget>> TargetsAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult<IReadOnlyList<LeaderTarget>>(targets);

        public Task<string?> PostingUrlAsync(string domain, string roleTitle, CancellationToken ct) =>
            Task.FromResult<string?>(domain == "northwind.com" ? "https://boards.example.com/northwind/staff" : null);
    }

    private sealed class Leaders : ILeaderSearch
    {
        public List<string> Asked { get; } = [];

        public bool Empty { get; init; }

        /// <summary>Names a leader only on every this many asks (the fourth, the eighth ...); 1 names one every time.</summary>
        public int Every { get; init; } = 1;

        /// <summary>The ask the finder refuses with its wall, or 0 for none.</summary>
        public int RefuseOn { get; init; }

        public string Name => "hunter";

        public Task<LeaderAnswer> LeadersAsync(LeaderQuery query, CancellationToken ct)
        {
            string asked = query.Domain ?? query.Company!;
            Asked.Add(asked);
            if (Asked.Count == RefuseOn)
            {
                throw new FinderRefusedException("hunter", "restricted_account", true);
            }
            string domain = query.Domain ?? asked.ToLowerInvariant() + ".com";
            return Task.FromResult(Empty || Asked.Count % Every != 0 ? new LeaderAnswer(null, 0)
                : new LeaderAnswer(new FoundLeader("Dana", "Ruiz", "VP of Engineering", $"dana@{domain}", $"https://{domain}/team", domain), 1));
        }
    }

    private sealed class Mx(bool has) : IMxCheck
    {
        public Task<bool?> HasMxAsync(string domain, CancellationToken ct) => Task.FromResult<bool?>(has);
    }

    private sealed class Fixed(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Calls(HttpStatusCode status, string body) : IHttpClientFactory
    {
        public List<string> Urls { get; } = [];

        public HttpStatusCode Status { get; } = status;

        public string Body { get; } = body;

        public HttpClient CreateClient(string name) => new(new Handler(this));

        private sealed class Handler(Calls calls) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                calls.Urls.Add(request.RequestUri!.ToString());
                return Task.FromResult(new HttpResponseMessage(calls.Status) { Content = new StringContent(calls.Body, Encoding.UTF8, "application/json") });
            }
        }
    }
}
