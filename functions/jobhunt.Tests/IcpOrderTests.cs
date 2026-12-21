using JobHunt.Application.Features.Campaign;
using JobHunt.Domain.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The company-fit score (ADR-118, the addendum "the fit line gets the room it needs, and the proof line follows the proof
/// key"): two points for an engineering leader the leaders lane named one level above the seat (RULE 73 check 2), one for a
/// company of 50 to 1,000 people on the research list, one for a remote company, one for a .NET posting seen in the last 14
/// days. It orders the day's eligible first touches inside their own group and nothing else: the cap, the eligible set and
/// the groups' order are what they were. Every person, company and address here is made up.
/// </summary>
public sealed class IcpOrderTests
{
    // 8:00 CDT on Saturday 24 October 2026, as CampaignSendTests reads it.
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);

    private static readonly DateOnly Today = new(2026, 10, 24);

    [Theory]
    [InlineData(false, 0, false, null, 0)]
    [InlineData(true, 0, false, null, 2)]
    [InlineData(false, 50, false, null, 1)]
    [InlineData(false, 1000, false, null, 1)]
    [InlineData(false, 49, false, null, 0)]
    [InlineData(false, 1001, false, null, 0)]
    [InlineData(false, 0, true, null, 1)]
    [InlineData(false, 0, false, 14, 1)]
    [InlineData(false, 0, false, 15, 0)]
    [InlineData(true, 300, true, 0, 5)]
    public void The_score_adds_its_four_signals(bool leaderAbove, int size, bool remote, int? dotNetDaysAgo, int score)
    {
        var inputs = new IcpInputs(leaderAbove, size, remote, dotNetDaysAgo is int days ? Today.AddDays(-days) : null);
        Assert.Equal(score, IcpScore.Score(inputs, Today));
    }

    [Fact]
    public void A_leader_the_leaders_lane_named_counts_and_a_poster_or_a_talent_title_does_not()
    {
        var leader = CampaignSendTests.Lead('A', edit: b => { b.CreatedBy = TrackAFeed.RunFor("leaders-20261024"); b.ContactTitle = "VP of Engineering"; });
        var talent = CampaignSendTests.Lead('A', edit: b => { b.CreatedBy = TrackAFeed.RunFor("leaders-20261024"); b.ContactTitle = "Head of Talent"; });
        var jobs = CampaignSendTests.Lead('A', edit: b => { b.CreatedBy = TrackAFeed.RunFor(null); b.ContactTitle = "VP of Engineering"; });
        var cold = CampaignSendTests.Lead('B', edit: b => b.ContactTitle = "VP of Engineering");
        var sizes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        Assert.True(IcpOrder.Inputs(leader, sizes).LeaderAbove);
        Assert.False(IcpOrder.Inputs(talent, sizes).LeaderAbove);
        Assert.False(IcpOrder.Inputs(jobs, sizes).LeaderAbove);
        Assert.False(IcpOrder.Inputs(cold, sizes).LeaderAbove);
    }

    [Fact]
    public void The_size_comes_from_the_research_list_by_domain_and_an_unknown_size_scores_nothing()
    {
        var sizes = IcpOrder.Sizes("Company\tDomain\tSize\tEvidenceUrl\tEvidenceDate\tWhy\nAcme\tACME.com\t300\thttps://acme.com/jobs\t2026-10-01\tC# on Azure\nBig\tbig.com\t\thttps://big.com/jobs\t2026-10-01\t.NET\n");

        Assert.Equal(300, IcpOrder.Inputs(CampaignSendTests.Lead('B', "Acme", "acme.com"), sizes).Size);
        Assert.Equal(0, IcpOrder.Inputs(CampaignSendTests.Lead('B', "Big", "big.com"), sizes).Size);
        Assert.Equal(0, IcpOrder.Inputs(CampaignSendTests.Lead('B', "Other", "other.com"), sizes).Size);
        Assert.Empty(IcpOrder.Sizes(null));
    }

    [Fact]
    public void The_score_orders_inside_a_group_and_never_moves_a_group()
    {
        var now = Eight;
        RankedLead Rank(long id, char track, int icp, DateOnly? first = null) =>
            new(id, 2, 5, now.AddDays(-1)) { Track = track, AppliedAt = track == 'A' ? now.AddHours(-id) : null, Icp = icp, FirstEmail = first };

        var sorted = SendOrder.Sort([Rank(1, 'B', 5), Rank(2, 'A', 0), Rank(3, 'B', 0), Rank(4, 'A', 3), Rank(5, 'B', 2), Rank(6, 'B', 9, Today.AddDays(-7)), Rank(7, 'B', 0, Today.AddDays(-9))]);

        // Track A first (the higher score first), the follow-ups by their first email as before, then Template B by the score.
        Assert.Equal([4L, 2L, 7L, 6L, 1L, 5L, 3L], sorted.Select(l => l.LeadId));
    }

    [Fact]
    public async Task The_score_changes_the_order_and_never_the_count_the_cap_or_who_is_eligible()
    {
        string root = Path.Combine(Path.GetTempPath(), "icp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "leaders"));
        File.WriteAllText(Path.Combine(root, MergePaths.Master), "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        // Twelve cold leads, eleven at companies of unknown size and the last one written at a company of 300 people.
        var leads = Enumerable.Range(1, 12).Select(i => CampaignSendTests.Lead('B', $"Company {i}", $"company{i}.com")).ToList();
        File.WriteAllText(Path.Combine(root, "leaders", "remote-dotnet-companies.tsv"),
            "Company\tDomain\tSize\tEvidenceUrl\tEvidenceDate\tWhy\nCompany 12\tcompany12.com\t300\thttps://company12.com/jobs\t2026-10-01\tC# on Azure\n");
        var db = new CampaignSendTests.MemoryCampaign(leads);
        var send = new CampaignSend(db, db, new CampaignSendTests.CountingSender(), new FolderMergeStore(root), new FixedTime(Eight)) { Spacing = TimeSpan.Zero };

        var result = await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);

        Assert.Equal(12, result.Eligible);
        Assert.Equal(CampaignRules.DailyCap, result.Written);
        Assert.Equal(CampaignRules.DailyCap, db.Emails.Count);
        Assert.Equal("Company 12", db.Emails[0].Company);
        Assert.Contains($"| icp: 12 scored, top {CampaignRules.DailyCap} sent", result.Line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Each_sent_first_touch_carries_its_template_version_and_proof_key()
    {
        string root = Path.Combine(Path.GetTempPath(), "icp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, MergePaths.Master), "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        var lead = CampaignSendTests.Lead('A', edit: b => { b.ProofKey = " Leadership "; b.CreatedBy = TrackAFeed.RunFor("leaders-20261024"); });
        var unknown = CampaignSendTests.Lead('B', "Contoso", "contoso.com", b => b.ProofKey = "speed");
        var db = new CampaignSendTests.MemoryCampaign([lead, unknown]);
        var send = new CampaignSend(db, db, new CampaignSendTests.CountingSender(), new FolderMergeStore(root), new FixedTime(Eight)) { Spacing = TimeSpan.Zero };

        await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);

        var a = db.Emails.Single(e => e.LeadId == lead.Id);
        Assert.Equal(("A", CampaignTemplate.LeaderVersion, ProofKey.Leadership), (a.TemplateId, a.TemplateVersion, a.ProofKey));
        Assert.Null(db.Emails.Single(e => e.LeadId == unknown.Id).ProofKey);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
