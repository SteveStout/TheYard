// The Netlify edge's credits graded the way a red is earned (ADR-102, the addendum "a red is earned"): the allowance and
// the period are Netlify's own, read each hour; the cycle's use is carried at the 7-day rate to the period's end (the
// average day of bandwidth and web requests over the kept hours of the last seven days inside the period, deploys left
// out of the rate and kept in what is used); red when that reaches the allowance, because running out pauses every site
// on the team until the next cycle. Not read means not judged: the dial and the row then say what is missing, never a
// typed allowance.
using System.Globalization;
using System.Text.Json;

namespace TheYard.Api.Features.Admin.Cloud;

/// <summary>Where the edge's credits stand and where they are heading, with the tone that earns.</summary>
/// <param name="Used">Credits counted this cycle; null when not read.</param>
/// <param name="Allowance">The cycle's credits, as Netlify states them for the account; null when not read.</param>
/// <param name="PeriodEnd">The cycle's end, as Netlify states it; null when not read.</param>
/// <param name="Projected">The use at the 7-day rate by the period's end; null when not judged.</param>
/// <param name="Tone">good, info, warning or alarm.</param>
/// <param name="Pace">The pace in words for the row: "at the 7-day rate 530 by Dec 24, 18 a day, deploys left out of the rate", or why it is not judged.</param>
/// <param name="Evidence">Where the allowance and the period were read, and when.</param>
/// <param name="Red">What a red asks for, and of whom, with the account's own credit pack when it is read.</param>
public sealed record EdgeCreditsGrade(double? Used, double? Allowance, DateTimeOffset? PeriodEnd, double? Projected, string Tone, string Pace, string Evidence, string Red)
{
    /// <summary>The action line a warning or an alarm carries; null when the grade needs nobody.</summary>
    public string? Action => Tone switch
    {
        "alarm" => Red,
        "warning" => "Needs nobody: this card reads Netlify every hour, and turns red with Steve's action if the projection reaches the allowance",
        _ => null,
    };

    /// <summary>"425 of 1,000", or the count with what is missing.</summary>
    public string OfAllowance => Used is not { } used ? "not read"
        : Allowance is { } all ? $"{used.ToString("N0", CultureInfo.InvariantCulture)} of {all.ToString("N0", CultureInfo.InvariantCulture)}"
        : $"{used.ToString("N0", CultureInfo.InvariantCulture)}, allowance not read";
}

/// <summary>The edge's credit grade, from the newest hour's facts and the kept hours.</summary>
public static class EdgeCredits
{
    /// <summary>The fact the reader keeps the allowance in: capabilities.credits.included, else plan_credits.</summary>
    public const string AllowanceFact = "credits_included";

    /// <summary>The facts the reader keeps the period's start and end in, from the bandwidth body.</summary>
    public const string PeriodStartFact = "period_start", PeriodEndFact = "period_end";

    /// <summary>The fact the reader keeps the account's plan name in (type_name).</summary>
    public const string PlanFact = "plan_type";

    /// <summary>The days of kept hours the rate is averaged over, inside the period.</summary>
    public const int RateDays = 7;

    /// <summary>The kept span under which the rate is not judged: one kept hour beside another says nothing about a day.</summary>
    public static readonly TimeSpan RateSpan = TimeSpan.FromHours(24);

    /// <summary>The grade's lines as chips: it is read on the projection, not on the used share, so the dial carries no marks.</summary>
    public static IReadOnlyList<CloudChip> Chips { get; } =
    [
        new($"credits amber past {CloudThresholds.EdgeCredits.Amber:0} % of the allowance by the period's end at the 7-day rate", "amber"),
        new($"credits red at the allowance by the period's end at the 7-day rate, or under {CloudThresholds.EdgeCreditsLeftShare:0} % left with over {CloudThresholds.EdgeCreditsLeftDays:0} days to go", "red"),
    ];

    /// <summary>The facts the reader keeps the account's credit pack in: plan_auto_topup_amount credits at plan_auto_topup_per_unit_cost dollars each.</summary>
    public const string PackFact = "pack_credits", PackUnitFact = "pack_unit_dollars";

    /// <summary>What a red asks for, and of whom: the account's own credit pack and its price when both are read, never a typed price.</summary>
    /// <param name="facts">The newest hour's facts.</param>
    public static string Action(IReadOnlyDictionary<string, string?>? facts) =>
        Number(facts?.GetValueOrDefault(PackFact)) is { } credits && Number(facts?.GetValueOrDefault(PackUnitFact)) is { } unit
            ? $"Needs Steve: a {credits.ToString("N0", CultureInfo.InvariantCulture)} credit pack (${(credits * unit).ToString("0.##", CultureInfo.InvariantCulture)}) or auto recharge, Netlify, Usage & billing"
            : "Needs Steve: a credit pack or auto recharge, Netlify, Usage & billing";

    /// <summary>The credits web requests are estimated at for a cycle's bandwidth, because no body Netlify's API answers states the requests.</summary>
    /// <param name="bandwidthGb">The cycle's bandwidth in GB.</param>
    public static double RequestCredits(double bandwidthGb) => bandwidthGb * NetlifyEdge.CreditsPerGb * CloudThresholds.EdgeRequestCreditsPerBandwidthCredit;

    /// <summary>The cycle's use, the allowance, the period and the 7-day rate, graded.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static EdgeCreditsGrade Of(ResourceCardInputs inputs)
    {
        var latest = ResourceView.Latest(inputs);
        double? used = ResourceView.Now(inputs, "credits");
        double? allowance = Number(latest?.Facts.GetValueOrDefault(AllowanceFact)) is { } a && a > 0 ? a : null;
        DateTimeOffset? start = Instant(latest?.Facts.GetValueOrDefault(PeriodStartFact));
        DateTimeOffset? end = Instant(latest?.Facts.GetValueOrDefault(PeriodEndFact));
        string evidence = latest is null ? "the allowance and the period are not read yet"
            : $"allowance {(allowance is { } al ? al.ToString("N0", CultureInfo.InvariantCulture) + " credits" : "not read")} and period {(start is { } s && end is { } e ? $"{Day(s)} to {Day(e)}" : "not read")}, read from Netlify's account and bandwidth at {latest.At.UtcDateTime.ToString("MMM d HH:mm 'UTC'", CultureInfo.InvariantCulture)}";
        string red = Action(latest?.Facts);
        EdgeCreditsGrade Info(string why) => new(used, allowance, end, null, "info", why, evidence, red);
        if (used is not { } so)
        {
            return Info("not read yet");
        }
        if (allowance is not { } all)
        {
            return Info("allowance not read, so not judged");
        }
        if (start is not { } from || end is not { } to)
        {
            return Info("period not read, so not judged");
        }
        if ((inputs.Now - from).TotalDays < MonthPace.DaysBeforeJudged)
        {
            return Info("too early in the period to project");
        }
        if (WeekRate(inputs, from) is not { } rate)
        {
            return Info("under a day of kept hours in this period, so the 7-day rate is not judged");
        }
        double daysLeft = Math.Max(0, (to - inputs.Now).TotalDays);
        double projected = so + rate * daysLeft;
        bool runsOut = projected >= all * CloudThresholds.EdgeCredits.Red / 100;
        bool nearlySpent = all - so < all * CloudThresholds.EdgeCreditsLeftShare / 100 && daysLeft > CloudThresholds.EdgeCreditsLeftDays;
        string tone = runsOut || nearlySpent ? "alarm" : projected > all * CloudThresholds.EdgeCredits.Amber / 100 ? "warning" : "good";
        string pace = $"at the 7-day rate {projected.ToString("N0", CultureInfo.InvariantCulture)} by {Day(to)}, {rate.ToString("N0", CultureInfo.InvariantCulture)} a day, deploys left out of the rate";
        return new(used, allowance, end, projected, tone, pace, evidence, red);
    }

    /// <summary>
    /// The 7-day rate: the credits of bandwidth and estimated web requests a day, averaged over the kept hours of the last
    /// seven days inside this period (all of them when the period is younger), from the oldest such hour to the newest.
    /// Deploys are left out: each is spent once and stays in what is used, so one deploy is never carried to the period's
    /// end. Both ends are counted again from their kept bandwidth (<see cref="Spent"/>), never from the kept "credits"
    /// fact, so a change to how credits are counted is never read as use. Null when the kept hours span under a day or the
    /// count fell (ADR-102, the addendum "a red is earned, on the edge's 7-day rate").
    /// </summary>
    /// <param name="inputs">The card's inputs: the month's kept hours and the newest sixty.</param>
    /// <param name="periodStart">The period's start: an hour before it counted the last period.</param>
    public static double? WeekRate(ResourceCardInputs inputs, DateTimeOffset periodStart)
    {
        var since = inputs.Now.AddDays(-RateDays) > periodStart ? inputs.Now.AddDays(-RateDays) : periodStart;
        var kept = inputs.Month.Select(bucket => (bucket.At, Values: bucket.Means)).Concat(inputs.LastHour.Select(minute => (minute.At, minute.Values)))
            .Where(hour => hour.At >= since && Spent(hour.Values) is not null)
            .OrderBy(hour => hour.At)
            .ToList();
        if (kept.Count < 2 || kept[^1].At - kept[0].At < RateSpan)
        {
            return null;
        }
        double gained = Spent(kept[^1].Values)!.Value - Spent(kept[0].Values)!.Value;
        return gained < 0 ? null : gained * 24 / (kept[^1].At - kept[0].At).TotalHours;
    }

    /// <summary>The credits a kept hour's bandwidth and its estimated web requests come to, deploys left out; null when its bandwidth is not kept.</summary>
    /// <param name="values">A kept hour's readings.</param>
    public static double? Spent(IReadOnlyDictionary<string, double?> values) =>
        values.GetValueOrDefault("bandwidth_gb") is { } gb ? gb * NetlifyEdge.CreditsPerGb + RequestCredits(gb) : null;

    /// <summary>The account the site belongs to, by its slug or its id, from the accounts list; null when none matches.</summary>
    /// <param name="accounts">The body of GET /api/v1/accounts.</param>
    /// <param name="account">The site's account_slug, or its account_id.</param>
    public static JsonElement? Account(JsonElement accounts, string account) =>
        accounts.ValueKind != JsonValueKind.Array ? null
            : accounts.EnumerateArray().Where(a => AzureMetrics.Text(a, "slug") == account || AzureMetrics.Text(a, "id") == account).Select(a => (JsonElement?)a).FirstOrDefault();

    /// <summary>The account's credits a cycle: capabilities.credits.included when above zero, else plan_credits when above zero, else null.</summary>
    /// <param name="account">One account of the accounts list.</param>
    public static string? Allowance(JsonElement account) =>
        new[] { AzureMetrics.Text(account, "capabilities.credits.included"), AzureMetrics.Text(account, "plan_credits") }
            .FirstOrDefault(v => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && n > 0);

    private static string Day(DateTimeOffset at) => at.ToString("MMM d", CultureInfo.InvariantCulture);

    private static double? Number(string? text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : null;

    private static DateTimeOffset? Instant(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;
}
