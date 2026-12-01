// A night with no network (ADR: The Foreman gets a model, recorded mode): replays a golden case's saved answer, making
// the same tool calls the recorded run made through the same toolbox, so the check reads what it would read live.
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Infrastructure.Features.Admin.Foreman;

/// <summary>One tool call a recorded run made.</summary>
/// <param name="Tool">ReadCard, ReadFailures, ReadRecord or ReadSource.</param>
/// <param name="Arguments">Its arguments, in order.</param>
public sealed record RecordedCall(string Tool, IReadOnlyList<string> Arguments);

// #region foreman-recorded
/// <summary>The reasoner that replays a saved answer.</summary>
/// <param name="answer">The saved answer, as the model wrote it.</param>
/// <param name="calls">The tool calls the recorded run made, in order.</param>
/// <param name="tokens">The recorded run's tokens in, cached and out.</param>
public sealed class RecordedReasoner(string answer, IReadOnlyList<RecordedCall> calls, (long In, long Cached, long Out) tokens) : IReasoner
{
    /// <summary>The trace id a recorded run carries: no trace was sent, so the reader answers from the recording.</summary>
    public const string TraceId = "recorded";

    /// <inheritdoc />
    public async Task<ReasonerAnswer> ReasonAsync(ReasonerAsk ask, ForemanToolbox tools, CancellationToken cancellation)
    {
        foreach (var call in calls)
        {
            string Arg(int at) => at < call.Arguments.Count ? call.Arguments[at] : "";
            _ = call.Tool switch
            {
                "ReadCard" => await tools.ReadCardAsync(Arg(0), cancellation),
                "ReadFailures" => await tools.ReadFailuresAsync(Arg(0), cancellation),
                "ReadRecord" => await tools.ReadRecordAsync(Arg(0), cancellation),
                "ReadSource" => await tools.ReadSourceAsync(Arg(0), Arg(1), cancellation),
                _ => "",
            };
        }
        int turns = Math.Min(ForemanCaps.Turns, 1 + (calls.Count + 1) / 2);
        return new ReasonerAnswer(answer, tokens.In, tokens.Cached, tokens.Out, turns, 0, TraceId);
    }
}
// #endregion foreman-recorded
