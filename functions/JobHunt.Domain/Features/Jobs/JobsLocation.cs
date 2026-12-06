using System.Text.RegularExpressions;
using JobHunt.Domain.Shared.Postings;

namespace JobHunt.Domain.Features.Jobs;

/// <summary>
/// The location gate under RULE 76 (hybrid and onsite roles are in; remote is negotiated once a human is on the other
/// side; amended: every US role is applied to regardless of location): a US role passes whatever its
/// arrangement, one abroad never does, and the picker ranks remote first, St. Louis hybrid second and every other US
/// role third.
/// </summary>
public static partial class JobsGates
{
    /// <summary>
    /// RULE 76 check 1 and its amendment (item A): the location gate's failure, or null. A location is
    /// never a failure for a US role, whatever the arrangement: onsite, hybrid in any US city, "North America", an office
    /// code, a bare city or no location at all. A role fails "outside the US: &lt;place&gt;" only when its location places it
    /// abroad (UsPlace), or, for a read that is not remote, when the location places nothing and the posting's text ties the
    /// hire to a place abroad; the place is the location as written, or for a remote read the location with the remote
    /// words, the brackets and the separators taken out. The named-states read still fails with its own words. When the
    /// location places nothing and the board's own country field names one (Lever's country, Ashby's addressCountry),
    /// that field decides, remote or not: the US passes, any other country fails "outside the US: &lt;place&gt; (board
    /// country &lt;country&gt;)". An empty field, or one that names no country ("Remote"), leaves the location and text
    /// reads as they were.
    /// </summary>
    /// <param name="remote">What RemoteRead gave.</param>
    /// <param name="location">The location as written.</param>
    /// <param name="text">The posting's text, empty for an alert.</param>
    /// <param name="country">The board's country field, empty when the board has none (Greenhouse, an alert).</param>
    public static string? LocationFailure(string remote, string location, string text = "", string? country = "")
    {
        string where = (location ?? string.Empty).Trim();
        if (remote.StartsWith(NamedStates, StringComparison.Ordinal))
        {
            return remote;
        }
        var placed = UsPlace.Of(where);
        string board = UsPlace.BoardCountry(country);
        string place = remote == "remote" ? RemotePlace(where) : where;
        if (placed == Placed.Unplaced && board.Length > 0)
        {
            return UsPlace.IsUsCountry(board) ? null : "outside the US: " + (place.Length > 0 ? $"{place} (board country {board})" : $"board country {board}");
        }
        if (placed == Placed.Us || (placed == Placed.Unplaced && (remote == "remote" || !UsPlace.TextSaysAbroad(text))))
        {
            return null;
        }
        return "outside the US: " + (place.Length > 0 ? place : "the posting's text names the country");
    }

    /// <summary>RULE 76 check 2's group: 0 fully remote, 1 St. Louis-area hybrid, 2 every other US hybrid or onsite role.</summary>
    /// <param name="remote">What RemoteRead gave.</param>
    public static int Arrangement(string remote) => remote switch
    {
        "remote" => 0,
        "hybrid, days unknown" => 1,
        _ when remote.StartsWith("St. Louis hybrid", StringComparison.Ordinal) => 1,
        _ => 2,
    };

    /// <summary>A remote location's place: the remote words and the brackets out, the separators folded to commas.</summary>
    private static string RemotePlace(string where) =>
        string.Join(", ", Separator().Split(RemoteWord().Replace(where, " ").Replace('(', ' ').Replace(')', ' ')).Select(p => p.Trim()).Where(p => p.Length > 0));

    [GeneratedRegex(@"\s*(?:[,;:/|]|\s[-\u2013\u2014]\s|^[-\u2013\u2014]|[-\u2013\u2014]$)\s*")]
    private static partial Regex Separator();
}
