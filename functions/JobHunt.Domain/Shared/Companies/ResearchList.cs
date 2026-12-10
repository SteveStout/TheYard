using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Shared.Companies;

/// <summary>One company of the research list: a dated public page shows it hires remote C#, .NET or Azure engineers.</summary>
/// <param name="Company">The company's name.</param>
/// <param name="Domain">Its registrable domain.</param>
/// <param name="Size">Employees, 0 when unknown (RULE 73 reads unknown as 200 and up).</param>
/// <param name="EvidenceUrl">The dated public page: a posting on its own board, the careers page or the engineering blog.</param>
/// <param name="EvidenceDate">The day that page shows.</param>
/// <param name="Why">What the page shows, in plain words, with the stack it names.</param>
/// <param name="Line">The row's line in the file, one-based, which a worklist row names as its source.</param>
public sealed record ResearchCompany(string Company, string Domain, int Size, string EvidenceUrl, DateOnly EvidenceDate, string Why, int Line);

/// <summary>
/// The standing research list of companies that hire remote .NET engineers (leaders/remote-dotnet-companies.tsv on the
/// share: Company, Domain, Size, EvidenceUrl, EvidenceDate, Why, tab separated, one header line). The 6 AM invites worklist
/// fills the day's room from it after every application, campaign and posted row, and the campaign's domain search asks
/// about its companies when the week's applications and postings leave the day's cap short, so a day with no postings
/// still reaches people. A row counts while its page is 120 days old or newer and its company is no former employer and no
/// staffing firm; BLACKLIST.md and every person gate are still applied by the reader, so this list narrows and never widens.
/// </summary>
public static partial class ResearchList
{
    /// <summary>The list's path on the share.</summary>
    public const string Path = "leaders/remote-dotnet-companies.tsv";

    /// <summary>The oldest a row's evidence may be, in days.</summary>
    public const int FreshDays = 120;

    /// <summary>Every well-formed row, in file order; a row with too few cells, no domain or no date is left out.</summary>
    /// <param name="tsv">The file's text, or null when it is missing.</param>
    public static IReadOnlyList<ResearchCompany> Parse(string? tsv)
    {
        var rows = new List<ResearchCompany>();
        string[] lines = (tsv ?? string.Empty).Replace("\r", string.Empty, StringComparison.Ordinal).Split('\n');
        for (int at = 0; at < lines.Length; at++)
        {
            string[] cells = lines[at].Split('\t');
            if (cells.Length < 6 || cells[0].Trim().Length == 0 || cells[0].StartsWith('#') || string.Equals(cells[0].Trim(), "Company", StringComparison.OrdinalIgnoreCase)
                || cells[1].Trim().Length == 0 || !DateOnly.TryParseExact(cells[4].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly seen))
            {
                continue;
            }
            int size = int.TryParse(cells[2].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int n) ? n : 0;
            rows.Add(new ResearchCompany(cells[0].Trim(), cells[1].Trim().ToLowerInvariant(), size, cells[3].Trim(), seen, cells[5].Trim(), at + 1));
        }
        return rows;
    }

    /// <summary>Why a row may not be used today, or null when it may.</summary>
    /// <param name="company">The row.</param>
    /// <param name="today">The Central day.</param>
    public static string? Excluded(ResearchCompany company, DateOnly today)
    {
        if (FormerEmployers.Of(company.Company, company.Domain) is { } former)
        {
            return $"former employer: {former.Name}";
        }
        if (Staffing().IsMatch(company.Company))
        {
            return "staffing firm";
        }
        if (!company.EvidenceUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return "no https page shows the evidence";
        }
        int age = today.DayNumber - company.EvidenceDate.DayNumber;
        return age is < 0 or > FreshDays ? $"evidence dated {company.EvidenceDate:yyyy-MM-dd}, outside the last {FreshDays} days" : null;
    }

    /// <summary>The rows usable today, newest evidence first, one a company.</summary>
    /// <param name="tsv">The file's text, or null when it is missing.</param>
    /// <param name="today">The Central day.</param>
    public static IReadOnlyList<ResearchCompany> Usable(string? tsv, DateOnly today) =>
        [.. Parse(tsv).Where(company => Excluded(company, today) is null)
            .OrderByDescending(company => company.EvidenceDate).ThenBy(company => company.Line)
            .DistinctBy(company => company.Domain, StringComparer.OrdinalIgnoreCase)];

    [GeneratedRegex(@"\b(staffing|consulting|recruit(ing|ers?|ment)|talent|placement)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Staffing();
}
