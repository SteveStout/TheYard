using JobHunt.Domain.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The no-role first touch (Template N v1), behind NOROLE_EMAIL and OFF until Steve says yes:
/// with the switch on, a Track B lead's first email at a company on the morning's hiring-signal file names their hiring
/// in N v1's words instead of B v2's, which needs no WhatTheyDo; with it off, or at a company not hiring now, nothing
/// changes. Every other gate (the 30 days, a live thread, a shared box, the source) runs before it, and a lead whose
/// first email named no role still gets no follow-up. Every lead, person and address is made up; memory stores only.
/// </summary>
public sealed class NoRoleEmailTests
{
    private const string Signal = "Anduril Industries\t6\nConnectWise\t5\n";

    private const string Body = "Pat,\n\nI saw Anduril is growing the engineering team. I build with AI and gate it so quality never slides. You can check my work in two minutes:\n"
        + "https://theyard.stevenstout.biz/?r=abc123\n\nI lead remote .NET and Azure teams, and I am looking for my next Staff or Lead seat.\n\n"
        + "Is it a bad idea to keep me in mind for your team?\n\nSteve\n";

    // 8:00 CDT on Saturday 24 October 2026, the send tests' hour.
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);

    [Fact]
    public void N_v1_is_the_planned_text_byte_for_byte_under_B_v2_s_approved_subject()
    {
        CampaignTemplate n = CampaignTemplate.NoRole;
        Assert.Equal(("N", "v1"), (n.Id, n.Version));
        Assert.StartsWith("Subject: Remote .NET architecture and technical leadership at {Company}\n\n{FirstName},\n\n", n.Text.Replace("\r\n", "\n", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.DoesNotContain("{WhatTheyDo}", n.Text, StringComparison.Ordinal);
        Assert.True(EmailWords.Count(Body) <= EmailWords.Max);
    }

    [Fact]
    public async Task On_a_Track_B_lead_at_a_company_hiring_now_with_no_WhatTheyDo_goes_with_N_v1()
    {
        LeadRecord lead = CampaignSendTests.Lead(company: "Anduril", key: "anduril.com", edit: b => b.WhatTheyDo = string.Empty);
        var db = new CampaignSendTests.MemoryCampaign([lead]);
        CampaignPassResult result = await Pass(db, Signal, on: true);

        var email = Assert.Single(result.Emails).Email;
        Assert.Equal(Body, email.Text);
        Assert.Equal("Remote .NET architecture and technical leadership at Anduril", email.Subject);
        var logged = Assert.Single(db.Emails);
        Assert.Equal(("N", "v1"), (logged.TemplateId, logged.TemplateVersion));
    }

    [Fact]
    public async Task Off_absent_or_not_on_nothing_changes()
    {
        LeadRecord bare = CampaignSendTests.Lead(company: "Anduril", key: "anduril.com", edit: b => b.WhatTheyDo = string.Empty);
        CampaignPassResult held = await Pass(new CampaignSendTests.MemoryCampaign([bare]), Signal, on: false);
        Assert.Empty(held.Emails);
        Assert.Equal(1, held.Held[LeaderSearch.NoWhatTheyDo.Split(':')[0]]);

        LeadRecord lead = CampaignSendTests.Lead(company: "Anduril", key: "anduril.com");
        var db = new CampaignSendTests.MemoryCampaign([lead]);
        await Pass(db, Signal, on: false);
        Assert.Equal(("B", "v2"), (db.Emails.Single().TemplateId, db.Emails.Single().TemplateVersion));
        Assert.False(CampaignSend.NoRoleSwitch(null));
        Assert.False(CampaignSend.NoRoleSwitch("shadow"));
        Assert.False(CampaignSend.NoRoleSwitch("yes"));
        Assert.True(CampaignSend.NoRoleSwitch("on"));
        Assert.True(CampaignSend.NoRoleSwitch(" ON "));
    }

    [Theory]
    [InlineData(null, "", false)]
    [InlineData(null, "NOROLE_EMAIL: on", true)]
    [InlineData("", "- `NOROLE_EMAIL: on`", true)]
    [InlineData(null, "NOROLE_EMAIL: off", false)]
    [InlineData(null, "NOROLE_EMAIL: shadow", false)]
    [InlineData("off", "NOROLE_EMAIL: on", false)]
    [InlineData("on", "", true)]
    [InlineData(null, "| NOROLE_EMAIL | unset (reads off) | yes |\n- NOROLE_EMAIL (C1): a sentence about it\nNOROLE_EMAIL: on", true)]
    [InlineData(null, "- NOROLE_EMAIL (C1): a sentence about it, on his yes", false)]
    public void NOROLE_EMAIL_reads_the_app_setting_first_then_the_share_line_and_absent_in_both_is_off(string? setting, string share, bool on)
    {
        Assert.Equal(on, CampaignSend.NoRoleSwitch(setting, "# SWITCHES\n\n## Share switches\n\n" + share + "\nFOLLOWUP7: on\n"));
    }

    [Fact]
    public void The_share_read_is_the_same_reader_FOLLOWUP7_uses()
    {
        const string text = "FOLLOWUP7: shadow\nNOROLE_EMAIL: on\nWHATTHEYDO_FILL=off\n";
        Assert.Equal(WeekMode.Shadow, WeekFiles.Mode(text));
        Assert.Equal("on", ShareSwitch.Value(text, "NOROLE_EMAIL"));
        Assert.Equal("off", ShareSwitch.Value(text, "WHATTHEYDO_FILL"));
        Assert.Null(ShareSwitch.Value(text, "NOROLE"));
        Assert.Equal(WeekFiles.Switches, ShareSwitch.File);
    }

    [Fact]
    public async Task On_a_company_not_hiring_now_or_a_Track_A_lead_keeps_its_own_template()
    {
        LeadRecord cold = CampaignSendTests.Lead(company: "Acme Dental", key: "acmedental.com");
        var db = new CampaignSendTests.MemoryCampaign([cold]);
        await Pass(db, Signal, on: true);
        Assert.Equal("B", db.Emails.Single().TemplateId);

        LeadRecord applied = CampaignSendTests.Lead(track: 'A', company: "ConnectWise", key: "connectwise.com");
        var dbA = new CampaignSendTests.MemoryCampaign([applied]);
        await Pass(dbA, Signal, on: true);
        Assert.Equal("A", dbA.Emails.Single().TemplateId);
    }

    [Fact]
    public async Task On_a_shared_box_still_waits_and_an_emailed_lead_gets_no_follow_up()
    {
        LeadRecord box = CampaignSendTests.Lead(company: "Anduril", key: "anduril.com", edit: b => { b.ContactEmail = "info@anduril.com"; b.WhatTheyDo = string.Empty; });
        CampaignPassResult result = await Pass(new CampaignSendTests.MemoryCampaign([box]), Signal, on: true);
        Assert.Empty(result.Emails);

        LeadRecord emailed = CampaignSendTests.Lead(company: "Anduril", key: "anduril.com", edit: b => { b.Touches = 1; b.WhatTheyDo = string.Empty; });
        Assert.False(CampaignSend.NoRoleFirstTouch(emailed, true, HiringNow.Companies(Signal)));
        Assert.True(CampaignSend.NoRoleFirstTouch(CampaignSendTests.Lead(company: "Anduril", key: "anduril.com"), true, HiringNow.Companies(Signal)));
        Assert.False(CampaignSend.NoRoleFirstTouch(CampaignSendTests.Lead(company: "Anduril", key: "anduril.com"), false, HiringNow.Companies(Signal)));
    }

    [Fact]
    public async Task A_cold_lead_whose_person_faces_customers_is_held_and_a_Track_A_poster_is_not()
    {
        LeadRecord partners = CampaignSendTests.Lead(company: "Acme Dental", key: "acmedental.com", edit: b => b.ContactTitle = "Vice President, Platform Partners");
        var db = new CampaignSendTests.MemoryCampaign([partners]);
        CampaignPassResult held = await Pass(db, Signal, on: true);
        Assert.Empty(held.Emails);
        Assert.Equal(1, held.Held["not an engineering leader"]);
        Assert.Empty(db.Blocked);

        LeadRecord chief = CampaignSendTests.Lead(company: "Acme Dental", key: "acmedental.com", edit: b => { b.ContactTitle = "Chief Technology Officer"; b.CreatedBy = LeaderSearch.ColdRun; });
        CampaignPassResult chiefHeld = await Pass(new CampaignSendTests.MemoryCampaign([chief]), Signal, on: true);
        Assert.Empty(chiefHeld.Emails);
        Assert.Equal(1, chiefHeld.Held["chief at unknown size"]);
        // RULE 73 check 3 at 200 and up: VP, Head or Director of Engineering, or a Senior Engineering Manager; never a plain manager.
        LeadRecord manager = CampaignSendTests.Lead(company: "Acme Dental", key: "acmedental.com", edit: b => { b.ContactTitle = "Engineering Manager"; b.CreatedBy = LeaderSearch.ColdRun; });
        CampaignPassResult managerHeld = await Pass(new CampaignSendTests.MemoryCampaign([manager]), Signal, on: true);
        Assert.Empty(managerHeld.Emails);
        Assert.Equal(1, managerHeld.Held["manager at unknown size"]);
        LeadRecord senior = CampaignSendTests.Lead(company: "Acme Dental", key: "acmedental.com", edit: b => { b.ContactTitle = "Senior Engineering Manager"; b.CreatedBy = LeaderSearch.ColdRun; });
        var dbSenior = new CampaignSendTests.MemoryCampaign([senior]);
        await Pass(dbSenior, Signal, on: true);
        Assert.Single(dbSenior.Emails);
        LeadRecord modelChief = CampaignSendTests.Lead(company: "Acme Dental", key: "acmedental.com", edit: b => { b.ContactTitle = "Chief Technology Officer"; b.CreatedBy = "leads-2026-11-25-2250"; });
        var dbModel = new CampaignSendTests.MemoryCampaign([modelChief]);
        await Pass(dbModel, Signal, on: true);
        Assert.Single(dbModel.Emails);

        LeadRecord poster = CampaignSendTests.Lead(track: 'A', company: "ConnectWise", key: "connectwise.com", edit: b => b.ContactTitle = "Director of Solutions Engineering");
        var dbA = new CampaignSendTests.MemoryCampaign([poster]);
        await Pass(dbA, Signal, on: true);
        Assert.Equal("A", dbA.Emails.Single().TemplateId);
    }

    private static async Task<CampaignPassResult> Pass(CampaignSendTests.MemoryCampaign db, string? signal, bool on)
    {
        string root = Path.Combine(Path.GetTempPath(), "norole-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "nightly"));
        File.WriteAllText(Path.Combine(root, MergePaths.Master), "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        if (signal is not null)
        {
            File.WriteAllText(Path.Combine(root, HiringNow.TsvPath), signal);
        }
        var send = new CampaignSend(db, db, new CampaignSendTests.CountingSender(), new FolderMergeStore(root), new FixedTime(Eight)) { Spacing = TimeSpan.Zero, NoRoleEmail = on };
        return await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
