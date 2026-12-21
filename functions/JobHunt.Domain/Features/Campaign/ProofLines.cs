namespace JobHunt.Domain.Features.Campaign;

/// <summary>
/// The proof line a fit-line template carries before its link (ADR-118, the addendum "the fit line gets the room it needs,
/// and the proof line follows the proof key"): one sentence chosen by the lead's proof key from this closed list, then
/// "Check my work in two minutes:". The two new texts are Steve's, approved word for word on 20 December 2026 at 19:00 CST
/// ("I approve all of these"); a key that is empty or not one of the four renders the sentence A v4 to P v4 carried. Nothing
/// outside this list is written into an email here, and a new text waits for his yes.
/// </summary>
public static class ProofLines
{
    /// <summary>The template's slot for the line.</summary>
    public const string Slot = "{ProofLine}";

    /// <summary>The AI key's line: the test gate.</summary>
    public const string Ai = "Every version passes a test gate before it ships. Check my work in two minutes:";

    /// <summary>The platform, reliability and leadership keys' line: the two stores and the written decisions.</summary>
    public const string Platform = "Two Azure data stores, one codebase, 150+ written decisions. Check my work in two minutes:";

    /// <summary>The line for an empty or unknown key: the check line A v4, A v5, P v3 and P v4 carry (FitLine.CheckLine).</summary>
    public const string Default = FitLine.CheckLine;

    /// <summary>The closed list, in the order above.</summary>
    public static IReadOnlyList<string> All { get; } = [Ai, Platform, Default];

    /// <summary>The proof line for a key, read as the proof key's own reader reads it (trimmed, any case).</summary>
    public static string For(string? proofKey) => Key(proofKey) switch
    {
        ProofKey.Ai => Ai,
        ProofKey.Platform or ProofKey.Reliability or ProofKey.Leadership => Platform,
        _ => Default,
    };

    /// <summary>The key as a sent row records it: one of the four, lower case, or null for an empty or unknown one.</summary>
    public static string? Key(string? proofKey) =>
        proofKey?.Trim().ToLowerInvariant() is { } key && ProofKey.Keys.Contains(key, StringComparer.Ordinal) ? key : null;
}
