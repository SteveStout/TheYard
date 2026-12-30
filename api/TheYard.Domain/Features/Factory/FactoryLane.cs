// What the factory page knows (ADR: The software factory is a page of its own, and ADR: A lane is private until it is
// marked public): a public lane as the box agent posts it and as the store keeps it, a version from the gate's
// files, a stopped gate run, and a version the checked-in list names. A private lane is never one of these: the
// agent sends only how many are running, and the gate's files lose their lane names before they reach this ring.
namespace TheYard.Domain.Features.Factory;

// #region factory-lane
/// <summary>One attempt of a public lane, as the factory page may show it.</summary>
/// <param name="Key">The opaque run key the box agent made; never the lane's name.</param>
/// <param name="Title">The lane's public title.</param>
/// <param name="Area">One of <see cref="FactoryRules.Areas"/>.</param>
/// <param name="Note">The lane's one public sentence; null for none.</param>
/// <param name="Model">The model in words, "Claude Opus 5.5"; null when not known.</param>
/// <param name="State">One of <see cref="FactoryRules.States"/>.</param>
/// <param name="QueuedAt">When it was queued; null when not known.</param>
/// <param name="StartedAt">When it started; null when not known.</param>
/// <param name="FinishedAt">When it finished; null while it runs.</param>
/// <param name="Step">The step of its plan it is on; null when not read.</param>
/// <param name="Steps">The steps in its plan; null when not read.</param>
/// <param name="Attempt">Which attempt this is, from 1.</param>
/// <param name="Version">The version it landed as; null before it lands.</param>
/// <param name="Commit">The landed commit; null before it lands.</param>
/// <param name="GateRuns">The gate runs its branches started.</param>
/// <param name="SeenAt">When the box last posted it.</param>
/// <param name="Versions">Every version it shipped with its commit, oldest first, at most twenty; null in a document kept before the list.</param>
public sealed record FactoryLane(
    string Key,
    string Title,
    string Area,
    string? Note,
    string? Model,
    string State,
    DateTimeOffset? QueuedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    int? Step,
    int? Steps,
    int Attempt,
    string? Version,
    string? Commit,
    IReadOnlyList<long> GateRuns,
    DateTimeOffset SeenAt,
    IReadOnlyList<FactoryShipped>? Versions = null)
{
    /// <summary>True while the lane is queued, building, in the gate or stopped by it and not finished.</summary>
    public bool Running => FinishedAt is null && State is FactoryRules.Queued or FactoryRules.Building or FactoryRules.Gate or FactoryRules.Stopped;

    /// <summary>Every version it shipped, oldest first: its list, else the one version a document kept before the list holds.</summary>
    public IReadOnlyList<FactoryShipped> ShippedVersions() =>
        Versions is { Count: > 0 } list ? list : Version is { } version ? [new FactoryShipped(version, Commit)] : [];
}

/// <summary>One version a lane shipped, with its commit.</summary>
/// <param name="Version">The version.</param>
/// <param name="Commit">Its landed commit; null when not known.</param>
public sealed record FactoryShipped(string Version, string? Commit);

/// <summary>One version as the box agent posts it: either field may be missing or wrong until the rules admit it.</summary>
/// <param name="Version">The version.</param>
/// <param name="Commit">Its landed commit.</param>
public sealed record FactoryShippedPost(string? Version, string? Commit);
// #endregion factory-lane

/// <summary>A lane as the box agent posts it: every field may be missing or wrong until the rules admit it.</summary>
/// <param name="Key">The opaque run key.</param>
/// <param name="Title">The public title.</param>
/// <param name="Area">The area.</param>
/// <param name="Note">The one sentence.</param>
/// <param name="Model">The model in words.</param>
/// <param name="State">The state.</param>
/// <param name="QueuedAt">When it was queued.</param>
/// <param name="StartedAt">When it started.</param>
/// <param name="FinishedAt">When it finished.</param>
/// <param name="Step">The step of its plan.</param>
/// <param name="Steps">The steps in its plan.</param>
/// <param name="Attempt">Which attempt.</param>
/// <param name="Version">The version it landed as.</param>
/// <param name="Commit">The landed commit.</param>
/// <param name="GateRuns">The gate run ids.</param>
/// <param name="Versions">Every version it shipped with its commit, oldest first.</param>
public sealed record FactoryLanePost(
    string? Key,
    string? Title,
    string? Area,
    string? Note,
    string? Model,
    string? State,
    DateTimeOffset? QueuedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    int? Step,
    int? Steps,
    int? Attempt,
    string? Version,
    string? Commit,
    IReadOnlyList<long>? GateRuns,
    IReadOnlyList<FactoryShippedPost>? Versions = null);

/// <summary>One reading of the box: when it was posted, how many private lanes were running, and the public lanes running then.</summary>
/// <param name="At">When the reading arrived, by this process's clock.</param>
/// <param name="PrivateRunning">How many private lanes were running.</param>
/// <param name="Running">The keys of the public lanes running in it.</param>
/// <param name="TheyardRunning">How many lanes building this site were running, public or private; null from an agent that did not count them.</param>
public sealed record FactoryReading(DateTimeOffset At, int PrivateRunning, IReadOnlyList<string> Running, int? TheyardRunning = null);

/// <summary>How a version's CodeRabbit review went, as the findings file says it.</summary>
public enum FactoryReview
{
    /// <summary>CodeRabbit reviewed it.</summary>
    Reviewed,

    /// <summary>CodeRabbit was rate limited and did not review it.</summary>
    RateLimited,

    /// <summary>No review finished inside the ceiling.</summary>
    NotReviewed,
}

/// <summary>One version the gate shipped, from its files.</summary>
/// <param name="Version">The version.</param>
/// <param name="LandedAt">The gate's ranAt, else the review row's at.</param>
/// <param name="Review">How its review went.</param>
/// <param name="Tests">Tests passing in its gate run; null when the file no longer holds it.</param>
/// <param name="Lines">Lines it changed; null when not held.</param>
/// <param name="LiveSeconds">Seconds from push to live; null when not held.</param>
public sealed record FactoryShip(string Version, DateTimeOffset LandedAt, FactoryReview Review, int? Tests, int? Lines, int? LiveSeconds);

/// <summary>A gate run that stopped a version, without the lane its branch named.</summary>
/// <param name="Run">The gate run id.</param>
/// <param name="At">When its branch was pushed.</param>
/// <param name="Failed">The jobs that failed.</param>
public sealed record FactoryRed(long Run, DateTimeOffset At, IReadOnlyList<string> Failed);

/// <summary>A before and after figure a version's entry holds.</summary>
/// <param name="Unit">What is counted, "bytes".</param>
/// <param name="Before">The figure before.</param>
/// <param name="After">The figure after.</param>
public sealed record FactoryMetric(string Unit, long Before, long After);

/// <summary>A past version the checked-in list names, with its public title.</summary>
/// <param name="Version">The version.</param>
/// <param name="Commit">Its commit, as short as the list writes it.</param>
/// <param name="Title">Its public title.</param>
/// <param name="Area">Its area.</param>
/// <param name="Note">Its one sentence; null for none.</param>
/// <param name="Metric">Its before and after; null for none.</param>
public sealed record FactorySeed(string Version, string? Commit, string Title, string Area, string? Note, FactoryMetric? Metric);
