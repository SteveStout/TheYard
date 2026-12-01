// One operation's spans from the workspace both Application Insights components send to (ADR: The Foreman gets a model),
// read with the site's identity through the same reader the cards use. Read only.
using System.Globalization;
using System.Text.RegularExpressions;
using TheYard.Application.Features.Admin.Cloud;

namespace TheYard.Api.Features.Admin.Cloud;

// #region insights-spans
/// <summary>The spans of one operation, by its trace id.</summary>
/// <param name="azure">The reader that queries the workspace.</param>
/// <param name="workspace">The workspace's resource path.</param>
public sealed partial class InsightsSpans(AzureMetrics azure, string workspace) : ITraceSpans
{
    /// <summary>The query: the operation's spans in the dependency table, oldest first, with the properties asked for.</summary>
    /// <param name="operationId">The trace id, 32 hex digits.</param>
    /// <param name="properties">The properties, plain names only.</param>
    public static string Kusto(string operationId, IReadOnlyList<string> properties) =>
        $"AppDependencies | where OperationId == '{operationId}' | order by TimeGenerated asc | project Name, DurationMs"
        + string.Concat(properties.Select((name, at) => $", P{at} = tostring(Properties['{name}'])"));

    /// <inheritdoc />
    public async Task<IReadOnlyList<TraceSpan>> SpansAsync(string operationId, IReadOnlyList<string> properties, CancellationToken cancellation)
    {
        if (!TraceId().IsMatch(operationId) || properties.Any(name => !PropertyName().IsMatch(name)))
        {
            throw new ArgumentException("A trace id is 32 hex digits and a property a plain name.", nameof(operationId));
        }
        var rows = await azure.QueryAsync(workspace, Kusto(operationId, properties), cancellation);
        return [.. rows.Select(row => new TraceSpan(
            row.GetValueOrDefault("Name") ?? "",
            double.TryParse(row.GetValueOrDefault("DurationMs"), NumberStyles.Float, CultureInfo.InvariantCulture, out double ms) ? ms : 0,
            properties.Select((name, at) => (name, value: row.GetValueOrDefault($"P{at}") ?? "")).ToDictionary(pair => pair.name, pair => pair.value, StringComparer.Ordinal)))];
    }

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex TraceId();

    [GeneratedRegex(@"^[A-Za-z0-9_.]+$")]
    private static partial Regex PropertyName();
}
// #endregion insights-spans
