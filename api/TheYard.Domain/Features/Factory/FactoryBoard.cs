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
            ships.Count(ship => DayOf(ship.LandedAt) == today && !listing.ContainsKey(ship.Version)), days, cards.FirstOrDefault());
    }

    /// <summary>One lane's page by its key, or by its version for a listed version before the store; null when nothing public has the key.</summary>
    /// <param name="input">What the box posted and what the gate's files hold.</param>
    /// <param name="key">The run key, or a version number.</param>
    public static FactoryEntry? Lane(FactoryInput input, string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }
        var listing = Listing(input);
        if (input.Lanes.Where(lane => lane.Key == key).OrderByDescending(lane => lane.SeenAt).FirstOrDefault() is { } lane)
        {
            return lane.Version is { } version && !lane.Running && input.Ships.FirstOrDefault(ship => ship.Version == version) is { } shipped
                ? Card(shipped, listing[version]) with { State = FactoryRules.Live, Model = lane.Model, QueuedAt = lane.QueuedAt, StartedAt = lane.StartedAt, FinishedAt = lane.FinishedAt, Step = lane.Step, Steps = lane.Steps, Attempt = lane.Attempt }
                : Running(lane, input.Reds);
        }
        return FactoryRules.IsVersion(key) && listing.TryGetValue(key, out var listed) && input.Ships.FirstOrDefault(ship => ship.Version == key) is { } ship
            ? Card(ship, listed)
            : null;
    }

    /// <summary>The words of a Central day as the history card heads it: "Tuesday 29 December".</summary>
    /// <param name="day">The day.</param>
    public static string Label(DateOnly day) => day.ToString("dddd d MMMM", CultureInfo.InvariantCulture);

    /// <summary>Every listed version and what lists it: a stored public lane first, then the checked-in list.</summary>
    private static Dictionary<string, Listed> Listing(FactoryInput input)
    {
        var listing = new Dictionary<string, Listed>(StringComparer.Ordinal);
        foreach (var seed in input.Seeds)
        {
            listing[seed.Version] = new Listed(seed.Version, seed.Title, FactoryRules.AreaOf(seed.Area), seed.Note, seed.Commit, seed.Metric);
        }
        foreach (var lane in input.Lanes.Where(lane => lane.Version is not null).OrderBy(lane => lane.SeenAt))
        {
            listing.TryGetValue(lane.Version!, out var seeded);
            listing[lane.Version!] = new Listed(lane.Key, lane.Title, lane.Area, lane.Note ?? seeded?.Note, lane.Commit ?? seeded?.Commit, seeded?.Metric);
        }
        return listing;
    }

    /// <summary>A shipped version as a card.</summary>
    private static FactoryEntry Card(FactoryShip ship, Listed listed) =>
        new(listed.Key, listed.Title, listed.Area, listed.Note, FactoryRules.Live, ship.Version, ship.LandedAt, ship.Review, ship.Tests, ship.Lines, ship.LiveSeconds,
            listed.Commit, listed.Metric, null, null, null, null, null, null, 1, []);

    /// <summary>A lane that has not shipped, with the jobs that failed in the newest of its stopped gate runs.</summary>
    private static FactoryEntry Running(FactoryLane lane, IReadOnlyList<FactoryRed> reds)
    {
        var failed = reds.Where(red => lane.GateRuns.Contains(red.Run)).OrderByDescending(red => red.At).FirstOrDefault()?.Failed ?? [];
        return new FactoryEntry(lane.Key, lane.Title, lane.Area, lane.Note, lane.State, lane.Version, null, null, null, null, null, lane.Commit, null,
            lane.Model, lane.QueuedAt, lane.StartedAt, lane.FinishedAt, lane.Step, lane.Steps, lane.Attempt, failed);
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
