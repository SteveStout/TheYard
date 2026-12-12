using System.Text.RegularExpressions;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// Two real days of the inbox pass's leads files (nightly/leads-2026-11-04.md and leads-2026-11-05.md, copied from the
/// share at 13:20 CST on 11/5), every row the Function wrote re-filtered: the old remote rule (the word remote in the
/// location or the title) against the new one (that word, or a location that is the country alone), both with an
/// empty tracker so only the remote rule and the band move. The numbers asserted here are the before and after the
/// 11/05 jobs lane's DONE note quotes; from RULE 76's amendment of 30 November every US lead passes wherever it sits
/// (UsPlace), so the new counts are 60 and 43, every row they add a US place or a company name in the location. The rows the digest header shifted are counted too: the file shows them with the
/// header in the Title column, and the parser now skips that line.
/// </summary>
public sealed partial class LeadsFixtureTests
{
    private static string Fixture(string name)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string path = Path.Combine(dir.FullName, "functions", "jobhunt.Tests", "Fixtures", "leads", name);
            if (File.Exists(path))
            {
                return File.ReadAllText(path);
            }
        }
        throw new InvalidOperationException("Fixtures/leads/" + name + " not found above " + AppContext.BaseDirectory);
    }

    /// <summary>Every row of the Function's own tables (six cells, a link, a filter verdict), as the file holds them.</summary>
    private static List<(Lead Lead, string Verdict)> Rows(string text)
    {
        var rows = new List<(Lead, string)>();
        foreach (string line in text.Split('\n'))
        {
            string[] cells = line.Trim().Trim('|').Split(" | ").Select(c => c.Trim()).ToArray();
            if (cells.Length != 6 || !cells[3].StartsWith("https://", StringComparison.Ordinal))
            {
                continue;
            }
            string where = cells[2];
            int band = where.IndexOf("; band ", StringComparison.Ordinal);
            var lead = new Lead(cells[0], cells[1], band < 0 ? where : where[..band], cells[3], cells[4]) { Band = band < 0 ? null : where[(band + 7)..] };
            rows.Add((lead, cells[5]));
        }
        return rows;
    }

    [Theory]
    [InlineData("leads-2026-11-04.md", 74, 12, 9, 11, 60)]
    [InlineData("leads-2026-11-05.md", 49, 15, 7, 12, 43)]
    public void Every_row_re_filtered_passes_more_on_the_new_remote_rule(string name, int rows, int filePass, int shifted, int oldPass, int newPass)
    {
        var all = Rows(Fixture(name));
        Assert.Equal(rows, all.Count);
        Assert.Equal(filePass, all.Count(r => r.Verdict == "pass"));
        Assert.Equal(shifted, all.Count(r => r.Lead.Title.StartsWith("Your job alert for", StringComparison.Ordinal)));

        var today = new DateOnly(2026, 11, 5);
        var judged = LeadsFilter.Judge(all.Select(r => r.Lead), [], [], today);
        int before = judged.Count(j => OldRemote().IsMatch(j.Lead.Location + " " + j.Lead.Title)
            && !(BoardAlerts.TopOfBand(j.Lead.Band) is { } top && top < LeadsFilter.Floor));
        Assert.Equal(oldPass, before);
        Assert.Equal(newPass, judged.Count(j => j.Failed is null));
    }

    [Fact]
    public void The_digest_header_is_skipped_and_counted_and_the_columns_stay_in_place()
    {
        // The plain text LinkedIn sent on 11/4 07:46 UTC (Gmail 1a1a585e7a5281ed), its tracking cut: the header line has no link.
        const string text = "Your job alert for lead dotnet developer in United States\nPrincipal Engineer, New Products\nPetDesk\nUnited States\nTop applicant\nView job: https://www.linkedin.com/comm/jobs/view/4485454908/?trackingId=x\n\n---------------------------------------------------------\n\nFull Stack Developer Lead\nSupplyLogic\nUnited States\nTop applicant\nApply with resume & profile\nView job: https://www.linkedin.com/comm/jobs/view/4483987515/?trackingId=y\n\n---------------------------------------------------------\n\nSee all jobs on LinkedIn: https://www.linkedin.com/comm/jobs/search-results/?keywords=x\n";
        var (leads, unread) = LinkedInAlert.Read(text, "1a1a585e7a5281ed");
        Assert.Equal(0, unread);
        Assert.Equal(1, LinkedInAlert.DigestHeaders(text));
        Assert.Equal(new Lead("PetDesk", "Principal Engineer, New Products", "United States", "https://www.linkedin.com/jobs/view/4485454908/", "1a1a585e7a5281ed"), leads[0]);
        Assert.Equal(("SupplyLogic", "Full Stack Developer Lead", "United States"), (leads[1].Company, leads[1].Title, leads[1].Location));
        Assert.All(LeadsFilter.Judge(leads, [], [], new DateOnly(2026, 11, 5)), j => Assert.Null(j.Failed));
    }

    [Fact]
    public void The_other_alerts_sections_and_the_single_job_opener_keep_every_column_in_place()
    {
        // The plain text of two digests LinkedIn sent on 12/10 (Gmail 1a260a24fe6f8f6f and 1a262c04d583ed60), their tracking cut.
        // Each opens "Hi Steven," over "<Company> is hiring for a <Role> role. This is based on your alert for ...", then
        // "New jobs from your other alerts" and one section per alert under an HTML header line ("<strong ...>staff
        // engineer</strong> jobs in United States") that follows the last section's Edit alert link. The 12/11 jobs lane
        // found five rows with the role in Company, that header in Title and the employer in Location, and the apply run a
        // sixth with "Hi Steven," as its title.
        var leads = new List<Lead>();
        int unread = 0;
        foreach (var (name, id) in new[] { ("linkedin-digest-2026-12-10.txt", "1a260a24fe6f8f6f"), ("linkedin-digest-2026-12-10-b.txt", "1a262c04d583ed60") })
        {
            var (found, missed) = LinkedInAlert.Read(Fixture(name), id);
            leads.AddRange(found);
            unread += missed;
        }

        Assert.Equal(0, unread);
        Assert.Equal(24, leads.Count);
        Assert.All(leads, lead => Assert.DoesNotMatch(@"<strong|^Hi \w+,$|is hiring for|^New jobs from|\bjobs in\b", lead.Company + "\n" + lead.Title));
        (string Link, string Company, string Title)[] shifted =
        [
            ("4490822347", "Astrana Health", "Staff Software Engineer"),
            ("4474130071", "Grainger", "Full Stack Tech Lead"),
            ("4491831416", "AbsenceSoft", "Software Engineer IV/Tech Lead - Platform"),
            ("4412165121", "NextPatient", "Staff Software Engineer"),
            ("4491440072", "Affirm", "Manager, Software Engineering (Code Standards)"),
            ("4484249818", "Cogency Global Inc.", "Development Lead, Platform Modernization"),
        ];
        foreach (var (link, company, title) in shifted)
        {
            Assert.All(leads.Where(l => l.Link == $"https://www.linkedin.com/jobs/view/{link}/"), l => Assert.Equal((company, title), (l.Company, l.Title)));
            Assert.Contains(leads, l => l.Link == $"https://www.linkedin.com/jobs/view/{link}/");
        }
        Assert.Equal("New Jersey, United States", leads.Single(l => l.Company == "Cogency Global Inc.").Location);
        var first = leads.Single(l => l.Link == "https://www.linkedin.com/jobs/view/4497481404/");
        Assert.Equal(("Errikos", "Staff Software Engineering Manager", "Salt Lake City, UT"), (first.Company, first.Title, first.Location));
    }

    [Fact]
    public void A_block_with_too_few_lines_under_a_header_is_still_counted_and_skipped()
    {
        const string text = "New jobs from your other alerts\n<strong class=\"font-bold\">lead developer</strong> jobs in St Louis\nNextPatient\nView job: https://www.linkedin.com/comm/jobs/view/4412165121/?trackingId=x\n";
        var (leads, unread) = LinkedInAlert.Read(text, "m");
        Assert.Empty(leads);
        Assert.Equal(1, unread);
    }

    [Theory]
    [InlineData("United States", true)]
    [InlineData("US", true)]
    [InlineData("USA", true)]
    [InlineData("Anywhere in the US", true)]
    [InlineData("United States (Remote)", true)]
    [InlineData("Remote", true)]
    [InlineData("Michigan, United States", false)]
    [InlineData("St Louis, MO", false)]
    [InlineData("New York, NY", false)]
    public void A_location_that_is_the_country_alone_reads_as_remote(string location, bool remote) =>
        Assert.Equal(remote, LeadsFilter.IsRemote(new Lead("Acme", "Staff Engineer", location, "https://l/1/", "m")));

    [GeneratedRegex(@"\bremote\b", RegexOptions.IgnoreCase)]
    private static partial Regex OldRemote();
}
