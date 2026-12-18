using TheYard.Api.Features.Admin.Cloud;

namespace TheYard.Tests;

/// <summary>
/// The blob card under the rule that a red is earned (ADR-102, the addendum "a red is earned", on the blob service): no
/// typed read line; red at the alert's own line on transactions an hour, read from Azure; amber when the last day's reads
/// cost more than the share card's quarter of a dollar a day at the retail read price; not read means not judged; and the
/// "Is it answering?" row graded on the store's status alone.
/// </summary>
public sealed partial class StorageCardTests
{
    /// <summary>The blob facts of 18 December: the alert's 25,000, the Hot LRS read price in centralus, a day of reads at about 4,740 an hour.</summary>
    private static Dictionary<string, string?> BlobFacts(double readsAnHour = 4_740, string? alert = "25000", string? price = "0.004") => new(StringComparer.Ordinal)
    {
        ["public_access"] = "none",
        ["alert_threshold"] = alert,
        ["alert_enabled"] = "true",
        [BlobReading.PriceFact] = price,
        [BlobReading.PriceMeterFact] = "Hot Read Operations, Hot LRS, centralus",
        [BlobReading.PriceDayFact] = "Dec 18",
        ["reads_hourly"] = Series.Encode(Enumerable.Range(0, 72).ToDictionary(i => Noon.AddHours(i - 72), _ => readsAnHour)),
        ["api_rows"] = "GetBlob\t4,740\t113,860\nGetBlobProperties\t6,160\t147,830",
        ["store_status"] = "200",
        ["store_ms"] = "43",
    };

    private static CloudReport Blob(double perMinute, Dictionary<string, string?> facts) => BlobCard.View(Inputs(perMinute, facts), new BlobLines(1e9, 1.8e9));

    /// <summary>The 18 December reading: 113,760 reads in a day, about $0.05 at $0.004 per 10,000, under the alert's line: green, and the old 24,000 read line is gone.</summary>
    [Fact]
    public void The_twelve_eighteen_blob_reading_is_green_and_no_typed_read_line_is_left()
    {
        var card = Blob(13_000.0 / 60, BlobFacts());
        var reading = card.Rows.Single(r => r.Key == "reading");

        Assert.Equal(("good", "13,000"), (reading.Tone, reading.Answer));
        Assert.Contains(reading.Detail, d => d.Text == "reads in the last 24 hours 113,760, about $0.05 at $0.004 per 10,000 (Hot Read Operations, Hot LRS, centralus, Azure's retail price list, read Dec 18) · amber over $0.25 a day, the share card's own line");
        Assert.Equal(("API", "GetBlob"), (reading.Table.Columns[0], reading.Table.Rows[0][0].Text));
        Assert.Equal(("43 ms", "good"), (card.Rows.Single(r => r.Key == "answering").Answer, card.Rows.Single(r => r.Key == "answering").Tone));
        Assert.DoesNotContain(card.Readout.Lines, l => l.Label == "The read line");
        Assert.Equal("25,000 transactions an hour, to his phone (on)", card.Readout.Lines.Single(l => l.Label == "The alert").Value);
        Assert.Null(card.Chart.Series.Single(s => s.Name == "Blob reads a day").Red);
        Assert.DoesNotContain("24,000", Text(card), StringComparison.Ordinal);
    }

    /// <summary>A day of 100,000 reads an hour was red at the typed line and stayed red through the next day; it costs about a dollar a day, so it is amber now, and the answering row never carries it.</summary>
    [Fact]
    public void A_busy_day_is_priced_amber_and_never_reddens_the_answering_row()
    {
        var card = Blob(1, BlobFacts(readsAnHour: 100_000));
        var reading = card.Rows.Single(r => r.Key == "reading");

        Assert.Equal("warning", reading.Tone);
        Assert.StartsWith("Needs nobody:", reading.Detail[^1].Text, StringComparison.Ordinal);
        Assert.Equal("good", card.Rows.Single(r => r.Key == "answering").Tone);
    }

    [Theory]
    [InlineData(24_990, "good")]
    [InlineData(25_000, "alarm")]
    public void Red_is_the_alert_s_own_line_on_the_last_60_minutes(double anHour, string tone)
    {
        var reading = Blob(anHour / 60, BlobFacts()).Rows.Single(r => r.Key == "reading");

        Assert.Equal(tone, reading.Tone);
        Assert.Equal(tone == "alarm", reading.Detail[^1].Text.StartsWith("Needs Steve:", StringComparison.Ordinal));
    }

    [Fact]
    public void An_alert_or_a_price_not_read_is_not_judged_and_says_so()
    {
        var noAlert = Blob(30_000.0 / 60, BlobFacts(alert: null)).Rows.Single(r => r.Key == "reading");
        var noPrice = Blob(1, BlobFacts(readsAnHour: 100_000, price: null)).Rows.Single(r => r.Key == "reading");

        Assert.Equal("info", noAlert.Tone);
        Assert.Contains("the alert's line is not read, so the hour is not judged", noAlert.Detail[0].Text, StringComparison.Ordinal);
        Assert.Equal("info", noPrice.Tone);
        Assert.Contains("the read price is not read, so the reads are not priced or judged", noPrice.Detail[1].Text, StringComparison.Ordinal);
    }

    /// <summary>The price list's answer: the block blob product's row over another product's, per 10,000; a row in an unknown unit is no price.</summary>
    [Fact]
    public void The_read_price_is_the_block_blob_row_of_the_price_list()
    {
        using var answer = System.Text.Json.JsonDocument.Parse("""
            {"Items":[
              {"productName":"Blob Storage","skuName":"Hot LRS","meterName":"Hot Read Operations","armRegionName":"centralus","retailPrice":0.005,"unitOfMeasure":"10K","type":"Consumption"},
              {"productName":"General Block Blob v2","skuName":"Hot LRS","meterName":"Hot Read Operations","armRegionName":"centralus","retailPrice":0.004,"unitOfMeasure":"10K","type":"Consumption"}]}
            """);
        using var odd = System.Text.Json.JsonDocument.Parse("""{"Items":[{"productName":"General Block Blob v2","retailPrice":1,"unitOfMeasure":"1 GB/Month"}]}""");

        Assert.Equal((0.004, "Hot Read Operations, Hot LRS, centralus"), BlobReading.Price(answer.RootElement));
        Assert.Null(BlobReading.Price(odd.RootElement));
        Assert.Contains("skuName eq 'Hot LRS' and meterName eq 'Hot Read Operations'", Uri.UnescapeDataString(BlobReading.PriceQuery("Hot", "LRS", "centralus")), StringComparison.Ordinal);
    }

    private static string Text(CloudReport card) =>
        string.Join("\n", card.Rows.SelectMany(r => r.Detail.Select(d => d.Text).Prepend(r.Answer)).Concat(card.Readout.Lines.Select(l => l.Value)).Append(card.Chart.Legend));
}
