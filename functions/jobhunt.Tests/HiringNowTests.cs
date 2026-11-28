using JobHunt.Domain.Features.Campaign;
using JobHunt.Domain.Features.Jobs;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// A company hiring now goes to the front within its rank: the hiring-signal file read once a pass, its names folded to
/// the key a lead's company names are matched by, and Strength 2 more for a lead at one of them. The file is the share's
/// nightly/hiring-signal.tsv as it stood on the morning of 28 November; every lead, person and address is made up, and
/// the pass runs on memory stores and a temporary folder.
/// </summary>
public sealed class HiringNowTests
{
    /// <summary>nightly/hiring-signal.tsv as the share held it on 28 November.</summary>
    private const string Signal = "NICE\t10\nAnduril Industries\t6\nConnectWise\t5\nInovalon\t4\nKaseya\t4\nNortal\t4\nStone - Linkedin\t4\nAffirm\t3\nEncora\t3\n";

    private static readonly DateOnly Today = new(2026, 10, 24);

    // 8:00 CDT on Saturday 24 October 2026, the send tests' hour.
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);

    [Fact]
    public void A_name_folds_to_its_key_without_case_punctuation_or_a_trailing_company_word()
    {
        Assert.Equal("anduril", HiringNow.Fold("Anduril Industries"));
        Assert.Equal(HiringNow.Fold("Anduril"), HiringNow.Fold("Anduril Industries"));
        Assert.Equal("acme", HiringNow.Fold("Acme Holdings, Inc."));
        Assert.Equal("stone linkedin", HiringNow.Fold("Stone - Linkedin"));
        Assert.Equal("group", HiringNow.Fold("Group"));
        Assert.NotEqual(HiringNow.Fold("NICE"), HiringNow.Fold("Nice Healthcare"));

        var hiring = HiringNow.Companies(Signal);
        Assert.Equal(9, hiring.Count);
        Assert.True(HiringNow.Has(hiring, ["Anduril"]));
        Assert.True(HiringNow.Has(hiring, ["Palmer Labs", "connectwise"]));
        Assert.False(HiringNow.Has(hiring, ["Nice Healthcare"]));
        Assert.False(HiringNow.Has(hiring, ["Stone"]));
        Assert.Empty(HiringNow.Companies(null));
        Assert.Empty(HiringNow.Companies(string.Empty));
        Assert.False(HiringNow.Has(HiringNow.Companies(string.Empty), ["Anduril"]));
        Assert.Equal(HiringSignal.TsvPath, HiringNow.TsvPath);
    }

    [Fact]
    public void A_company_hiring_now_scores_exactly_two_more_and_the_formula_is_version_three()
    {
        var inputs = new StrengthInputs(RemoteStance.Remote, 2, false, null, 0, Today.AddDays(-9), null);
        Assert.Equal(Strength.Score(inputs, Today) + 2, Strength.Score(inputs, Today, hiringNow: true));
        Assert.Equal(Strength.Score(inputs, Today, 1) + 2, Strength.Score(inputs, Today, 1, true));
        Assert.Equal("3", Strength.Version);
    }

    [Fact]
    public async Task Two_leads_of_one_LinkedIn_rank_send_the_company_hiring_now_first_and_no_file_changes_nothing()
    {
        LeadRecord older = CampaignSendTests.Lead(company: "Acme Dental", key: "acmedental.com", edit: b => b.CreatedAt = Eight.AddDays(-5));
        LeadRecord hiring = CampaignSendTests.Lead(company: "Anduril", key: "anduril.com", edit: b => b.CreatedAt = Eight.AddDays(-1));

        var withFile = await Pass(new CampaignSendTests.MemoryCampaign([older, hiring]), Signal);
        Assert.Equal(["Anduril", "Acme Dental"], withFile.Emails.Select(e => e.Lead.CompanyName));

        var without = await Pass(new CampaignSendTests.MemoryCampaign([older, hiring]), null);
        Assert.Equal(["Acme Dental", "Anduril"], without.Emails.Select(e => e.Lead.CompanyName));

        var stone = CampaignSendTests.Lead(company: "Stone", key: "stone.com", edit: b => b.CreatedAt = Eight.AddDays(-1));
        var notStone = await Pass(new CampaignSendTests.MemoryCampaign([older, stone]), Signal);
        Assert.Equal(["Acme Dental", "Stone"], notStone.Emails.Select(e => e.Lead.CompanyName));
    }

    private static async Task<CampaignPassResult> Pass(CampaignSendTests.MemoryCampaign db, string? signal)
    {
        string root = Path.Combine(Path.GetTempPath(), "hiring-now-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "nightly"));
        File.WriteAllText(Path.Combine(root, MergePaths.Master), "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        if (signal is not null)
        {
            File.WriteAllText(Path.Combine(root, HiringNow.TsvPath), signal);
        }
        var send = new CampaignSend(db, db, new CampaignSendTests.CountingSender(), new FolderMergeStore(root), new FixedTime(Eight)) { Spacing = TimeSpan.Zero };
        return await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
