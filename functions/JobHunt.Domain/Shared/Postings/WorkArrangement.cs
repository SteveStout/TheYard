namespace JobHunt.Domain.Shared.Postings;

/// <summary>
/// RULE 76 check 2's three groups, one rule with two readers: the night's picker ranks its passed rows by them
/// (JobsGates.Arrangement) and the 6 AM apply list orders its rows by them, so the two cannot drift.
/// </summary>
public static class WorkArrangement
{
    /// <summary>Fully remote.</summary>
    public const int Remote = 0;

    /// <summary>St. Louis-area hybrid at one day or less, or with its days unknown.</summary>
    public const int StLouis = 1;

    /// <summary>Every other US hybrid or onsite role, and a role whose arrangement nothing read.</summary>
    public const int Other = 2;

    /// <summary>The group of what the picker's remote gate read (its Remote column): remote, St. Louis hybrid, anything else.</summary>
    /// <param name="remote">The remote read, as JobsGates.RemoteRead writes it.</param>
    public static int Group(string remote) => remote switch
    {
        "remote" => Remote,
        "hybrid, days unknown" => StLouis,
        _ when remote.StartsWith("St. Louis hybrid", StringComparison.Ordinal) => StLouis,
        _ => Other,
    };
}
