using System.Text.Json;

namespace TheYard.Application.Features.Admin.Foreman;

/// <summary>The price of a million tokens on the deployment's three meters, as read from the Azure Retail Prices API.</summary>
/// <param name="In">Input tokens.</param>
/// <param name="Cached">Cached input tokens.</param>
/// <param name="Out">Output tokens.</param>
/// <param name="ReadMs">When they were read, milliseconds since the epoch, UTC.</param>
public sealed record ForemanPrices(decimal In, decimal Cached, decimal Out, long ReadMs)
{
    /// <summary>The three meters' prices this build carries for gpt-5-mini on Global Standard, used only until a read succeeds.</summary>
    public static readonly ForemanPrices Known = new(0.25m, 0.025m, 2.00m, 0);
}

/// <summary>One night's run as kept in foreman.Run.</summary>
/// <param name="Night">The Central date of the 02:00 it is for.</param>
/// <param name="Attempt">1, 2 or 3.</param>
/// <param name="Status">running, done, skipped or failed.</param>
/// <param name="StartedMs">When the attempt started.</param>
/// <param name="FinishedMs">When it finished, or null while it runs.</param>
/// <param name="Version">The build that ran it.</param>
/// <param name="TokensIn">Input tokens, cached ones included.</param>
/// <param name="TokensCached">Of those, the cached ones.</param>
/// <param name="TokensOut">Output tokens.</param>
/// <param name="ToolCalls">Tool calls.</param>
/// <param name="Retries">Model turns retried.</param>
/// <param name="Prices">The prices used.</param>
/// <param name="TraceId">The run's trace id, or null.</param>
/// <param name="PageJson">The night's page as the route answers it, or null.</param>
/// <param name="Note">Why it failed or skipped the model, or null.</param>
public sealed record ForemanRun(DateOnly Night, int Attempt, string Status, long StartedMs, long? FinishedMs, string Version, long TokensIn, long TokensCached, long TokensOut, int ToolCalls, int Retries, ForemanPrices Prices, string? TraceId, string? PageJson, string? Note)
{
    /// <summary>What the run cost in dollars, computed from its tokens and its prices, never kept rounded.</summary>
    public decimal Cost => ((TokensIn - TokensCached) * Prices.In + TokensCached * Prices.Cached + TokensOut * Prices.Out) / 1_000_000m;

    /// <summary>How long it took, in seconds; zero while it runs.</summary>
    public double Seconds => FinishedMs is { } finished ? (finished - StartedMs) / 1000d : 0;
}

/// <summary>One sentence the agent wrote, kept or dropped, as kept in foreman.Finding.</summary>
/// <param name="Id">Its id, which a grade names.</param>
/// <param name="Ordinal">Its place in the answer, from 1.</param>
/// <param name="Text">The sentence.</param>
/// <param name="CitationsJson">What it cited, JSON.</param>
/// <param name="Kept">Whether the check kept it.</param>
public sealed record ForemanFinding(int Id, int Ordinal, string Text, string CitationsJson, bool Kept);

// #region foreman-store
/// <summary>
/// Port: the Foreman's own schema (ADR: The Foreman gets a model). The night's row is its lease: the insert starts a run,
/// so a second process or a second tick fails it and does nothing; a stale or failed row is taken again by its attempt.
/// </summary>
public interface IForemanStore
{
    /// <summary>A night's run, or null when it has none.</summary>
    /// <param name="night">The night.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<ForemanRun?> RunAsync(DateOnly night, CancellationToken cancellation);

    /// <summary>Inserts a night's first attempt; false when the night already has a row.</summary>
    /// <param name="run">The run, running.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<bool> StartAsync(ForemanRun run, CancellationToken cancellation);

    /// <summary>Takes a night again as the next attempt; false when another process took it first.</summary>
    /// <param name="run">The run, running, with its attempt one past the row's.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<bool> RetakeAsync(ForemanRun run, CancellationToken cancellation);

    /// <summary>Writes the run as it finished and its sentences, replacing any an earlier attempt wrote.</summary>
    /// <param name="run">The run, finished.</param>
    /// <param name="findings">Every sentence, kept or dropped; their ids are ignored.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task FinishAsync(ForemanRun run, IReadOnlyList<ForemanFinding> findings, CancellationToken cancellation);

    /// <summary>The newest nights, newest first.</summary>
    /// <param name="nights">How many.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<IReadOnlyList<ForemanRun>> RecentAsync(int nights, CancellationToken cancellation);

    /// <summary>A night's sentences, in order.</summary>
    /// <param name="night">The night.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<IReadOnlyList<ForemanFinding>> FindingsAsync(DateOnly night, CancellationToken cancellation);

    /// <summary>The last good price read, or null.</summary>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<ForemanPrices?> PricesAsync(CancellationToken cancellation);

    /// <summary>Keeps a good price read in place of the last.</summary>
    /// <param name="prices">The read.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task KeepPricesAsync(ForemanPrices prices, CancellationToken cancellation);
}

/// <summary>One graded finding, as the grades script turns it into a golden case.</summary>
/// <param name="FindingId">The finding.</param>
/// <param name="Night">Its night, yyyy-MM-dd.</param>
/// <param name="Text">The sentence.</param>
/// <param name="CitationsJson">What it cited, JSON.</param>
/// <param name="Verdict">agree, wrong or not_incident.</param>
/// <param name="RealCause">The real cause, for wrong.</param>
/// <param name="AtMs">When it was graded.</param>
/// <param name="PageJson">The night's page, whose readings the case is built from.</param>
public sealed record ForemanGradedFinding(int FindingId, string Night, string Text, string CitationsJson, string Verdict, string? RealCause, long AtMs, string? PageJson);

/// <summary>Port: a person's grades of the agent's findings (ADR: The Foreman gets a model, rung 4).</summary>
public interface IForemanGrades
{
    /// <summary>Keeps a grade of a kept finding; false when no kept finding has the id.</summary>
    /// <param name="findingId">The finding.</param>
    /// <param name="verdict">agree, wrong or not_incident.</param>
    /// <param name="realCause">The real cause, for wrong.</param>
    /// <param name="atMs">When.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    Task<bool> GradeAsync(int findingId, string verdict, string? realCause, long atMs, CancellationToken cancellation);

    /// <summary>Findings graded, each counted once by its newest grade.</summary>
    /// <param name="cancellation">The request's cancellation.</param>
    Task<ForemanGraded> CountsAsync(CancellationToken cancellation);

    /// <summary>Every graded finding by its newest grade, newest first, with its night's page.</summary>
    /// <param name="cancellation">The request's cancellation.</param>
    Task<IReadOnlyList<ForemanGradedFinding>> GradedAsync(CancellationToken cancellation);
}

/// <summary>Port: the Azure Retail Prices API's three meters for the deployment.</summary>
public interface IForemanPriceList
{
    /// <summary>The three prices, or null when the API did not answer after its retries.</summary>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<ForemanPrices?> ReadAsync(CancellationToken cancellation);
}

/// <summary>Port: a run's trace, read back from the workspace by its trace id.</summary>
public interface IForemanTraces
{
    /// <summary>The run's spans, or a trace marked not available with why.</summary>
    /// <param name="traceId">The run's trace id.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<ForemanTrace> ReadAsync(string traceId, CancellationToken cancellation);
}
// #endregion foreman-store

/// <summary>The night's clock: which night a moment belongs to, and the limits a month is held to.</summary>
public static class ForemanNights
{
    /// <summary>The month's model cost at which a night skips the model.</summary>
    public const decimal MonthStop = 4.00m;

    /// <summary>The month's model cost at which the Monitored tile reads red, the budget's own amount.</summary>
    public const decimal MonthBudget = 5.00m;

    /// <summary>A running row older than this was cut off by a roll and may be taken again.</summary>
    public const long StaleMs = 10 * 60_000;

    /// <summary>Attempts a night may take.</summary>
    public const int Attempts = 3;

    /// <summary>The wire's own JSON: snake case, as the route answers it, so a kept page reads back as it was served.</summary>
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private static readonly TimeZoneInfo Central = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");

    /// <summary>The night a moment belongs to: the Central date of the most recent 02:00 that has passed.</summary>
    /// <param name="now">The moment.</param>
    public static DateOnly NightOf(DateTimeOffset now)
    {
        var local = TimeZoneInfo.ConvertTime(now, Central);
        var day = DateOnly.FromDateTime(local.DateTime);
        return local.TimeOfDay >= TimeSpan.FromHours(2) ? day : day.AddDays(-1);
    }

    /// <summary>What the nights of a month cost so far.</summary>
    /// <param name="runs">Recent runs.</param>
    /// <param name="night">A night of the month.</param>
    public static decimal MonthCost(IEnumerable<ForemanRun> runs, DateOnly night) =>
        runs.Where(run => run.Night.Year == night.Year && run.Night.Month == night.Month).Sum(run => run.Cost);
}
