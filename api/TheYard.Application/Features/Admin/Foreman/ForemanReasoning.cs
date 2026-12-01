namespace TheYard.Application.Features.Admin.Foreman;

// #region foreman-reasoner
/// <summary>
/// Port: the model rung of the Foreman (ADR: The Foreman gets a model). One night's ask goes in with four read-only tools,
/// and the model's answer comes back as the JSON the check reads, with what the run cost in tokens. It suggests and
/// never acts: the only things it can call are the tools it is handed, and every one of them reads.
/// </summary>
public interface IReasoner
{
    /// <summary>Asks the model about one night.</summary>
    /// <param name="ask">The instructions and the night's readings.</param>
    /// <param name="tools">The four tools, logged and capped for this run.</param>
    /// <param name="cancellation">The run's cancellation, which carries its time cap.</param>
    Task<ReasonerAnswer> ReasonAsync(ReasonerAsk ask, ForemanToolbox tools, CancellationToken cancellation);
}

/// <summary>One night's ask.</summary>
/// <param name="Night">The night's key, the Central date of the 02:00 it is for, as yyyy-MM-dd.</param>
/// <param name="Instructions">The standing instructions, the same every night.</param>
/// <param name="Prompt">The night's readings and the night's question.</param>
public sealed record ReasonerAsk(string Night, string Instructions, string Prompt);

/// <summary>What the model answered, and what it cost.</summary>
/// <param name="Text">The answer, JSON as the instructions ask for it.</param>
/// <param name="TokensIn">Input tokens across every turn, cached ones included.</param>
/// <param name="TokensCached">Of those, the ones served from the prompt cache.</param>
/// <param name="TokensOut">Output tokens across every turn, reasoning included.</param>
/// <param name="Turns">How many model turns the run took.</param>
/// <param name="Retries">How many turns were retried after a transient failure.</param>
/// <param name="TraceId">The run's trace id, or null when no trace was recorded.</param>
public sealed record ReasonerAnswer(string Text, long TokensIn, long TokensCached, long TokensOut, int Turns, int Retries, string? TraceId);

/// <summary>The caps on one run (ADR: The Foreman gets a model, the caps).</summary>
public static class ForemanCaps
{
    /// <summary>Model turns in one run.</summary>
    public const int Turns = 6;

    /// <summary>Tool calls in one run.</summary>
    public const int ToolCalls = 8;

    /// <summary>Seconds one run may take.</summary>
    public const int Seconds = 120;

    /// <summary>Output tokens one turn may write.</summary>
    public const int OutputTokens = 4000;

    /// <summary>Characters one tool answer carries.</summary>
    public const int ToolCharacters = 6000;

    /// <summary>Sentences one answer may hold.</summary>
    public const int Claims = 5;

    /// <summary>Characters one sentence may hold.</summary>
    public const int ClaimCharacters = 240;
}
// #endregion foreman-reasoner
