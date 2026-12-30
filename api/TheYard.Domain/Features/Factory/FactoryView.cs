// The factory page's reading as FactoryBoard builds it (ADR: The software factory is a page of its own). The wire
// is snake_case under these names. Nothing here carries a lane's name: a lane is its opaque key and its public title,
// and a version nobody listed is only counted.
namespace TheYard.Domain.Features.Factory;

/// <summary>What the box posted and what the gate's files hold, the board's whole input.</summary>
/// <param name="Reading">The newest reading of the box; null before the first.</param>
/// <param name="Lanes">Every stored public lane attempt.</param>
/// <param name="Ships">Every version the gate shipped.</param>
/// <param name="Reds">Every gate run that stopped a version.</param>
/// <param name="Seeds">The versions the checked-in list names.</param>
public sealed record FactoryInput(FactoryReading? Reading, IReadOnlyList<FactoryLane> Lanes, IReadOnlyList<FactoryShip> Ships, IReadOnlyList<FactoryRed> Reds, IReadOnlyList<FactorySeed> Seeds);

// #region factory-view
/// <summary>The page's reading.</summary>
/// <param name="Window">The window read: 7d, 30d or all.</param>
/// <param name="AsOf">When it was built.</param>
/// <param name="ReadingAt">When the box last posted; null before the first reading.</param>
/// <param name="Quiet">True when the box has not posted for three minutes: the belt and the clock stop.</param>
/// <param name="PrivateRunning">How many private lanes were running at the last reading.</param>
/// <param name="Running">The public lanes running at the last reading, newest first.</param>
/// <param name="Figures">The four figures.</param>
/// <param name="Cards">The window's listed versions, newest first.</param>
/// <param name="Versions">How many versions shipped in the window, listed or not.</param>
/// <param name="UnlistedToday">How many versions shipped today that nobody listed.</param>
/// <param name="Days">A card a Central day with something on it, newest first.</param>
/// <param name="LastListed">The newest listed version of all, for the home strip; null when none is listed.</param>
/// <param name="TheyardRunning">How many lanes building this site were running at the last reading, public or private; 0 when the server is quiet.</param>
public sealed record FactoryView(
    string Window,
    DateTimeOffset AsOf,
    DateTimeOffset? ReadingAt,
    bool Quiet,
    int PrivateRunning,
    IReadOnlyList<FactoryEntry> Running,
    FactoryFigures Figures,
    IReadOnlyList<FactoryEntry> Cards,
    int Versions,
    int UnlistedToday,
    IReadOnlyList<FactoryDay> Days,
    FactoryEntry? LastListed,
    int TheyardRunning);
// #endregion factory-view

/// <summary>The four figures, on Central calendar days.</summary>
/// <param name="Today">Versions shipped today.</param>
/// <param name="Week">Versions shipped in the last seven days.</param>
/// <param name="Tests">Tests passing in the newest run that has a count; null when none has.</param>
/// <param name="Stopped">Gate runs stopped in the last seven days.</param>
public sealed record FactoryFigures(int Today, int Week, int? Tests, int Stopped);

/// <summary>One lane or listed version, as a card, a band or a lane page draws it.</summary>
/// <param name="Key">What its page is opened by: the run key, or the version for a version before the store.</param>
/// <param name="Title">Its public title.</param>
/// <param name="Area">Its area.</param>
/// <param name="Note">Its one sentence; null for none.</param>
/// <param name="State">One of FactoryRules.States.</param>
/// <param name="Version">The version it shipped as; null before.</param>
/// <param name="LandedAt">When it landed; null before.</param>
/// <param name="Review">How CodeRabbit's review went; null before it landed.</param>
/// <param name="Tests">Tests passing in its gate run; null when not held.</param>
/// <param name="Lines">Lines it changed; null when not held.</param>
/// <param name="LiveSeconds">Seconds from push to live; null when not held.</param>
/// <param name="Commit">Its commit; null when not known.</param>
/// <param name="Metric">Its before and after; null for none.</param>
/// <param name="Model">The model in words; null when not known.</param>
/// <param name="QueuedAt">When it was queued; null when not known.</param>
/// <param name="StartedAt">When it started; null when not known.</param>
/// <param name="FinishedAt">When it finished; null while it runs.</param>
/// <param name="Step">The step of Claude's plan; null when not read.</param>
/// <param name="Steps">The steps in Claude's plan; null when not read.</param>
/// <param name="Attempt">Which attempt, from 1.</param>
/// <param name="Failed">The jobs that failed in its newest stopped gate run; empty for none.</param>
/// <param name="Versions">On a lane's page, every version the lane shipped, newest first; empty on a card.</param>
public sealed record FactoryEntry(
    string Key,
    string Title,
    string Area,
    string? Note,
    string State,
    string? Version,
    DateTimeOffset? LandedAt,
    FactoryReview? Review,
    int? Tests,
    int? Lines,
    int? LiveSeconds,
    string? Commit,
    FactoryMetric? Metric,
    string? Model,
    DateTimeOffset? QueuedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    int? Step,
    int? Steps,
    int Attempt,
    IReadOnlyList<string> Failed,
    IReadOnlyList<FactoryVersion> Versions);

/// <summary>One version on a lane's page: its own listed title and sentence when the checked-in list names it, else the lane's.</summary>
/// <param name="Version">The version.</param>
/// <param name="Commit">Its commit; null when not known.</param>
/// <param name="Title">Its public title.</param>
/// <param name="Note">Its one sentence; null for none.</param>
/// <param name="LandedAt">When it landed; null when the gate's files no longer hold it.</param>
public sealed record FactoryVersion(string Version, string? Commit, string Title, string? Note, DateTimeOffset? LandedAt);

/// <summary>One Central day's card.</summary>
/// <param name="Date">The day, yyyy-MM-dd.</param>
/// <param name="Label">The day in words, "Tuesday 29 December".</param>
/// <param name="Shipped">How many versions shipped that day.</param>
/// <param name="Rows">Its listed versions and its public lanes' stops, newest first.</param>
/// <param name="Unlisted">Versions that day nobody listed.</param>
/// <param name="StoppedUnlisted">Gate runs stopped that day on unlisted work.</param>
/// <param name="Stopped">Every gate run stopped that day.</param>
public sealed record FactoryDay(string Date, string Label, int Shipped, IReadOnlyList<FactoryRow> Rows, int Unlisted, int StoppedUnlisted, int Stopped);

/// <summary>One row of a day's card: a listed version, or a public lane's stopped run.</summary>
/// <param name="Key">The page it opens.</param>
/// <param name="Version">The version; null for a stopped run.</param>
/// <param name="Title">The public title.</param>
/// <param name="At">When it landed, or when the stopped run's branch was pushed.</param>
/// <param name="Review">How the version's review went; null for a stopped run.</param>
/// <param name="Failed">The jobs that failed; empty for a version.</param>
public sealed record FactoryRow(string Key, string? Version, string Title, DateTimeOffset At, FactoryReview? Review, IReadOnlyList<string> Failed);
