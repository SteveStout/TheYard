// The Azure Cosmos DB card (ADR: One frame for every resource): request units a second against
// the free thousand and storage against the free 25 GB on the dials, throttled requests on the
// chart, the containers it keeps and their expiries, and whether the free tier still fits.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>The document store's card.</summary>
public static class CosmosCard
{
    /// <summary>Where each row and readout line of this card is read, by row key or line label (CardFrame.Sourced).</summary>
    private static readonly IReadOnlyDictionary<string, string> Sources = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["runs"] = "ARM record",
        ["throttling"] = "Azure Monitor, and this process's store log for the end-to-end line",
        ["keeping"] = "Azure Monitor",
        ["tier"] = "kept minutes, Azure Monitor",
        ["bill"] = "the bill, the ARM record and the site's own region",
        ["RU/s now"] = "Azure Monitor",
        ["RU/s p95, 30 d"] = CardFrame.KeptMinutes,
        ["Normalized peak"] = "Azure Monitor",
        ["Storage"] = "Azure Monitor",
        ["Documents"] = "Azure Monitor",
        ["Requests, hour"] = "Azure Monitor",
        ["Throttled"] = "Azure Monitor",
        ["Latency"] = "Azure Monitor",
    };

    /// <summary>
    /// The free tier's storage, which the storage dial is read against. Typed, because no record
    /// Azure returns for the account states it; the throughput the RU dial is read against is the
    /// account's own provisioned figure, read each hour.
    /// </summary>
    public const double FreeGb = 25;

    /// <summary>
    /// The newest document count above zero. Azure Monitor reports the count at five minutes, and the minute a bucket
    /// is still open reads 0: on an account holding gigabytes that zero is an unread bucket, not an empty store, and the
    /// card used to say "0 documents" over 3.5 million. Null when no minute of the hour has counted any.
    /// </summary>
    public static double? Documents(ResourceCardInputs inputs) =>
        inputs.LastHour.LastOrDefault(minute => minute.Values.GetValueOrDefault("documents") is > 0)?.Values["documents"];

    /// <summary>The metrics the card keeps.</summary>
    public static readonly IReadOnlyList<AzureMetric> Metrics =
    [
        new("TotalRequestUnits", "total", "ru_per_s", 1.0 / 60),
        new("NormalizedRUConsumption", "maximum", "normalized"),
        new("DataUsage", "total", "storage_gb", 1.0 / 1024 / 1024 / 1024, Interval: "PT5M"),
        new("DocumentCount", "total", "documents", Interval: "PT5M"),
        new("ServerSideLatency", "average", "latency_ms"),
        new("TotalRequests", "count", "requests"),
        new("TotalRequests", "count", "throttled", Filter: "StatusCode eq '429'"),
        // The live tests' copies (tests-*) share the database's throughput: the gate's own suites
        // made nearly nine in ten of the throttles the card used to count as the site's, so the card
        // reads them apart and judges the site by its own (the ADR has the measurement).
        new("TotalRequests", "count", "requests_tests", Filter: "CollectionName sw 'tests-'"),
        new("TotalRequests", "count", "throttled_tests", Filter: "StatusCode eq '429' and CollectionName sw 'tests-'"),
    ];

    /// <summary>
    /// The share of the site's own requests throttled past which the card turns amber: Azure's guidance
    /// reads one to five per cent of requests answered 429 and retried by the SDK as healthy, so the
    /// line sits at the top of that band (CloudThresholds.CosmosThrottledShare has the source).
    /// </summary>
    public const double ThrottledAmberShare = CloudThresholds.CosmosThrottledShare / 100;

    /// <summary>
    /// Whether a store operation ended in a 429 the SDK gave up on. A point read, write, delete or batch is recorded
    /// with the number ("failed: 429") and a query with the name ("failed: TooManyRequests"), so both count.
    /// </summary>
    public static bool GaveUpOn429(string outcome) =>
        outcome.StartsWith("failed: ", StringComparison.Ordinal)
        && (outcome.EndsWith(" 429", StringComparison.Ordinal) || outcome.EndsWith("TooManyRequests", StringComparison.Ordinal));

    /// <summary>
    /// What this process's store log says the account did for the site, read each hour beside the record: how many of
    /// the newest operations it keeps ran out of the SDK's retries on a 429, and the 95th percentile of its point
    /// reads and writes, end to end with those retries. Azure Monitor's latency is the server's own average, which
    /// never sees a retry, so the line that judges latency reads this one.
    /// </summary>
    /// <param name="operations">The store log's ring, the newest operations this process made.</param>
    public static IReadOnlyDictionary<string, string?> StoreFacts(IReadOnlyList<StoreOperation> operations)
    {
        var points = operations.Where(operation => operation.Kind is StoreOperationKind.PointRead or StoreOperationKind.PointWrite or StoreOperationKind.PointDelete)
            .Select(operation => operation.DurationMs).Order().ToList();
        long? p95 = points.Count == 0 ? null : points[Math.Min(points.Count - 1, (int)Math.Ceiling(points.Count * 0.95) - 1)];
        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["store_operations"] = operations.Count.ToString(CultureInfo.InvariantCulture),
            ["gave_up_429"] = operations.Count(operation => GaveUpOn429(operation.Outcome)).ToString(CultureInfo.InvariantCulture),
            ["point_p95_ms"] = p95?.ToString(CultureInfo.InvariantCulture),
        };
    }

    /// <summary>The site's own throttles and requests over the window: every container's less the live tests' copies.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static (double? Throttled, double? Requests, double? TestsThrottled) SiteThrottling(ResourceCardInputs inputs)
    {
        double? all = ResourceView.WindowSum(inputs, "throttled");
        double? tests = ResourceView.WindowSum(inputs, "throttled_tests");
        double? requests = ResourceView.WindowSum(inputs, "requests");
        double testRequests = ResourceView.WindowSum(inputs, "requests_tests") ?? 0;
        return (all is { } a ? Math.Max(0, a - (tests ?? 0)) : null, requests is { } r ? Math.Max(0, r - testRequests) : null, tests);
    }

    /// <summary>
    /// The throttling row's tone, by the owner's colour rule (green at rest, red only when something needs him): alarm
    /// when a 429 reached the application, the SDK having given up retrying it; warning past ThrottledAmberShare of the
    /// site's requests, when the point operations' p95 passes its line, or when there are throttles and no requests read
    /// to weigh them against; otherwise the throughput's own tone. Under five per cent with latency under its line is
    /// Microsoft's "healthy sign that the RU/s are being fully utilized", so it reads green.
    /// </summary>
    public static string ThrottleTone(double? throttled, double? requests, PlanTone ruTone, double? gaveUp = null, double? pointP95Ms = null)
    {
        // The worst of the three, so a warning on the 429s or the latency never hides the throughput's own red.
        string throughput = CloudTones.Of(ruTone == PlanTone.Info ? PlanTone.Good : ruTone);
        string throttles = gaveUp is > 0 ? "alarm"
            : (throttled is > 0 && (requests is not > 0 || throttled.Value / requests.Value > ThrottledAmberShare)) || pointP95Ms > CloudThresholds.CosmosPointLatencyMs ? "warning"
            : "good";
        return BoxRows.Worst([throughput, throttles]);
    }

    /// <summary>
    /// The point operations' p95 of the two newest kept hours, newest first: every other level on the frame is held, so the
    /// latency line reads two hours, not one ring of the newest operations, where four slow calls in seventy set it (ADR-102,
    /// the addendum "a red is earned", on Cosmos latency).
    /// </summary>
    /// <param name="inputs">The card's inputs.</param>
    public static (double? Newest, double? Before) PointP95Hours(ResourceCardInputs inputs)
    {
        var kept = inputs.Hours.Select(hour => double.TryParse(hour.Facts.GetValueOrDefault("point_p95_ms"), NumberStyles.Float, CultureInfo.InvariantCulture, out double ms) ? ms : (double?)null)
            .Where(ms => ms is not null).TakeLast(2).ToList();
        return kept.Count switch { 0 => (null, null), 1 => (kept[0], null), _ => (kept[1], kept[0]) };
    }

    /// <summary>The p95 the line judges: the lower of the two newest kept hours, so it passes only when both pass; null with fewer than two.</summary>
    /// <param name="newest">The newest kept hour's p95.</param>
    /// <param name="before">The kept hour before it.</param>
    public static double? HeldP95(double? newest, double? before) => newest is { } n && before is { } b ? Math.Min(n, b) : null;

    /// <summary>A store fact read as a number, or null when it is not kept yet.</summary>
    private static double? StoreNumber(ResourceCardInputs inputs, string key) =>
        double.TryParse(ResourceView.Fact(inputs, key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : null;

    /// <summary>RU/s amber at 70 per cent of the thousand and red at 90; storage amber at 70 and red at 90.</summary>
    public static readonly (double Amber, double Red) Throughput = CloudThresholds.CosmosThroughput;
    public static readonly (double Amber, double Red) Storage = CloudThresholds.CosmosStorage;

    public static CloudReport View(ResourceCardInputs inputs)
    {
        double? provisioned = double.TryParse(ResourceView.Fact(inputs, "throughput", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out double ru) ? ru : null;
        string limitWords = provisioned is { } p ? $"{p.ToString("N0", CultureInfo.InvariantCulture)} RU/s" : "the provisioned RU/s, not read yet";
        // The free tier's storage allowance applies only while the account's record says the free
        // tier is on; off it, storage has no ceiling this card knows, and the dial says so.
        double? storageLimit = ResourceView.Fact(inputs, "free_tier", "") == "on" ? FreeGb : null;
        string storageWords = storageLimit is { } s ? $"{s} GB" : "GB, no free-tier allowance on this account";
        var dials = new[]
        {
            ResourceView.Dial(inputs, "ru_per_s", "RU/s, right now", provisioned, Throughput, v => v is { } r ? $"{r.ToString("0", CultureInfo.InvariantCulture)} of {limitWords}" : "not read"),
            ResourceView.Dial(inputs, "storage_gb", "Storage", storageLimit, Storage, v => v is { } g ? $"{g.ToString("0.00", CultureInfo.InvariantCulture)} of {storageWords}" : "not read"),
        };
        var (throttled, siteRequests, testsThrottled) = SiteThrottling(inputs);
        // The answer leads with the share the tone judges, then the count it came from, so the row never prints a
        // count beside a tone that judged a different number.
        string throttleAnswer = throttled is not { } t ? "not read yet"
            : siteRequests is > 0 ? string.Create(CultureInfo.InvariantCulture, $"{(t / siteRequests.Value * 100).ToString("0.00", CultureInfo.InvariantCulture)} % of the site's requests ({t:N0} of {siteRequests.Value:N0})")
            : string.Create(CultureInfo.InvariantCulture, $"{t:N0} throttled, no requests read to weigh them against");
        static double SiteOf(ResourceBucket b) => Math.Max(0, (b.Sums.GetValueOrDefault("throttled") ?? 0) - (b.Sums.GetValueOrDefault("throttled_tests") ?? 0));
        var throttles = inputs.Buckets.Where(b => SiteOf(b) > 0)
            .Select(b => new CloudMark(b.At.ToUnixTimeMilliseconds(), "count", $"{SiteOf(b):0} of the site's requests throttled (429)"));
        var events = inputs.Hours.SelectMany(h => h.Events).ToList();
        var ruTone = PlanThresholds.ToneOf(ResourceView.Hour(inputs, "ru_per_s").Select(v => ResourceView.Share(v, provisioned)).ToList(), Throughput);
        double? gaveUp = StoreNumber(inputs, "gave_up_429"), pointP95 = StoreNumber(inputs, "point_p95_ms");
        var (newestP95, beforeP95) = PointP95Hours(inputs);
        string throttleTone = ThrottleTone(throttled, siteRequests, ruTone, gaveUp, HeldP95(newestP95, beforeP95));
        string storeWords = StoreNumber(inputs, "store_operations") is not { } kept ? "the store log's end-to-end reading: not kept yet"
            : string.Create(CultureInfo.InvariantCulture, $"of the newest {kept:N0} operations this site made, {gaveUp ?? 0:N0} ran out of the SDK's retries on a 429 (red at one) · point reads and writes p95 {(pointP95 is { } ms ? $"{ms:N0} ms" : "not read")} end to end, {(beforeP95 is { } prior ? $"{prior:N0} ms the kept hour before" : "no kept hour before it yet")}, amber when the two newest kept hours both pass {CloudThresholds.CosmosPointLatencyMs:N0} ms");
        var rows = new List<CloudRow>
        {
            new("runs", "What runs on it?", inputs.Hours.Count == 0 ? "not read yet" : $"{ResourceView.Fact(inputs, "container_count")} containers",
                [], "good") { Table = CloudTable.FromFact(ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("container_rows"), "Container", "Type", "Kept for") },
            new("throttling", "Is it throttling?", throttleAnswer,
                [new($"the site's 429s in the window, retried by the SDK · green to {ThrottledAmberShare * 100:0} %, which Microsoft calls a healthy sign the RU/s are fully used · normalized peak {PlanView.Percent(ResourceFolding.Spread(inputs.Month, "normalized").Peak)} · server latency {ResourceView.Number(ResourceView.Now(inputs, "latency_ms"), "0.0")} ms", null),
                    new(testsThrottled is { } tt ? $"the live tests' copies (tests-*) were throttled {ResourceView.Number(tt)} more times on the same shared throughput, counted apart" : "the live tests' copies (tests-*): not read yet, so every throttle above is counted as the site's", null),
                    new(storeWords, null)],
                throttleTone),
            new("keeping", "What is it keeping?", Documents(inputs) is { } docs ? $"{docs.ToString("N0", CultureInfo.InvariantCulture)} documents" : "not read yet",
                [new($"storage {ResourceView.Number(ResourceView.Now(inputs, "storage_gb"), "0.00")} GB · every kept container expires its own documents", null)], "info"),
            new("tier", "Is the free tier still right?", inputs.Month.Count == 0 ? "not enough kept yet" : ruTone == PlanTone.Alarm ? "no, throughput is past its line" : ruTone == PlanTone.Warning ? "for now; throughput is past its amber line" : "yes, throughput first",
                [new($"RU/s p95 {ResourceView.Number(ResourceFolding.Spread(inputs.Month, "ru_per_s").P95, "0")} of {limitWords} over 30 d · free tier {ResourceView.Fact(inputs, "free_tier")} · amber at {Throughput.Amber} %, red at {Throughput.Red} % held {PlanThresholds.Sustained} min", null)],
                ruTone is PlanTone.Alarm or PlanTone.Warning ? CloudTones.Of(ruTone) : "good"),
            Bill(inputs),
        };
        var readout = new CloudReadout(
            "The account",
            ResourceView.Uptime(inputs),
            $"up, {CloudTones.WindowWords(inputs.Window)}",
            [
                new("RU/s now", ResourceView.Number(ResourceView.Now(inputs, "ru_per_s"), "0"), CloudTones.Of(ruTone)),
                new("RU/s p95, 30 d", ResourceView.Number(ResourceFolding.Spread(inputs.Month, "ru_per_s").P95, "0"), "info"),
                new("Normalized peak", PlanView.Percent(ResourceFolding.Spread(inputs.Month, "normalized").Peak), "info"),
                new("Storage", storageLimit is { } free ? $"{ResourceView.Number(ResourceView.Now(inputs, "storage_gb"), "0.00")} / {free} GB" : $"{ResourceView.Number(ResourceView.Now(inputs, "storage_gb"), "0.00")} GB", "info"),
                new("Documents", ResourceView.Number(Documents(inputs)), "info"),
                new("Requests, hour", ResourceView.Number(ResourceView.HourSum(inputs, "requests") is { } hourAll ? (double?)Math.Max(0, hourAll - (ResourceView.HourSum(inputs, "requests_tests") ?? 0)) : null), "info"),
                new("Throttled", ResourceView.Number(throttled), ThrottleTone(throttled, siteRequests, PlanTone.Good, gaveUp) == "warning" ? "warning" : "info"),
                new("Latency", $"{ResourceView.Number(ResourceView.Now(inputs, "latency_ms"), "0.0")} ms", "info"),
                new("Containers", ResourceView.Fact(inputs, "container_count"), "info") { Source = "ARM record" },
                new("Free tier", ResourceView.Fact(inputs, "free_tier"), "info") { Source = "ARM record" },
                ResourceView.Cost(inputs),
                ResourceView.LiveRead(inputs),
            ],
            $"{inputs.Availability.Reason}, one minute each; live every 60 s from Azure Monitor");
        return CardFrame.Sourced(new CloudReport(
            inputs.Window, PlanView.Windows, inputs.Availability.Available && inputs.LastHour.Count > 0,
            ResourceView.Note(inputs, ResourceView.FirstRead(inputs, "minute")),
            inputs.Now.ToUnixTimeMilliseconds(), ResourceView.Age(inputs),
            "Cosmos DB",
            ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("spec"),
            ResourceView.Resource(inputs),
            dials,
            [ResourceView.Spark(inputs, "ru_per_s", "RU/s, 60 min", provisioned), ResourceView.Spark(inputs, "normalized", "Normalized RU, 60 min", 100, percentReading: true)],
            ResourceView.Chart(inputs, "RU/s and storage", ("ru_per_s", "RU/s", provisioned, false), ("storage_gb", "Storage", storageLimit, false), Throughput.Red, $"teal RU/s · green storage · gold deploys · red 429s · dashed {Throughput.Red} %", throttles, (Throughput.Amber, Throughput.Red), (Storage.Amber, Storage.Red)),
            rows,
            readout), Sources);
    }

    /// <summary>
    /// Why a free-tier account costs anything: the free tier covers the throughput and the first 25 GB, and what the
    /// bill carries is the data the account sends out of its region. Read on the bill by meter, it is all "Inter Region
    /// Data Transfer Out", because the account is in one region and the site that reads it in another, so every read
    /// crosses between them and fewer reads cost less. The two regions are the account's record and the site's own.
    /// </summary>
    public static CloudRow Bill(ResourceCardInputs inputs)
    {
        string account = ResourceView.Fact(inputs, "location", ""), site = ResourceView.Fact(inputs, "site_region", "");
        string cost = inputs.CostMonth is { } dollars ? $"${dollars.ToString("0.00", CultureInfo.InvariantCulture)} month to date" : "not on the bill yet";
        // What the free tier covers is said only while the account's record says the tier is on.
        string covers = ResourceView.Fact(inputs, "free_tier", "") == "on" ? "the free tier covers the throughput and the first 25 GB; " : "the free tier is not on this account; ";
        string why = account.Length == 0 || site.Length == 0
            ? covers + "the account's region or the site's is not read yet"
            : Region(account) == Region(site)
            ? covers + $"the account and the site are both in {site}, so little crosses a region"
            : covers + $"the bill is the data the account sends out of {account} to the site in {site}, the meter Inter Region Data Transfer Out, so every read the site makes crosses the two and fewer reads cost less";
        return new CloudRow("bill", "Why does a free account cost anything?", cost, [new(why, null)], "info");
    }

    /// <summary>A region's name as one word, so "West US 3" and "westus3" are the same region.</summary>
    /// <param name="name">The region as Azure or App Service writes it.</param>
    public static string Region(string name) => new([.. name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);

    /// <summary>A container's time to live in words: off, on with no default, or the default in days or hours.</summary>
    public static string TimeToLive(string? seconds) =>
        seconds is null ? "kept until deleted"
        : seconds == "-1" ? "on, no default"
        : double.TryParse(seconds, NumberStyles.Float, CultureInfo.InvariantCulture, out double s)
            ? s >= 86_400 ? $"{(s / 86_400).ToString("0.#", CultureInfo.InvariantCulture)} days" : $"{(s / 3_600).ToString("0.#", CultureInfo.InvariantCulture)} hours"
            : seconds;

    /// <summary>The hour's facts from the account's record and its containers' definitions.</summary>
    /// <param name="account">The account's record.</param>
    /// <param name="containers">The account's containers' definitions.</param>
    /// <param name="throughput">The database's shared throughput, or null when it was not read.</param>
    /// <param name="siteRegion">The region the site runs in, App Service's REGION_NAME; null where it is not set.</param>
    public static IReadOnlyDictionary<string, string?> Facts(System.Text.Json.JsonElement account, System.Text.Json.JsonElement containers, string? throughput = null, string? siteRegion = null)
    {
        var list = containers.TryGetProperty("value", out var value)
            ? value.EnumerateArray().Select(c => (Name: AzureMetrics.Text(c, "name") ?? "?", Ttl: AzureMetrics.Text(c, "properties.resource.defaultTtl"))).OrderBy(c => c.Name, StringComparer.Ordinal).ToList()
            : [];
        string? free = AzureMetrics.Text(account, "properties.enableFreeTier");
        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["container_count"] = list.Count.ToString(CultureInfo.InvariantCulture),
            ["containers"] = string.Join(" · ", list.Select(c => c.Ttl is null or "-1" ? c.Name : $"{c.Name} {(double.Parse(c.Ttl, CultureInfo.InvariantCulture) / 86_400).ToString("0.#", CultureInfo.InvariantCulture)} d")),
            ["container_rows"] = CloudTable.ToFact(list.Select(c => new[] { c.Name, "Cosmos DB container", TimeToLive(c.Ttl) })),
            ["free_tier"] = free == "true" ? "on" : free == "false" ? "off" : null,
            ["throughput"] = throughput,
            ["location"] = AzureMetrics.Text(account, "location"),
            ["site_region"] = siteRegion,
            ["spec"] = string.Join(' ', new[] { free == "true" ? "FREE TIER" : null, double.TryParse(throughput, CultureInfo.InvariantCulture, out double ru) ? $"{ru.ToString("N0", CultureInfo.InvariantCulture)} RU/S SHARED" : null, AzureMetrics.Text(account, "location")?.ToUpperInvariant() }.Where(p => p is not null)),
        };
    }
}
