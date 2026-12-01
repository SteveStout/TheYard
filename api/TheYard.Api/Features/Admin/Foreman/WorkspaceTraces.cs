// A night's trace, read back (ADR: The Foreman gets a model): the agent's spans as the workspace kept them, found by the
// run's trace id, so the table on the card proves the telemetry arrived. Names, times, token counts and each tool's
// argument are logged; prompts and answers are not. A trace the workspace has not ingested yet, or a workspace that does
// not answer, is a trace marked not available with one sentence why.
using System.Globalization;
using TheYard.Application.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Api.Features.Admin.Foreman;

// #region foreman-traces
/// <summary>The run's spans as the card's steps.</summary>
/// <param name="spans">The workspace's spans of one operation.</param>
public sealed class WorkspaceTraces(ITraceSpans spans) : IForemanTraces
{
    /// <summary>The span properties a step reads: a model turn's tokens and a tool's argument.</summary>
    public static readonly IReadOnlyList<string> Properties = ["gen_ai.usage.input_tokens", "gen_ai.usage.output_tokens", "foreman.argument"];

    /// <inheritdoc />
    public async Task<ForemanTrace> ReadAsync(string traceId, CancellationToken cancellation)
    {
        if (traceId.Length != 32 || !traceId.All(Uri.IsHexDigit))
        {
            return new ForemanTrace(traceId, false, "This run kept no trace id the workspace can be asked for.", []);
        }
        try
        {
            var steps = Steps(await spans.SpansAsync(traceId.ToLowerInvariant(), Properties, cancellation));
            return steps.Count == 0
                ? new ForemanTrace(traceId, false, "Application Insights has not shown this run's spans yet; they arrive a few minutes after the run.", [])
                : new ForemanTrace(traceId, true, null, steps);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellation.IsCancellationRequested)
        {
            return new ForemanTrace(traceId, false, $"Application Insights did not answer ({ex.GetType().Name}).", []);
        }
    }

    /// <summary>The spans as steps: a chat span is a model turn with its tokens, an execute_tool span is a tool with its argument.</summary>
    /// <param name="read">The operation's spans, oldest first.</param>
    public static IReadOnlyList<ForemanTraceStep> Steps(IReadOnlyList<TraceSpan> read)
    {
        var steps = new List<ForemanTraceStep>();
        foreach (var span in read)
        {
            if (span.Name.StartsWith("chat", StringComparison.Ordinal))
            {
                steps.Add(new ForemanTraceStep("Model turn", (long)span.DurationMs, Number(span.Properties, Properties[0]) + Number(span.Properties, Properties[1])));
            }
            else if (span.Name.StartsWith("execute_tool", StringComparison.Ordinal))
            {
                string argument = span.Properties.GetValueOrDefault(Properties[2]) ?? "";
                steps.Add(new ForemanTraceStep($"Tool: {span.Name["execute_tool".Length..].Trim()}{(argument.Length > 0 ? " " + argument : "")}", (long)span.DurationMs, null));
            }
        }
        return steps;
    }

    private static long Number(IReadOnlyDictionary<string, string> properties, string name) =>
        long.TryParse(properties.GetValueOrDefault(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out long value) ? value : 0;
}
// #endregion foreman-traces
