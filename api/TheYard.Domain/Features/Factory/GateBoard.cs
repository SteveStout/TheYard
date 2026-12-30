// The releases route's answer, built from the gate's files (ADR: The factory page leads with the gates): every
// release counted by the proof it carries, a square a release, a page of cards newest first, the stopped runs week by
// week, CodeRabbit's misses beside its reviews, and the ratchet's numbers from its first version. A result carried from
// an earlier release is never counted as run, and a record with a failure is its own square. Nothing here reads a clock
// or a file: the handler hands in the files and the time.
using System.Globalization;

namespace TheYard.Domain.Features.Factory;

/// <summary>Builds <see cref="GateReleasesView"/>.</summary>
public static class GateBoard
{
    /// <summary>Cards a page holds when the query names no count.</summary>
    public const int Page = 8;

    /// <summary>Cards "Show older" adds at a time, and the most a page may ask for.</summary>
    public const int Older = 20;

    /// <summary>The newest stops the answer lists.</summary>
    public const int LatestStops = 6;

    /// <summary>The most readings a number's line carries.</summary>
    public const int LinePoints = 60;

    /// <summary>The suites a Cosmos DB pass is, the two a release may carry from an earlier one.</summary>
    public static readonly IReadOnlyList<string> CosmosPasses = ["xunit-cosmos", "browser-cosmos"];

    /// <summary>The answer for one query.</summary>
    /// <param name="files">What the gate's files hold.</param>
    /// <param name="live">The release this process serves.</param>
    /// <param name="pages">The every-page reading; null before the first sweep.</param>
    /// <param name="query">The page of cards, the release and the stopped run asked for.</param>
    /// <param name="now">The time the answer is built.</param>
    public static GateReleasesView Build(GateFiles files, GateLive live, GatePages? pages, GateQuery query, DateTimeOffset now)
    {
        var cards = files.Cards;
        int count = Math.Clamp(query.Count ?? Page, 1, Older);
        int end = query.Before is { } before && cards.Select((card, at) => (card, at)).FirstOrDefault(pair => pair.card.Version == before) is { card: not null } found
            ? found.at
            : cards.Count;
        var rows = cards.Take(end).Reverse().Take(count).Select(card => Named(card, live)).ToList();
        var stop = query.Run is { } run ? files.Stops.FirstOrDefault(red => red.Run == run) : null;
        var release = query.Release is { } version ? cards.FirstOrDefault(card => card.Version == version) : null;
        return new GateReleasesView(
            now,
            live,
            files.Gates,
            Counts(cards),
            string.Concat(cards.Select(Square)),
            rows,
            end - rows.Count > 0,
            release is null ? null : Named(release, live),
            Stops(files.Stops),
            stop,
            stop is not null && cards.Any(card => card.Version == stop.Version) ? stop.Version : null,
            Review(files.Reviews),
            Ratchet(files.Quality),
            pages);
    }

    /// <summary>A card with the live release's commit filled in, which its own row cannot name.</summary>
    private static GateCard Named(GateCard card, GateLive live) =>
        card.Commit is null && card.Version == live.Version && live.Commit is { Length: >= 7 } commit && !commit.Equals("local", StringComparison.Ordinal)
            ? card with { Commit = commit }
            : card;

    /// <summary>A release's square: r its record names its run, o its own record only, f its record shows a failure, n no record.</summary>
    /// <param name="card">The release.</param>
    public static char Square(GateCard card) => !card.HasRecord ? 'n' : card.Failed ? 'f' : card.RunId is not null ? 'r' : 'o';

    /// <summary>How many releases, and how many carry each kind of proof.</summary>
    /// <param name="cards">Every card, oldest first.</param>
    public static GateCounts Counts(IReadOnlyList<GateCard> cards) => new(
        cards.Count,
        cards.FirstOrDefault()?.Version,
        cards.Count(card => card.HasRecord),
        cards.Count(card => card.HasRecord && card.RunId is not null),
        [.. cards.Where(card => card.Failed).Select(card => card.Version)],
        cards.Count(card => (card.Suites ?? []).Any(suite => suite.Carried is not null && CosmosPasses.Contains(suite.Id))),
        cards.Count(card => card.Attested == true),
        cards.FirstOrDefault(card => card.RunId is not null)?.Version,
        cards.FirstOrDefault(card => card.HasRecord && card.Attested != false)?.Version);

    /// <summary>The stopped runs: how many, since when, per job, week by week, and the newest six.</summary>
    /// <param name="stops">Every stopped run, newest first.</param>
    public static GateStops Stops(IReadOnlyList<GateStop> stops)
    {
        var byJob = stops.SelectMany(stop => stop.Failed.Select(JobOf).Distinct(StringComparer.Ordinal)).GroupBy(job => job, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var weeks = stops.GroupBy(stop => WeekOf(stop.At)).ToDictionary(group => group.Key, group => group.Count());
        return new GateStops(
            stops.Count,
            stops.Count == 0 ? null : stops.Min(stop => stop.At),
            byJob,
            stops.Count(stop => stop.Failed.Count == 0),
            [.. EveryWeek(weeks.Keys).Select(week => new GateWeek(Day(week), weeks.GetValueOrDefault(week)))],
            [.. stops.OrderByDescending(stop => stop.At).Take(LatestStops)]);
    }

    /// <summary>The gate.yml job a failed job's name is: "browser 1 of 2" is the browser job's first half.</summary>
    /// <param name="failed">The name the log gives.</param>
    public static string JobOf(string failed) => System.Text.RegularExpressions.Regex.Replace(failed, @" \d+ of \d+$", "");

    /// <summary>CodeRabbit week by week, misses included, and what it found.</summary>
    /// <param name="reviews">Every row, oldest first.</param>
    public static GateReviewView Review(IReadOnlyList<GateReviewRow> reviews)
    {
        var weeks = reviews.GroupBy(row => WeekOf(row.At)).ToDictionary(group => group.Key, group => group.ToList());
        var tracked = reviews.Where(row => row.Fixed is not null || row.Wrong is not null).ToList();
        return new GateReviewView(
            [.. EveryWeek(weeks.Keys).Select(week => (week, rows: weeks.GetValueOrDefault(week) ?? []))
                .Select(pair => new GateReviewWeek(Day(pair.week), pair.rows.Count(row => row.Said == "reviewed"), pair.rows.Count(row => row.Said == "rate limited"), pair.rows.Count(row => row.Said == "not reviewed")))],
            reviews.Count(row => row.Said == "reviewed"),
            reviews.Count(row => row.Said == "rate limited"),
            reviews.Count(row => row.Said == "not reviewed"),
            reviews.Sum(row => row.Critical),
            reviews.Sum(row => row.Major),
            reviews.Sum(row => row.Minor),
            reviews.Sum(row => row.Trivial),
            tracked.Count,
            tracked.Sum(row => row.Fixed ?? 0),
            tracked.Sum(row => row.Wrong ?? 0),
            reviews.Count(row => row.Said == "reviewed" && row.Critical > 0));
    }

    /// <summary>The ratchet's numbers from its first version, and the releases since the last one where a number got worse.</summary>
    /// <param name="quality">The measured readings from the ratchet's first version, oldest first.</param>
    public static GateRatchetView Ratchet(IReadOnlyList<GateQualityRow> quality)
    {
        if (quality.Count == 0)
        {
            return new GateRatchetView(null, null, null, 0, []);
        }
        int lastWorse = -1;
        for (int at = 1; at < quality.Count; at++)
        {
            if (quality[at].Numbers.Any(number => Worse(number.Key, quality[at - 1].Numbers.GetValueOrDefault(number.Key, double.NaN), number.Value)))
            {
                lastWorse = at;
            }
        }
        var first = quality[0];
        var newest = quality[^1];
        var numbers = newest.Numbers.Keys.Where(first.Numbers.ContainsKey).Select(key =>
        {
            var rises = Enumerable.Range(1, quality.Count - 1)
                .Where(at => quality[at].Numbers.TryGetValue(key, out double value) && Worse(key, quality[at - 1].Numbers.GetValueOrDefault(key, double.NaN), value)).ToList();
            var line = quality.Where(row => row.Numbers.ContainsKey(key)).Select(row => row.Numbers[key]).ToList();
            return new GateNumber(key, first.Numbers[key], newest.Numbers[key], rises.Count, rises.Count == 0 ? null : quality[rises[^1]].Version, Thin(line));
        }).ToList();
        return new GateRatchetView(first.Version, first.Date, newest.Version, quality.Count - 1 - lastWorse, numbers);
    }

    /// <summary>Whether a number moved the wrong way: down for one that is better higher, up for the rest. A missing side is not.</summary>
    /// <param name="key">The number's key.</param>
    /// <param name="before">The reading before.</param>
    /// <param name="after">The reading after.</param>
    public static bool Worse(string key, double before, double after) =>
        !double.IsNaN(before) && !double.IsNaN(after) && (key.EndsWith("_higher_is_better", StringComparison.Ordinal) ? after < before : after > before);

    /// <summary>At most <see cref="LinePoints"/> readings, evenly spaced, the first and the newest always kept.</summary>
    private static List<double> Thin(List<double> line) =>
        line.Count <= LinePoints ? line : [.. Enumerable.Range(0, LinePoints).Select(at => line[(int)Math.Round(at * (line.Count - 1) / (double)(LinePoints - 1))])];

    /// <summary>The Monday that begins the Central week a moment falls in.</summary>
    /// <param name="at">The moment.</param>
    public static DateOnly WeekOf(DateTimeOffset at)
    {
        var day = FactoryBoard.DayOf(at);
        return day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
    }

    /// <summary>Every Monday from the first week to the last, so a quiet week is drawn as nothing rather than skipped.</summary>
    private static List<DateOnly> EveryWeek(IEnumerable<DateOnly> weeks)
    {
        var known = weeks.ToList();
        if (known.Count == 0)
        {
            return [];
        }
        var all = new List<DateOnly>();
        for (var week = known.Min(); week <= known.Max(); week = week.AddDays(7))
        {
            all.Add(week);
        }
        return all;
    }

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

/// <summary>What one read of the releases asks for.</summary>
/// <param name="Before">The version the page of cards ends before, for older ones; null for the newest.</param>
/// <param name="Count">How many cards; null for <see cref="GateBoard.Page"/>, at most <see cref="GateBoard.Older"/>.</param>
/// <param name="Release">The release whose card a release page draws; null for none.</param>
/// <param name="Run">The stopped run a stopped page draws; null for none.</param>
public sealed record GateQuery(string? Before, int? Count, string? Release, long? Run);
