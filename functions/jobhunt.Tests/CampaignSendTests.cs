using System.Text;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The renderer and the send path (ADR-118, Decision 3; the review, F4, F7, F8, F12): the approved templates
/// rendered byte for byte against checked-in files, every variable given by the row, a blank named, the
/// switch's words, the 8 o'clock hour, and the pass over memory stores: shadow writes and never reaches the
/// mail port, on sends the cap and the ramp and no more, a second firing in the day sends nothing, and the
/// rules hold leads with their reasons named. Every person, company and address here is made up.
/// </summary>
public sealed class CampaignSendTests
{
    private static string Fixture(string name)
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

    // 8:00 CDT on Saturday 24 October 2026.
    private static readonly DateTimeOffset Eight = new(2026, 10, 24, 13, 0, 5, TimeSpan.Zero);

    private static int _next;

    internal static LeadRecord Lead(char track = 'B', string company = "Acme Dental", string key = "acmedental.com", Action<LeadRecordBuilder>? edit = null)
    {
        var b = new LeadRecordBuilder
        {
            Id = Interlocked.Increment(ref _next),
            Track = track,
            Company = new CompanyRecord(Interlocked.Increment(ref _next), key, null, [company], "Remote", null, null, 2, false),
            CompanyName = company,
            RoleTitle = track == 'A' ? "Staff Software Engineer" : null,
            WhatTheyDo = "builds practice management software for dental offices",
            FirstName = "Pat",
            ContactName = "Pat Lee",
            ContactTitle = "VP of Engineering",
            ContactEmail = $"pat@{key}",
            EmailSource = $"https://{key}/team",
            MxChecked = true,
            AppliedAt = track == 'A' ? Eight.AddHours(-1) : null,
            FirstSeen = new DateOnly(2026, 10, 20),
            RefCode = "abc123",
            ResumeLink = "https://theyard.stevenstout.biz/resume?src=email&r=abc123",
            SiteLink = "https://theyard.stevenstout.biz/?r=abc123",
            GitHubLink = "https://theyard.stevenstout.biz/api/go/github?r=abc123",
            LinkedInLink = "https://theyard.stevenstout.biz/api/go/linkedin?r=abc123",
            AboutLink = "https://theyard.stevenstout.biz/?doc=author&r=abc123",
            CreatedAt = Eight.AddDays(-2),
        };
        edit?.Invoke(b);
        return b.Build();
    }

    [Theory]
    [InlineData('A', "A-v2", 1)]
    [InlineData('B', "B-v1", 7)]
    [InlineData('B', "B-v2", 1)]
    [InlineData('A', "A-v1", 7)]
    public void F12_each_approved_template_renders_byte_for_byte(char track, string fixture, int links)
    {
        var template = CampaignTemplate.All.Single(t => t.Id == fixture[..1] && t.Version == fixture[2..]);
        var email = TemplateRender.Render(template, TemplateRender.Values(Lead(track), Eight), TemplateRender.Optional);
        Assert.True(email.Complete, string.Join(", ", email.Blanks));
        Assert.Equal(Fixture(fixture + ".subject.txt").TrimEnd('\n'), email.Subject);
        Assert.Equal(Fixture(fixture + ".txt"), email.Text);
        Assert.Equal(Fixture(fixture + ".html"), email.Html);
        Assert.DoesNotContain("**", email.Text, StringComparison.Ordinal);
        Assert.Equal(links, System.Text.RegularExpressions.Regex.Matches(email.Html!, "href=\"[^\"]+\\?[^\"]*r=abc123\"").Count);
    }

    // Steve 11/29 08:16 CST: "All emails like this should include my blog link". The block is Resume, Site,
    // GitHub, LinkedIn, About, Blog, Recommendations (his 11/19 and 11/28 rulings), every link carrying the send's one code,
    // each label the bold link text and the address only in the href (10/26).
    [Theory]
    [InlineData("A", "v1")]
    [InlineData("B", "v1")]
    public void A_links_block_email_carries_the_blog_after_about_with_the_send_s_code(string id, string version)
    {
        var template = CampaignTemplate.All.Single(t => t.Id == id && t.Version == version);
        var email = TemplateRender.Render(template, TemplateRender.Values(Lead(id[0]), Eight), TemplateRender.Optional);

        Assert.True(email.Complete, string.Join(", ", email.Blanks));
        Assert.Contains("\nAbout: https://theyard.stevenstout.biz/?doc=author&r=abc123\nBlog: https://theyard.stevenstout.biz/blog?r=abc123\n", email.Text, StringComparison.Ordinal);
        Assert.Contains("href=\"https://theyard.stevenstout.biz/blog?r=abc123\"", email.Html, StringComparison.Ordinal);
        string[] labels = [.. System.Text.RegularExpressions.Regex.Matches(email.Html!, "<li><a href=\"[^\"]+[?&;]r=abc123\"><b>([^<]+)</b></a>[^<]*</li>").Select(m => m.Groups[1].Value)];
        Assert.Equal(["Resume", "Site", "GitHub", "LinkedIn", "About", "Blog", "Recommendations"], labels);
        Assert.DoesNotContain(">https://", email.Html, StringComparison.Ordinal);
    }

    // The LinkedIn bullet says what LinkedIn checked (ADR-118 and ADR-124, the addenda on it). The linked word stays
    // "LinkedIn" and the words after the mark read as plain text, in the two templates that still read back with the block
    // (the reconnect carries the one link since the addendum on one link in every message).
    [Fact]
    public void The_LinkedIn_line_reads_identity_verified_in_A_v1_and_B_v1()
    {
        const string Words = "LinkedIn \u2713 identity verified";
        const string Address = "https://theyard.stevenstout.biz/api/go/linkedin?r=abc123";
        const string Html = "<a href=\"" + Address + "\"><b>LinkedIn</b></a> \u2713 identity verified</li>";
        foreach (var (id, version) in new[] { ("A", "v1"), ("B", "v1") })
        {
            var template = CampaignTemplate.All.Single(t => t.Id == id && t.Version == version);
            var email = TemplateRender.Render(template, TemplateRender.Values(Lead(id[0]), Eight), TemplateRender.Optional);
            Assert.Contains($"\n{Words}: {Address}\n", email.Text, StringComparison.Ordinal);
            Assert.Contains(Html, email.Html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_lead_banked_before_the_blog_link_gets_blog_and_recommendations_from_its_own_code()
    {
        // Every lead in the book today has the five stored links and its code only; the 8 AM send must not re-mint.
        var banked = Lead(edit: b => b.RefCode = "xyz789");

        var values = TemplateRender.Values(banked, Eight);

        Assert.Equal("https://theyard.stevenstout.biz/blog?r=xyz789", values["BlogLink"]);
        Assert.Equal("https://theyard.stevenstout.biz/api/go/linkedin-recs?r=xyz789", values["RecommendationsLink"]);
        var email = TemplateRender.Render(CampaignTemplate.All.Single(t => t.Id == "B" && t.Version == "v1"), TemplateRender.Values(Lead(edit: b => b.RefCode = null), Eight), TemplateRender.Optional);
        Assert.False(email.Complete);
        Assert.Equal(["BlogLink", "RecommendationsLink"], email.Blanks);
    }

    [Fact]
    public void F12_an_optional_line_renders_with_its_values_and_goes_whole_without_them()
    {
        var template = new CampaignTemplate("B", "test", Fixture("B-optional.md"));
        var with = Lead(edit: b => b.Company = b.Company with { LastDotNetPostingTitle = "Senior .NET Engineer", LastDotNetPostingAt = new DateOnly(2026, 10, 9) });
        Assert.Equal(Fixture("B-optional-with.txt"), TemplateRender.Render(template, TemplateRender.Values(with, Eight), TemplateRender.Optional).Text);
        Assert.Equal(Fixture("B-optional-without.txt"), TemplateRender.Render(template, TemplateRender.Values(Lead(), Eight), TemplateRender.Optional).Text);
    }

    [Fact]
    public void F12_every_variable_of_both_templates_is_given_by_the_row_and_a_blank_is_named()
    {
        var values = TemplateRender.Values(Lead('A'), Eight);
        foreach (var template in CampaignTemplate.All)
        {
            Assert.All(TemplateFill.Variables(template.Text), variable => Assert.True(values.ContainsKey(variable), $"{template.Id}-{template.Version} names {{{variable}}}"));
        }
        // P is no track: a posted lead picks it by its CreatedBy (CampaignTemplate.For(lead)), never by CurrentFor; nor is N,
        // the no-role first touch, picked by NOROLE_EMAIL and the hiring-signal file (CampaignSend.NoRoleFirstTouch); nor is C, picked by the
        // company key's hash among B's leads (AuditSplit).
        Assert.Equal(["A", "B"], CampaignTemplate.All.Where(t => t.Id != CampaignTemplate.PostedId && t.Id != CampaignTemplate.FollowUp.Id && t.Id != CampaignTemplate.NoRole.Id && t.Id != CampaignTemplate.AuditId && t.Version == CampaignTemplate.CurrentFor(t.Id[0])).Select(t => t.Id).Order());
        var blank = TemplateRender.Render(CampaignTemplate.For('B'), TemplateRender.Values(Lead(edit: b => b.WhatTheyDo = " "), Eight), TemplateRender.Optional);
        Assert.False(blank.Complete);
        Assert.Equal(["WhatTheyDo"], blank.Blanks);
        var nameless = Lead(edit: b => b.FirstName = " ");
        var noName = TemplateRender.Render(CampaignTemplate.For('B'), TemplateRender.Values(nameless, Eight), TemplateRender.OptionalFor(nameless));
        Assert.False(noName.Complete);
        Assert.Equal(["FirstName"], noName.Blanks);
    }

    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    public void A_named_contact_with_no_first_name_is_an_incomplete_email(char track)
    {
        var pat = Lead(track, edit: b => b.FirstName = "");

        var email = TemplateRender.Render(CampaignTemplate.For(track), TemplateRender.Values(pat, Eight, FitLine.Fallback(null)), TemplateRender.OptionalFor(pat));

        Assert.False(email.Complete);
        Assert.Equal(["FirstName"], email.Blanks);
        Assert.Null(CampaignTestSend.TestMail(pat, "steve@example.com", Eight));
    }

    [Fact]
    public async Task A_named_contact_with_no_first_name_already_in_the_book_is_held_and_never_sent()
    {
        var (send, db, mail) = Pass([Lead(company: "Acme Dental", key: "acmedental.com", edit: b => b.FirstName = "")]);

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Equal(0, mail.Calls);
        Assert.Equal(0, result.Written);
        Assert.Empty(db.Emails);
        Assert.Equal(1, result.Held["blank"]);
    }

    [Fact]
    public void A_test_send_goes_to_the_test_address_only_marked_and_with_the_test_code()
    {
        var lead = Lead('B');
        var mail = CampaignTestSend.TestMail(lead, " steve@example.com ", Eight);

        Assert.NotNull(mail);
        Assert.Equal("steve@example.com", mail!.To);
        Assert.StartsWith("[TEST] ", mail.Subject, StringComparison.Ordinal);
        Assert.DoesNotContain("pat@acmedental.com", mail.Text + mail.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("r=abc123", mail.Text + mail.Html, StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(mail.Html, "r=tst001"));
        Assert.Null(CampaignTestSend.TestMail(Lead('B', edit: b => b.WhatTheyDo = " "), "steve@example.com", Eight));
    }

    [Theory]
    [InlineData('A')]
    [InlineData('B')]
    public void A_company_mailbox_with_no_first_name_opens_on_the_greeting_alone(char track)
    {
        var named = TemplateRender.Render(CampaignTemplate.For(track), TemplateRender.Values(Lead(track), Eight, FitLine.Fallback(null)), TemplateRender.Optional);
        var mailbox = Lead(track, edit: b => { b.FirstName = ""; b.ContactName = "Acme Dental"; b.ContactTitle = LeadSpool.CompanyMailbox; b.ContactEmail = "careers@acmedental.com"; });
        var email = TemplateRender.Render(CampaignTemplate.For(track), TemplateRender.Values(mailbox, Eight, FitLine.Fallback(null)), TemplateRender.OptionalFor(mailbox));
        // A opens on the role since 12/3 (A v2, the Check my work line leads, Steve 09:22 CST; A v4 keeps that line); B on the greeting.
        string opener = track == 'A' ? "I just applied " : "Good morning! ";
        Assert.True(email.Complete, string.Join(", ", email.Blanks));
        Assert.StartsWith(opener, email.Text, StringComparison.Ordinal);
        Assert.StartsWith("<div dir=\"ltr\">\n<div>" + opener, email.Html, StringComparison.Ordinal);
        string namedText = named.Text!;
        Assert.Equal(namedText[namedText.IndexOf(opener, StringComparison.Ordinal)..], email.Text);
        Assert.Equal(named.Subject, email.Subject);
    }

    [Theory]
    [InlineData("steve@example.com", true)]
    [InlineData(" steve@example.com ", true)]
    [InlineData("steve@example.com, pat@example.com", false)]
    [InlineData("steve@example.com;pat@example.com", false)]
    [InlineData("Steve <steve@example.com>", false)]
    [InlineData("not an address", false)]
    public void The_test_address_is_one_address_or_nothing_is_sent(string setting, bool one) =>
        Assert.Equal(one, CampaignTestSend.OneAddress(setting));

    [Theory]
    [InlineData("shadow", CampaignMode.Shadow)]
    [InlineData(" ON ", CampaignMode.On)]
    [InlineData("off", CampaignMode.Off)]
    [InlineData("yes", CampaignMode.Off)]
    [InlineData(null, CampaignMode.Off)]
    public void F4_the_switch_is_on_or_shadow_and_anything_else_is_off(string? value, CampaignMode mode) =>
        Assert.Equal(mode, CampaignSendTimer.Mode(value));

    [Fact]
    public void F7_the_eight_o_clock_hour_is_found_on_both_sides_of_the_clock_change()
    {
        Assert.True(CentralClock.IsCampaignHour(new DateTimeOffset(2026, 10, 31, 13, 0, 0, TimeSpan.Zero)));
        Assert.False(CentralClock.IsCampaignHour(new DateTimeOffset(2026, 11, 1, 13, 0, 0, TimeSpan.Zero)));
        Assert.True(CentralClock.IsCampaignHour(new DateTimeOffset(2026, 11, 1, 14, 0, 0, TimeSpan.Zero)));
        Assert.Single(Enumerable.Range(0, 24).Select(h => new DateTimeOffset(2026, 11, 3, h, 0, 0, TimeSpan.Zero)), at => CentralClock.IsCampaignHour(at));
    }

    private static (CampaignSend Send, MemoryCampaign Db, CountingSender Mail) Pass(IEnumerable<LeadRecord> leads, string? master = null, DateTimeOffset? now = null)
    {
        string root = Path.Combine(Path.GetTempPath(), "campaign-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, MergePaths.Master), master ?? "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        var db = new MemoryCampaign([.. leads]);
        var mail = new CountingSender();
        return (new CampaignSend(db, db, mail, new FolderMergeStore(root), new FixedTime(now ?? Eight)) { Spacing = TimeSpan.Zero }, db, mail);
    }

    [Fact]
    public async Task F4_shadow_writes_the_would_sends_and_never_reaches_the_mail_port()
    {
        var (send, db, mail) = Pass(Enumerable.Range(0, 12).Select(i => Lead(company: $"Shop {i}", key: $"shop{i}.com")));

        var result = await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);

        Assert.Equal(0, mail.Calls);
        Assert.Equal(10, result.Written);
        Assert.All(db.Emails, e => Assert.True(e.Shadow));
        Assert.All(db.Emails, e => Assert.Null(e.GmailMessageId));
        Assert.Equal("planned", result.Came);
        Assert.StartsWith("shadow: 12 open, 12 eligible, 10 written of 10 left today", result.Line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://acmedental.com/team", "acmedental.com", "the company's site")]
    [InlineData("https://www.acmedental.com/about", "acmedental.com", "the company's site")]
    [InlineData("https://github.com/acme/app/commit/abc.patch", "acmedental.com", "GitHub")]
    [InlineData("https://boards.greenhouse.io/acmedental/jobs/1", "acmedental.com", "the posting")]
    [InlineData("https://www.linkedin.com/in/pat-lee", "acmedental.com", "a public profile")]
    [InlineData("https://devconf.example.org/speakers", "acmedental.com", "another public page")]
    public void Rung7_an_address_s_page_is_named_by_its_kind(string url, string key, string kind) => Assert.Equal(kind, CampaignReport.SourceKind(url, key));

    [Fact]
    public async Task Rung7_the_shadow_report_carries_the_counts_the_holds_the_sources_and_every_would_send_whole()
    {
        var (send, _, _) = Pass([Lead(company: "Acme Dental", key: "acmedental.com"), Lead(company: "Quiet", key: "quiet.com", edit: b => b.ContactEmail = null)]);

        var result = await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);
        string report = CampaignReport.Write(new DateOnly(2026, 10, 24), result);

        Assert.StartsWith("# Campaign shadow report 2026-10-24\n\nWritten by the Function's 8 AM pass in shadow: nothing below was sent. shadow: 2 open, 1 eligible, 1 written", report, StringComparison.Ordinal);
        Assert.Contains("- the company's site: 1\n", report, StringComparison.Ordinal);
        Assert.Contains("- no address: 1\n", report, StringComparison.Ordinal);
        Assert.Contains("### Acme Dental, track B, to Pat Lee (VP of Engineering)", report, StringComparison.Ordinal);
        Assert.Contains("- To: pat@acmedental.com, read from https://acmedental.com/team", report, StringComparison.Ordinal);
        Assert.Contains("Good morning! I saw that Acme Dental builds practice management software", report, StringComparison.Ordinal);
        Assert.DoesNotContain('\u2014', report);
    }

    [Fact]
    public async Task Rung8_each_real_send_is_reported_in_Rule_46_s_block()
    {
        var (send, _, _) = Pass([Lead(company: "Acme Dental", key: "acmedental.com")]);

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Equal(1, result.Written);
        Assert.Equal($"--\r\n**SENT** - **TO:** Pat Lee pat@acmedental.com - **SUBJECT:** {result.Emails[0].Email.Subject}\r\n--\r\n", CampaignReport.Sent(result));
    }

    [Fact]
    public async Task F17_a_real_send_spools_its_code_with_the_send_time_and_thread_and_shadow_spools_nothing()
    {
        var (send, _, _) = Pass([Lead(company: "Acme Dental", key: "acmedental.com"), Lead(company: "No Code", key: "nocode.com", edit: b => b.RefCode = null)]);
        var at = new DateTimeOffset(2026, 11, 2, 13, 0, 7, TimeSpan.Zero);

        var on = await send.RunAsync(CampaignMode.On, CancellationToken.None);
        var rows = CampaignReport.TokenRows(on, at);

        var row = Assert.Single(rows);
        Assert.Equal("inbox/link-tokens/20261102-130007Z-campaign-abc123.csv", row.Path);
        Assert.Equal("code,person,company,channel,role,thread,sent,lane\r\nabc123,Pat Lee,Acme Dental,Email,,t-1,2026-11-02T13:00:07Z,campaign\r\n", row.Text);

        var (shadowSend, _, _) = Pass([Lead(company: "Acme Dental", key: "acmedental.com")]);
        var shadow = await shadowSend.RunAsync(CampaignMode.Shadow, CancellationToken.None);
        Assert.Equal(1, shadow.Written);
        Assert.Empty(CampaignReport.TokenRows(shadow, at));
    }

    [Fact]
    public async Task F4_on_sends_ten_of_eleven_and_a_second_firing_the_same_day_sends_nothing()
    {
        var (send, db, mail) = Pass(Enumerable.Range(0, 11).Select(i => Lead(company: $"Shop {i}", key: $"shop{i}.com")));
        foreach (int day in new[] { 5, 4, 3 })
        {
            db.Emails.Add(Logged(day, shadow: false));
        }

        var first = await send.RunAsync(CampaignMode.On, CancellationToken.None);
        var second = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Equal((10, 10), (first.Written, mail.Calls));
        Assert.Equal(0, second.Written);
        Assert.Equal(10, db.Emails.Count(e => !e.Shadow && e.CentralDay == new DateOnly(2026, 10, 24)));
        Assert.All(db.Emails.Where(e => e.CentralDay == new DateOnly(2026, 10, 24)), e => Assert.Equal("m-" + e.LeadId, e.GmailMessageId));
    }

    [Fact]
    public async Task The_on_path_counts_its_days_with_dates_SQL_accepts()
    {
        // One real send yesterday and a shadow row the day before: today is the second day of on, whose cap is five.
        var (send, db, mail) = Pass(Enumerable.Range(0, 8).Select(i => Lead(company: $"Shop {i}", key: $"shop{i}.com")));
        db.Emails.Add(Logged(1, shadow: false));
        db.Emails.Add(Logged(2, shadow: true));

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Equal(CampaignRules.Ramp[1], result.Written);
        Assert.Equal(5, mail.Calls);
        Assert.Equal(5, CampaignRules.CapFor(2));
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1, 5)]
    [InlineData(2, 10)]
    public async Task The_first_three_days_of_on_send_three_then_five_then_ten(int daysBefore, int expected)
    {
        var (send, db, mail) = Pass(Enumerable.Range(0, 11).Select(i => Lead(company: $"Shop {i}", key: $"shop{i}.com")));
        for (int day = 1; day <= daysBefore; day++)
        {
            db.Emails.Add(Logged(day, shadow: false));
        }
        db.Emails.Add(Logged(1, shadow: true));

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Equal(expected, result.Written);
        Assert.Equal(expected, mail.Calls);
    }

    private static EmailRecord Logged(int daysAgo, bool shadow) => new()
    {
        LeadId = 9000 + daysAgo,
        Key = $"old{daysAgo}.com",
        Company = $"Old {daysAgo}",
        To = $"x@old{daysAgo}.com",
        TemplateId = "B",
        TemplateVersion = "v1",
        Subject = "s",
        BodyText = "t",
        BodyHtml = "h",
        SentAt = Eight.AddDays(-daysAgo),
        CentralDay = new DateOnly(2026, 10, 24).AddDays(-daysAgo),
        Touch = 1,
        Shadow = shadow,
    };

    // Steve 11/19: the 10 leaders Hunter found had their first email at info@ or press@, which never reached
    // them. That send starts no 30 days and is no touch (the SQL counts it out), so B v1 goes to the person's own address;
    // a send a person could read still holds the company for 30 days.
    [Fact]
    public async Task A_shared_box_send_starts_no_thirty_days_and_the_person_gets_the_first_email()
    {
        var leader = Lead(company: "Seeq", key: "seeq.com", edit: b => { b.ContactEmail = "dustin.johnson@seeq.com"; b.FirstName = "Dustin"; });
        var other = Lead(company: "Ylopo", key: "ylopo.com");
        var (send, db, mail) = Pass([leader, other], now: Eight);
        db.Emails.Add(Logged(20, shadow: false) with { LeadId = leader.Id, Key = "seeq.com", Company = "Seeq", To = "info@seeq.com" });
        db.Emails.Add(Logged(20, shadow: false) with { LeadId = 9999, Key = "ylopo.com", Company = "Ylopo", To = "chris@ylopo.com" });

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        var sent = Assert.Single(db.Emails, e => e.CentralDay == new DateOnly(2026, 10, 24));
        Assert.Equal(("dustin.johnson@seeq.com", "B", "v2"), (sent.To, sent.TemplateId, sent.TemplateVersion));
        Assert.Equal(1, result.Held["30-day rule"]);
        Assert.Equal(1, mail.Calls);
    }

    // heal-w12-campaignsend-20261126: from 21 to 25 November each 8 AM pass sent one leader B v1 at their own address and
    // then failed writing it, "duplicate key value is (43, 1)", because the 29 October send to the shared box was already
    // that lead's Touch 1. The email went, the row did not, and the pass stopped after the first send of the morning.
    [Fact]
    public async Task The_person_s_first_email_after_a_shared_box_send_is_written_beside_it_and_the_pass_goes_on()
    {
        var leader = Lead(company: "Ellevation Education", key: "ellevation.example", edit: b => { b.ContactEmail = "lisa@ellevation.example"; b.FirstName = "Lisa"; });
        var next = Lead(company: "Origami Risk", key: "origami.example", edit: b => { b.ContactEmail = "curtis@origami.example"; b.FirstName = "Curtis"; });
        var (send, db, mail) = Pass([leader, next], now: Eight);
        db.Emails.Add(Logged(25, shadow: false) with { LeadId = leader.Id, Key = "ellevation.example", Company = "Ellevation Education", To = "info@ellevation.example" });
        db.Emails.Add(Logged(25, shadow: false) with { LeadId = next.Id, Key = "origami.example", Company = "Origami Risk", To = "info@origami.example" });

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Equal(2, mail.Calls);
        Assert.Equal(2, result.Written);
        var sent = db.Emails.Where(e => e.CentralDay == new DateOnly(2026, 10, 24)).OrderBy(e => e.To, StringComparer.Ordinal).ToList();
        Assert.Equal([("curtis@origami.example", 1), ("lisa@ellevation.example", 1)], sent.Select(e => (e.To, e.Touch)));
        // The key still refuses the same touch to the same address a second time.
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.WriteAsync(sent[1] with { SentAt = Eight.AddDays(1) }, CancellationToken.None));
    }

    [Fact]
    public async Task The_rules_hold_leads_with_their_reasons_and_one_company_gets_one_email()
    {
        var master = "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n3001,,Threaded,LinkedIn,10/20/2026,,INBOUND: a manager wrote back\r\n";
        var leads = new[]
        {
            Lead(company: "Storee Construction", key: "storee.com"),
            Lead(company: "Quiet", key: "quiet.com", edit: b => b.ContactEmail = null),
            Lead(company: "Sourceless", key: "sourceless.com", edit: b => b.EmailSource = null),
            Lead(company: "Personal", key: "personal.com", edit: b => b.ContactEmail = "pat@gmail.com"),
            Lead(company: "Unchecked", key: "unchecked.com", edit: b => b.MxChecked = null),
            Lead(company: "Threaded", key: "threaded.com"),
            Lead(company: "Stopped", key: "stopped.com", edit: b => b.Company = b.Company with { DoNotEmail = true }),
            Lead(company: "Wordy", key: "wordy.com", edit: b => b.WhatTheyDo = "builds robust dental software"),
            Lead('A', company: "Yesterday", key: "yesterday.com", edit: b => b.AppliedAt = Eight.AddDays(-1)),
            Lead('A', company: "Old", key: "old.com", edit: b => b.AppliedAt = Eight.AddDays(-9)),
            Lead(company: "Twice", key: "twice.com"),
            Lead(company: "Twice", key: "twice.com"),
            Lead('A', company: "Today", key: "today.com"),
            Lead('A', company: "Mailbox", key: "mailbox.com", edit: b => b.ContactEmail = "info@mailbox.com"),
        };
        var (send, db, mail) = Pass(leads, master);

        var result = await send.RunAsync(CampaignMode.Shadow, CancellationToken.None);

        // Template A v2 says "I just applied", true for the whole seven days, so yesterday's application is written too.
        Assert.Equal(["today.com", "twice.com", "yesterday.com"], db.Emails.Select(e => e.Key).Order());
        Assert.Equal(1, result.Held["Track A"]);
        Assert.Equal(1, result.Held["former employer"]);
        Assert.Equal(1, result.Held["no address"]);
        Assert.Equal(1, result.Held["no source"]);
        Assert.Equal(1, result.Held["personal domain (gmail.com)"]);
        Assert.Equal(1, result.Held["MX not checked"]);
        Assert.Equal(1, result.Held["live thread, Count 3001"]);
        Assert.Equal(1, result.Held["do not email"]);
        Assert.Equal(1, result.Held["WhatTheyDo"]);
        Assert.Equal(1, result.Held["applied 2026-10-15, outside 7 days"]);
        Assert.Equal(1, result.Held["30-day rule"]);
        Assert.Equal(["WhatTheyDo: a tell (robust)"], db.Blocked.Values);
        Assert.Equal(0, mail.Calls);
    }

    [Fact]
    public async Task Off_reads_nothing_and_writes_nothing()
    {
        var (send, db, _) = Pass([Lead()]);
        var result = await send.RunAsync(CampaignMode.Off, CancellationToken.None);
        Assert.Equal(("unchanged", "off", 0), (result.Came, result.Line, db.Reads));
    }

    [Fact]
    public void The_message_is_two_bodies_in_base64_and_refuses_a_second_address()
    {
        string mime = GmailSender.Mime(new OutgoingMail("pat@acme.com", "Remote .NET at Acme", "Hi\nthere", "<div>Hi</div>"), "b1");
        Assert.StartsWith("To: pat@acme.com\r\nSubject: Remote .NET at Acme\r\nMIME-Version: 1.0\r\nContent-Type: multipart/alternative; boundary=\"b1\"\r\n", mime, StringComparison.Ordinal);
        Assert.Contains(Convert.ToBase64String(Encoding.UTF8.GetBytes("Hi\r\nthere")), mime, StringComparison.Ordinal);
        Assert.Contains("Content-Type: text/html; charset=\"UTF-8\"", mime, StringComparison.Ordinal);
        Assert.EndsWith("--b1--\r\n", mime, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => GmailSender.Mime(new OutgoingMail("pat@acme.com\r\nBcc: x@y.com", "s", "t", "h"), "b"));
        Assert.Throws<ArgumentException>(() => GmailSender.Mime(new OutgoingMail("a@b.com, c@d.com", "s", "t", "h"), "b"));
    }

    // From 11/21 to 11/25 the write after each 8 AM send threw on the unique index: five emails went with no row, and the
    // 30 days would have mailed the same people again. The row is now written first, with its Gmail ids empty, and
    // stamped after the send; a send whose outcome is not known is settled from Gmail's Sent by the next pass.
    private static (CampaignSend Send, MemoryCampaign Db) PassWith(IEnumerable<LeadRecord> leads, IMailSender mail, ISentSearch? box, DateTimeOffset now, MemoryCampaign? db = null)
    {
        string root = Path.Combine(Path.GetTempPath(), "campaign-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, MergePaths.Master), "\"Count\",Person,Company,Communication,Date,Phone/Email,Notes\r\n");
        db ??= new MemoryCampaign([.. leads]);
        return (new CampaignSend(db, db, mail, new FolderMergeStore(root), new FixedTime(now)) { Spacing = TimeSpan.Zero, SentBox = box }, db);
    }

    [Fact]
    public async Task The_row_is_written_before_the_email_is_sent_and_stamped_after()
    {
        MemoryCampaign? seen = null;
        var mail = new WatchingSender(() => seen!);
        var (send, db) = PassWith([Lead(company: "Acme Dental", key: "acmedental.com")], mail, null, Eight);
        seen = db;

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Equal(1, result.Written);
        // At the moment of the send the row was already there, with no Gmail ids.
        Assert.Equal([("pat@acmedental.com", (string?)null)], mail.RowsAtSend);
        var row = Assert.Single(db.Emails);
        Assert.Equal(("g-1", "t-g1", "<g1@mail.gmail.com>"), (row.GmailMessageId, row.GmailThreadId, row.RfcMessageId));
    }

    [Fact]
    public async Task A_write_the_unique_index_refuses_sends_nothing()
    {
        var lead = Lead(company: "Acme Dental", key: "acmedental.com");
        var mail = new CountingSender();
        var (send, db) = PassWith([lead], mail, null, Eight);
        // The same lead's first touch to the same address, long enough ago that the 30 days do not hold it: only the index does.
        db.Emails.Add(Logged(90, shadow: false) with { LeadId = lead.Id, To = "pat@acmedental.com", Touch = 1 });

        await Assert.ThrowsAsync<InvalidOperationException>(() => send.RunAsync(CampaignMode.On, CancellationToken.None));

        Assert.Equal(0, mail.Calls);
    }

    [Fact]
    public async Task A_send_that_throws_leaves_its_row_and_the_next_pass_stamps_it_from_Sent()
    {
        var lead = Lead(company: "Acme Dental", key: "acmedental.com");
        var (first, db) = PassWith([lead], new ThrowingSender(), null, Eight);
        await Assert.ThrowsAsync<HttpRequestException>(() => first.RunAsync(CampaignMode.On, CancellationToken.None));
        var row = Assert.Single(db.Emails);
        Assert.Null(row.GmailMessageId);

        var box = new SentCopies { Copies = { new SentCopy(new SentMail("g-9", "t-9", "<g9@mail.gmail.com>"), " " + row.Subject.ToUpperInvariant() + " ", Eight.AddSeconds(2)) } };
        var mail = new CountingSender();
        var (next, _) = PassWith([lead], mail, box, Eight.AddMinutes(10), db);
        var result = await next.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Equal(("g-9", "t-9"), (db.Emails[0].GmailMessageId, db.Emails[0].GmailThreadId));
        Assert.False(db.Emails[0].Shadow);
        Assert.Equal([("pat@acmedental.com", Eight.AddMinutes(-1))], box.Asked);
        Assert.Contains("settled: 1 found in Sent, 0 not sent, 0 left", result.Line, StringComparison.Ordinal);
        Assert.Equal(0, mail.Calls);  // the stamped row is the lead's touch: nobody is mailed twice
    }

    [Fact]
    public async Task A_row_none_in_Sent_after_thirty_minutes_is_not_sent_and_its_lead_is_free_again()
    {
        var lead = Lead(company: "Acme Dental", key: "acmedental.com");
        var (first, db) = PassWith([lead], new ThrowingSender(), null, Eight);
        await Assert.ThrowsAsync<HttpRequestException>(() => first.RunAsync(CampaignMode.On, CancellationToken.None));

        // Twenty-nine minutes on, nothing in Sent yet: the row is left, counted as sent, and nothing goes.
        var early = new CountingSender();
        var (soon, _) = PassWith([lead], early, new SentCopies(), Eight.AddMinutes(29), db);
        var wait = await soon.RunAsync(CampaignMode.On, CancellationToken.None);
        Assert.Contains("settled: 0 found in Sent, 0 not sent, 1 left", wait.Line, StringComparison.Ordinal);
        Assert.Equal(0, early.Calls);
        Assert.False(db.Emails[0].Shadow);

        var mail = new CountingSender();
        var (late, _) = PassWith([lead], mail, new SentCopies(), Eight.AddMinutes(31), db);
        var result = await late.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.True(db.Emails[0].Shadow);
        Assert.Equal(UnstampedSends.NotSentReason, db.NotSent[1]);
        Assert.Contains("settled: 0 found in Sent, 1 not sent, 0 left", result.Line, StringComparison.Ordinal);
        Assert.Equal((1, 1), (mail.Calls, result.Written));  // the lead is free: its email goes now, once
        Assert.Equal("m-" + lead.Id, db.Emails[1].GmailMessageId);
    }

    [Fact]
    public async Task A_row_Sent_shows_under_another_subject_or_a_search_that_fails_is_never_freed()
    {
        var lead = Lead(company: "Acme Dental", key: "acmedental.com");
        var (first, db) = PassWith([lead], new ThrowingSender(), null, Eight);
        await Assert.ThrowsAsync<HttpRequestException>(() => first.RunAsync(CampaignMode.On, CancellationToken.None));

        var other = new SentCopies { Copies = { new SentCopy(new SentMail("g-5", "t-5", null), "Lunch on Friday?", Eight.AddMinutes(1)) } };
        var mail = new CountingSender();
        await PassWith([lead], mail, other, Eight.AddHours(2), db).Send.RunAsync(CampaignMode.On, CancellationToken.None);
        await PassWith([lead], mail, new SentCopies { Fail = true }, Eight.AddHours(3), db).Send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.False(db.Emails[0].Shadow);
        Assert.Null(db.Emails[0].GmailMessageId);
        Assert.Equal(0, mail.Calls);
    }

    [Fact]
    public async Task A_held_day_writes_no_row_and_sends_nothing()
    {
        var mail = new HeldSender();
        var (send, db) = PassWith([Lead(company: "Acme Dental", key: "acmedental.com")], mail, null, Eight);

        var result = await send.RunAsync(CampaignMode.On, CancellationToken.None);

        Assert.Empty(db.Emails);
        Assert.Equal(0, mail.Calls);
        Assert.Equal(1, result.Held["no_email_day"]);
    }

    /// <summary>A sender that notes, at each send, the rows the log already holds for that address and their Gmail ids.</summary>
    private sealed class WatchingSender(Func<MemoryCampaign> db) : IMailSender
    {
        public List<(string To, string? MessageId)> RowsAtSend { get; } = [];

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            RowsAtSend.AddRange(db().Emails.Where(e => e.To == mail.To).Select(e => (e.To, e.GmailMessageId)));
            int n = RowsAtSend.Count;
            return Task.FromResult(new SentMail($"g-{n}", $"t-g{n}", $"<g{n}@mail.gmail.com>"));
        }
    }

    /// <summary>A send whose outcome is not known: the call throws as a lost connection would.</summary>
    private sealed class ThrowingSender : IMailSender
    {
        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct) => throw new HttpRequestException("the connection closed");
    }

    /// <summary>A sender on a no-email day: it says so before anything is sent.</summary>
    private sealed class HeldSender : IMailSender
    {
        public int Calls { get; private set; }

        public string? HeldReason(OutgoingMail mail) => "no_email_day";

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            Calls++;
            throw new MailHeldException("no_email_day");
        }
    }

    /// <summary>Gmail's Sent in memory; Fail makes the search throw, as an unanswered call would.</summary>
    private sealed class SentCopies : ISentSearch
    {
        public List<SentCopy> Copies { get; } = [];

        public List<(string To, DateTimeOffset After)> Asked { get; } = [];

        public bool Fail { get; init; }

        public Task<IReadOnlyList<SentCopy>> SentToAsync(string to, DateTimeOffset after, CancellationToken ct)
        {
            Asked.Add((to, after));
            return Fail ? throw new HttpRequestException("Gmail did not answer") : Task.FromResult<IReadOnlyList<SentCopy>>([.. Copies.Where(c => c.At >= after)]);
        }
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    internal sealed class CountingSender : IMailSender
    {
        public int Calls { get; private set; }

        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new SentMail("pending", "t-" + Calls, $"<{Calls}@mail.gmail.com>"));
        }
    }

    internal sealed class MemoryCampaign(List<LeadRecord> leads) : ILeadStore, IEmailLog
    {
        public List<EmailRecord> Emails { get; } = [];

        public Dictionary<long, string> Blocked { get; } = [];

        public int Reads { get; private set; }

        public Task<IReadOnlyList<LeadRecord>> OpenAsync(CancellationToken ct)
        {
            Reads++;
            return Task.FromResult<IReadOnlyList<LeadRecord>>([.. leads.Where(l => !Blocked.ContainsKey(l.Id))]);
        }

        public Task BlockAsync(long leadId, string reason, CancellationToken ct)
        {
            Blocked[leadId] = reason;
            return Task.CompletedTask;
        }

        public Task MarkUnverifiedAsync(long leadId, string reason, CancellationToken ct) => Task.CompletedTask;

        public Task SaveAsync(int companyId, SpoolLead lead, bool? mx, int strength, string inputsHash, string? blocked, string run, DateTimeOffset at, CancellationToken ct) => Task.CompletedTask;

        /// <summary>The oldest day SQL's `datetime` holds; the client refuses an earlier one before the query is sent.</summary>
        public static readonly DateOnly SqlFloor = new(1753, 1, 1);

        public Task<IReadOnlyList<LoggedEmail>> SinceAsync(DateOnly centralDay, CancellationToken ct)
        {
            Reads++;
            // The log holds SQL's range, so a pass that asks for a day SQL cannot carry fails here as it would in Azure.
            ArgumentOutOfRangeException.ThrowIfLessThan(centralDay, SqlFloor);
            return Task.FromResult<IReadOnlyList<LoggedEmail>>([.. Emails.Where(e => e.CentralDay >= centralDay).Select(e => new LoggedEmail(e.LeadId, e.Key, e.ParentKey, e.Company, e.CentralDay, e.Shadow)
            {
                To = e.To, Touch = e.Touch, Template = e.TemplateId + "-" + e.TemplateVersion, Subject = e.Subject, ThreadId = e.GmailThreadId,
                RfcMessageId = e.RfcMessageId, SentAt = e.SentAt,
            })]);
        }

        public Task<IReadOnlyList<DateOnly>> OnDaysAsync(CancellationToken ct)
        {
            Reads++;
            return Task.FromResult<IReadOnlyList<DateOnly>>([.. Emails.Where(e => !e.Shadow).Select(e => e.CentralDay).Distinct()]);
        }

        public Task<int> CountAsync(DateOnly centralDay, bool shadow, CancellationToken ct) => Task.FromResult(Emails.Count(e => e.CentralDay == centralDay && e.Shadow == shadow));

        /// <summary>
        /// The columns of EmailsSent's unique index on real sends, read from the SQL project, so a write the table refuses
        /// fails here as it does in Azure (heal-w12-campaignsend-20261126: five mornings sent and then failed on this key).
        /// </summary>
        public static readonly IReadOnlyList<string> SentKey = SentKeyColumns();

        public Task<long> WriteAsync(EmailRecord email, CancellationToken ct)
        {
            if (!email.Shadow && Emails.Any(e => !e.Shadow && SentKey.All(column => SameValue(column, e, email))))
            {
                throw new InvalidOperationException($"Cannot insert duplicate key row in object 'campaign.EmailsSent' with unique index 'IX_EmailsSent_Lead_Touch_Sent' ({string.Join(", ", SentKey)}).");
            }
            Emails.Add(email.GmailMessageId is null ? email : email with { GmailMessageId = "m-" + email.LeadId });
            Writes.Add(Emails.Count);
            return Task.FromResult((long)Emails.Count);
        }

        /// <summary>The id of each write, in order; a row's id is its place in <see cref="Emails"/> plus one.</summary>
        public List<long> Writes { get; } = [];

        /// <summary>Why a recorded send was marked not sent, by id.</summary>
        public Dictionary<long, string> NotSent { get; } = [];

        public Task<IReadOnlyList<UnstampedEmail>> UnstampedAsync(DateTimeOffset since, CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<UnstampedEmail>>([.. Emails.Select((e, i) => (e, Id: (long)i + 1))
                .Where(x => !x.e.Shadow && x.e.GmailMessageId is null && x.e.SentAt >= since)
                .Select(x => new UnstampedEmail(x.Id, x.e.LeadId, x.e.To, x.e.Subject, x.e.SentAt))]);

        public Task StampAsync(long emailId, SentMail sent, CancellationToken ct)
        {
            var row = Emails[(int)emailId - 1];
            if (row.GmailMessageId is null)
            {
                // The same id the write gave a sent row before the order changed, so the older tests read as they did.
                Emails[(int)emailId - 1] = row with { GmailMessageId = sent.MessageId == "pending" ? "m-" + row.LeadId : sent.MessageId, GmailThreadId = sent.ThreadId, RfcMessageId = sent.RfcMessageId };
            }
            return Task.CompletedTask;
        }

        public Task MarkNotSentAsync(long emailId, string reason, CancellationToken ct)
        {
            var row = Emails[(int)emailId - 1];
            if (!row.Shadow && row.GmailMessageId is null)
            {
                Emails[(int)emailId - 1] = row with { Shadow = true };
                NotSent[emailId] = reason;
            }
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<SentThread>> SentThreadsAsync(DateOnly centralDay, CancellationToken ct) => Task.FromResult<IReadOnlyList<SentThread>>([]);

        public Task MarkBouncedAsync(long emailId, string reason, CancellationToken ct) => Task.CompletedTask;

        public Task MarkReplyAsync(string gmailThreadId, DateTimeOffset at, CancellationToken ct) => Task.CompletedTask;

        private static IReadOnlyList<string> SentKeyColumns()
        {
            string sql = File.ReadAllText(Path.Combine(CampaignSqlTests.Root(), "functions", "JobHunt.Database", "Tables", "EmailsSent.sql"));
            var index = System.Text.RegularExpressions.Regex.Match(sql, @"CREATE UNIQUE INDEX \[IX_EmailsSent_Lead_Touch_Sent\] ON \[campaign\]\.\[EmailsSent\] \(([^)]+)\) WHERE \[Shadow\] = 0;");
            Assert.True(index.Success, "EmailsSent.sql has no unique index on real sends");
            return [.. index.Groups[1].Value.Split(',').Select(c => c.Trim().Trim('[', ']'))];
        }

        // The database's collation reads text without case, so pat@ and Pat@ are one address to the index.
        private static bool SameValue(string column, EmailRecord a, EmailRecord b)
        {
            var property = typeof(EmailRecord).GetProperty(column) ?? throw new InvalidOperationException("EmailRecord has no " + column);
            object? x = property.GetValue(a), y = property.GetValue(b);
            return x is string s && y is string t ? string.Equals(s, t, StringComparison.OrdinalIgnoreCase) : Equals(x, y);
        }
    }
}

/// <summary>A mutable copy of a lead for the tests to change one field at a time.</summary>
internal sealed class LeadRecordBuilder
{
    public long Id { get; set; }
    public char Track { get; set; }
    public required CompanyRecord Company { get; set; }
    public string CompanyName { get; set; } = "";
    public string? RoleTitle { get; set; }
    public string WhatTheyDo { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string ContactName { get; set; } = "";
    public string ContactTitle { get; set; } = "";
    public string? ContactEmail { get; set; }
    public string? EmailSource { get; set; }
    public bool? MxChecked { get; set; }
    public DateTimeOffset? AppliedAt { get; set; }
    public DateOnly FirstSeen { get; set; }
    public string? RefCode { get; set; }
    public string? ResumeLink { get; set; }
    public string? SiteLink { get; set; }
    public string? GitHubLink { get; set; }
    public string? LinkedInLink { get; set; }
    public string? AboutLink { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public string? CreatedBy { get; set; }
    public int Touches { get; set; }
    public string? PostingUrl { get; set; }
    public string? AskFor1 { get; set; }
    public string? AskFor2 { get; set; }
    public string? ProofKey { get; set; }
    // Every older test pins the remote wording ("Remote {RoleTitle}"), so its role reads remote; RemoteWordsTests sets its own read, null included.
    public RoleRead? Arrangement { get; set; } = RemoteWordsTests.Remote;

    public LeadRecord Build() => new()
    {
        Id = Id,
        Company = Company,
        Track = Track,
        CompanyName = CompanyName,
        RoleTitle = RoleTitle,
        WhatTheyDo = WhatTheyDo,
        FirstName = FirstName,
        ContactName = ContactName,
        ContactTitle = ContactTitle,
        ContactEmail = ContactEmail,
        EmailSource = EmailSource,
        MxChecked = MxChecked,
        AppliedAt = AppliedAt,
        FirstSeen = FirstSeen,
        RefCode = RefCode,
        ResumeLink = ResumeLink,
        SiteLink = SiteLink,
        GitHubLink = GitHubLink,
        LinkedInLink = LinkedInLink,
        AboutLink = AboutLink,
        CreatedAt = CreatedAt,
        CreatedBy = CreatedBy,
        Touches = Touches,
        PostingUrl = PostingUrl,
        AskFor1 = AskFor1,
        AskFor2 = AskFor2,
        ProofKey = ProofKey,
        Arrangement = Arrangement,
    };
}
