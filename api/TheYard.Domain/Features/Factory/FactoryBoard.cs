// The factory page's whole reading, built from what the box posted and what the gate's files hold (ADR: The software
// factory is a page of its own): the lanes running, the four figures, the listed versions as cards, a card a day,
// and one lane. A version is listed only when the checked-in list or a stored public lane names it; every other
// version, and every stop that is not a public lane's, is a count in its day with no time and no title.
using System.Globalization;

namespace TheYard.Domain.Features.Factory;

/// <summary>Builds the factory page's reading. Pure: every moment it needs is given to it.</summary>
public static class FactoryBoard
{
    /// <summary>The zone the page's days are written in.</summary>
    public const string ZoneId = "America/Chicago";

    /// <summary>How old a reading may be before the page says the server is quiet.</summary>
    public static readonly TimeSpan Quiet = TimeSpan.FromMinutes(3);

    /// <summary>The windows the page reads, and the Central days each covers; null for every day.</summary>
    public static readonly IReadOnlyDictionary<string, int?> Windows = new Dictionary<string, int?>(StringComparer.Ordinal) { ["7d"] = 7, ["30d"] = 30, ["all"] = null };

    private static readonly TimeZoneInfo Central = TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

    /// <summary>The Central calendar day a moment falls on.</summary>
    /// <param name="at">The moment.</param>
    public static DateOnly DayOf(DateTimeOffset at) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(at, Central).DateTime);

    /// <summary>A window the page knows, else 7d.</summary>
    /// <param name="window">The window asked for.</param>
    public static string WindowOf(string? window) => window is not null && Windows.ContainsKey(window) ? window : "7d";

    /// <summary>
    /// The page's reading at <paramref name="now"/> over <paramref name="window"/>: the running lanes newest first, the
    /// four figures, the listed versions of the window newest first, a card a day newest first, and the newest listed
    /// version of all for the home strip.
    /// </summary>
    /// <param name="input">What the box posted and what the gate's files hold.</param>
    /// <param name="window">7d, 30d or all.</param>
    /// <param name="now">This process's clock.</param>
    public static FactoryView Build(FactoryInput input, string window, DateTimeOffset now)
    {
        window = WindowOf(window);
        var today = DayOf(now);
        int? span = Windows[window];
        bool InWindow(DateTimeOffset at) => span is not { } days || DayOf(at) > today.AddDays(-days);
        bool InWeek(DateTimeOffset at) => DayOf(at) > today.AddDays(-7);
        var listing = Listing(input);
        var ships = input.Ships.OrderByDescending(ship => ship.LandedAt).ToList();
        var cards = ships.Where(ship => listing.ContainsKey(ship.Version)).Select(ship => Card(ship, listing[ship.Version])).ToList();
        var publicRuns = input.Lanes.SelectMany(lane => lane.GateRuns.Select(run => (run, lane))).GroupBy(pair => pair.run).ToDictionary(group => group.Key, group => group.First().lane);
        var figures = new FactoryFigures(
            ships.Count(ship => DayOf(ship.LandedAt) == today),
            ships.Count(ship => InWeek(ship.LandedAt)),
            ships.FirstOrDefault(ship => ship.Tests is not null)?.Tests,
            input.Reds.Count(red => InWeek(red.At)));
        var windowShips = ships.Where(ship => InWindow(ship.LandedAt)).ToList();
        var windowReds = input.Reds.Where(red => InWindow(red.At)).ToList();
        var days = windowShips.Select(ship => DayOf(ship.LandedAt)).Concat(windowReds.Select(red => DayOf(red.At))).Distinct().OrderDescending()
            .Select(day => Day(day, windowShips, windowReds, listing, publicRuns)).ToList();
        bool quiet = input.Reading is not { } reading || now - reading.At > Quiet;
        var running = input.Reading is { } read
            ? input.Lanes.Where(lane => read.Running.Contains(lane.Key) && lane.Running).OrderByDescending(lane => lane.StartedAt ?? lane.SeenAt)
                .Select(lane => Running(lane, input.Reds)).ToList()
            : [];
        return new FactoryView(window, now, input.Reading?.At, quiet, input.Reading?.PrivateRunning ?? 0, running, figures,
            [.. cards.Where(card => card.LandedAt is { } at && InWindow(at))], windowShips.Count,
            ships.Count(ship => DayOf(ship.LandedAt) == today && !listing.ContainsKey(ship.Version)), days, cards.FirstOrDefault(),
            quiet ? 0 : input.Reading?.TheyardRunning ?? 0);
    }

    /// <summary>
    /// One lane's page by its key, or by its version for a listed version before the store; null when nothing public has
    /// the key. A stored lane still marked at work that a fresh reading no longer lists has ended (or shipped, with its
    /// versions), with no running clock; a reading older than <see cref="Quiet"/> leaves it as it was.
    /// </summary>
    /// <param name="input">What the box posted and what the gate's files hold.</param>
    /// <param name="key">The run key, or a version number.</param>
    /// <param name="now">This process's clock, which says whether the reading is fresh.</param>
    public static FactoryEntry? Lane(FactoryInput input, string? key, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }
        var listing = Listing(input);
        if (input.Lanes.Where(lane => lane.Key == key).OrderByDescending(lane => lane.SeenAt).FirstOrDefault() is { } found)
        {
            bool gone = found.Running && input.Reading is { } reading && now - reading.At <= Quiet && !reading.Running.Contains(found.Key);
            var lane = gone ? found with { State = found.ShippedVersions().Count > 0 ? FactoryRules.Live : FactoryRules.Ended, FinishedAt = found.SeenAt } : found;
            var versions = VersionsOf(lane, listing, input.Ships);
            var newest = lane.ShippedVersions().Reverse().Select(shipped => input.Ships.FirstOrDefault(ship => ship.Version == shipped.Version)).FirstOrDefault(ship => ship is not null);
            return !lane.Running && newest is not null
                ? Card(newest, listing[newest.Version]) with { Title = lane.Title, Area = lane.Area, State = FactoryRules.Live, Model = lane.Model, QueuedAt = lane.QueuedAt, StartedAt = lane.StartedAt, FinishedAt = lane.FinishedAt, Step = lane.Step, Steps = lane.Steps, Attempt = lane.Attempt, Versions = versions }
                : Running(lane, input.Reds) with { Versions = versions };
        }
        return FactoryRules.IsVersion(key) && listing.TryGetValue(key, out var listed) && input.Ships.FirstOrDefault(ship => ship.Version == key) is { } ship
            ? Card(ship, listed)
            : null;
    }

    /// <summary>The words of a Central day as the history card heads it: "Tuesday 29 December".</summary>
    /// <param name="day">The day.</param>
    public static string Label(DateOnly day) => day.ToString("dddd d MMMM", CultureInfo.InvariantCulture);

    /// <summary>
    /// Every listed version and what lists it: the checked-in list, and every version a stored public lane shipped. A
    /// version's own entry in the checked-in list names it (its title, area, sentence and figures) even when a lane
    /// shipped it, so four versions of one lane are four names; the lane gives the key its card opens and its commit.
    /// </summary>
    private static Dictionary<string, Listed> Listing(FactoryInput input)
    {
        var listing = new Dictionary<string, Listed>(StringComparer.Ordinal);
        var seeds = new Dictionary<string, FactorySeed>(StringComparer.Ordinal);
        foreach (var seed in input.Seeds)
        {
            seeds[seed.Version] = seed;
            listing[seed.Version] = new Listed(seed.Version, seed.Title, FactoryRules.AreaOf(seed.Area), seed.Note, seed.Commit, seed.Metric);
        }
        foreach (var lane in input.Lanes.OrderBy(lane => lane.SeenAt))
        {
            foreach (var shipped in lane.ShippedVersions())
            {
                listing[shipped.Version] = seeds.TryGetValue(shipped.Version, out var seed)
                    ? new Listed(lane.Key, seed.Title, FactoryRules.AreaOf(seed.Area), seed.Note, shipped.Commit ?? seed.Commit, seed.Metric)
                    : new Listed(lane.Key, lane.Title, lane.Area, lane.Note, shipped.Commit, null);
            }
        }
        return listing;
    }

    /// <summary>A lane's versions for its page, newest first, each under its listed title and with when it landed.</summary>
    private static IReadOnlyList<FactoryVersion> VersionsOf(FactoryLane lane, Dictionary<string, Listed> listing, IReadOnlyList<FactoryShip> ships) =>
        [.. lane.ShippedVersions().Reverse().Select(shipped =>
        {
            var listed = listing.GetValueOrDefault(shipped.Version);
            return new FactoryVersion(shipped.Version, shipped.Commit ?? listed?.Commit, listed?.Title ?? lane.Title, listed is null ? lane.Note : listed.Note,
                ships.FirstOrDefault(ship => ship.Version == shipped.Version)?.LandedAt);
        })];

    /// <summary>A shipped version as a card.</summary>
    private static FactoryEntry Card(FactoryShip ship, Listed listed) =>
        new(listed.Key, listed.Title, listed.Area, listed.Note, FactoryRules.Live, ship.Version, ship.LandedAt, ship.Review, ship.Tests, ship.Lines, ship.LiveSeconds,
            listed.Commit, listed.Metric, null, null, null, null, null, null, 1, [], []);

    /// <summary>A lane that has not shipped, with the jobs that failed in the newest of its stopped gate runs.</summary>
    private static FactoryEntry Running(FactoryLane lane, IReadOnlyList<FactoryRed> reds)
    {
        var failed = reds.Where(red => lane.GateRuns.Contains(red.Run)).OrderByDescending(red => red.At).FirstOrDefault()?.Failed ?? [];
        return new FactoryEntry(lane.Key, lane.Title, lane.Area, lane.Note, lane.State, lane.Version, null, null, null, null, null, lane.Commit, null,
            lane.Model, lane.QueuedAt, lane.StartedAt, lane.FinishedAt, lane.Step, lane.Steps, lane.Attempt, failed, []);
    }

    /// <summary>One Central day's card: its listed versions and its public lanes' stops newest first, and the rest as counts.</summary>
    private static FactoryDay Day(DateOnly day, List<FactoryShip> ships, List<FactoryRed> reds, Dictionary<string, Listed> listing, Dictionary<long, FactoryLane> publicRuns)
    {
        var dayShips = ships.Where(ship => DayOf(ship.LandedAt) == day).ToList();
        var dayReds = reds.Where(red => DayOf(red.At) == day).ToList();
        var rows = dayShips.Where(ship => listing.ContainsKey(ship.Version))
            .Select(ship => new FactoryRow(listing[ship.Version].Key, ship.Version, listing[ship.Version].Title, ship.LandedAt, ship.Review, []))
            .Concat(dayReds.Where(red => publicRuns.ContainsKey(red.Run))
                .Select(red => new FactoryRow(publicRuns[red.Run].Key, null, publicRuns[red.Run].Title, red.At, null, red.Failed)))
            .OrderByDescending(row => row.At).ToList();
        return new FactoryDay(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), Label(day), dayShips.Count, rows,
            dayShips.Count(ship => !listing.ContainsKey(ship.Version)), dayReds.Count(red => !publicRuns.ContainsKey(red.Run)), dayReds.Count);
    }

    /// <summary>What lists a version: the key its page is opened by, and the public words and figures it carries.</summary>
    private sealed record Listed(string Key, string Title, string Area, string? Note, string? Commit, FactoryMetric? Metric);
}
