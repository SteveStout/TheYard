namespace TheYard.Application.Features.Admin.Cloud;

// #region trace-spans
/// <summary>
/// Port: one operation's spans as Application Insights kept them, oldest first (ADR: The Foreman gets a model). Every
/// span this site sends lands in the workspace's dependency table; a span is found by the operation it belongs to.
/// </summary>
public interface ITraceSpans
{
    /// <summary>The operation's spans, each with the properties asked for; empty while the workspace has not ingested them.</summary>
    /// <param name="operationId">The operation's trace id, 32 hex digits.</param>
    /// <param name="properties">The span properties to read, by name.</param>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<IReadOnlyList<TraceSpan>> SpansAsync(string operationId, IReadOnlyList<string> properties, CancellationToken cancellation);
}

/// <summary>One span as kept.</summary>
/// <param name="Name">Its name.</param>
/// <param name="DurationMs">How long it took.</param>
/// <param name="Properties">The properties asked for, by name; a property the span does not carry is empty.</param>
public sealed record TraceSpan(string Name, double DurationMs, IReadOnlyDictionary<string, string> Properties);
// #endregion trace-spans
