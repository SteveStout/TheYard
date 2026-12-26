using System.Text;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The WhatTheyDo fill: a lead the domain search wrote with no clause, which
/// waited on a lead run that never comes back to it, takes the clause another lead at the same company already carries,
/// or one read from the company's own home page, and its source is written beside it. A row with neither stays held as
/// before. The real home-page descriptions below were read 12/18 from the held companies' own sites. Every lead and
/// address is made up; memory stores only.
/// </summary>
public sealed class WhatTheyDoFillTests
{
    // 8:00 CST on Friday 18 December 2026.
    private static readonly DateTimeOffset Eight = new(2026, 12, 18, 14, 0, 5, TimeSpan.Zero);

    private static string Page(string description) =>
        $"<html><head><title>x</title><meta name=\"description\" content=\"{description}\"></head><body></body></html>";

    [Theory]
    [InlineData("Accela provides cloud-based software to state and local governments. Learn more.", "Accela",
        "provides cloud-based software to state and local governments")]
    [InlineData("Alvys is a cloud TMS for trucking carriers, freight brokers and hybrid brokerages. 3,000+ companies run dispatch, EDI and billing on it. Book a demo.", "Alvys",
        "builds a cloud TMS for trucking carriers, freight brokers and hybrid brokerages")]
    [InlineData("Elite is the legal tech AI financial operations platform for large law firms: 3E, Time, Proforma, Validate, eBillingHub, Payments, and Data Connect.", "Elite",
        "builds the legal tech AI financial operations platform for large law firms")]
    [InlineData("VALIS Insights specializes in software for optimized scrap metal sorting. Visit our website to learn more about our products and their solutions today.", "Valis Insights",
        "builds software for optimized scrap metal sorting")]
    [InlineData("Built Technologies is the AI operating system for real estate finance. Lenders, owners, developers, and contractors manage projects on one platform.", "Built Technologies",
        "builds the AI operating system for real estate finance")]
    [InlineData("Accela provides cloud-based software to U.S. state and local governments. Learn more.", "Accela",
        "provides cloud-based software to U.S. state and local governments")]
    [InlineData("Accela provides cloud-based software to St. Louis County and other governments. Learn more.", "Accela",
        "provides cloud-based software to St. Louis County and other governments")]
    public void A_home_page_that_says_what_the_company_does_in_its_own_sentence_gives_the_clause(string description, string company, string clause)
    {
        Assert.Equal(clause, HomePageClause.From(Page(description), [company]).Clause);
    }

    [Theory]
    [InlineData("EarnIn is an app that gives you access to the pay you&#39;ve earned - when you want it.", "EarnIn")]
    [InlineData("Improve clinical efficiency and patient satisfaction with PerfectServe&#39;s award-winning healthcare communication systems.", "PerfectServe")]
    [InlineData("Esri’s GIS software is the most powerful mapping &amp; spatial analytics technology available.", "Esri")]
    [InlineData("Bitwarden is the trusted, open source password manager for individuals, teams, and enterprises.", "Bitwarden")]
    [InlineData("Mattermost is the sovereign collaboration and human-machine teaming platform for national security, cybersecurity and engineering teams, running on infrastructure you control.", "Mattermost")]
    [InlineData("Shipwell brings AI into transportation management, helping shippers automate workflows.", "Shipwell")]
    [InlineData("WelbeHealth is a PACE program designed to meet the needs of seniors who want to live independently at home.", "WelbeHealth")]
    [InlineData("Accela is the leading platform for government software.", "Accela")]
    [InlineData("Accela provides cloud-based solutions to enhance government operations, boost efficiency, and improve citizen engagement.", "Accela")]
    public void A_page_that_does_not_say_it_plainly_gives_no_clause(string description, string company)
    {
        var read = HomePageClause.From(Page(description), [company]);
        Assert.Null(read.Clause);
        Assert.NotNull(read.Why);
    }

    [Fact]
    public void A_page_with_no_description_or_no_page_gives_no_clause()
    {
        Assert.Null(HomePageClause.From("<html><head><title>Asure Software</title></head></html>", ["Asure Software"]).Clause);
        Assert.Null(HomePageClause.From(null, ["Asure Software"]).Clause);
        string reversed = "<meta content=\"Alvys is a cloud TMS for trucking carriers and freight brokers.\" property=\"og:description\">";
        Assert.Equal("builds a cloud TMS for trucking carriers and freight brokers", HomePageClause.From(reversed, ["Alvys"]).Clause);
    }

    [Fact]
    public async Task On_a_held_row_takes_the_clause_another_lead_at_its_company_carries_and_its_source_is_written_beside_it()
    {
        var book = new Book([Waiting(159, "PerfectServe", "perfectserve.com", (21, "sells clinical communication and physician scheduling software for hospitals and care teams"))]);
        var store = new MemoryShare();
        string line = await Fill(book, store, new Pages(), "on");

        Assert.Equal("sells clinical communication and physician scheduling software for hospitals and care teams", book.Filled[159]);
        Assert.Contains("whattheydo: 1 filled (1 from a lead at the company, 0 from the home page), 0 held: no source", line, StringComparison.Ordinal);
        string ledger = store.Text(WhatTheyDoFill.LedgerPath(new DateOnly(2026, 12, 18)));
        Assert.Contains("2026-12-18\t159\tPerfectServe\tlead\tcampaign lead 21\tsells clinical communication", ledger, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_row_with_no_other_lead_reads_the_home_page_and_its_address_is_the_source()
    {
        var book = new Book([Waiting(186, "Alvys", "alvys.com")]);
        var store = new MemoryShare();
        var pages = new Pages { ["https://alvys.com/"] = Page("Alvys is a cloud TMS for trucking carriers, freight brokers and hybrid brokerages. Book a demo.") };
        await Fill(book, store, pages, "on");

        Assert.Equal("builds a cloud TMS for trucking carriers, freight brokers and hybrid brokerages", book.Filled[186]);
        Assert.Contains("\t186\tAlvys\thome\thttps://alvys.com/\tbuilds a cloud TMS", store.Text(WhatTheyDoFill.LedgerPath(new DateOnly(2026, 12, 18))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_row_with_no_source_stays_held_and_is_counted()
    {
        var book = new Book([Waiting(187, "EarnIn", "earnin.com"), Waiting(162, "Asure Software", "asuresoftware.com")]);
        var pages = new Pages { ["https://earnin.com/"] = Page("EarnIn is an app that gives you access to the pay you have earned.") };
        string line = await Fill(book, new MemoryShare(), pages, "on");

        Assert.Empty(book.Filled);
        Assert.Contains("0 filled (0 from a lead at the company, 0 from the home page), 2 held: no source", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_clause_another_lead_carries_that_names_this_company_or_breaks_the_rule_is_not_taken()
    {
        var book = new Book([Waiting(181, "Conga", "conga.com", (106, "sells Conga software to commercial teams"), (90, "Sells pricing software."))]);
        await Fill(book, new MemoryShare(), new Pages(), "on");
        Assert.Empty(book.Filled);
    }

    [Fact]
    public async Task Shadow_writes_the_would_fill_list_and_touches_no_row_and_off_does_nothing()
    {
        var waiting = Waiting(159, "PerfectServe", "perfectserve.com", (21, "sells clinical communication and physician scheduling software for hospitals and care teams"));
        var book = new Book([waiting]);
        var store = new MemoryShare();
        string line = await Fill(book, store, new Pages(), "shadow");
        Assert.Empty(book.Filled);
        Assert.Contains("\t159\tPerfectServe\tlead\tcampaign lead 21\t", store.Text(WhatTheyDoFill.WouldPath(new DateOnly(2026, 12, 18))), StringComparison.Ordinal);
        Assert.StartsWith("whattheydo shadow:", line, StringComparison.Ordinal);

        var offBook = new Book([waiting]);
        var offStore = new MemoryShare();
        Assert.Equal(string.Empty, await Fill(offBook, offStore, new Pages(), null));
        Assert.Equal(0, offBook.Reads);
        Assert.Empty(offStore.Files);
    }

    [Fact]
    public async Task A_lead_or_company_on_the_never_list_is_left_held()
    {
        var book = new Book([
            Waiting(159, "PerfectServe", "perfectserve.com", (21, "sells clinical communication and physician scheduling software for hospitals and care teams")),
            Waiting(186, "Alvys", "alvys.com")]);
        var store = new MemoryShare();
        store.Files[WhatTheyDoFill.Never] = Encoding.UTF8.GetBytes("LeadOrCompany\tWhy\n159\tthe check read a stale clause\nalvys.com\tnot confirmed\n");
        var pages = new Pages { ["https://alvys.com/"] = Page("Alvys is a cloud TMS for trucking carriers.") };
        await Fill(book, store, pages, "on");
        Assert.Empty(book.Filled);
        Assert.Empty(pages.Asked);
    }

    [Fact]
    public async Task The_pass_reads_no_more_home_pages_than_its_cap()
    {
        var waiting = Enumerable.Range(1, 30).Select(i => Waiting(i, $"Co{i}", $"co{i}.com")).ToList();
        var pages = new Pages();
        await Fill(new Book(waiting), new MemoryShare(), pages, "on");
        Assert.Equal(WhatTheyDoFill.MostPages, pages.Asked.Count);
    }

    [Fact]
    public async Task Rows_with_no_source_do_not_hold_the_page_budget_every_day()
    {
        var waiting = Enumerable.Range(1, 30).Select(i => Waiting(i, $"Co{i}", $"co{i}.com")).ToList();
        var first = new Pages();
        var second = new Pages();
        await new WhatTheyDoFill(new Book(waiting), first, new MemoryShare(), new FixedTime(Eight)).RunAsync(CampaignMode.On, CancellationToken.None);
        await new WhatTheyDoFill(new Book(waiting), second, new MemoryShare(), new FixedTime(Eight.AddDays(1))).RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Equal(WhatTheyDoFill.MostPages, first.Asked.Count);
        Assert.Equal(WhatTheyDoFill.MostPages, second.Asked.Count);
        Assert.Equal(30, first.Asked.Union(second.Asked).Count());
    }

    [Fact]
    public async Task Each_filled_row_is_in_the_ledger_before_the_next_row_is_filled()
    {
        var book = new Book([Waiting(7, "Acme", "acme.com", (3, "builds payroll software for small businesses")),
            Waiting(8, "Beta", "beta.com", (4, "builds scheduling software for clinics"))]) { FailOn = 8 };
        var store = new MemoryShare();

        await Assert.ThrowsAsync<InvalidOperationException>(() => new WhatTheyDoFill(book, new Pages(), store, new FixedTime(Eight)).RunAsync(CampaignMode.On, CancellationToken.None));

        Assert.Contains("\t7\tAcme\tlead\tcampaign lead 3\tbuilds payroll software for small businesses", store.Text(WhatTheyDoFill.LedgerPath(new DateOnly(2026, 12, 18))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_never_list_saved_with_a_byte_order_mark_still_reads_its_first_row()
    {
        var book = new Book([Waiting(159, "Acme", "acme.com", (3, "builds payroll software for small businesses"))]);
        var store = new MemoryShare();
        store.Files[WhatTheyDoFill.Never] = [0xEF, 0xBB, 0xBF, .. System.Text.Encoding.UTF8.GetBytes("159\tnot this one\n")];

        await Fill(book, store, new Pages(), "on");

        Assert.Empty(book.Filled);
    }

    [Fact]
    public async Task The_switches_file_that_cannot_be_read_reads_as_no_line_and_says_so()
    {
        var store = new MemoryShare().Put(ShareSwitch.File, "## Share switches\nWHATTHEYDO_FILL: on\n");
        Assert.Equal(("## Share switches\nWHATTHEYDO_FILL: on\n", ""), await ShareSwitchFile.ReadAsync(store, CancellationToken.None));
        Assert.Equal(("", ""), await ShareSwitchFile.ReadAsync(new MemoryShare(), CancellationToken.None));
        var (text, note) = await ShareSwitchFile.ReadAsync(new BrokenShare(), CancellationToken.None);
        Assert.Equal("", text);
        Assert.Equal("switches not read: IOException", note);
    }

    [Fact]
    public void A_fill_that_failed_part_way_still_gets_the_second_pass()
    {
        Assert.True(WhatTheyDoFill.MayHaveWritten("whattheydo: FAILED: SqlException"));
        Assert.True(WhatTheyDoFill.MayHaveWritten("whattheydo: 1 filled (1 from a lead at the company, 0 from the home page), 0 held: no source"));
        Assert.False(WhatTheyDoFill.MayHaveWritten("whattheydo: 0 filled (0 from a lead at the company, 0 from the home page), 4 held: no source"));
        Assert.False(WhatTheyDoFill.MayHaveWritten(string.Empty));
    }

    [Theory]
    [InlineData(null, null, CampaignMode.Off)]
    [InlineData(null, "WHATTHEYDO_FILL: on", CampaignMode.On)]
    [InlineData(null, "WHATTHEYDO_FILL: shadow", CampaignMode.Shadow)]
    [InlineData("off", "WHATTHEYDO_FILL: on", CampaignMode.Off)]
    public void The_switch_is_the_app_setting_then_the_share_line_and_absent_is_off(string? setting, string? share, CampaignMode mode)
    {
        Assert.Equal(mode, WhatTheyDoFill.Mode(setting, share ?? string.Empty));
    }

    [Fact]
    public void The_timer_runs_the_fill_again_after_the_domain_search_wrote_a_row_and_a_second_pass_after_it_filled_one()
    {
        Assert.True(LeaderSearch.WroteAny("domain search: 10 asked for 7 room, 5 found (0 Track A, 0 posted, 5 cold), 0 dropped, 264 of 1500 this month"));
        Assert.False(LeaderSearch.WroteAny("domain search: 10 asked for 7 room, 0 found (0 Track A, 0 posted, 0 cold), 0 dropped, 264 of 1500 this month"));
        Assert.False(LeaderSearch.WroteSendable("domain search: 10 asked for 7 room, 5 found (0 Track A, 0 posted, 5 cold), 0 dropped, 264 of 1500 this month"));
        Assert.True(WhatTheyDoFill.Wrote("whattheydo: 3 filled (2 from a lead at the company, 1 from the home page), 4 held: no source"));
        Assert.False(WhatTheyDoFill.Wrote("whattheydo: 0 filled (0 from a lead at the company, 0 from the home page), 4 held: no source"));
        Assert.False(WhatTheyDoFill.Wrote("whattheydo shadow: 3 would fill (3 from a lead at the company, 0 from the home page), 0 held: no source"));
        Assert.False(WhatTheyDoFill.Wrote("whattheydo: FAILED: SqlException"));
        Assert.False(WhatTheyDoFill.Wrote(string.Empty));
    }

    private static Task<string> Fill(Book book, MemoryShare store, Pages pages, string? mode) =>
        new WhatTheyDoFill(book, pages, store, new FixedTime(Eight)).RunAsync(WhatTheyDoFill.Mode(null, mode is null ? "" : $"WHATTHEYDO_FILL: {mode}"), CancellationToken.None);

    private static WaitingClause Waiting(long id, string company, string key, params (long Id, string Clause)[] others) =>
        new(id, company, key, [company], [.. others.Select(o => new OtherClause(o.Id, o.Clause))]);

    private sealed class Book(List<WaitingClause> waiting) : IWhatTheyDoBook
    {
        public Dictionary<long, string> Filled { get; } = [];

        public int Reads { get; private set; }

        public Task<IReadOnlyList<WaitingClause>> WaitingAsync(CancellationToken ct)
        {
            Reads++;
            return Task.FromResult<IReadOnlyList<WaitingClause>>(waiting);
        }

        public long FailOn { get; init; }

        public Task<bool> FillAsync(long leadId, string clause, DateTimeOffset at, CancellationToken ct)
        {
            if (leadId == FailOn)
            {
                throw new InvalidOperationException("the database went away");
            }
            Filled[leadId] = clause;
            return Task.FromResult(true);
        }
    }

    private sealed class Pages : Dictionary<string, string>, IPageReader
    {
        public List<string> Asked { get; } = [];

        public Task<string?> ReadAsync(Uri page, CancellationToken ct)
        {
            Asked.Add(page.AbsoluteUri);
            return Task.FromResult(TryGetValue(page.AbsoluteUri, out string? html) ? html : null);
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class BrokenShare : IMergeStore
    {
        public Task<bool> ExistsAsync(string path, CancellationToken ct) => Task.FromResult(true);

        public Task<byte[]> ReadAsync(string path, CancellationToken ct) => throw new IOException("the share went away");

        public Task<MergeEntry?> StatAsync(string path, CancellationToken ct) => throw new IOException("the share went away");

        public Task<IReadOnlyList<MergeEntry>> ListFilesAsync(string folder, CancellationToken ct) => throw new IOException("the share went away");

        public Task WriteAsync(string path, byte[] content, CancellationToken ct) => throw new IOException("the share went away");

        public Task AppendAsync(string path, byte[] content, CancellationToken ct) => throw new IOException("the share went away");

        public Task EnsureFolderAsync(string folder, CancellationToken ct) => throw new IOException("the share went away");

        public Task ReplaceAsync(string tempPath, string path, CancellationToken ct) => throw new IOException("the share went away");

        public Task MoveAsync(string path, string destination, CancellationToken ct) => throw new IOException("the share went away");

        public Task<IReadOnlyList<string>> ListFoldersAsync(string folder, CancellationToken ct) => throw new IOException("the share went away");
    }
}
