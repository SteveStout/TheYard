using System.Text.RegularExpressions;
using JobHunt.Domain.Shared.Applications;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// The employer a tracker row's Company cell names, for grouping rows into opportunities. It starts from the application
/// cap's normalising (ApplicationCap.Normal) and reads the cell's first parenthesis: a person's title is dropped; a client
/// an agency names ("client: X", "for X", "re X", or a bare name after a known agency) is the company, with the agency
/// beside it; an unnamed client keeps the agency as the company; a parent or brand is dropped, except under a parent
/// whose brands are different employers, where the brand is the company. "NA", blank and parenthesis-only cells name no
/// company. Agencies and parents are read from the tracker's own cells (CompanyHints), so no name is written here.
/// </summary>
public static partial class OutcomeCompany
{
    /// <summary>The employer the cell names, or null when it names none.</summary>
    /// <param name="cell">The Company cell as written.</param>
    /// <param name="hints">The agencies and parents read from every cell.</param>
    public static CompanyName? Read(string? cell, CompanyHints hints)
    {
        var (name, paren) = Split(cell);
        if (Key(name) is not { Length: > 0 } baseKey || IsList(name))
        {
            return null;
        }
        if (paren is null)
        {
            return new CompanyName(name, null, baseKey);
        }
        if (Client(paren) is { } client)
        {
            return Unnamed().IsMatch(client) || Key(client).Length == 0 ? new CompanyName(name, null, baseKey) : new CompanyName(client, name, Key(client));
        }
        if (IsBrand(paren) && hints.Agencies.Contains(baseKey))
        {
            return new CompanyName(paren.Trim(), name, Key(paren));
        }
        if (IsBrand(paren) && hints.Parents.Contains(baseKey))
        {
            return new CompanyName(paren.Trim(), null, Key(paren));
        }
        return new CompanyName(name, null, baseKey);
    }

    /// <summary>
    /// A company's key: ApplicationCap.Normal with a trailing legal form (inc, llc, ltd, corp and the like) dropped; empty
    /// for "NA", "N/A", a dash or nothing.
    /// </summary>
    public static string Key(string? name)
    {
        string normal = LegalForm().Replace(ApplicationCap.Normal(name ?? string.Empty), string.Empty).Trim();
        return normal is "na" or "n a" or "none" or "unknown" ? string.Empty : normal;
    }

    /// <summary>The name before the first parenthesis and what the parenthesis holds (null for none); an unclosed one runs to the end.</summary>
    public static (string Name, string? Paren) Split(string? cell)
    {
        string value = (cell ?? string.Empty).Trim();
        int open = value.IndexOf('(', StringComparison.Ordinal);
        if (open < 0)
        {
            return (value, null);
        }
        int close = value.IndexOf(')', open + 1);
        string inside = close < 0 ? value[(open + 1)..] : value[(open + 1)..close];
        return (value[..open].Trim(), inside.Trim());
    }

    /// <summary>The client a parenthesis names ("client: X", "recruiter; client X", "for X", "re X"), cut at its first comma, or null.</summary>
    public static string? Client(string paren)
    {
        var match = ClientWord().Match(paren);
        if (!match.Success)
        {
            match = ForWord().Match(paren);
        }
        if (!match.Success)
        {
            return Unnamed().IsMatch(paren) && AgencyWord().IsMatch(paren) ? "unnamed" : null;
        }
        string client = Cut().Replace(match.Groups["c"].Value, string.Empty).Trim();
        return PortfolioLead().Replace(client, string.Empty).Trim();
    }

    /// <summary>True when the name lists more than one company ("A, B", "A / B", "A; B"): it names no one employer.</summary>
    public static bool IsList(string name) =>
        Separators().Split(name).Select(part => Key(part)).Count(part => part.Length > 0 && !LegalOnly().IsMatch(part)) > 1;

    /// <summary>True when the parenthesis reads as a person's title or a note about the person, not an employer.</summary>
    public static bool IsTitle(string paren) => TitleWord().IsMatch(paren);

    /// <summary>True when the parenthesis is a bare employer name: capitalised, short, no title word, no digit, no comma.</summary>
    public static bool IsBrand(string paren) => BareName().IsMatch(paren.Trim()) && !IsTitle(paren) && Client(paren) is null;

    /// <summary>True when the parenthesis says the row's company is an agency: it names a client, or calls itself staffing or an agency.</summary>
    public static bool IsAgencyNote(string paren) => Client(paren) is not null || AgencyWord().IsMatch(paren);

    /// <summary>True when the name itself says agency: staffing, recruiting, talent, search, consulting.</summary>
    public static bool IsAgencyName(string name) => AgencyName().IsMatch(name);

    [GeneratedRegex(@"\s+(inc|incorporated|llc|ltd|limited|corp|corporation|co|plc|gmbh|lp|llp)$")]
    private static partial Regex LegalForm();

    [GeneratedRegex(@"(?:^|[;,]\s*)(?:end\s+)?clients?:?\s+(?<c>[^,;]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ClientWord();

    [GeneratedRegex(@"^(?:for|re|retained search for)\s+(?<c>[^,;]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ForWord();

    [GeneratedRegex(@"\s+(?:per|via)\s.*$", RegexOptions.IgnoreCase)]
    private static partial Regex Cut();

    [GeneratedRegex(@"^portfolio company\s+", RegexOptions.IgnoreCase)]
    private static partial Regex PortfolioLead();

    [GeneratedRegex(@"\b(?:unnamed|undisclosed|not named|not stated|confidential)\b|^(?:an?|the)\s", RegexOptions.IgnoreCase)]
    private static partial Regex Unnamed();

    [GeneratedRegex(@"\b(?:staffing|agency|clients?|retained search)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AgencyWord();

    [GeneratedRegex(@"\b(?:staffing|recruit\w*|talent\w*|search|consulting|manpower)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AgencyName();

    [GeneratedRegex(@"\s*(?:,|;|\s/\s|\s&\s|\band\b)\s*")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^(?:inc|incorporated|llc|ltd|limited|corp|corporation|co|plc|gmbh|lp|llp)$")]
    private static partial Regex LegalOnly();

    [GeneratedRegex(@"^[A-Z][\p{L}&.'\- ]{1,48}$")]
    private static partial Regex BareName();

    [GeneratedRegex(@"\b(?:C[ETOIFP]O|VP|SVP|EVP|GM|HR|Vice President|President|Director|Manager|Recruit\w*|Talent|Engineer\w*|Architect|Founder|Co-Founder|Founding|Head|Lead|Leader|Partner|Officer|Chief|Human Resources|People|Advisor|Specialist|Sourcer|Consultant|Developer|Administrator|Executive|Owner|alum|colleague|coworker|referral|friend|former|formerly|profile|connected|network|pitch|vendor|carousel|laid off|claimed|job leads|account|staffing|agency|independent|recruitment)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TitleWord();
}

/// <summary>The employer a row names: its name, the agency that brought it when there is one, and its key.</summary>
public sealed record CompanyName(string Company, string? Agency, string Key);

/// <summary>
/// What the tracker's own cells say about names: the keys that are agencies (a cell of theirs names a client or calls them
/// staffing), and the keys that are parents of separate employers (two or more different bare brand names in their cells).
/// </summary>
public sealed record CompanyHints(IReadOnlySet<string> Agencies, IReadOnlySet<string> Parents)
{
    /// <summary>No agencies and no parents.</summary>
    public static CompanyHints None { get; } = new(new HashSet<string>(), new HashSet<string>());

    /// <summary>The hints every Company cell gives.</summary>
    public static CompanyHints From(IEnumerable<string> cells)
    {
        var agencies = new HashSet<string>(StringComparer.Ordinal);
        var brands = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (string cell in cells)
        {
            var (name, paren) = OutcomeCompany.Split(cell);
            string key = OutcomeCompany.Key(name);
            if (key.Length == 0 || paren is null)
            {
                continue;
            }
            if (OutcomeCompany.IsAgencyNote(paren) || OutcomeCompany.IsAgencyName(name))
            {
                agencies.Add(key);
            }
            else if (OutcomeCompany.IsBrand(paren))
            {
                (brands.TryGetValue(key, out var set) ? set : brands[key] = new HashSet<string>(StringComparer.Ordinal)).Add(OutcomeCompany.Key(paren));
            }
        }
        return new CompanyHints(agencies, brands.Where(b => b.Value.Count >= 2 && !agencies.Contains(b.Key)).Select(b => b.Key).ToHashSet(StringComparer.Ordinal));
    }
}
