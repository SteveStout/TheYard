using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// Where each candidate was first discovered (DiscoverySources): a posting the scan read carries its board's feed, or
/// the seed that brought its board onto the watchlist; an alert carries the board that sent it; anything else reads
/// unknown; and the picker writes the value on every row of the candidates file, passed and failed.
/// </summary>
public sealed partial class JobsTests
{
    private const string Seeds = "CompanyKey\tCompany\tBoardKind\tBoardToken\tSource\r\njoinmoxie.com\tMoxie\tashby\tMoxie\twellfound\r\nhooli.com\tHooli\tgreenhouse\thooli\tjob-boards.md\r\nglobex.com\tGlobex\tworkday\tglobex\twellfound\r\n";

    [Theory]
    [InlineData("greenhouse", "acme", "feed", "greenhouse-feed")]
    [InlineData("lever", "acme", "feed", "lever-feed")]
    [InlineData("ashby", "moxie", "feed", "wellfound")]
    [InlineData("ashby", "MOXIE", "feed", "wellfound")]
    [InlineData("workday", "acme", "feed", "unknown")]
    [InlineData("LinkedIn digest", "", "alert", "linkedin-alert")]
    [InlineData("alerts@ziprecruiter.com", "", "alert", "ziprecruiter-alert")]
    [InlineData("Ladders", "", "alert", "ladders-alert")]
    [InlineData("Built In", "", "alert", "builtin-alert")]
    [InlineData("team@hi.wellfound.com", "", "alert", "wellfound")]
    [InlineData("hello@mail.remotehunter.com", "", "alert", "unknown")]
    [InlineData("employer-page", "Beemo Automation", "page", "employer-page")]
    [InlineData("LinkedIn digest", "", "page", "unknown")]
    public void A_role_s_discovery_source_is_its_seed_its_feed_or_its_alert_and_never_a_guess(string kind, string token, string confirmed, string source)
    {
        var seeded = DiscoverySources.SeededBoards([Seeds]);
        var role = Role(confirmed: confirmed) with { BoardKind = kind, BoardToken = token };

        Assert.Equal(source, DiscoverySources.Of(role, seeded));
        Assert.Contains(source, DiscoverySources.Values);
    }

    [Fact]
    public void Only_a_seed_named_in_a_boards_inbox_row_s_Source_cell_marks_a_board_the_scan_reads()
    {
        var seeded = DiscoverySources.SeededBoards([Seeds, "", "not\ta\trow"]);

        Assert.Equal([(("ashby", "moxie"), "wellfound")], seeded.Select(s => (s.Key, s.Value)));
        Assert.Equal(DiscoverySources.Values.Count, DiscoverySources.Values.Distinct(StringComparer.Ordinal).Count());
        Assert.All(DiscoverySources.Seeds, seed => Assert.Contains(seed, DiscoverySources.Values));
    }

    [Fact]
    public async Task The_picker_writes_the_discovery_source_on_every_passed_and_failed_row()
    {
        using var scratch = new Scratch();
        scratch.Write("campaign/boards-inbox/merged/20261202-010010-20261201-0930-wellfound-sources1130.tsv", Seeds);
        scratch.Write("campaign/boards-inbox/merged/notes.txt", "ashby\tacme\twellfound");
        scratch.Write("nightly/leads-2026-11-06.md", "\n## 1a1a | LinkedIn digest, x | 2026-11-06 01:10 Central | s | 1 requisitions\n\n| Company | Title | Location / remote line as written | Link | Source Gmail id | Filter |\n|---|---|---|---|---|---|\n| Globex | Staff .NET Engineer | United States | https://www.linkedin.com/jobs/view/2/ | 1a1a | pass |\n");
        var postings = new Feed(true)
        {
            Rows =
            {
                (1, Role() with { BoardToken = "acme" }),
                (2, Role(title: "Lead .NET Engineer", company: "Moxie") with { BoardKind = "ashby", BoardToken = "moxie", Url = "https://jobs.ashbyhq.com/Moxie/1" }),
                (3, Role(title: "Software Engineer II", company: "Initech") with { BoardToken = "initech", Url = "https://job-boards.greenhouse.io/initech/jobs/3" }),
            },
        };

        await new JobsPick(scratch.Store, postings, new Tracker([]), new NoForms(), new Fixed(Night)).RunAsync(CancellationToken.None);
        string[] lines = scratch.Text("nightly/jobs-candidates-2026-11-06.tsv").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        int at = JobsFiles.Columns.ToList().IndexOf("DiscoverySource");
        var passed = lines.Skip(2).TakeWhile(l => l != "# FAILED").Select(l => l.Split('\t')).ToDictionary(r => r[1], r => r[at]);
        string[] failed = lines.SkipWhile(l => l != "# FAILED").Skip(2).Single().Split('\t');

        Assert.Equal("DiscoverySource", JobsFiles.Columns[^1]);
        Assert.Equal(new Dictionary<string, string> { ["Acme"] = "greenhouse-feed", ["Moxie"] = "wellfound", ["Globex"] = "linkedin-alert" }, passed);
        Assert.Equal(("Initech", "greenhouse-feed", "level Mid"), (failed[1], failed[at], failed[^1]));
    }
}
