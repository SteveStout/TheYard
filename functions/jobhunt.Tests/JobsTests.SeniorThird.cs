using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The senior third (SeniorMix): after the picker's own rank, a Senior role whose band tops at $180,000 or more holds
/// about one place in three while any are left; a Senior under that line fails the floor as it always did; a day with
/// no such role keeps its order; and an onsite US role is never failed for its location (RULE 76).
/// </summary>
public sealed partial class JobsTests
{
    private static Candidate Seat(string company, string title, int? band, int age, string location = "Remote, US", string stance = "Remote") =>
        Role(title: title, company: company, location: location, stance: stance, band: band, age: age) with { Url = $"https://job-boards.greenhouse.io/{company.ToLowerInvariant()}/jobs/1" };

    [Fact]
    public async Task Nine_eligible_roles_put_a_Senior_role_that_pays_in_the_first_three_places_and_hold_the_170K_Senior_to_the_floor()
    {
        using var scratch = new Scratch();
        var postings = new Feed(true)
        {
            Rows =
            {
                (1, Seat("Low", "Senior Software Engineer", 170_000, 0)),
                (2, Seat("Alpha", "Staff Software Engineer", 210_000, 1)),
                (3, Seat("Bravo", "Staff Software Engineer", 210_000, 2)),
                (4, Seat("Charlie", "Staff .NET Engineer", 210_000, 3)),
                (5, Seat("Delta", "Staff Platform Engineer", 210_000, 4)),
                (6, Seat("Echo", "Staff Backend Engineer", 210_000, 5)),
                (7, Seat("Foxtrot", "Senior Software Engineer", 190_000, 6)),
                (8, Seat("Golf", "Sr. Software Engineer II", 200_000, 7)),
                (9, Seat("Hotel", "Senior .NET Engineer", 185_000, 8)),
            },
        };

        await new JobsPick(scratch.Store, postings, new Tracker([]), new NoForms(), new Fixed(Night)).RunAsync(CancellationToken.None);
        var lines = scratch.Text("nightly/jobs-candidates-2026-11-06.tsv").Split('\n');
        var passed = lines.Skip(2).TakeWhile(l => l != "# FAILED").Select(l => l.Split('\t')[1]).ToList();

        Assert.Equal(["Alpha", "Bravo", "Foxtrot", "Charlie", "Delta", "Golf", "Echo", "Hotel"], passed);
        Assert.Contains(lines.SkipWhile(l => l != "# FAILED"), l => l.Contains("\tLow\t", StringComparison.Ordinal) && l.EndsWith("senior, band tops at $170,000", StringComparison.Ordinal));
    }

    [Fact]
    public void The_mix_only_orders_a_list_and_leaves_one_with_no_Senior_role_that_pays_as_it_was()
    {
        string[] staff = ["Staff A", "Staff B", "Staff C", "Senior Manager D", "Senior Staff E"];
        Assert.Equal(staff, SeniorMix.Order(staff, s => SeniorMix.Counts(s, 250_000)));

        string[] ranked = ["S1", "S2", "O1", "S3", "O2"];
        Assert.Equal(["S1", "O1", "O2", "S2", "S3"], SeniorMix.Order(ranked, s => s.StartsWith('S')));
        Assert.Equal(["O1", "O2", "S1"], SeniorMix.Order(["O1", "O2", "S1"], s => s.StartsWith('S')));
        Assert.Equal(["S1", "S2"], SeniorMix.Order(["S1", "S2"], s => s.StartsWith('S')));
        Assert.Empty(SeniorMix.Order(Array.Empty<string>(), _ => true));
    }

    [Theory]
    [InlineData("Senior Software Engineer", 180_000, true)]
    [InlineData("Sr. Software Engineer III", 230_000, true)]
    [InlineData("Senior Software Engineer", 179_999, false)]
    [InlineData("Senior Software Engineer", null, false)]
    [InlineData("Senior Engineering Manager", 250_000, false)]
    [InlineData("Senior Staff Software Engineer", 250_000, false)]
    [InlineData("Staff Software Engineer", 250_000, false)]
    public void Only_a_Senior_title_with_a_band_topping_180K_counts_toward_the_third(string title, int? band, bool counts) =>
        Assert.Equal(counts, SeniorMix.Counts(title, band));

    [Theory]
    [InlineData("$190,000-$230,000", 230_000)]
    [InlineData("$185K - $240K, Ashby compensation field", 240_000)]
    [InlineData("$160000 to $205000", 205_000)]
    [InlineData("LCA 2026, Senior Engineer, $193,400, read 02:07 CST. PASS", 193_400)]
    [InlineData("$45/hour or $1,200,000 equity", null)]
    [InlineData("RANGE Q FIRST", null)]
    [InlineData("", null)]
    public void A_band_cell_reads_as_its_highest_yearly_figure(string cell, int? top) =>
        Assert.Equal(top, SeniorMix.BandTop(cell));

    [Fact]
    public async Task An_onsite_US_Senior_role_that_pays_passes_every_gate_and_is_ranked_not_failed()
    {
        using var scratch = new Scratch();
        var onsite = Seat("Kilo", "Senior Software Engineer", 195_000, 2, location: "Chicago, IL", stance: "Onsite");
        Assert.Null(JobsGates.Judge(onsite, [], [], Today).Failed);
        var postings = new Feed(true) { Rows = { (1, Seat("Lima", "Staff Software Engineer", 210_000, 1)), (2, onsite) } };

        await new JobsPick(scratch.Store, postings, new Tracker([]), new NoForms(), new Fixed(Night)).RunAsync(CancellationToken.None);
        var passed = scratch.Text("nightly/jobs-candidates-2026-11-06.tsv").Split('\n').Skip(2).TakeWhile(l => l != "# FAILED").Select(l => l.Split('\t')).ToList();

        Assert.Equal(["Lima", "Kilo"], passed.Select(r => r[1]));
        Assert.Equal("onsite: Chicago, IL", passed[1][10]);
    }
}
