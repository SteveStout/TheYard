using System.Text.RegularExpressions;
using JobHunt.Application.Features.Campaign;
using JobHunt.Domain.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The fit line (ADR-118, the addendum "A first touch proves fit in the posting's own words"): A v4, A v5, P v3 and P v4 put
/// one paragraph after the first line saying what the posting asks for and where Steve did it, then the short check line,
/// the link alone and the ask, a blank line between every paragraph, sixty words or fewer. Code builds the line: the two
/// phrases the lead run wrote are kept only when each is one to three words of the resume's own terms, appears in the
/// posting's own text and holds no digit; anything else renders the clause alone as a sentence. Every person, company and
/// address here is made up.
/// </summary>
public sealed class FitLineTests
{
    // 8:00 CDT on Saturday 24 October 2026, as CampaignSendTests reads it.
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);

    private static readonly DateOnly Today = new(2026, 10, 24);

    private const string Posting = "<p>We are hiring a Staff Software Engineer. You bring deep .NET experience and Azure in production, and some React.</p><ul><li>Team lead for four</li></ul>";

    private static LeadRecord Lead(string version, Action<LeadRecordBuilder>? edit = null) => CampaignSendTests.Lead('A', edit: b =>
    {
        b.SiteLink = "https://theyard.stevenstout.biz/?view=review&r=abc123";
        b.PostingUrl = "https://boards.example.com/acme/1";
        b.AskFor1 = ".NET";
        b.AskFor2 = "Azure";
        b.ProofKey = ProofKey.Platform;
        b.CreatedBy = version switch
        {
            "A-v5" => TrackAFeed.RunFor("leaders-20261024"),
            "P-v3" => PostedFeed.RunFor("server6am", emailFirst: true),
            "P-v4" => PostedFeed.RunFor("leaders-20261024", emailFirst: true),
            _ => TrackAFeed.RunFor(null),
        };
        if (version.StartsWith('P'))
        {
            b.AppliedAt = null;
        }
        edit?.Invoke(b);
    });

    private static (CampaignVerdict Verdict, RenderedEmail? Email, bool Block) Check(LeadRecord lead, string? posting = Posting) =>
        CampaignCheck.Run(lead, [], [], [], Today, Eight, FollowUps.None, posting);

    [Theory]
    [InlineData("A-v4", "A-v6")]
    [InlineData("A-v5", "A-v7")]
    [InlineData("P-v3", "P-v5")]
    [InlineData("P-v4", "P-v6")]
    public void Each_fit_line_version_is_replaced_by_its_proof_line_version(string version, string now)
    {
        var template = CampaignTemplate.For(Lead(version));
        Assert.Equal(now, template.Id + "-" + template.Version);
    }

    [Theory]
    [InlineData("A-v4")]
    [InlineData("A-v5")]
    [InlineData("P-v3")]
    [InlineData("P-v4")]
    public void Each_new_version_renders_byte_for_byte_with_the_fit_line_under_sixty_words_and_its_link_alone(string version)
    {
        var lead = Lead(version);
        var email = TemplateRender.Render(CampaignTemplate.All.Single(t => t.Id + "-" + t.Version == version),
            TemplateRender.Values(lead, Eight, FitLine.Build(lead.AskFor1, lead.AskFor2, lead.ProofKey, Posting).Line), TemplateRender.Optional) with { FullFit = true };

        Assert.Equal(Fixture(version + ".subject.txt").TrimEnd('\n'), email.Subject);
        Assert.Equal(Fixture(version + ".txt"), email.Text);
        Assert.Equal(Fixture(version + ".html"), email.Html);
        Assert.True(email.FullFit);
        string[] paragraphs = email.Text!.TrimEnd('\n').Split("\n\n");
        Assert.All(paragraphs, p => Assert.DoesNotContain('\n', p));
        Assert.StartsWith("You're asking for .NET and Azure, and I did both at Storee, cutting release cycle time 50%.", paragraphs[2], StringComparison.Ordinal);
        Assert.Equal(FitLine.CheckLine, paragraphs[3]);
        Assert.Equal("https://theyard.stevenstout.biz/?view=review&r=abc123", paragraphs[4]);
        Assert.InRange(EmailWords.Count(email.Text), 1, EmailWords.Max);
        Assert.Single(Regex.Matches(email.Text, "https://"));
        Assert.DoesNotContain('\u2014', email.Subject + email.Text + email.Html);
        Assert.Empty(Tells.Find(email.Subject + "\n" + email.Text));
    }

    [Theory]
    [InlineData("A-v2", "A-v4")]
    [InlineData("A-v3", "A-v5")]
    [InlineData("P-v1", "P-v3")]
    [InlineData("P-v2", "P-v4")]
    public void A_new_version_keeps_its_parent_s_first_line_and_ask(string parent, string child)
    {
        string[] old = Paragraphs(parent), now = Paragraphs(child);
        Assert.Equal(old[0], now[0]);
        Assert.Equal(old[1], now[1]);
        Assert.Equal(FitLine.Slot, now[2]);
        Assert.Equal(FitLine.CheckLine, now[3]);
        Assert.Equal(old[^2], now[^2]);
        Assert.Equal("Steve", now[^1]);
    }

    [Theory]
    [InlineData("Kubernetes", "Azure", "not a resume term")]
    [InlineData(".NET", "Rust", "not a resume term")]
    [InlineData(".NET", "SQL Server", "not in the posting")]
    [InlineData(".NET", "Azure cloud architecture leadership", "over three words")]
    [InlineData(".NET", ".net", "the same phrase twice")]
    [InlineData(".NET", "C# 12", "a digit")]
    [InlineData("", "Azure", "blank")]
    [InlineData(".NET", null, "blank")]
    public void A_phrase_the_guards_refuse_renders_the_fallback(string? one, string? two, string why)
    {
        var (verdict, email, _) = Check(Lead("A-v4", b => { b.AskFor1 = one; b.AskFor2 = two; }));

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.False(email!.FullFit);
        Assert.Contains("\n\nAt Storee, I cut release cycle time 50%.\n\n", email.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("asking for", email.Text, StringComparison.Ordinal);
        Assert.Contains(why, FitLine.Build(one, two, ProofKey.Platform, Posting).Why, StringComparison.Ordinal);
    }

    [Fact]
    public void No_stored_posting_text_renders_the_fallback()
    {
        var (_, email, _) = Check(Lead("A-v4"), posting: null);

        Assert.False(email!.FullFit);
        Assert.Contains("At Storee, I cut release cycle time 50%.", email.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ProofKey.Platform, "at Storee, cutting release cycle time 50%", "At Storee, I cut release cycle time 50%.")]
    [InlineData(ProofKey.Reliability, "at Conway, shipping 200+ releases", "At Conway, I shipped 200+ releases.")]
    [InlineData(ProofKey.Leadership, "at Storee, leading a four-person team", "At Storee, I led a four-person team.")]
    [InlineData(ProofKey.Ai, "at Storee as Lead Software Engineer", "I was Lead Software Engineer at Storee.")]
    [InlineData(null, "at Storee as Lead Software Engineer", "I was Lead Software Engineer at Storee.")]
    [InlineData("unknown", "at Storee as Lead Software Engineer", "I was Lead Software Engineer at Storee.")]
    public void Each_proof_key_has_its_clause_and_its_fallback(string? key, string clause, string fallback)
    {
        Assert.Equal($"You're asking for .NET and Azure, and I did both {clause}.", FitLine.Build(".NET", "Azure", key, Posting).Line);
        Assert.Equal(fallback, FitLine.Build(null, null, key, Posting).Line);
    }

    [Theory]
    [InlineData("React", "Azure")]
    [InlineData(".NET", "team lead")]
    [InlineData("leadership", "Azure")]
    public void React_or_a_leadership_term_never_takes_the_Conway_clause(string one, string two)
    {
        string posting = Posting + " leadership";
        Assert.EndsWith("at Storee, cutting release cycle time 50%.", FitLine.Build(one, two, ProofKey.Reliability, posting).Line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(".NET on Azure", true)]
    [InlineData("C#", true)]
    [InlineData("SQL Server", true)]
    [InlineData("CI/CD", true)]
    [InlineData("technical lead", true)]
    [InlineData("the cloud", true)]
    [InlineData("SQL", false)]
    [InlineData("team", false)]
    [InlineData("Go", false)]
    [InlineData("12 years", false)]
    public void Every_word_of_a_phrase_is_a_resume_lock_term_or_a_joining_word(string phrase, bool kept)
    {
        Assert.Equal(kept, FitLine.Terms(phrase));
    }

    [Fact]
    public void A_phrase_is_read_in_the_posting_s_text_without_its_markup_or_case()
    {
        Assert.Null(FitLine.Problem("team lead", Posting));
        Assert.Null(FitLine.Problem("REACT", Posting));
        Assert.Equal("not in the posting", FitLine.Problem("TypeScript", Posting));
    }

    [Fact]
    public void A_full_line_over_sixty_words_in_a_fit_line_template_now_renders_full()
    {
        // A v5 named the title twice and this title took the full line past sixty words; from 12/21 the fit line runs to seventy-five (ProofLineTests).
        var lead = Lead("A-v5", b => b.RoleTitle = "Senior Staff Software Engineer Platform");
        var (verdict, email, _) = Check(lead);

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.True(email!.FullFit);
        Assert.InRange(EmailWords.Count(email.Text!), EmailWords.Max + 1, EmailWords.FitMax);
    }

    [Fact]
    public void A_fallback_still_over_seventy_five_words_is_held_and_counted()
    {
        var lead = Lead("A-v5", b => b.RoleTitle = "Senior Staff Principal Software Engineer Lead Platform Reliability Data Systems Cloud Infrastructure and Developer Experience");
        var (verdict, email, block) = Check(lead);

        Assert.False(verdict.Allowed);
        Assert.StartsWith("over seventy-five words", verdict.Reason, StringComparison.Ordinal);
        Assert.Null(email);
        Assert.False(block);
    }

    [Fact]
    public void The_Day_7_bump_keeps_the_new_versions()
    {
        Assert.All(new[] { "A-v6", "A-v7", "P-v5", "P-v6", "A-v4", "A-v5", "P-v3", "P-v4", "A-v2", "A-v3", "P-v1", "P-v2" }, id => Assert.Contains(id, DaySeven.RoleTemplates));
    }

    [Fact]
    public void B_stays_v2_and_the_old_versions_stay_readable()
    {
        Assert.Equal("v6", CampaignTemplate.CurrentFor('A'));
        Assert.Equal("v2", CampaignTemplate.CurrentFor('B'));
        Assert.Equal("v7", CampaignTemplate.LeaderVersion);
        foreach (string old in new[] { "A-v2", "A-v3", "A-v4", "A-v5", "P-v1", "P-v2", "P-v3", "P-v4", "B-v2" })
        {
            Assert.Single(CampaignTemplate.All, t => t.Id + "-" + t.Version == old);
        }
    }

    [Fact]
    public async Task The_pass_line_counts_full_lines_and_fallbacks_per_template()
    {
        var full = Lead("A-v4");
        var fallback = Lead("A-v4", b => { b.AskFor1 = null; b.CompanyName = "Contoso"; b.Company = b.Company with { Key = "contoso.com", Names = ["Contoso"] }; b.ContactEmail = "pat@contoso.com"; b.EmailSource = "https://contoso.com/team"; });
        string root = Path.Combine(Path.GetTempPath(), "fitline-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, MergePaths.Master), "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        var db = new CampaignSendTests.MemoryCampaign([full, fallback]);
        var send = new CampaignSend(db, db, new CampaignSendTests.CountingSender(), new FolderMergeStore(root), new FixedTime(Eight))
        {
            Spacing = TimeSpan.Zero,
            Postings = new Texts(new Dictionary<string, string> { [full.PostingUrl!] = Posting }),
        };

        var result = await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);

        Assert.Contains("fit: A-v6 1 full 1 fallback", result.Line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("A-v5")]
    [InlineData("P-v4")]
    public void A_domain_search_row_takes_the_phrases_its_company_s_other_lead_carries_for_the_same_posting(string version)
    {
        var sibling = Lead(version, b => b.ContactEmail = null);
        var row = DomainSearchRow(version);

        var (verdict, email, _) = Check(CampaignCheck.Borrow(row, [sibling, row], Posting));

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.True(email!.FullFit);
        Assert.Contains("You're asking for .NET and Azure, and I did both", email.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_pass_counts_a_borrowed_pair_as_a_full_line()
    {
        // The leaders lane's row read the posting and has no address yet; the domain search's row found the address.
        var sibling = Lead("A-v5", b => b.ContactEmail = null);
        var row = DomainSearchRow("A-v5");
        string root = Path.Combine(Path.GetTempPath(), "fitline-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, MergePaths.Master), "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        var db = new CampaignSendTests.MemoryCampaign([sibling, row]);
        var send = new CampaignSend(db, db, new CampaignSendTests.CountingSender(), new FolderMergeStore(root), new FixedTime(Eight))
        {
            Spacing = TimeSpan.Zero,
            Postings = new Texts(new Dictionary<string, string> { [row.PostingUrl!] = Posting }),
        };

        var result = await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);

        Assert.Contains("fit: A-v7 1 full 0 fallback", result.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void A_row_with_stored_posting_text_and_no_phrases_gets_none_invented()
    {
        var row = DomainSearchRow("A-v5");

        var borrowed = CampaignCheck.Borrow(row, [row], Posting);
        var (_, email, _) = Check(borrowed);

        Assert.Same(row, borrowed);
        Assert.False(email!.FullFit);
        Assert.Contains(FitLine.Fallbacks[ProofKey.Platform], email.Text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("technical leadership", "React", null, null)]
    [InlineData(".NET", "Kubernetes", null, null)]
    [InlineData(".NET", "Azure", "https://boards.example.com/acme/2", null)]
    [InlineData(".NET", "Azure", null, "other.example.com")]
    public void A_pair_that_fails_or_belongs_to_another_posting_or_company_is_not_borrowed(string one, string two, string? url, string? key)
    {
        var sibling = Lead("A-v5", b =>
        {
            b.ContactEmail = null;
            b.AskFor1 = one;
            b.AskFor2 = two;
            b.PostingUrl = url ?? b.PostingUrl;
            b.Company = b.Company with { Key = key ?? b.Company.Key };
        });
        var row = DomainSearchRow("A-v5");

        var (_, email, _) = Check(CampaignCheck.Borrow(row, [sibling, row], Posting + "<p>Kubernetes and technical leadership.</p>"));

        Assert.False(email!.FullFit);
    }

    [Fact]
    public void A_row_that_carries_its_own_pair_keeps_it()
    {
        var sibling = Lead("A-v5", b => b.ContactEmail = null);
        var row = DomainSearchRow("A-v5", b => { b.AskFor1 = "technical leadership"; b.AskFor2 = "React"; });

        Assert.Same(row, CampaignCheck.Borrow(row, [sibling, row], Posting));
    }

    [Fact]
    public void The_newest_sibling_s_passing_pair_is_the_one_borrowed()
    {
        var older = Lead("A-v5", b => { b.ContactEmail = null; b.AskFor1 = "React"; b.AskFor2 = "Azure"; b.CreatedAt = Eight.AddDays(-5); });
        var newer = Lead("A-v5", b => { b.ContactEmail = null; b.CreatedAt = Eight.AddDays(-3); });
        var row = DomainSearchRow("A-v5");

        var borrowed = CampaignCheck.Borrow(row, [older, newer, row], Posting);

        Assert.Equal((".NET", "Azure"), (borrowed.AskFor1, borrowed.AskFor2));
    }

    // A row the domain search wrote (LeaderSearch): the same company and posting as Lead's, a found leader's address, no phrases.
    private static LeadRecord DomainSearchRow(string version, Action<LeadRecordBuilder>? edit = null) => Lead(version, b =>
    {
        b.AskFor1 = null;
        b.AskFor2 = null;
        b.FirstName = "Sam";
        b.ContactName = "Sam Ortiz";
        b.ContactEmail = "sam@acmedental.com";
        b.EmailSource = "https://acmedental.com/about";
        b.CreatedBy = version.StartsWith('P') ? PostedFeed.RunFor(LeaderSearch.Lane, emailFirst: true) : TrackAFeed.RunFor(LeaderSearch.Lane);
        edit?.Invoke(b);
    });

    private static string[] Paragraphs(string version)
    {
        var template = CampaignTemplate.All.Single(t => t.Id + "-" + t.Version == version);
        string text = template.Text.Replace("\r\n", "\n", StringComparison.Ordinal);
        return text[(text.IndexOf('\n', StringComparison.Ordinal) + 1)..].Trim('\n').Split("\n\n");
    }

    internal static string Fixture(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "functions", "jobhunt.Tests", "Fixtures", "campaign", name);
            if (File.Exists(path))
            {
                return File.ReadAllText(path).Replace("\r\n", "\n", StringComparison.Ordinal);
            }
        }
        throw new InvalidOperationException("Fixtures/campaign/" + name + " not found");
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    /// <summary>The posting texts by URL, as SqlPostingTexts answers them.</summary>
    internal sealed class Texts(IReadOnlyDictionary<string, string> texts, IReadOnlyDictionary<string, string>? stances = null) : IPostingTexts
    {
        /// <summary>Every link asked for a stance, in order.</summary>
        public List<string> StancesAsked { get; } = [];

        public Task<IReadOnlyDictionary<string, string>> TextsAsync(IReadOnlyCollection<string> urls, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<string, string>>(texts.Where(t => urls.Contains(t.Key)).ToDictionary(t => t.Key, t => t.Value));

        public Task<IReadOnlyDictionary<string, string>> StancesAsync(IReadOnlyCollection<string> urls, CancellationToken ct)
        {
            StancesAsked.AddRange(urls);
            return Task.FromResult<IReadOnlyDictionary<string, string>>((stances ?? new Dictionary<string, string>()).Where(t => urls.Contains(t.Key)).ToDictionary(t => t.Key, t => t.Value));
        }
    }
}
