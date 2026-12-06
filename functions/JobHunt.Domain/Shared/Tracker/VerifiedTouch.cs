using System.Text.RegularExpressions;

namespace JobHunt.Domain.Shared.Tracker;

/// <summary>
/// Whether a tracker row's Notes record a touch the program verified (failure-log 7512: a record row is not a send). Never
/// UNVERIFIED, a draft, a NOT SENT record, a shadow or a dry run; the word "Verified" in the notes; and an invite only when
/// it was seen Pending on the sent page ("Verified on the sent page"). RULE 87's tag (OutreachArms) and the campaign's
/// sequence (Sequence) both count by this one test, so a touch counts the same in both.
/// </summary>
public static partial class VerifiedTouch
{
    /// <summary>True for a touch the program verified.</summary>
    /// <param name="notes">The row's Notes.</param>
    public static bool Is(string notes)
    {
        string opening = notes.TrimStart()[..Math.Min(TrackerRows.OpeningLength, notes.TrimStart().Length)];
        if (notes.Contains("UNVERIFIED", StringComparison.Ordinal) || !notes.Contains("Verified", StringComparison.Ordinal) || NotASend().IsMatch(opening))
        {
            return false;
        }
        return !Invite().IsMatch(opening) || notes.Contains("Verified on the sent page", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\b(DRAFT(ED)?|NOT SENT|SHADOW|DRY)\b", RegexOptions.IgnoreCase)]
    private static partial Regex NotASend();

    [GeneratedRegex(@"CONNECTION REQUEST|INVITE", RegexOptions.IgnoreCase)]
    private static partial Regex Invite();
}
