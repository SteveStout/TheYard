using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// A dial's own sentence under its ring (ADR-102, the addendum on a dial's own words): why a dark arc is dark, which line
/// lit the share's transactions dial, what the free grant dial reads against, and a line's own words on its chip.
/// </summary>
public sealed class DialWordsTests
{
    /// <summary>Against a 70 % amber line: 64 is green and says nothing, 66 and 68 are within five points, 74 past it and not held yet; held, it is amber and not dark.</summary>
    [Theory]
    [InlineData(64.0, "good", null)]
    [InlineData(66.0, "info", "Dark: 66 % is within 5 points of the 70 % amber line.")]
    [InlineData(70.0, "info", "Dark: 70 % is past the 70 % amber line, but not for 15 min yet.")]
    [InlineData(74.0, "info", "Dark: 74 % is past the 70 % amber line, but not for 15 min yet.")]
    [InlineData(74.0, "warning", null)]
    public void A_dark_arc_says_why_it_is_dark(double now, string tone, string? words) =>
        Assert.Equal(words, CloudTones.DarkWords(now, (70, 85), tone));

    /// <summary>A dial whose low side is the bad one (its amber above its red), one with no reading, and one read against no line are never called dark.</summary>
    [Fact]
    public void A_dial_with_its_bad_side_low_or_no_reading_or_no_line_is_never_called_dark()
    {
        Assert.Null(CloudTones.DarkWords(52, (50, 20), "info"));
        Assert.Null(CloudTones.DarkWords(null, (70, 85), "info"));
        Assert.Null(CloudTones.DarkWords(99, (double.PositiveInfinity, double.PositiveInfinity), "info"));
    }

    /// <summary>The share's transactions dial: the listings line is named before it lights, which line lit it after, and why when the alert's line is not read.</summary>
    [Fact]
    public void The_share_s_transactions_dial_names_the_line_that_lit_it()
    {
        Assert.Equal("Amber also when folder listings pass 7,000 an hour; the ring counts every transaction against the alert's 150,000.", ShareDialWords.Transactions(44_294, 150_000, 4_632, "info"));
        Assert.Equal("Amber: 7,201 folder listings this hour, over the 7,000 line; the ring counts every transaction against the alert's 150,000.", ShareDialWords.Transactions(44_294, 150_000, 7_201, "warning"));
        Assert.Equal("Red: 151,000 transactions this hour, at or over the alert's 150,000.", ShareDialWords.Transactions(151_000, 150_000, 7_201, "alarm"));
        Assert.Equal("Not read: the alert's line is not read.", ShareDialWords.Transactions(44_294, null, 7_201, "info"));
    }

    /// <summary>The free grant dial: past the grant and under it, the Function's line of the bill, the amber line in dollars and the month's pace.</summary>
    [Fact]
    public void The_free_grant_dial_says_what_it_reads_against_and_what_the_bill_says()
    {
        Assert.Equal("179,562 GB-s used: past Azure's free grant for Flex Consumption, 100,000 a month. The Function's own line of the bill is $2.00 this month; amber at $10.00 past the free amount. At the last day's rate 192 % by the month's end.",
            NightlyRows.GrantWords(179_562, 2, "at the last day's rate 192 % by the month's end"));
        Assert.StartsWith("61,000 GB-s used of Azure's free grant for Flex Consumption, 100,000 a month. The Function's own line is not on the bill yet;",
            NightlyRows.GrantWords(61_000, null, "too early in the month to project"), StringComparison.Ordinal);
    }

    /// <summary>A line in the dial's own words is named on its chip in the same words; one without keeps "amber N %".</summary>
    [Fact]
    public void A_chip_names_a_line_in_the_dial_s_own_words()
    {
        var own = new CloudDial("Cache hits", 90, "90 %", "of 4 cacheable", 50, 20, null, null, "good") { AmberText = "amber <50 %", RedText = "red <20 %" };
        var plain = new CloudDial("CPU, right now", 10, "10 %", "0.1 of 1 vCPU", 70, 85, null, null, "good");

        Assert.Equal(["Cache hits amber <50 %", "Cache hits red <20 %", "CPU amber 70 %", "CPU red 85 %"], CardFrame.Chips([own, plain], held: false).Select(chip => chip.Label));
    }
}
