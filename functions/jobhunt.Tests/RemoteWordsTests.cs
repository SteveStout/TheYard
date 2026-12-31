using System.Text;
using JobHunt.Application.Features.Campaign;
using JobHunt.Domain.Features.Campaign;
using JobHunt.Domain.Shared.Postings;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// "Remote" only for a remote role (ADR-118, the addendum "Remote only for a remote role"; RULE 76 amendment B): the four
/// role templates the send renders (A v6, A v7, P v5, P v6) put "Remote" before the title. A role a reading says is fully
/// remote renders exactly the text it rendered before; any other role, and a role nothing read, gets the sibling version (A
/// v8, A v9, P v7, P v8): the same words with "Remote " gone from the subject and the first line, and Steve's one line, "I am
/// targeting fully remote roles.", on its own paragraph directly above the ask. The reading is the 6 AM list's order of trust:
/// the ARR: token, then the candidates file's Remote cell, then the posting's own stored field. People and companies are made up.
/// </summary>
public sealed class RemoteWordsTests
{
    // 8:00 CDT on Saturday 24 October 2026, as CampaignSendTests reads it.
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);

    private static readonly DateOnly Today = new(2026, 10, 24);

    private const string Line = "I am targeting fully remote roles.";

    private const string Url = "https://boards.example.com/acme/1";

    private const string Posting = "<p>We are hiring a Staff Software Engineer. You bring deep .NET experience and Azure in production, and some React.</p><ul><li>Team lead for four</li></ul>";

    internal static readonly RoleRead Remote = new(true, "ARR token (JOBS-2026-10-24.md)");

    /// <summary>The prompt's own example of A v6 for a role that is not remote, word for word.</summary>
    private const string ApprovedAv8 = """
        Subject: {RoleTitle} at {Company}

        {FirstName},

        I just applied for your {RoleTitle} opening.

        {FitLine}

        {ProofLine}

        {SiteLink}

        I am targeting fully remote roles.

        Would it be a bad idea to set up a time to talk?

        Steve

        """;

    internal static LeadRecord Lead(string version, RoleRead? arrangement, Action<LeadRecordBuilder>? edit = null) => CampaignSendTests.Lead('A', edit: b =>
    {
        b.SiteLink = "https://theyard.stevenstout.biz/?view=review&r=abc123";
        b.PostingUrl = Url;
        b.AskFor1 = ".NET";
        b.AskFor2 = "Azure";
        b.ProofKey = ProofKey.Platform;
        b.CreatedBy = version switch
        {
            "A-v7" => TrackAFeed.RunFor("leaders-20261024"),
            "P-v5" => PostedFeed.RunFor("server6am", emailFirst: true),
            "P-v6" => PostedFeed.RunFor("leaders-20261024", emailFirst: true),
            _ => TrackAFeed.RunFor(null),
        };
        if (version.StartsWith('P'))
        {
            b.AppliedAt = null;
        }
        b.Arrangement = arrangement;
        edit?.Invoke(b);
    });

    private static string Text(string version) => CampaignTemplate.All.Single(t => t.Id + "-" + t.Version == version).Text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private static (CampaignVerdict Verdict, RenderedEmail? Email, bool Block) Check(LeadRecord lead) =>
        CampaignCheck.Run(lead, [], [], [], Today, Eight, FollowUps.None, Posting);

    [Fact]
    public void A_v8_is_the_approved_not_remote_A_v6_word_for_word()
    {
        Assert.Equal(Encoding.UTF8.GetBytes(ApprovedAv8), Encoding.UTF8.GetBytes(Text("A-v8")));
    }

    [Theory]
    [InlineData("A-v6", "A-v8")]
    [InlineData("A-v7", "A-v9")]
    [InlineData("P-v5", "P-v7")]
    [InlineData("P-v6", "P-v8")]
    public void Each_not_remote_version_is_its_parent_with_Remote_out_and_the_one_line_over_the_ask(string parent, string child)
    {
        string[] old = Text(parent).Split("\n\n");
        string[] now = Text(child).Split("\n\n");
        int ask = Array.FindIndex(old, p => p.EndsWith('?'));

        Assert.Contains("Remote {RoleTitle}", old[0], StringComparison.Ordinal);
        Assert.Equal(old[0].Replace("Remote {RoleTitle}", "{RoleTitle}", StringComparison.Ordinal), now[0]);
        Assert.Equal(old[2].Replace("Remote {RoleTitle}", "{RoleTitle}", StringComparison.Ordinal), now[2]);
        Assert.Equal([now[0], old[1], now[2], .. old[3..ask], Line, .. old[ask..]], now);
        Assert.DoesNotContain("Remote", Text(child), StringComparison.Ordinal);
        Assert.Single(now, p => p.EndsWith('?'));
    }

    [Theory]
    [InlineData("A-v6")]
    [InlineData("A-v7")]
    [InlineData("P-v5")]
    [InlineData("P-v6")]
    public void A_remote_role_renders_byte_for_byte_what_it_rendered_before(string version)
    {
        var (verdict, email, _) = Check(Lead(version, Remote));

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.Equal(version, email!.Template!.Id + "-" + email.Template.Version);
        Assert.Equal(FitLineTests.Fixture(version + ".subject.txt").TrimEnd('\n'), email.Subject);
        Assert.Equal(FitLineTests.Fixture(version + ".txt"), email.Text);
        Assert.Equal(FitLineTests.Fixture(version + ".html"), email.Html);
    }

    public static TheoryData<string, string, string> NotRemote() => new()
    {
        { "A-v6", "A-v8", "candidates" }, { "A-v7", "A-v9", "candidates" }, { "P-v5", "P-v7", "candidates" }, { "P-v6", "P-v8", "candidates" },
        { "A-v6", "A-v8", "unknown" }, { "A-v7", "A-v9", "unknown" }, { "P-v5", "P-v7", "unknown" }, { "P-v6", "P-v8", "unknown" },
        { "A-v6", "A-v8", "none" }, { "A-v7", "A-v9", "none" }, { "P-v5", "P-v7", "none" }, { "P-v6", "P-v8", "none" },
    };

    [Theory]
    [MemberData(nameof(NotRemote))]
    public void A_not_remote_or_unknown_role_loses_Remote_and_gains_the_line_above_the_ask(string version, string child, string read)
    {
        var arrangement = read switch { "candidates" => new RoleRead(false, "candidates Remote cell"), "unknown" => RoleRead.Unknown, _ => null };

        var (verdict, email, _) = Check(Lead(version, arrangement));

        Assert.True(verdict.Allowed, verdict.Reason);
        Assert.Equal(child, email!.Template!.Id + "-" + email.Template.Version);
        string before = FitLineTests.Fixture(version + ".txt");
        string[] old = before.TrimEnd('\n').Split("\n\n");
        string[] now = email.Text!.TrimEnd('\n').Split("\n\n");
        int ask = Array.FindIndex(old, p => p.EndsWith('?'));
        Assert.Equal(FitLineTests.Fixture(version + ".subject.txt").TrimEnd('\n').Replace("Remote ", "", StringComparison.Ordinal), email.Subject);
        Assert.Equal([old[0], old[1].Replace("Remote ", "", StringComparison.Ordinal), .. old[2..ask], Line, .. old[ask..]], now);
        Assert.DoesNotContain("Remote", email.Subject + email.Text + email.Html, StringComparison.Ordinal);
        Assert.Contains("<div>" + Line + "</div>\n<div><br></div>\n<div>" + old[ask] + "</div>", email.Html, StringComparison.Ordinal);
        Assert.Empty(Tells.Find(email.Subject + "\n" + email.Text));
        Assert.InRange(EmailWords.Count(email.Text), 1, EmailWords.FitMax);
    }

    [Fact]
    public void A_cold_lead_s_template_is_the_same_whatever_the_reading()
    {
        var cold = CampaignSendTests.Lead('B');

        Assert.Equal(CampaignTemplate.For(cold), CampaignTemplate.For(cold with { Arrangement = RoleRead.Unknown }));
        Assert.Equal(CampaignTemplate.For(cold), CampaignTemplate.For(cold with { Arrangement = Remote }));
        Assert.DoesNotContain("Remote", CampaignTemplate.FollowUp.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_new_versions_name_a_role_for_the_day_7_follow_up()
    {
        Assert.Superset(new HashSet<string>(["A-v8", "A-v9", "P-v7", "P-v8"]), new HashSet<string>(DaySeven.RoleTemplates));
    }

    private static MemoryShare Share(string? jobs = null, string? candidates = null, int daysBack = 0)
    {
        var share = new MemoryShare();
        if (jobs is not null)
        {
            share.Put(RoleArrangement.JobsFile(Today.AddDays(-daysBack)), "## READY TO APPLY\n| # | Company | Role | Link | Board | Band | Posted | Notes |\n|---|---|---|---|---|---|---|---|\n"
                + $"| 1 | Acme | Staff Software Engineer | {Url}/application | ashby | $200,000 | 2026-10-23 | {jobs} |\n");
        }
        if (candidates is not null)
        {
            share.Put(RoleArrangement.CandidatesFile(Today.AddDays(-daysBack)), "Source\tCompany\tTitle\tUrl\tRemote\n"
                + $"ashby\tAcme\tStaff Software Engineer\t{Url}\t{candidates}\n# FAILED\nashby\tAcme\tOther\thttps://boards.example.com/acme/2\tremote\n");
        }
        return share;
    }

    private static async Task<RoleRead?> ReadAsync(MemoryShare share, IReadOnlyDictionary<string, string>? stances = null, LeadRecord? lead = null)
    {
        var read = await RoleArrangement.ReadAsync(share, new FitLineTests.Texts(new Dictionary<string, string>(), stances), [lead ?? Lead("A-v6", null)], Today, CancellationToken.None);
        return Assert.Single(read).Arrangement;
    }

    [Fact]
    public async Task The_ARR_token_reads_first_then_the_candidates_cell_then_the_posting_field()
    {
        Assert.Equal(new RoleRead(false, "ARR token (JOBS-2026-10-24.md)"), await ReadAsync(Share("Chicago. ARR:other", "remote"), new Dictionary<string, string> { [Url] = "Remote" }));
        Assert.Equal(new RoleRead(true, "ARR token (JOBS-2026-10-22.md)"), await ReadAsync(Share("ARR:remote", "not remote: Austin, TX", daysBack: 2)));
        Assert.Equal(new RoleRead(false, "candidates Remote cell (nightly/jobs-candidates-2026-10-24.tsv)"), await ReadAsync(Share("remote ask in the first human reply (RULE 76)", "hybrid: New York, NY"), new Dictionary<string, string> { [Url] = "Remote" }));
        Assert.Equal(new RoleRead(true, "candidates Remote cell (nightly/jobs-candidates-2026-10-24.tsv)"), await ReadAsync(Share(candidates: "remote")));
        Assert.Equal(new RoleRead(true, "posting field: Remote"), await ReadAsync(Share(candidates: ""), new Dictionary<string, string> { [Url] = "Remote" }));
        Assert.Equal(new RoleRead(false, "posting field: Onsite"), await ReadAsync(Share(), new Dictionary<string, string> { [Url] = "Onsite" }));
    }

    [Fact]
    public async Task Unknown_is_not_remote()
    {
        Assert.Equal(RoleRead.Unknown, await ReadAsync(Share()));
        Assert.Equal(RoleRead.Unknown, await ReadAsync(Share(jobs: "Remote, United States (Lever field). remote ask in the first human reply"), new Dictionary<string, string> { [Url] = "Unknown" }));
        Assert.Equal(RoleRead.Unknown, await ReadAsync(Share(candidates: "remote", daysBack: TrackAFeed.WindowDays)));
        Assert.False(RoleRead.Unknown.Remote);
        Assert.Null(RoleArrangement.Stance("Unknown"));
    }

    [Fact]
    public async Task Only_a_Track_A_first_email_is_read_and_a_lead_with_no_posting_is_unknown()
    {
        var share = Share(candidates: "remote");
        var leads = new[]
        {
            Lead("A-v6", null), Lead("A-v6", null, b => b.Touches = 1), CampaignSendTests.Lead('B', edit: b => { b.PostingUrl = Url; b.Arrangement = null; }), Lead("A-v6", null, b => b.PostingUrl = null),
        };

        var read = await RoleArrangement.ReadAsync(share, null, leads, Today, CancellationToken.None);

        Assert.Equal([true, null, null, null], read.Select(l => l.Arrangement?.Remote));
        Assert.Same(leads[3], read[3]);
    }

    [Fact]
    public async Task An_address_that_needs_its_query_is_never_read_as_another_posting_on_its_path()
    {
        const string Adp = "https://workforcenow.adp.com/mascsr/default/mdf/recruitment/recruitment.html?cid=c1&jobId=111";
        const string Careers = "https://example.com/careers/?gh_jid=222";
        const string Embed = "https://job-boards.greenhouse.io/embed/job_app?for=acme&token=333";
        var share = new MemoryShare().Put(RoleArrangement.CandidatesFile(Today), "Source\tUrl\tRemote\n"
            + "x\thttps://workforcenow.adp.com/mascsr/default/mdf/recruitment/recruitment.html?cid=c2&jobId=999\tremote\n"
            + "x\thttps://example.com/careers/?gh_jid=888\tremote\n"
            + "x\t" + Embed + "\tremote\n");
        var texts = new FitLineTests.Texts(new Dictionary<string, string>(), new Dictionary<string, string> { [Careers] = "Hybrid" });
        var leads = new[] { Adp, Careers, Embed }.Select(u => Lead("A-v6", null, b => b.PostingUrl = u)).ToList();

        var read = await RoleArrangement.ReadAsync(share, texts, leads, Today, CancellationToken.None);

        Assert.Equal([RoleRead.Unknown, new RoleRead(false, "posting field: Hybrid"), new RoleRead(true, "candidates Remote cell (nightly/jobs-candidates-2026-10-24.tsv)")], read.Select(l => l.Arrangement));
        Assert.Equal([Adp, Careers], texts.StancesAsked);
        Assert.False(RoleArrangement.ByPath(Adp));
        Assert.True(RoleArrangement.ByPath(Embed));
        Assert.True(RoleArrangement.ByPath(Url));
    }

    [Fact]
    public async Task A_lead_handed_in_with_a_read_keeps_it()
    {
        var read = await RoleArrangement.ReadAsync(Share(candidates: "not remote: Austin, TX"), null, [Lead("A-v6", Remote)], Today, CancellationToken.None);

        Assert.Equal(Remote, Assert.Single(read).Arrangement);
    }

    [Fact]
    public async Task The_posting_field_is_asked_only_for_what_the_share_left_unread()
    {
        var texts = new FitLineTests.Texts(new Dictionary<string, string>(), new Dictionary<string, string> { [Url + "/2"] = "Hybrid" });
        var leads = new[] { Lead("A-v6", null), Lead("A-v6", null, b => b.PostingUrl = Url + "/2") };

        var read = await RoleArrangement.ReadAsync(Share(candidates: "remote"), texts, leads, Today, CancellationToken.None);

        Assert.Equal([Url + "/2"], texts.StancesAsked);
        Assert.Equal([true, false], read.Select(l => l.Arrangement!.Remote));
    }

    [Fact]
    public void The_shared_reading_is_the_one_the_apply_list_takes()
    {
        Assert.Equal(WorkArrangement.Remote, ArrangementRead.Token("Remote US. ARR:remote"));
        Assert.Equal(WorkArrangement.StLouis, ArrangementRead.Token("arr:STL"));
        Assert.Equal(WorkArrangement.Other, ArrangementRead.Token("ARR:other"));
        Assert.Null(ArrangementRead.Token("Remote, United States"));
        Assert.Equal("https://jobs.ashbyhq.com/acme/1", ArrangementRead.Key("https://jobs.ashbyhq.com/Acme/1/application?src=x"));
        Assert.NotEqual(ArrangementRead.Key("https://boards.greenhouse.io/embed/job_app?for=a&token=1"), ArrangementRead.Key("https://boards.greenhouse.io/embed/job_app?for=b&token=2"));
        Assert.Equal(new Dictionary<string, int> { [Url] = WorkArrangement.Other }, ArrangementRead.Candidates("Source\tUrl\tRemote\nx\t" + Url + "/\tonsite: Chicago\nx\thttps://b/2\t\n# FAILED\nx\thttps://b/3\tremote\n"));
        Assert.Empty(ArrangementRead.Candidates("Source\tUrl\n"));
        Assert.Empty(ArrangementRead.Candidates("no header"));
        Assert.Equal(new Dictionary<string, int> { [Url] = WorkArrangement.Remote }, RoleArrangement.Tokens($"| 1 | Acme | {Url}/application | ARR:remote |\n| 2 | Beta | no link | ARR:remote |\nplain ARR:remote {Url}/9\n"));
    }

    [Fact]
    public async Task The_send_mails_a_not_remote_role_without_Remote_and_a_remote_one_as_before()
    {
        using var scratch = new Scratch();
        scratch.Master(string.Empty);
        scratch.Write(RoleArrangement.CandidatesFile(Today), "Source\tCompany\tTitle\tUrl\tRemote\nashby\tAcme Dental\tStaff Software Engineer\t" + Url + "\tnot remote: San Francisco, CA\n");
        var db = new CampaignSendTests.MemoryCampaign([Lead("A-v6", null)]);

        await new CampaignSend(db, db, new CampaignSendTests.CountingSender(), scratch.Store, new FixedTime(Eight)) { Spacing = TimeSpan.Zero }.RunAsync(CampaignMode.On, CancellationToken.None);

        var sent = Assert.Single(db.Emails);
        Assert.Equal(("A", "v8"), (sent.TemplateId, sent.TemplateVersion));
        Assert.DoesNotContain("Remote", sent.Subject + sent.BodyText, StringComparison.Ordinal);
        Assert.Contains("\n\n" + Line + "\n\nWould it be a bad idea to set up a time to talk?\n", sent.BodyText, StringComparison.Ordinal);

        scratch.Write(RoleArrangement.CandidatesFile(Today), "Source\tCompany\tTitle\tUrl\tRemote\nashby\tAcme Dental\tStaff Software Engineer\t" + Url + "\tremote\n");
        var remote = new CampaignSendTests.MemoryCampaign([Lead("A-v6", null)]);
        await new CampaignSend(remote, remote, new CampaignSendTests.CountingSender(), scratch.Store, new FixedTime(Eight)) { Spacing = TimeSpan.Zero }.RunAsync(CampaignMode.On, CancellationToken.None);
        Assert.Equal(("A", "v6"), (remote.Emails.Single().TemplateId, remote.Emails.Single().TemplateVersion));
        Assert.StartsWith("Remote ", remote.Emails.Single().Subject, StringComparison.Ordinal);
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
