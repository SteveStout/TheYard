using System.Globalization;
using System.Text;

namespace JobHunt.Application.Features.Campaign;

/// <summary>A clause another lead at the same company carries, as the lead run wrote it.</summary>
public sealed record OtherClause(long LeadId, string Clause);

/// <summary>An open lead with an address and no email yet whose {WhatTheyDo} is empty, with its company's other clauses, newest first.</summary>
public sealed record WaitingClause(long LeadId, string Company, string CompanyKey, IReadOnlyList<string> Names, IReadOnlyList<OtherClause> Others);

/// <summary>The leads waiting on a clause, and the clause written onto one.</summary>
public interface IWhatTheyDoBook
{
    /// <summary>The open leads with an address, no real email and an empty WhatTheyDo, oldest first.</summary>
    Task<IReadOnlyList<WaitingClause>> WaitingAsync(CancellationToken ct);

    /// <summary>Writes the clause onto the lead only while its WhatTheyDo is still empty and it is not blocked; false when it was not.</summary>
    Task<bool> FillAsync(long leadId, string clause, DateTimeOffset at, CancellationToken ct);
}

/// <summary>
/// The WhatTheyDo fill, before the 8 AM send: the domain search writes a named
/// leader with no clause and the row waits "on the lead run", which never comes back to it, so B v2 never goes, and the
/// leaders found in place of a shared mailbox (careers@, info@) waited the same way. Each waiting row takes, in order: the
/// clause another lead at the same company already carries (the lead run wrote it and WhatTheyDoRule held it; it must
/// pass again for this row's names), then a clause read from the company's own home page (HomePageClause). The source is
/// written beside the clause on the month's ledger, campaign/whattheydo/&lt;yyyy-MM&gt;.tsv: "campaign lead &lt;id&gt;" or
/// the page's address. A row with neither stays held as before. A lead or company key on never.tsv is left alone. The
/// switch WHATTHEYDO_FILL (the app setting, else the share line in J:\dispatch\SWITCHES.md; absent is off): on writes the
/// clause onto the row; shadow writes only would-&lt;day&gt;.tsv. It sends nothing: the send's own rules still run on the row.
/// </summary>
public sealed class WhatTheyDoFill(IWhatTheyDoBook book, IPageReader pages, IMergeStore store, TimeProvider time)
{
    /// <summary>The switch's name, as an app setting and as a share line.</summary>
    public const string Name = "WHATTHEYDO_FILL";

    /// <summary>The fill's folder on the share.</summary>
    public const string Folder = "campaign/whattheydo";

    /// <summary>Lead ids and company keys never filled, the first cell of each line: rows a check could not confirm.</summary>
    public const string Never = Folder + "/never.tsv";

    /// <summary>The most home pages one pass reads, so one slow morning never holds the send's hour.</summary>
    public const int MostPages = 25;

    /// <summary>How long one home page may take to answer.</summary>
    public static readonly TimeSpan PageCap = TimeSpan.FromSeconds(8);

    /// <summary>Whether a pass line says it wrote at least one clause onto a row.</summary>
    public static bool Wrote(string line) => line.StartsWith("whattheydo: ", StringComparison.Ordinal)
        && int.TryParse(line["whattheydo: ".Length..].Split(' ')[0], NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n > 0;

    private const string Header = "Day\tLeadId\tCompany\tKind\tSource\tClause\n";

    /// <summary>The month's ledger of clauses written, with their sources.</summary>
    public static string LedgerPath(DateOnly day) => $"{Folder}/{day.ToString("yyyy-MM", CultureInfo.InvariantCulture)}.tsv";

    /// <summary>The day's would-fill list in shadow.</summary>
    public static string WouldPath(DateOnly day) => $"{Folder}/would-{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}.tsv";

    /// <summary>The switch as a mode: the app setting when set, else the share's line; on and shadow, anything else or absent off.</summary>
    /// <param name="setting">WHATTHEYDO_FILL's app setting, null when absent.</param>
    /// <param name="switches">J:\dispatch\SWITCHES.md's text.</param>
    public static CampaignMode Mode(string? setting, string switches) => ShareSwitch.Setting(setting, switches, Name)?.ToLowerInvariant() switch
    {
        "on" => CampaignMode.On,
        "shadow" => CampaignMode.Shadow,
        _ => CampaignMode.Off,
    };

    /// <summary>One pass; answers the pass line's part, empty when the switch is off.</summary>
    public async Task<string> RunAsync(CampaignMode mode, CancellationToken ct)
    {
        if (mode == CampaignMode.Off)
        {
            return string.Empty;
        }
        var now = time.GetUtcNow();
        var day = DateOnly.FromDateTime(CentralClock.Local(now));
        var never = await NeverAsync(ct);
        int fromLead = 0, fromHome = 0, held = 0, read = 0;
        var lines = new StringBuilder();
        foreach (var row in await book.WaitingAsync(ct))
        {
            if (never.Contains(row.LeadId.ToString(CultureInfo.InvariantCulture)) || never.Contains(row.CompanyKey))
            {
                continue;
            }
            string kind = "lead", source = string.Empty;
            string? clause = null;
            var names = row.Names.Append(row.Company).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (row.Others.FirstOrDefault(o => WhatTheyDoRule.Check(o.Clause, names) is null) is { } other)
            {
                clause = other.Clause;
                source = $"campaign lead {other.LeadId}";
            }
            else if (read < MostPages && Uri.TryCreate($"https://{row.CompanyKey}/", UriKind.Absolute, out var home) && row.CompanyKey.Contains('.', StringComparison.Ordinal))
            {
                read++;
                clause = HomePageClause.From(await pages.ReadAsync(home, ct), names).Clause;
                kind = "home";
                source = home.AbsoluteUri;
            }
            if (clause is null || (mode == CampaignMode.On && !await book.FillAsync(row.LeadId, clause, now, ct)))
            {
                held++;
                continue;
            }
            fromLead += kind == "lead" ? 1 : 0;
            fromHome += kind == "home" ? 1 : 0;
            lines.Append(string.Join('\t', day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), row.LeadId.ToString(CultureInfo.InvariantCulture),
                Cell(row.Company), kind, source, clause)).Append('\n');
        }
        if (lines.Length > 0)
        {
            string path = mode == CampaignMode.On ? LedgerPath(day) : WouldPath(day);
            await store.EnsureFolderAsync(Folder, ct);
            string head = await store.ExistsAsync(path, ct) ? string.Empty : Header;
            await store.AppendAsync(path, Encoding.UTF8.GetBytes(head + lines), ct);
        }
        string word = mode == CampaignMode.On ? "whattheydo" : "whattheydo shadow";
        return string.Create(CultureInfo.InvariantCulture,
            $"{word}: {fromLead + fromHome} {(mode == CampaignMode.On ? "filled" : "would fill")} ({fromLead} from a lead at the company, {fromHome} from the home page), {held} held: no source");
    }

    private async Task<HashSet<string>> NeverAsync(CancellationToken ct) =>
        await store.ExistsAsync(Never, ct)
            ? Encoding.UTF8.GetString(await store.ReadAsync(Never, ct)).Split('\n').Select(l => l.Split('\t')[0].Trim()).Where(c => c.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static string Cell(string text) => text.Replace('\t', ' ').Replace('\n', ' ');
}
