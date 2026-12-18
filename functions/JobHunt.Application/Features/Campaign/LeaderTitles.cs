using System.Text.RegularExpressions;

namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The titles the domain search and the send hold to RULE 73 (aim one level above the seat, the level by company size): the
/// leaders lane's order, the customer-facing, security and IT titles that lead no team a .NET architect joins, and the CTO
/// and CEO, which the domain search cannot judge because Hunter gives no company size.
/// </summary>
public static partial class LeaderTitles
{
    /// <summary>
    /// A title's place in the leaders lane's order (RULE 73, one level above the seat): 0 VP or Head of Engineering, 1 CTO,
    /// 2 Director of Engineering, 3 Senior Engineering Manager, 4 Engineering Manager; -1 for any other, an HR or talent title too,
    /// and a customer-facing, security or IT one (partners, alliances, sales, solutions, pre-sales, field, customer, support,
    /// security, information technology, systems engineering), which leads no team a .NET architect joins.
    /// </summary>
    public static int Rank(string? position)
    {
        if (string.IsNullOrWhiteSpace(position) || PostedFeed.IsTalent(position) || CustomerFacing().IsMatch(position))
        {
            return -1;
        }
        Regex[] order = [VpOrHead(), Cto(), Director(), SeniorManager(), Manager()];
        return Array.FindIndex(order, pattern => pattern.IsMatch(position));
    }

    /// <summary>Whether a title faces customers or partners (sales, solutions, field, alliances and the like) rather than leading an engineering team.</summary>
    public static bool IsCustomerFacing(string? position) => position is not null && CustomerFacing().IsMatch(position);

    /// <summary>The hold for a cold lead whose person faces customers: RULE 73 aims at the engineering leader above the seat.</summary>
    public const string NotALeader = "not an engineering leader: a customer-facing, security or IT title";

    /// <summary>The hold for a domain search row naming a CTO or CEO: Hunter gives no company size, and RULE 73 check 3 reads an unknown size as 200 and up.</summary>
    public const string ChiefUnknownSize = "chief at unknown size: RULE 73 reads it as 200 and up, where the CTO and CEO are not the target";

    /// <summary>The hold for a domain search row naming a plain engineering manager: at 200 and up RULE 73 check 3 names VP, Head or Director of Engineering, or a Senior Engineering Manager.</summary>
    public const string ManagerUnknownSize = "manager at unknown size: RULE 73 reads it as 200 and up, where a Senior Engineering Manager is the lowest target";

    /// <summary>Whether a title is a plain engineering manager's (<see cref="Rank"/> 4), below RULE 73's bar at 200 and up.</summary>
    public static bool IsPlainManager(string? position) => Rank(position) == 4;

    /// <summary>Whether a title is a CTO's or a CEO's.</summary>
    public static bool IsChief(string? position) => position is not null && (Cto().IsMatch(position) || Ceo().IsMatch(position));

    /// <summary>
    /// Whether the domain search may keep a person with this title: a leader by <see cref="Rank"/>, and never a CTO, a CEO or a
    /// plain engineering manager, since Hunter gives no company size and RULE 73 check 3 reads an unknown size as 200 and up.
    /// </summary>
    public static bool Usable(string? position) => Rank(position) >= 0 && !IsChief(position) && !IsPlainManager(position);

    /// <summary>Whether a lead row was written by the domain search (a cold row, or a Track A or posted row under its lane).</summary>
    public static bool IsDomainSearchRow(string? createdBy) => createdBy is not null && (createdBy == LeaderSearch.ColdRun || createdBy.Contains(LeaderSearch.Lane, StringComparison.Ordinal));

    [GeneratedRegex(@"\b(partners?|partnerships?|alliances?|sales|solutions?|pre-?sales|field|customers?|support|business development|security|information technology|information systems|systems engineering|(?-i:IT))\b", RegexOptions.IgnoreCase)]
    private static partial Regex CustomerFacing();

    [GeneratedRegex(@"(?=.*\b(vp|svp|evp|vice president|head)\b)(?=.*\b(engineering|software|technology|platform)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex VpOrHead();

    [GeneratedRegex(@"\b(ceo|chief executive officer)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Ceo();

    [GeneratedRegex(@"\b(cto|chief technology officer|chief technical officer|chief product (and|&) technology officer)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Cto();

    [GeneratedRegex(@"(?=.*\bdirector\b)(?=.*\b(engineering|software)\b)", RegexOptions.IgnoreCase)]
    private static partial Regex Director();

    [GeneratedRegex(@"\b(senior|sr\.?) (software )?engineering manager\b", RegexOptions.IgnoreCase)]
    private static partial Regex SeniorManager();

    [GeneratedRegex(@"\b(software )?engineering manager\b", RegexOptions.IgnoreCase)]
    private static partial Regex Manager();
}
