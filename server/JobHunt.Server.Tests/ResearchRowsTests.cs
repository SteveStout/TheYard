using JobHunt.Domain.Shared.Companies;

namespace JobHunt.Server.Tests;

/// <summary>
/// The invites worklist fills the day's room from the research list of companies that hire remote .NET engineers after every
/// other row, so a day with no applications and no postings still sends to its room; a research row never takes a paired
/// row's place, never passes the room, and never goes to a former employer, a staffing firm, a BLACKLIST.md company or a
/// company that already holds a named person this week. Made-up companies on the Morning's fake share (RULE 79).
/// </summary>
public sealed class ResearchRowsTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);
    private const string Queue = "linkedin-proof/QUEUE-hotmgr-2026-12-10.md";
    private const string Posting = "https://jobs.ashbyhq.com/pairco/11111111-2222-3333-4444-555555555555";
    private const string Note = "{0},\n\nYour platform work caught my eye. I cut release cycle time 50% on one .NET platform.\n\ntheyard.stevenstout.biz/?r=[code]\n\nWould it be a bad idea to connect?\n\nThanks,\nSteve";

    private static string Row(string company, string domain, string date = "2026-11-20", string why = "remote Senior .NET Engineer posting (C#, Azure), US remote") =>
        $"{company}\t{domain}\t150\thttps://jobs.lever.co/{domain.Split('.')[0]}/abc\t{date}\t{why}\n";

    private static string List(params string[] rows) => "Company\tDomain\tSize\tEvidenceUrl\tEvidenceDate\tWhy\n" + string.Concat(rows);

    private static string Block(int number, string person, string company, string posting = "") =>
        $"### {number}. {person}, {company} (VP Engineering). Code [code].\n- Profile: https://www.linkedin.com/in/{person.ToLowerInvariant().Replace(' ', '-')}\n- Hot: B\n"
        + (posting.Length > 0 ? $"- Posting: {posting}\n" : string.Empty)
        + "\n```\n" + string.Format(System.Globalization.CultureInfo.InvariantCulture, Note, person.Split(' ')[0]) + "\n```\n\n";

    private static Morning Bare(string extraRows = "")
    {
        var morning = new Morning(_ => throw new InvalidOperationException("no lane runs in this test"), Fixture.Read("tracker.csv") + extraRows);
        foreach (string queue in morning.Share.Files.Keys.Where(path => path.StartsWith("linkedin-proof/QUEUE-", StringComparison.Ordinal)).ToList())
        {
            morning.Share.Files.Remove(queue);
        }
        return morning;
    }

    private static async Task<Worklist> BuildAsync(Morning morning, int room) =>
        await new WorklistBuilder(morning.Share, morning.Minter, new FakeProse(), morning.Resumes, morning.Config)
            .InvitesAsync(await new DayReader(morning.Share).ReadAsync(Today, default), room, dry: false, default);

    [Fact]
    public async Task A_day_with_no_application_and_no_posted_row_fills_its_room_from_the_research_list()
    {
        var morning = Bare();
        morning.Share.Files[ResearchList.Path] = List(Row("Alder Health", "alderhealth.com"), Row("Birch Ledger", "birchledger.com"), Row("Cedar Freight", "cedarfreight.com"), Row("Dogwood Pay", "dogwoodpay.com"));

        Worklist list = await BuildAsync(morning, 3);

        Assert.Equal(3, list.Rows.Count);
        Assert.All(list.Rows, row => Assert.Equal(string.Empty, row.Person));
        Assert.All(list.Rows, row => Assert.StartsWith(ResearchList.Path + ":", row.Source, StringComparison.Ordinal));
        string text = list.Texts[list.Rows[0].Row];
        Assert.StartsWith("[First name],\n\nYour team hires remote engineers for .NET, C# and Azure work; same stack I build on.", text, StringComparison.Ordinal);
        Assert.Matches(@"theyard\.stevenstout\.biz/\?r=[a-z0-9]{6}\n", text);
        Assert.Contains(list.Dropped, line => line.What.StartsWith("1 research company", StringComparison.Ordinal) && line.Reason.StartsWith("over the day's room", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Research_rows_come_after_every_queued_row_and_never_pass_the_room()
    {
        var morning = Bare("9001,NA,Pair Co,Ashby,12/10/2026,,\"APPLICATION SUBMITTED by Claude. Page " + Posting + ". | MATCH:8 T1\"\n");
        morning.Share.Files[Queue] = "> RULES FIRST\n\n# QUEUE-hotmgr-2026-12-10\n\n" + Block(1, "Cora Cold", "Cold Co") + Block(2, "Pia Paired", "Pair Co", Posting);
        morning.Share.Files[ResearchList.Path] = List(Row("Alder Health", "alderhealth.com"), Row("Birch Ledger", "birchledger.com"), Row("Cedar Freight", "cedarfreight.com"));

        Worklist small = await BuildAsync(morning, 1);
        Assert.Equal("Pia Paired", Assert.Single(small.Rows).Person);

        Worklist list = await BuildAsync(morning, 3);
        Assert.Equal(["Pia Paired", "Cora Cold", string.Empty], list.Rows.Select(row => row.Person));
        Assert.Equal("Alder Health", list.Rows[2].Company);
    }

    [Fact]
    public async Task An_excluded_company_never_makes_a_row()
    {
        var morning = Bare("9002,Nell Named,Elm Works,LinkedIn,12/8/2026,,\"LINKEDIN MESSAGE SENT by Claude. Code zzz111.\"\n");
        morning.Share.Files[ResearchList.Path] = List(
            Row("Conway Investment Research", "conwayis.com"), Row("Storee Construction", "storee.com"), Row("Ace Staffing Group", "acestaffing.com"),
            Row("PetDesk", "petdesk.com"), Row("Elm Works", "elmworks.com"), Row("Old Oak", "oldoak.com", date: "2026-07-01"), Row("Good Pine", "goodpine.com"));

        Worklist list = await BuildAsync(morning, 10);

        Assert.Equal("Good Pine", Assert.Single(list.Rows).Company);
        Assert.Contains(list.Dropped, line => line.What.Contains("Elm Works", StringComparison.Ordinal) && line.Reason.StartsWith("the company already holds a named contact this week (Count 9002)", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("remote .NET engineer, US remote", ".NET")]
    [InlineData("remote C# developer on Azure", "C# and Azure")]
    [InlineData("remote backend engineer", ".NET")]
    public void The_hook_names_the_stack_the_evidence_shows(string why, string stack) =>
        Assert.Equal(stack, ResearchRows.Stack(why));

    [Fact]
    public void The_list_reads_its_rows_and_keeps_one_a_company_newest_first()
    {
        string tsv = List(Row("Alder Health", "alderhealth.com", "2026-10-01"), "broken\trow\n", Row("Alder Health", "AlderHealth.com", "2026-11-30"), Row("Birch Ledger", "birchledger.com", "2026-11-01"));

        var usable = ResearchList.Usable(tsv, Today);

        Assert.Equal(["Alder Health", "Birch Ledger"], usable.Select(company => company.Company));
        Assert.Equal(new DateOnly(2026, 11, 30), usable[0].EvidenceDate);
        Assert.Equal(4, usable[0].Line);
        Assert.Empty(ResearchList.Usable(null, Today));
    }

}
