namespace JobHunt.Domain.Features.Campaign;

/// <summary>The stored facts the company-fit score reads.</summary>
/// <param name="LeaderAbove">The person is an engineering leader the leaders lane named one level above the seat (RULE 73 check 2).</param>
/// <param name="Size">The company's employees from the research list, 0 when unknown.</param>
/// <param name="RemoteFirst">The company's stance is remote.</param>
/// <param name="LastDotNetPostingAt">The newest .NET or Azure posting the scan or the leads files saw.</param>
public sealed record IcpInputs(bool LeaderAbove, int Size, bool RemoteFirst, DateOnly? LastDotNetPostingAt);

/// <summary>
/// The company-fit score (ADR-118, the addendum "the fit line gets the room it needs, and the proof line follows the proof
/// key"): two points for the leader one level above the seat, one for 50 to 1,000 people, one for a remote company, one for a
/// .NET or Azure posting in the last 14 days. It is an order and nothing else: the send sorts the day's eligible first
/// touches by it inside their own group (SendOrder), and it never raises a cap, adds a send or changes who is eligible.
/// </summary>
public static class IcpScore
{
    /// <summary>The points for the leader one level above the seat.</summary>
    public const int LeaderPoints = 2;

    /// <summary>The smallest company the size point takes.</summary>
    public const int SmallestSize = 50;

    /// <summary>The largest company the size point takes.</summary>
    public const int LargestSize = 1000;

    /// <summary>How recent a .NET or Azure posting must be, in days, for its point.</summary>
    public const int DotNetDays = 14;

    /// <summary>The score for one lead on a Central day, 0 to 5.</summary>
    public static int Score(IcpInputs inputs, DateOnly today) =>
        (inputs.LeaderAbove ? LeaderPoints : 0)
        + (inputs.Size is >= SmallestSize and <= LargestSize ? 1 : 0)
        + (inputs.RemoteFirst ? 1 : 0)
        + (inputs.LastDotNetPostingAt is { } seen && seen >= today.AddDays(-DotNetDays) ? 1 : 0);
}
