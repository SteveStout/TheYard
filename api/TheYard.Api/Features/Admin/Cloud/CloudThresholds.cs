// Every resource card's lines in one place (ADR: One frame for every resource): the two scarce
// numbers each card dials, where each turns amber and red, as a percentage of its limit. Each
// level counts only when fifteen minutes in a row hold it (PlanThresholds.ToneOf), so a deploy's
// warm-up reads as a spike; CloudThresholdTests holds every number here.
namespace TheYard.Api.Features.Admin.Cloud;

// #region cloud-thresholds
/// <summary>The amber and red line of each resource card's two dials, in per cent.</summary>
public static class CloudThresholds
{
    /// <summary>Azure SQL Database: DTU of the five, amber at 60 per cent and red at 90.</summary>
    public static readonly (double Amber, double Red) SqlDtu = (60, 90);

    /// <summary>Azure SQL Database: data space of the 2 GB, amber at 70 and red at 85.</summary>
    public static readonly (double Amber, double Red) SqlSpace = (70, 85);

    /// <summary>Cosmos DB: request units a second of the 1,000 shared, amber at 70 and red at 90.</summary>
    public static readonly (double Amber, double Red) CosmosThroughput = (70, 90);

    /// <summary>
    /// Cosmos DB: the share of the site's own requests answered 429 and retried by the SDK past which the throttling row
    /// is amber, in per cent. Source: Microsoft, "Diagnose and troubleshoot Azure Cosmos DB request rate too large (429)
    /// exceptions": "between 1-5% of requests with 429 responses, and your end to end latency is acceptable, this is a
    /// healthy sign that the RU/s are being fully utilized. No action is required." The line sits at the top of that band.
    /// </summary>
    public const double CosmosThrottledShare = 5;

    /// <summary>
    /// Cosmos DB: the 95th percentile of the site's point reads and writes, end to end with the SDK's retries, past which
    /// the throttling row is amber, in milliseconds. Source: this card's own reading, about 70 ms across the two regions
    /// (site in West US 3, account in West US 2; ADR-102's addendum has the date); a burst of retried 429s waits hundreds of milliseconds and crosses it. Judged on
    /// one p95 over the site's newest PointSample.Size point reads, writes and deletes, which a restart does not empty, so five slow calls in the hundred stay
    /// green and six turn the row amber; under a hundred it is not judged (ADR-102, the addendum "a red is earned", on Cosmos latency, one sample of a hundred).
    /// </summary>
    public const double CosmosPointLatencyMs = 250;

    /// <summary>Cosmos DB: storage of the free 25 GB, amber at 70 and red at 90.</summary>
    public static readonly (double Amber, double Red) CosmosStorage = (70, 90);

    /// <summary>Application Insights: today's ingestion against the daily cap, amber at 70 and red at 90; a capped hour is red at once, outside these.</summary>
    public static readonly (double Amber, double Red) InsightsIngestion = (70, 90);

    /// <summary>Application Insights: what sampling dropped, amber at 50 per cent and red at 90.</summary>
    public static readonly (double Amber, double Red) InsightsDropped = (50, 90);

    /// <summary>Communication Services: sends this hour of the sender's hourly limit (10 for the Azure-managed sender, Microsoft's service limits), amber at 60 and red at 85.</summary>
    public static readonly (double Amber, double Red) MailSends = (60, 85);

    /// <summary>Communication Services: bounces of the delivery outcomes, amber at 5 per cent and red at 10, read on the window rather than held.</summary>
    public static readonly (double Amber, double Red) MailBounces = (5, 10);

    /// <summary>
    /// The Netlify edge: where the cycle's credits are heading by the period's end at the 7-day rate, deploys left out of the
    /// rate (EdgeCredits.WeekRate), as a share of the allowance Netlify states for the account, amber past 80 and red at
    /// 100. Running out pauses every site on the team until the next cycle, so the harm has a date, the period's end. Both
    /// the allowance and the period are read from Netlify; neither is typed here (ADR-102, the addendum "a red is earned",
    /// and its addendum on the edge's 7-day rate).
    /// </summary>
    public static readonly (double Amber, double Red) EdgeCredits = (80, 100);

    /// <summary>
    /// The Netlify edge: red at once when less than this share of the allowance is left with more than
    /// <see cref="EdgeCreditsLeftDays"/> days to go, in per cent. Source: the same addendum as <see cref="EdgeCredits"/>.
    /// </summary>
    public const double EdgeCreditsLeftShare = 5;

    /// <summary>The Netlify edge: the days left in the period past which a nearly spent allowance is red, see <see cref="EdgeCreditsLeftShare"/>.</summary>
    public const double EdgeCreditsLeftDays = 2;

    /// <summary>
    /// The Netlify edge: web request credits for every bandwidth credit, used to estimate the requests Netlify's API does
    /// not state. Source: Netlify's billing page for the account, 162.1 request credits beside 275.2 bandwidth credits
    /// (ADR-102, the addendum "a red is earned", has the read). The card says "web requests estimated" wherever it is used.
    /// </summary>
    public const double EdgeRequestCreditsPerBandwidthCredit = 0.589;

    /// <summary>
    /// The blob service: the last twenty-four hours' reads, at the read price Azure's retail price list states, past which
    /// the reading row is amber, in dollars a day. Source: the share card's own amber line, listings that add about a
    /// quarter of a dollar a day (<see cref="ShareWalkingListings"/>); one priced line for both storage cards (ADR-102, the
    /// addendum "a red is earned", on the blob service).
    /// </summary>
    public const double BlobReadDollarsADay = 0.25;

    /// <summary>The Netlify edge: cache misses of the sampled pages, amber at 50 and red at 80.</summary>
    public static readonly (double Amber, double Red) EdgeMisses = (50, 80);

    /// <summary>
    /// The nightly Function: slots that did not fire on time over thirty days, amber at 5 per cent and
    /// red at 10. The dial shows the share on time, a floor (amber under 95, red under 90), so its tone
    /// is read on the misses the way the edge's cache dial is. Source: the levels the owner set for the card
    /// (PROMPT-THEYARD-NIGHTLY-FUNCTION-CARD): one late or missed slot in twenty is worth a look, one in ten is broken.
    /// </summary>
    public static readonly (double Amber, double Red) NightlyMisses = (5, 10);

    /// <summary>
    /// The two cost dials (the Function's free grant, Insights' cost row): amber once the card's own month, projected at
    /// the last day's rate, costs this many dollars past its free amount. Source: the owner's ruling that green is working
    /// as expected and amber is worth researching, so a month past its free amount by a few dollars is green (ADR-102,
    /// the addendum on what a colour means). It replaces the grant dial's 80 and 95 per cent.
    /// </summary>
    public const double CostPastFreeDollars = 10;

    /// <summary>The two cost dials: amber when the last day's use is this many times the median of the seven days before it, a spike to research.</summary>
    public const double CostDaySpike = 1.5;

    /// <summary>
    /// The two cost dials: red only when the card is past <see cref="CostPastFreeDollars"/> and the subscription's month
    /// forecast is past this budget, in dollars, the line the subscription's Azure budget holds.
    /// </summary>
    public const double CostBudgetDollars = 70;

    /// <summary>
    /// Azure Functions pricing page, Flex Consumption on-demand execution time past the free grant, dollars a gigabyte-second
    /// (Microsoft Learn's "Estimating consumption-based costs" uses the same rate). Typed, as the grant is.
    /// </summary>
    public const double DollarsPerGbSecond = 0.000026;

    /// <summary>
    /// The tracker merger: minutes a lane's row file may wait in a spool folder. Past 5 it is counted
    /// and the row says so; past 10 the row is a warning, because the merger runs every two minutes and a
    /// file that has sat through five passes is stuck, not queued. Source: the levels the owner set for
    /// the row (PROMPT-JOBHUNT-MERGER-CODE, step 4).
    /// </summary>
    public static readonly (double Amber, double Red) MergerWait = (5, 10);

    /// <summary>
    /// Claude usage: today's tokens out against the trailing seven days' daily average, in per cent.
    /// Amber at twice the average and red at four times. Source: the level the owner set for the card
    /// (PROMPT-THEYARD-FOLLOWON, step 12a: "a day over twice the seven-day average is warning"); red at
    /// four times is this card's own, a day that would spend a week's plan in two.
    /// </summary>
    public static readonly (double Amber, double Red) ClaudeDay = (200, 400);

    /// <summary>
    /// Claude usage: the plan's weekly limit used, amber at 80 per cent and red at 95. Source: the levels
    /// the owner set for the card (PROMPT-THEYARD-FOLLOWON, step 12c). Read only once the plan's usage
    /// endpoint is set; until then the dial says it is not read.
    /// </summary>
    public static readonly (double Amber, double Red) ClaudePlanWeek = (80, 95);

    /// <summary>
    /// Claude usage: a run's wall time past which its row is a warning, in seconds. Source: the step's
    /// own measurement, a backlog run of 1,405 s against runs of 150 to 860 s (PROMPT-THEYARD-FOLLOWON, step 12a).
    /// </summary>
    public const double ClaudeRunSeconds = 1_200;

    /// <summary>
    /// Azure Functions pricing page, Flex Consumption on-demand free grant, per subscription: gigabyte-seconds a month.
    /// Typed, because no record Azure returns for the app or the plan states the grant.
    /// </summary>
    public const double FreeGrantGbSeconds = 100_000;

    /// <summary>Azure Functions pricing page, Flex Consumption on-demand free grant, per subscription: executions a month.</summary>
    public const double FreeGrantExecutions = 250_000;

    /// <summary>
    /// The box's processor load has no line, so nothing on the card lights for it at any percent: WickedAwsome is a work
    /// server for media conversion, and every core at 100 per cent is the work it is for (ADR-127, the addendum "the
    /// processor's load is never lit"). The dial and the chart print the load; what does warn is the memory, the disks,
    /// the GPUs, the temperatures and the services.
    /// </summary>
    public static readonly (double? Amber, double? Red) BoxCpu = (null, null);

    /// <summary>The box: memory of its 32 GB, amber at 85 and red at 95. Source: the box's own number, with the headroom it has.</summary>
    public static readonly (double Amber, double Red) BoxMemory = (85, 95);

    /// <summary>
    /// The box: swap reads amber past this share of the swap, or past <see cref="BoxSwapBytes"/>, whichever is smaller.
    /// The kernel parks a few pages in swap on a box with free memory, so any byte at all is noise, not a call to act.
    /// Source: the owner's colour rule (green at rest, amber only for something worth a look; ADR-102's addendum).
    /// </summary>
    public const double BoxSwapShare = 10;

    /// <summary>The box: swap reads amber past 256 MiB in use, or past <see cref="BoxSwapShare"/> per cent, whichever is smaller.</summary>
    public const long BoxSwapBytes = 256L * 1024 * 1024;

    /// <summary>
    /// The box: swap reads amber when pages move through it at this many bytes a second, in and out together, averaged over five
    /// minutes. Used only once the agent reads the rate (version 2); before that the two lines above. Parked pages move nothing,
    /// so they read zero here however full the swap is; one MiB a second for five minutes is 300 MiB through the disk, which is
    /// paging. Source: the honesty rule (ADR-102's addendum on it): the card judges what hurts the box, not what fills a counter.
    /// </summary>
    public const long BoxPagingBps = 1024L * 1024;

    /// <summary>The box: swap reads amber when some task waited on memory this share of the last five minutes, the kernel's own pressure figure.</summary>
    public const double BoxMemoryPressure = 10;

    /// <summary>The box: swap reads amber when it is this full and the memory the kernel could free is less than the swap in use, so the box could not take it back.</summary>
    public const double BoxSwapNearlyFull = 90;

    /// <summary>
    /// The box: a file system, amber at 80 per cent full and red at 90. Source: the box's own number. Not "/" when the snapshot
    /// carries the space keeper's lines: the keeper holds "/" between its own lines, and BoxKeeper grades it on them.
    /// </summary>
    public static readonly (double Amber, double Red) BoxFileSystem = (80, 90);

    /// <summary>
    /// The file share's transactions dial, in per cent of the alert's own line read from Azure: half the line drawn and
    /// chipped, never graded (amber comes from the walking row), and red at the line. Source: the alert that already emails
    /// (ADR-158, the share alerts on a loop and on downloads).
    /// </summary>
    public static readonly (double Amber, double Red) ShareTransactions = (50, 100);

    /// <summary>
    /// The file share's walking row: amber past this many listings an hour, where listings alone add about a quarter of a
    /// dollar a day at the Transaction optimized tier's list price (ADR-158). The red is the alert's own line, read from
    /// Azure; with the alert not read there is no red line (ADR-102, the addendum "a red is earned", on the rules table).
    /// </summary>
    public const double ShareWalkingListings = 7_000;

    /// <summary>The file share's quota dial: amber at 80 per cent of the quota Azure states for the share, red at 90 (ADR-158).</summary>
    public static readonly (double Amber, double Red) ShareQuota = (80, 90);

    /// <summary>The nightly picker's boards dial: amber when a tenth of the boards did not answer the newest scan, red at a quarter (ADR-125).</summary>
    public static readonly (double Amber, double Red) PickerSilentBoards = (10, 25);
}
// #endregion cloud-thresholds
