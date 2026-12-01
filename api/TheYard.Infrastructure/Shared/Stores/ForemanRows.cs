namespace TheYard.Infrastructure.Shared.Stores;

/// <summary>A row of foreman.Run (ADR: The Foreman gets a model): one night, its lease and its record.</summary>
public sealed class ForemanRunRow
{
    /// <summary>The Central date of the 02:00 the run is for.</summary>
    public DateOnly Night { get; set; }

    /// <summary>1, 2 or 3.</summary>
    public int Attempt { get; set; }

    /// <summary>running, done, skipped or failed.</summary>
    public required string Status { get; set; }

    /// <summary>When the attempt started, milliseconds since the epoch, UTC.</summary>
    public long StartedMs { get; set; }

    /// <summary>When it finished, or null while it runs.</summary>
    public long? FinishedMs { get; set; }

    /// <summary>The build that ran it.</summary>
    public required string Version { get; set; }

    /// <summary>Input tokens, cached ones included.</summary>
    public long TokensIn { get; set; }

    /// <summary>Of those, the cached ones.</summary>
    public long TokensCached { get; set; }

    /// <summary>Output tokens.</summary>
    public long TokensOut { get; set; }

    /// <summary>Tool calls the agent made.</summary>
    public int ToolCalls { get; set; }

    /// <summary>Model turns retried.</summary>
    public int Retries { get; set; }

    /// <summary>Dollars a million input tokens, as read that night.</summary>
    public decimal PriceIn { get; set; }

    /// <summary>Dollars a million cached input tokens.</summary>
    public decimal PriceCached { get; set; }

    /// <summary>Dollars a million output tokens.</summary>
    public decimal PriceOut { get; set; }

    /// <summary>The run's trace id, or null.</summary>
    public string? TraceId { get; set; }

    /// <summary>The night's page as the route answers it, JSON.</summary>
    public string? PageJson { get; set; }

    /// <summary>Why it failed or skipped the model.</summary>
    public string? Note { get; set; }
}

/// <summary>A row of foreman.Finding: one sentence the agent wrote, kept or dropped.</summary>
public sealed class ForemanFindingRow
{
    /// <summary>The finding's id.</summary>
    public int Id { get; set; }

    /// <summary>Its night.</summary>
    public DateOnly Night { get; set; }

    /// <summary>Its place in the answer, from 1.</summary>
    public int Ordinal { get; set; }

    /// <summary>The sentence.</summary>
    public required string Text { get; set; }

    /// <summary>What it cited, JSON.</summary>
    public required string CitationsJson { get; set; }

    /// <summary>Whether the check kept it.</summary>
    public bool Kept { get; set; }
}

/// <summary>A row of foreman.Grade: a person's grade of one finding.</summary>
public sealed class ForemanGradeRow
{
    /// <summary>The grade's id.</summary>
    public int Id { get; set; }

    /// <summary>The finding graded.</summary>
    public int FindingId { get; set; }

    /// <summary>agree, wrong or not_incident.</summary>
    public required string Verdict { get; set; }

    /// <summary>The real cause, for wrong.</summary>
    public string? RealCause { get; set; }

    /// <summary>When it was graded.</summary>
    public long AtMs { get; set; }
}

/// <summary>The row of foreman.Price: the last good read of the three meters, Id 1.</summary>
public sealed class ForemanPriceRow
{
    /// <summary>Always 1.</summary>
    public int Id { get; set; }

    /// <summary>Dollars a million input tokens.</summary>
    public decimal PriceIn { get; set; }

    /// <summary>Dollars a million cached input tokens.</summary>
    public decimal PriceCached { get; set; }

    /// <summary>Dollars a million output tokens.</summary>
    public decimal PriceOut { get; set; }

    /// <summary>When it was read.</summary>
    public long ReadMs { get; set; }
}
