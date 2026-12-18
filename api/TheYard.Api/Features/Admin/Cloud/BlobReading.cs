// Who is reading the blob service, graded the way a red is earned (ADR-102, the addendum "a red is earned", and its
// addendum on the blob service): red at the line that already emails, the alert rule's own threshold read from Azure;
// amber when the reads of the last twenty-four hours cost more than the share card's own quarter of a dollar a day, at
// the read price Azure's retail price list states for the account's tier, redundancy and region. Not read means not
// judged: no typed line and no typed price stand in.
using System.Globalization;
using System.Text.Json;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>The blob card's "Who is reading it?" row, its grade, and the read price it is priced at.</summary>
public static class BlobReading
{
    /// <summary>The alert rule on the blob service's transactions an hour, whose threshold is the row's red line.</summary>
    public const string AlertName = "alert-jobhunt-blob-transactions";

    /// <summary>The facts the read price is kept in: dollars per 10,000 reads, the meter it was read from, and the day it was read.</summary>
    public const string PriceFact = "read_price_10k", PriceMeterFact = "read_price_meter", PriceDayFact = "read_price_day";

    /// <summary>The retail price list's product for a general-purpose v2 account's block blobs, which the account's kind (StorageV2) names.</summary>
    public const string Product = "General Block Blob v2";

    /// <summary>The query for the read price of a tier, a redundancy and a region in Azure's public retail price list.</summary>
    /// <param name="tier">The account's access tier: Hot.</param>
    /// <param name="redundancy">The account's redundancy, the last part of its SKU: LRS.</param>
    /// <param name="region">The account's region, its record's location: centralus.</param>
    public static string PriceQuery(string tier, string redundancy, string region) =>
        "https://prices.azure.com/api/retail/prices?$filter=" + Uri.EscapeDataString($"serviceName eq 'Storage' and armRegionName eq '{region}' and skuName eq '{tier} {redundancy}' and meterName eq '{tier} Read Operations'");

    /// <summary>
    /// The read price from the price list's answer, in dollars per 10,000 reads, and the meter it came from: the block blob
    /// product's row when the answer has one, else the first consumption row; null when no row states a price per a known unit.
    /// </summary>
    /// <param name="answer">The price list's answer.</param>
    public static (double Per10k, string Meter)? Price(JsonElement answer)
    {
        if (!answer.TryGetProperty("Items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return null;
        }
        var rows = items.EnumerateArray().Where(i => AzureMetrics.Text(i, "type") is null or "Consumption").ToList();
        var row = rows.FirstOrDefault(i => AzureMetrics.Text(i, "productName") == Product);
        row = row.ValueKind == JsonValueKind.Object ? row : rows.FirstOrDefault();
        if (row.ValueKind != JsonValueKind.Object || !double.TryParse(AzureMetrics.Text(row, "retailPrice"), NumberStyles.Float, CultureInfo.InvariantCulture, out double price)
            || Unit(AzureMetrics.Text(row, "unitOfMeasure")) is not { } unit)
        {
            return null;
        }
        return (price * 10_000 / unit, $"{AzureMetrics.Text(row, "meterName")}, {AzureMetrics.Text(row, "skuName")}, {AzureMetrics.Text(row, "armRegionName")}");
    }

    /// <summary>The count a price list unit stands for: "10K" is 10,000, "1M" a million, "1" one; null for any other.</summary>
    private static double? Unit(string? unit) => unit switch
    {
        "1" => 1,
        "10K" => 10_000,
        "1M" => 1_000_000,
        _ => null,
    };

    /// <summary>The row: transactions in the last 60 minutes against the alert's line, the last day's reads priced, and the table by API.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static CloudRow Row(ResourceCardInputs inputs)
    {
        double? thisHour = ResourceView.HourSum(inputs, "transactions");
        double? line = Number(ResourceView.Fact(inputs, "alert_threshold", ""));
        var reads = Series.Decode(ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("reads_hourly"));
        double? day = reads.Count == 0 ? null : reads.TakeLast(24).Sum(r => r.Value);
        double? per10k = Number(ResourceView.Fact(inputs, PriceFact, ""));
        double? dollars = day * per10k / 10_000;
        string tone = thisHour is { } tx && line is { } red && tx >= red ? "alarm"
            : dollars > CloudThresholds.BlobReadDollarsADay ? "warning"
            : line is not null && dollars is not null && thisHour is not null ? "good"
            : "info";
        string read = ResourceView.Latest(inputs) is { } hour ? hour.At.UtcDateTime.ToString("MMM d HH:mm 'UTC'", CultureInfo.InvariantCulture) : "not read";
        var detail = new List<CloudLink>
        {
            new(line is { } l
                ? $"transactions in the last 60 minutes, red at the alert's line of {l.ToString("N0", CultureInfo.InvariantCulture)} an hour ({AlertName}, read from Azure {read}, {(ResourceView.Fact(inputs, "alert_enabled", "") == "true" ? "on" : "off")})"
                : "transactions in the last 60 minutes · the alert's line is not read, so the hour is not judged", null),
            new(day is not { } d ? "the last day's reads are not read yet"
                : per10k is not { } p ? $"reads in the last 24 hours {d.ToString("N0", CultureInfo.InvariantCulture)} · the read price is not read, so the reads are not priced or judged"
                : $"reads in the last 24 hours {d.ToString("N0", CultureInfo.InvariantCulture)}, about ${dollars!.Value.ToString("0.00", CultureInfo.InvariantCulture)} at ${p.ToString("0.####", CultureInfo.InvariantCulture)} per 10,000 ({ResourceView.Fact(inputs, PriceMeterFact)}, Azure's retail price list, read {ResourceView.Fact(inputs, PriceDayFact)}) · amber over ${CloudThresholds.BlobReadDollarsADay.ToString("0.00", CultureInfo.InvariantCulture)} a day, the share card's own line", null),
            new("the table is the last full clock hour and yesterday, by what was asked for · the Functions host's own reads, by the account key, are left out of the priced figure", null),
        };
        if (Action(tone) is { } action)
        {
            detail.Add(new(action, null));
        }
        return new CloudRow("reading", "Who is reading it?", thisHour is null ? "not read yet" : ResourceView.Number(thisHour), detail, tone)
        {
            Table = CloudTable.FromFact(ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("api_rows"), "API", "Last full hour", "Yesterday"),
        };
    }

    /// <summary>What a warning or an alarm on the row asks for, and of whom; null otherwise.</summary>
    /// <param name="tone">The row's tone.</param>
    public static string? Action(string tone) => tone switch
    {
        "alarm" => "Needs Steve: the alert has emailed at the same line; find the caller in the table and stop it, the storage account in the Azure portal",
        "warning" => "Needs nobody: worth a look at who reads; this card prices the reads every hour and turns red only at the alert's line",
        _ => null,
    };

    private static double? Number(string? text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : null;
}
