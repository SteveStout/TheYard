// The Cosmos DB card's store log facts: what the hour keeps from this process's own store log, and the words the
// throttling row reads them back in. Its own file because the card was near its three hundred lines, and because the
// latency line's sample is one subject (ADR-102, the addendum "a red is earned", on Cosmos latency).
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>The store log's hour facts on the Cosmos DB card, the p95 its latency line judges and its words.</summary>
public static class CosmosStoreFacts
{
    /// <summary>
    /// What this process's store log says the account did for the site, read each hour beside the record: how many of
    /// the newest operations its ring keeps ran out of the SDK's retries on a 429, and the 95th percentile of the site's
    /// newest hundred point reads, writes and deletes, end to end with those retries, written only when a hundred are
    /// held. Azure Monitor's latency is the server's own average, which never sees a retry, so the line that judges
    /// latency reads this one.
    /// </summary>
    /// <param name="operations">The store log's ring, the newest operations this process made.</param>
    /// <param name="points">The newest point operations, newest first: the latency sample (PointSample).</param>
    public static IReadOnlyDictionary<string, string?> StoreFacts(IReadOnlyList<StoreOperation> operations, IReadOnlyList<StoreOperation> points)
    {
        var sample = points.Where(PointSample.IsPoint).Take(PointSample.Size).Select(operation => operation.DurationMs).Order().ToList();
        long? p95 = sample.Count < PointSample.Size ? null : sample[(int)Math.Ceiling(sample.Count * 0.95) - 1];
        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["store_operations"] = operations.Count.ToString(CultureInfo.InvariantCulture),
            ["gave_up_429"] = operations.Count(operation => CosmosCard.GaveUpOn429(operation.Outcome)).ToString(CultureInfo.InvariantCulture),
            ["point_sample"] = sample.Count.ToString(CultureInfo.InvariantCulture),
            ["point_p95_ms"] = p95?.ToString(CultureInfo.InvariantCulture),
        };
    }

    /// <summary>
    /// The p95 the latency line judges: the newest kept hour's, over the site's newest hundred point operations, and
    /// null when that hour held fewer than a hundred or was kept before the hour counted them, so a few dozen calls
    /// never set the line (ADR-102, the addendum "a red is earned", on Cosmos latency, and its addendum on one sample of
    /// a hundred).
    /// </summary>
    /// <param name="inputs">The card's inputs.</param>
    public static double? JudgedP95(ResourceCardInputs inputs) =>
        Number(inputs, "point_sample") >= PointSample.Size ? Number(inputs, "point_p95_ms") : null;

    /// <summary>The store log's words: the ring's operations and its 429 give-ups, then the latency sample's p95 or how many it holds.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static string Words(ResourceCardInputs inputs)
    {
        if (Number(inputs, "store_operations") is not { } kept)
        {
            return "the store log's end-to-end reading: not kept yet";
        }

        double? gaveUp = Number(inputs, "gave_up_429"), held = Number(inputs, "point_sample");
        string latency = JudgedP95(inputs) is { } ms
            ? string.Create(CultureInfo.InvariantCulture, $"point reads and writes p95 {ms:N0} ms end to end over the newest {PointSample.Size}, amber past {CloudThresholds.CosmosPointLatencyMs:N0} ms")
            : held is { } count
            ? string.Create(CultureInfo.InvariantCulture, $"point reads and writes: {count:N0} of the newest {PointSample.Size} the latency line reads are kept, so latency is not judged yet")
            : $"point reads and writes: not counted yet, latency is judged over the newest {PointSample.Size}";
        return string.Create(CultureInfo.InvariantCulture, $"of the newest {kept:N0} operations this site made, {gaveUp ?? 0:N0} ran out of the SDK's retries on a 429 (red at one) · {latency}");
    }

    /// <summary>
    /// The latency line's own evidence when it alone lit the throttling row: the rules table names the 429 share first for
    /// that row, so without this an amber set by slow reads would print the 429 share's line beside it. Null when latency
    /// is under its line or a 429 rule lit the row too.
    /// </summary>
    /// <param name="inputs">The card's inputs.</param>
    /// <param name="throttlesTone">The row's tone from its 429 rules alone, before latency and throughput.</param>
    public static CloudLink? LatencyEvidence(ResourceCardInputs inputs, string throttlesTone) =>
        JudgedP95(inputs) > CloudThresholds.CosmosPointLatencyMs && throttlesTone == "good"
            ? new CloudLink(CardEvidence.Words(CardRules.All.Single(rule => rule.Line == $"{nameof(CloudThresholds)}.{nameof(CloudThresholds.CosmosPointLatencyMs)}"), CardEvidence.ReadAt(inputs.Now)), null)
            : null;

    /// <summary>A store fact read as a number, or null when it is not kept yet.</summary>
    public static double? Number(ResourceCardInputs inputs, string key) =>
        double.TryParse(ResourceView.Fact(inputs, key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : null;
}
