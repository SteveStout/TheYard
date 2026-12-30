using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// A Senior posting whose band is written only in its text: most of the board rows one night's picker failed "senior, no
/// band" printed a range in the posting (ADR-125, the addendum on the apply order), and the gate never read it because
/// the text was read only for rows that had already passed. The picker now reads the text of a row
/// failed for that reason alone and takes the range it names; the floor, the gate and every other row are as they were.
/// </summary>
public sealed partial class JobsTests
{
    [Theory]
    [InlineData("The base salary range for this role is $180,000\u2014$215,000 USD per year.", 180_000, 215_000)]
    [InlineData("Pay: $185K - $240K, plus equity.", 185_000, 240_000)]
    [InlineData("Zone 1: $190,000 to $230,000. Zone 2: $171,000 to $207,000.", 171_000, 230_000)]
    [InlineData("A $5 billion company with a $50,000 sign-on bonus.", null, null)]
    [InlineData("Contract at $60 - $80 per hour.", null, null)]
    [InlineData("No pay is published.", null, null)]
    [InlineData("Base salary: $140,000 - $160,000 per year. Equity grant: $190,000 - $220,000 over four years.", 140_000, 160_000)]
    [InlineData("Salary: $180,000 - $215,000 CAD per year.", null, null)]
    [InlineData("Salary: CA$180,000 - CA$215,000 per year.", null, null)]
    [InlineData("Salary: US$180,000 - US$215,000 per year.", 180_000, 215_000)]
    [InlineData("Salary: $180,000.00 - $215,000.00 per year.", 180_000, 215_000)]
    [InlineData("Salary: $180,000 - $2150000 per year.", null, null)]
    [InlineData("Salary: $50,000 - $10,000,000,000 per year.", null, null)]
    public void A_posting_s_text_band_is_a_dollar_range_and_nothing_else(string text, int? low, int? top)
    {
        var band = PostingBand.FromText(text);
        Assert.Equal(low, band?.Min);
        Assert.Equal(top, band?.Max);
    }

    [Fact]
    public void Only_a_Senior_row_with_no_band_takes_its_text_s_band()
    {
        const string Text = "C# and .NET on Azure. The salary range is $190,000 - $215,000.";
        Assert.Equal(215_000, JobsGates.WithText(Role(title: "Senior Software Engineer", band: null), Text).BandMax);
        Assert.Equal(190_000, JobsGates.WithText(Role(title: "Senior Software Engineer", band: null), Text).BandMin);
        Assert.Equal(200_000, JobsGates.WithText(Role(title: "Senior Software Engineer", band: 200_000), Text).BandMax);
        Assert.Null(JobsGates.WithText(Role(title: "Staff Software Engineer", band: null), Text).BandMax);
        Assert.Equal(Text, JobsGates.WithText(Role(title: "Staff Software Engineer", band: null), Text).Text);
    }

    [Fact]
    public async Task A_Senior_posting_failed_for_no_band_has_its_text_read_and_passes_on_the_band_it_prints()
    {
        using var scratch = new Scratch();
        var postings = new Feed(true)
        {
            Rows =
            {
                (1, Seat("Examplebill", "Senior Software Engineer (Billing)", null, 1)),
                (2, Seat("Examplelow", "Senior Software Engineer", null, 1)),
                (3, Seat("Examplenone", "Senior Software Engineer", null, 1)),
            },
            Texts =
            {
                [1] = "C# and .NET on Azure. The base salary range is $180,000 - $215,000.",
                [2] = "C# and .NET on Azure. The base salary range is $140,000 - $160,000.",
                [3] = "C# and .NET on Azure. Competitive pay.",
            },
        };

        await new JobsPick(scratch.Store, postings, new Tracker([]), new NoForms(), new Fixed(Night)).RunAsync(CancellationToken.None);
        var lines = scratch.Text("nightly/jobs-candidates-2026-11-06.tsv").Split('\n');

        Assert.Contains(lines.TakeWhile(l => l != "# FAILED"), l => l.Contains("\tExamplebill\t", StringComparison.Ordinal) && l.Contains("\t$180,000-$215,000\tPASS\t", StringComparison.Ordinal));
        Assert.Contains(lines.SkipWhile(l => l != "# FAILED"), l => l.Contains("\tExamplelow\t", StringComparison.Ordinal) && l.EndsWith("senior, band tops at $160,000", StringComparison.Ordinal));
        Assert.Contains(lines.SkipWhile(l => l != "# FAILED"), l => l.Contains("\tExamplenone\t", StringComparison.Ordinal) && l.EndsWith("senior, no band", StringComparison.Ordinal));
    }
}
