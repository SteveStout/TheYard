// The Netlify edge card (ADR: One frame for every resource): credits spent this cycle of the allowance Netlify states,
// graded on where they are heading by the period's end at the 7-day rate (EdgeCredits), and the share of sampled pages the edge served from its cache on the dials, the
// certificate it answers with, what it is costing, and the date it is meant to go. Netlify's
// figures move hourly, so the card keeps one document an hour; without a token it says so.
using System.Globalization;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>The edge's card.</summary>
public static class EdgeCard
{
    /// <summary>Where each row and readout line of this card is read, by row key or line label (CardFrame.Sourced).</summary>
    private static readonly IReadOnlyDictionary<string, string> Sources = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["through"] = "Netlify API",
        ["credits"] = "Netlify API",
        ["cached"] = "the edge's Cache-Status, sampled hourly",
        ["needed"] = "configuration, Edge:Retires",
        ["Credits"] = "Netlify API",
        ["Allowance"] = "Netlify API, the account and its bandwidth period",
        ["Credits p95, 30 d"] = CardFrame.KeptMinutes,
        ["Deploys, cycle"] = "Netlify API",
        ["Bandwidth, cycle"] = "Netlify API",
        ["Cache hits"] = "the edge's Cache-Status, sampled hourly",
        ["Domain"] = "Netlify API",
        ["Certificate"] = "Netlify API",
        ["Expires"] = "Netlify API",
        ["Builds"] = "Netlify API",
        ["Retires"] = "configuration, Edge:Retires",
        ["Cost"] = "Netlify API",
    };

    /// <summary>The project's page on Netlify, which the card's name links to: the site record's admin_url, else none until it is read.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static string? ProjectUrl(ResourceCardInputs inputs) => ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("admin_url");

    public static readonly (double Amber, double Red) Credits = CloudThresholds.EdgeCredits;

    /// <summary>The cache dial runs the other way, so its tone is read on the misses.</summary>
    public static readonly (double Amber, double Red) Misses = CloudThresholds.EdgeMisses;

    public static readonly IReadOnlyList<string> Readings = ["credits", "bandwidth_gb", "deploys", "cache_hit"];

    /// <param name="inputs">The card's inputs.</param>
    /// <param name="configured">Whether the Netlify token is set.</param>
    /// <param name="project">The Netlify project's name, from configuration (Azure:Resources:Edge).</param>
    /// <param name="retires">When the edge is meant to retire, from configuration (Edge:Retires): the registrar transfer that moves the domain off it; null when no date is set and the edge stays.</param>
    public static CloudReport View(ResourceCardInputs inputs, bool configured, string project, DateOnly? retires)
    {
        string? admin = ProjectUrl(inputs);
        // What the last hour actually scored, as the reader wrote it, never a list typed here.
        string? sampled = ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("sampled");
        int sampledCount = sampled is null ? 0 : sampled.Split(", ").Length;
        double? credits = ResourceView.Now(inputs, "credits");
        // The share is read from the newest hour's per-address statuses, the same sample the row's
        // detail prints, so the dial, the tone and the detail can never disagree. The sparkline's
        // newest value and the chart's newest point are that same sample (SameSample below).
        var (hit, _) = NetlifyEdge.ShareOf(ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("cache_status"));
        // One count and one allowance for the dial, the row, the readout, the spec line, the spark and the chart.
        var grade = EdgeCredits.Of(inputs);
        double? allowance = grade.Allowance;
        double? creditShare = ResourceView.Share(credits, allowance);
        var (creditP95, creditPeak) = ResourceFolding.Spread(inputs.Month, "credits");
        var missTone = ResourceView.Tone([hit is { } sampleShare ? 100 - sampleShare : (double?)null], Misses, hourly: true);
        var dials = new[]
        {
            // No marks on the used share: the grade is on the projection, and the card's own chips say so.
            // With no allowance read the count is the figure and the ring line says what is missing (22 characters at most).
            new CloudDial("Credits, this cycle", creditShare, grade is { Allowance: null, Used: { } counted } ? counted.ToString("N0", CultureInfo.InvariantCulture) : PlanView.Percent(creditShare),
                grade is { Allowance: null, Used: not null } ? "allowance not read" : grade.OfAllowance, null, null, ResourceView.Share(creditP95, allowance), ResourceView.Share(creditPeak, allowance), grade.Tone,
                $"{(grade.Projected is null ? "Not judged: " : "Graded ")}{grade.Pace} (the line: {CardRules.Earned}, on the edge's 7-day rate)"),
            ResourceView.Dial(inputs, "cache_hit", "Cache hits", 100, (100 - Misses.Amber, 100 - Misses.Red), v => v is { } h ? $"of {sampledCount} cacheable" : "not sampled yet", percentReading: true, hourly: true) with
            {
                // Low is bad here, so the lines are named for the side they light; the percent is the big figure, printed once.
                Percent = hit, Big = PlanView.Percent(hit), Absolute = hit is null ? "not sampled yet" : $"of {sampledCount} cacheable", Tone = CloudTones.Of(missTone),
                AmberText = $"amber <{100 - Misses.Amber:0} %", RedText = $"red <{100 - Misses.Red:0} %",
            },
        };
        string? cert = ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("cert_expires");
        bool certSoon = DateTimeOffset.TryParse(cert, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var expires) && expires - inputs.Now < TimeSpan.FromDays(14);
        // The date a reader reads, not the timestamp Netlify sends.
        string expiresOn = cert is not null && DateTimeOffset.TryParse(cert, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var on) ? on.UtcDateTime.ToString("MMM d, yyyy", CultureInfo.InvariantCulture) : "not read";
        var rows = new List<CloudRow>
        {
            new("through", "What goes through it?", inputs.Hours.Count == 0 ? (configured ? "not read yet" : "no token set") : ResourceView.Fact(inputs, "domain"),
                [new($"certificate for {ResourceView.Fact(inputs, "cert_names")} · expires {expiresOn} · {ResourceView.Fact(inputs, "answered_by", "who answers not sampled yet")}", null)],
                certSoon ? "warning" : "good"),
            new("credits", "Is it costing credits?", credits is not null ? $"{grade.OfAllowance} this cycle" : configured ? "not read yet" : "no token set",
                [new(grade.Pace, null),
                    new($"{ResourceView.Number(ResourceView.Now(inputs, "deploys"))} deploys at {NetlifyEdge.CreditsPerDeploy:0} · {ResourceView.Number(ResourceView.Now(inputs, "bandwidth_gb"), "0.000")} GB at {NetlifyEdge.CreditsPerGb:0} a GB · web requests estimated at {ResourceView.Number(ResourceView.Now(inputs, "bandwidth_gb") is { } gb ? EdgeCredits.RequestCredits(gb) : null, "0")}", null),
                    new(grade.Evidence, null),
                    .. grade.Action is { } action ? [new CloudLink(action, null)] : Array.Empty<CloudLink>(),
                    new("the deploy log on Netlify", admin is null ? null : admin + "/deploys")],
                grade.Tone is "alarm" ? "alarm" : ResourceView.Fact(inputs, "deploys_failed", "0") != "0" ? "warning" : grade.Tone)
            { Table = CloudTable.FromFact(ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("deploy_rows"), "When", "Type", "Came to") },
            new("cached", "What is cached?", hit is { } h ? $"{h.ToString("0", CultureInfo.InvariantCulture)} % of the addresses the edge may keep" : "not sampled yet",
                [new(sampled is null ? "not sampled yet" : $"sampled hourly: {sampled} · read from the Cache-Status header", null),
                    new(ResourceView.Fact(inputs, "sample_note", "") is { Length: > 0 } note ? note : ResourceView.Fact(inputs, "cache_status", "per-address status not read yet"), null),
                    new("the page and /api are asked only to name who answered; neither may be kept, so neither is scored", null)],
                CloudTones.Of(missTone)),
            Needed(retires, inputs.Now),
        };
        var readout = new CloudReadout(
            "The edge",
            ResourceView.Uptime(inputs, 60),
            $"answered, {CloudTones.WindowWords(inputs.Window)}",
            [
                new("Credits", $"{ResourceView.Number(credits, "0")} / {ResourceView.Number(allowance, "0")}, web requests estimated{(grade.Projected is { } heading && grade.PeriodEnd is { } end ? $" · {heading.ToString("N0", CultureInfo.InvariantCulture)} by {end.ToString("MMM d", CultureInfo.InvariantCulture)} at the 7-day rate" : "")}", grade.Tone),
                new("Allowance", grade.Evidence, "info"),
                new("Credits p95, 30 d", ResourceView.Number(ResourceFolding.Spread(inputs.Month, "credits").P95, "0"), "info"),
                new("Deploys, cycle", ResourceView.Number(ResourceView.Now(inputs, "deploys")), "info"),
                new("Bandwidth, cycle", $"{ResourceView.Number(ResourceView.Now(inputs, "bandwidth_gb"), "0.000")} GB", "info"),
                new("Cache hits", hit is { } ch ? $"{ch.ToString("0", CultureInfo.InvariantCulture)} %" : "not sampled", CloudTones.Of(missTone)),
                new("Domain", ResourceView.Fact(inputs, "domain"), "info"),
                new("Certificate", ResourceView.Fact(inputs, "cert_names"), "info"),
                new("Expires", expiresOn, certSoon ? "warning" : "info"),
                new("Builds", $"{ResourceView.Fact(inputs, "deploys_live", "0")} live · {ResourceView.Fact(inputs, "deploys_skipped", "0")} skipped · {ResourceView.Fact(inputs, "deploys_failed", "0")} failed", ResourceView.Fact(inputs, "deploys_failed", "0") != "0" ? "warning" : "info"),
                new("Retires", retires is { } date ? date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "not set, the edge stays", "info"),
                new("Cost", "not on the Azure bill; Netlify bills in credits", "info"),
                ResourceView.LiveRead(inputs),
            ],
            configured ? $"{inputs.Availability.Reason}, one document an hour from Netlify" : "NETLIFY_TOKEN is not set, so nothing is read from Netlify");
        return CardFrame.Sourced(new CloudReport(
            inputs.Window, PlanView.Windows, configured && inputs.Availability.Available && inputs.LastHour.Count > 0,
            !configured ? "NETLIFY_TOKEN is not set, so the edge is not read."
                : ResourceView.Latest(inputs)?.Facts.GetValueOrDefault("site") is { } missing ? $"NETLIFY_TOKEN is set, but {missing}, so the edge is not read."
                : ResourceView.Note(inputs, ResourceView.FirstRead(inputs, "hour")),
            inputs.Now.ToUnixTimeMilliseconds(), ResourceView.Age(inputs),
            "Netlify edge",
            $"{(ResourceView.Latest(inputs)?.Facts.GetValueOrDefault(EdgeCredits.PlanFact) is { } plan ? plan.ToUpperInvariant() + " PLAN" : "PLAN NOT READ")} · {(allowance is { } n ? n.ToString("0", CultureInfo.InvariantCulture) + " CREDITS" : "ALLOWANCE NOT READ")}",
            new CloudLink(project, admin),
            dials,
            [ResourceView.Spark(inputs, "credits", "Credits, 60 h", allowance), SameSample(ResourceView.Spark(inputs, "cache_hit", "Cache hits, 60 h", 100, percentReading: true), hit)],
            SameSample(ResourceView.Chart(inputs, "Credits and cache hits", ("credits", "Credits", allowance, false), ("cache_hit", "Cache hits", 100, true), Credits.Red, $"teal credits of the allowance · green cache hits · gold deploys · dashed {Credits.Red} % the allowance", firstLines: (null, Credits.Red), secondLines: (100 - Misses.Amber, 100 - Misses.Red)), "Cache hits", hit),
            rows,
            readout)
        { Thresholds = EdgeCredits.Chips }, Sources);
    }
    /// <summary>
    /// Whether the edge is still needed: with no retirement date set it stays, as information; before its date it counts
    /// the days, as information; on its date and after, a warning that names the date.
    /// </summary>
    /// <param name="retires">The retirement date from configuration, or null when none is set.</param>
    /// <param name="now">The card's clock.</param>
    public static CloudRow Needed(DateOnly? retires, DateTimeOffset now)
    {
        if (retires is not { } date)
        {
            return new("needed", "Is it still needed?", "the edge stays",
                [new("no retirement date is set: the registrar transfer to Azure is off, because Front Door would cost more than the edge's free plan", null)], "info");
        }
        int daysLeft = date.DayNumber - DateOnly.FromDateTime(now.UtcDateTime).DayNumber;
        return new("needed", "Is it still needed?", daysLeft > 0 ? $"until {date.ToString("MMM d", CultureInfo.InvariantCulture)}, {daysLeft} days" : "past its date; retire it",
            [new(daysLeft > 0 ? "the registrar transfer moves the domain straight to Azure, and then this card retires with the edge"
                : $"the edge is past its date, {date.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}: the registrar transfer should have moved the domain to Azure", null)],
            daysLeft > 0 ? "info" : "warning");
    }

    /// <summary>The cache sparkline with its newest value the dial's sample, so the two read one figure; unchanged before a sample.</summary>
    /// <param name="spark">The sparkline as the kept minutes give it.</param>
    /// <param name="hit">The newest hour's share, the dial's.</param>
    public static CloudSpark SameSample(CloudSpark spark, double? hit)
    {
        int last = spark.Values.Count - 1;
        return hit is null || last < 0 ? spark : spark with { Values = [.. spark.Values.Take(last), hit] };
    }

    /// <summary>The chart with the named series' newest point the dial's sample; unchanged before a sample or with no points.</summary>
    /// <param name="chart">The chart as the kept buckets give it.</param>
    /// <param name="series">The series that carries the cache share.</param>
    /// <param name="hit">The newest hour's share, the dial's.</param>
    public static CloudChart SameSample(CloudChart chart, string series, double? hit) =>
        hit is null ? chart : chart with
        {
            Series = [.. chart.Series.Select(line => line.Name != series || line.Points.Count == 0 ? line
                : line with { Points = [.. line.Points.Take(line.Points.Count - 1), line.Points[^1] with { Value = hit }] })],
        };
}
