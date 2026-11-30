namespace JobHunt.Application.Features.NetworkLog;

/// <summary>What one row came to.</summary>
internal enum ReconnectOutcome
{
    /// <summary>A guard held it.</summary>
    Held,

    /// <summary>A check failed or the send did not read back.</summary>
    Failed,

    /// <summary>Sent and read back.</summary>
    Sent,

    /// <summary>Drafted, in shadow.</summary>
    Drafted,

    /// <summary>A no-email day: nothing more goes this pass.</summary>
    Stopped,
}

/// <summary>One pass's inputs and running counts.</summary>
/// <param name="inputs">What the guards read from the share.</param>
/// <param name="sentTo">The companies sent a reconnect in the last 60 days, this pass's added as they go.</param>
internal sealed class ReconnectPass(ReconnectInputs inputs, List<string> sentTo)
{
    /// <summary>What the guards read from the share.</summary>
    public ReconnectInputs Inputs => inputs;

    /// <summary>The companies sent a reconnect in the last 60 days.</summary>
    public List<string> SentTo => sentTo;

    /// <summary>The companies this pass sent or drafted to.</summary>
    public List<string> GoneTo { get; } = [];

    /// <summary>Held rows by the first guard that held them.</summary>
    public Dictionary<string, int> Held { get; } = new(StringComparer.Ordinal);

    /// <summary>Failed rows, each with the reason.</summary>
    public List<string> Failed { get; } = [];

    /// <summary>Every held or failed row with every reason, for the day's held file.</summary>
    public List<(Conversation Row, IReadOnlyList<string> Reasons)> Lines { get; } = [];

    /// <summary>Reconnects sent and read back.</summary>
    public int Sent { get; set; }

    /// <summary>Reconnects drafted, in shadow.</summary>
    public int Drafted { get; set; }

    /// <summary>Counts a failed row and writes its held line.</summary>
    public ReconnectOutcome Fail(Conversation row, string reason)
    {
        Failed.Add($"{row.PersonKey}: {reason}");
        Lines.Add((row, [reason]));
        return ReconnectOutcome.Failed;
    }
}
