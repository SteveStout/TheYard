using System.Text.RegularExpressions;

namespace JobHunt.Server.Domain.Shared.Worklists;

/// <summary>
/// A posting's work arrangement (RULE 76 check 2's group), read in this order of trust: (1) the ARR: token the jobs lane
/// writes in a READY row's Notes from the posting's own text (ARR:remote, ARR:stl, ARR:other; a posting that says remote
/// or "office optional" is ARR:remote whatever its board tag says); (2) the picker's Remote column for the same address
/// (WorkArrangement.Group); (3) the Notes, with the RULE 76 note taken out first (ApplyBoards.NotesArrangement). Unknown
/// stays unknown: it never counts as remote, and it orders with the third group (ApplyOrder). When the Notes alone
/// decided, the RULE 76 note ("remote ask in the first human reply") read as remote on onsite rows (ADR-125, the
/// addendum on the apply order).
/// </summary>
public static partial class PostingArrangement
{
    /// <summary>The token's words, as the jobs lane writes them.</summary>
    public const string RemoteToken = "ARR:remote";

    /// <summary>The St. Louis-area hybrid token.</summary>
    public const string StLouisToken = "ARR:stl";

    /// <summary>Every other US hybrid or onsite role.</summary>
    public const string OtherToken = "ARR:other";

    /// <summary>The group the Notes' ARR: token names, or null when they carry none.</summary>
    /// <param name="notes">A READY row's Notes.</param>
    public static int? Token(string notes) => TokenWord().Match(notes) is { Success: true } m
        ? m.Groups["v"].Value.ToLowerInvariant() switch
        {
            "remote" => WorkArrangement.Remote,
            "stl" => WorkArrangement.StLouis,
            _ => WorkArrangement.Other,
        }
        : null;

    /// <summary>The posting with its arrangement decided and its Remote flag set from it (true only for the first group).</summary>
    /// <param name="posting">The posting as its reader left it.</param>
    /// <param name="column">The picker's Remote column as groups, by ApplySkips.Key of the address (FreshPostings.Arrangements).</param>
    public static Posting Resolve(Posting posting, IReadOnlyDictionary<string, int> column)
    {
        int? group = posting.Arrangement
            ?? (posting.Link.Trim().Length > 0 && column.TryGetValue(ApplySkips.Key(posting.Link), out int read) ? read : (int?)null)
            ?? ApplyBoards.NotesArrangement(posting.Notes);
        return group is null ? posting with { Remote = null } : posting with { Arrangement = group, Remote = group == WorkArrangement.Remote };
    }

    [GeneratedRegex(@"\bARR:(?<v>remote|stl|other)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TokenWord();
}
