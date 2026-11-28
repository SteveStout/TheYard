namespace JobHunt.Domain.Features.Campaign;

/// <summary>
/// The companies hiring now, as the send pass reads them: the hiring-signal file the jobs pass rewrites each night, one
/// "company TAB seats" line for each company that opened three or more engineering seats in seven days, matched to a
/// lead by a fold of the company's name. The file is grouped by the raw name, so the key is a name fold and not the
/// registrable domain: lowercase, punctuation removed, spaces collapsed, then the trailing words inc, llc, corp,
/// corporation, co, technologies, industries, group and holdings removed, so "Anduril Industries" and "Anduril" are one
/// company while "Nice Healthcare" and "NICE", or "Stone - Linkedin" and "Stone", are two.
/// </summary>
public static class HiringNow
{
    /// <summary>The file on the share, the same path the jobs pass writes (HiringSignal.TsvPath).</summary>
    public const string TsvPath = "nightly/hiring-signal.tsv";

    private static readonly string[] Suffixes = ["inc", "llc", "corp", "corporation", "co", "technologies", "industries", "group", "holdings"];

    /// <summary>
    /// A company name as the key: lowercase, every punctuation mark and symbol dropped, runs of spaces made one, then
    /// the trailing suffix words taken off one by one. A name that is nothing but suffix words keeps its last one, so
    /// "Group" still names a company rather than matching every name.
    /// </summary>
    /// <param name="name">A company name as a lead or the file writes it.</param>
    public static string Fold(string? name)
    {
        string kept = new([.. (name ?? string.Empty).ToLowerInvariant().Where(c => !char.IsPunctuation(c) && !char.IsSymbol(c))]);
        var words = kept.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToList();
        while (words.Count > 1 && Suffixes.Contains(words[^1], StringComparer.Ordinal))
        {
            words.RemoveAt(words.Count - 1);
        }
        return string.Join(' ', words);
    }

    /// <summary>The keys of the companies the file names; an empty or missing file names none.</summary>
    /// <param name="tsv">The file's text, empty when it is not on the share.</param>
    public static IReadOnlySet<string> Companies(string? tsv) =>
        (tsv ?? string.Empty).Split('\n').Select(l => Fold(l.Split('\t')[0])).Where(k => k.Length > 0).ToHashSet(StringComparer.Ordinal);

    /// <summary>Whether any of a lead's company names is on the file: the point the send pass adds (Strength.Score).</summary>
    /// <param name="companies">The keys from <see cref="Companies"/>.</param>
    /// <param name="names">The lead's company names.</param>
    public static bool Has(IReadOnlySet<string> companies, IEnumerable<string> names) =>
        companies.Count > 0 && names.Any(n => companies.Contains(Fold(n)));
}
