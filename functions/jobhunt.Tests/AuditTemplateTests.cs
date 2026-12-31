using System.Security.Cryptography;
using System.Text;
using JobHunt.Domain.Features.Campaign;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// Template C v1, the audit and contract-to-hire first touch (ADR-118, the addendum "Template C splits B v2's leads"): the text
/// Steve approved word for word, sent to exactly the leads B v2 reaches, split by the company key's stable hash (even C v1,
/// odd B v2) so the two can be compared, under the seventy-five-word cap, with the version on the sent record and a count on
/// the pass line. The split never changes who is eligible or how many go. Every person, company and address is made up.
/// </summary>
public sealed class AuditTemplateTests
{
    // 8:00 CDT on Saturday 24 October 2026, the send tests' hour.
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);

    /// <summary>The text of J:\mentor\email-templates\TEMPLATE-C-audit-v1.md, approved by Steve 12/20 19:00 CST.</summary>
    private const string Approved = """
        Subject: Azure and .NET architecture review at {Company}

        {FirstName},

        Good morning! I saw that {Company} {WhatTheyDo}. I offer a fixed two-week Azure and .NET architecture audit with a written report, and I am open to contract work that can turn into a full-time role.

        My own platform runs one codebase over Azure SQL and Cosmos DB: {SiteLink}

        Who on your team owns your Azure architecture?

        Steve

        """;

    private const string Body = "Pat,\n\nGood morning! I saw that Initech builds practice management software for dental offices. I offer a fixed two-week Azure "
        + "and .NET architecture audit with a written report, and I am open to contract work that can turn into a full-time role.\n\n"
        + "My own platform runs one codebase over Azure SQL and Cosmos DB: https://theyard.stevenstout.biz/?r=abc123\n\n"
        + "Who on your team owns your Azure architecture?\n\nSteve\n";

    // Company keys whose SHA-256 first byte is even (C v1) and odd (B v2).
    private static readonly string[] Even = ["initech.com", "umbrella.com", "contoso.com"];
    private static readonly string[] Odd = ["acmedental.com", "anduril.com", "globex.com"];

    [Fact]
    public void C_v1_is_the_approved_text_byte_for_byte()
    {
        CampaignTemplate c = CampaignTemplate.Audit;
        Assert.Equal(("C", "v1"), (c.Id, c.Version));
        Assert.Equal(Approved.Replace("\r\n", "\n", StringComparison.Ordinal), c.Text.Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    [Fact]
    public void C_v1_renders_byte_for_byte_with_the_variables_filled()
    {
        LeadRecord lead = CampaignSendTests.Lead(company: "Initech", key: "initech.com");
        var email = TemplateRender.Render(CampaignTemplate.For(lead), TemplateRender.Values(lead, Eight), TemplateRender.OptionalFor(lead));

        Assert.Equal("Azure and .NET architecture review at Initech", email.Subject);
        Assert.Equal(Body, email.Text);
        Assert.Equal("<div dir=\"ltr\">\n" + string.Concat(Body.TrimEnd('\n').Split('\n').Select(l => "<div>" + (l.Length == 0 ? "<br>" : l) + "</div>\n")) + "</div>\n", email.Html);
    }

    [Fact]
    public void The_split_is_the_company_key_s_stable_hash_even_C_odd_B_v2()
    {
        foreach (string key in Even)
        {
            Assert.Equal(0, SHA256.HashData(Encoding.UTF8.GetBytes(key))[0] % 2);
            Assert.True(AuditSplit.IsAudit(key), key);
            Assert.True(AuditSplit.IsAudit(key.ToUpperInvariant() + " "), key);
            LeadRecord lead = CampaignSendTests.Lead(company: "Even", key: key);
            Assert.Equal(("C", "v1"), (CampaignTemplate.For(lead).Id, CampaignTemplate.For(lead).Version));
        }
        foreach (string key in Odd)
        {
            Assert.False(AuditSplit.IsAudit(key), key);
            LeadRecord lead = CampaignSendTests.Lead(company: "Odd", key: key);
            Assert.Equal(("B", "v2"), (CampaignTemplate.For(lead).Id, CampaignTemplate.For(lead).Version));
        }
    }

    [Fact]
    public void Only_B_v2_s_leads_split_a_no_role_lead_keeps_N_and_a_Track_A_lead_keeps_A()
    {
        LeadRecord noRole = CampaignSendTests.Lead(company: "Initech", key: "initech.com");
        Assert.Equal(("N", "v1"), (CampaignTemplate.For(noRole, true).Id, CampaignTemplate.For(noRole, true).Version));
        LeadRecord applied = CampaignSendTests.Lead('A', "Initech", "initech.com");
        Assert.Equal("A", CampaignTemplate.For(applied).Id);
        Assert.Equal("B", CampaignTemplate.For('B').Id);
    }

    [Fact]
    public async Task The_split_never_changes_who_is_eligible_or_how_many_go_and_each_record_carries_its_version()
    {
        var leads = Even.Concat(Odd).Select((key, i) => CampaignSendTests.Lead(company: $"Company {i}", key: key)).ToList();
        var db = new CampaignSendTests.MemoryCampaign(leads);
        CampaignPassResult result = await Pass(db);

        Assert.Equal(leads.Count, result.Eligible);
        Assert.Equal(leads.Count, result.Written);
        Assert.Equal(Even.Length, db.Emails.Count(e => e.TemplateId + "-" + e.TemplateVersion == "C-v1"));
        Assert.Equal(Odd.Length, db.Emails.Count(e => e.TemplateId + "-" + e.TemplateVersion == "B-v2"));
        Assert.All(db.Emails.Where(e => e.TemplateId == "C"), e => Assert.StartsWith("Azure and .NET architecture review at ", e.Subject, StringComparison.Ordinal));
        Assert.Contains(" | audit: 3 C sent, 3 B v2 sent", result.Line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_pass_with_no_cold_lead_still_says_its_audit_count()
    {
        var db = new CampaignSendTests.MemoryCampaign([CampaignSendTests.Lead('A', "Initech", "initech.com")]);
        CampaignPassResult result = await Pass(db);
        Assert.Contains(" | audit: 0 C sent, 0 B v2 sent", result.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void C_runs_about_sixty_one_words_under_the_seventy_five_word_cap_and_B_v2_keeps_its_own()
    {
        Assert.Equal(EmailWords.FitMax, EmailWords.MaxFor(CampaignTemplate.Audit));
        Assert.Equal(EmailWords.Max, EmailWords.MaxFor(CampaignTemplate.For('B')));
        int words = EmailWords.Count(Body);
        Assert.InRange(words, EmailWords.Max + 1, EmailWords.FitMax);
    }

    [Fact]
    public async Task A_C_email_past_seventy_five_words_goes_as_B_v2_so_it_still_goes()
    {
        // An eight-word name and a fourteen-word clause: C would run to 77, past its cap.
        const string name = "Initech Dental Practice Software Group of North America";
        const string clause = "builds practice management billing and patient messaging software for dental offices and clinics";
        LeadRecord lead = CampaignSendTests.Lead(company: name, key: "initech.com", edit: b => b.WhatTheyDo = clause);
        var c = TemplateRender.Render(CampaignTemplate.Audit, TemplateRender.Values(lead, Eight), TemplateRender.OptionalFor(lead));
        Assert.Equal(77, EmailWords.Count(c.Text!));

        var db = new CampaignSendTests.MemoryCampaign([lead]);
        CampaignPassResult result = await Pass(db);
        Assert.Equal(1, result.Written);
        Assert.Equal(("B", "v2"), (db.Emails.Single().TemplateId, db.Emails.Single().TemplateVersion));
        Assert.StartsWith("Remote .NET architecture and technical leadership at ", db.Emails.Single().Subject, StringComparison.Ordinal);
        Assert.Contains(" | audit: 0 C sent, 1 B v2 sent", result.Line, StringComparison.Ordinal);
    }

    [Fact]
    public void No_banned_word_is_in_C()
    {
        // Built from parts so a search of this file for the banned words finds nothing either.
        string[] banned = ["con" + "currency", "serial" + "ization", "bid " + "handling", "ADR " + "110", "ADR " + "027", "ADR-" + "110", "ADR-" + "027", "Con" + "way", "Sto" + "ree", "client", "$", "per hour", "/hr", "engagements", "audited"];
        string text = CampaignTemplate.Audit.Text;
        Assert.All(banned, word => Assert.DoesNotContain(word, text, StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain('\u2014', text);
        Assert.Empty(Tells.Find(Body));
    }

    [Fact]
    public void Every_older_version_is_held_byte_for_byte_and_C_v1_is_the_only_new_one()
    {
        // The SHA-256 (first 16 hex) of each template's text as it stood on main at 1.0.5.382, before C v1.
        var pinned = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["A-v1"] = "8c1a4f0269c2ff44", ["A-v2"] = "01f115378cdd4aa7", ["A-v3"] = "c8dbe96fc2de166b", ["A-v4"] = "073c3948a06745a3",
            ["A-v5"] = "df46abe7b4844c74", ["A-v6"] = "66ea750274d40e88", ["A-v7"] = "5d6ebd52af9f0168", ["B-v1"] = "03380dd1fb3554d0",
            ["B-v2"] = "1f28694e9427a6ed", ["F-v1"] = "1205b94d3071ffed", ["N-v1"] = "8e5a2859f353679c", ["P-v1"] = "e3db896c9e6c643d",
            ["P-v2"] = "f9898017624216fc", ["P-v3"] = "29b660fec301822b", ["P-v4"] = "adc84e30068044de", ["P-v5"] = "4a53b9475f9b2264",
            ["P-v6"] = "578bdf52bdd3aa0c",
        };
        var now = CampaignTemplate.All.ToDictionary(t => t.Id + "-" + t.Version, t => Sha(t.Text), StringComparer.Ordinal);
        Assert.All(pinned, p => Assert.Equal(p.Value, now.GetValueOrDefault(p.Key)));
        // C v1, and the four not-remote siblings of the role templates (RemoteWordsTests holds their words).
        Assert.Equal(["A-v8", "A-v9", "C-v1", "P-v7", "P-v8"], now.Keys.Except(pinned.Keys).Order(StringComparer.Ordinal));
    }

    private static string Sha(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.Replace("\r\n", "\n", StringComparison.Ordinal))))[..16];

    private static async Task<CampaignPassResult> Pass(CampaignSendTests.MemoryCampaign db)
    {
        string root = Path.Combine(Path.GetTempPath(), "audit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "nightly"));
        File.WriteAllText(Path.Combine(root, MergePaths.Master), "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        var send = new CampaignSend(db, db, new CampaignSendTests.CountingSender(), new FolderMergeStore(root), new FixedTime(Eight)) { Spacing = TimeSpan.Zero };
        return await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
