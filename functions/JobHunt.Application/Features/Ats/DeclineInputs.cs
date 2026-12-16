namespace JobHunt.Application.Features.Ats;

/// <summary>
/// What the decided nos read from the share, each once a pass and only when a decline reaches the gates: the tracker,
/// BLACKLIST.md, targeting-criteria.md's target words, standard-answers.md's W2 hourly figure, FIT-NUMBERS.md's ask, responders.md, the codes
/// taken, and the ledger (every day's file of a mode's folder), which a send this pass adds to.
/// </summary>
/// <param name="store">The job-hunt share.</param>
public sealed class DeclineInputs(IMergeStore store)
{
    /// <summary>targeting-criteria.md on the share.</summary>
    public const string Targeting = "targeting-criteria.md";

    /// <summary>standard-answers.md on the share.</summary>
    public const string Answers = "standard-answers.md";

    private IReadOnlyList<string[]>? tracker;
    private Blacklist? blacklist;
    private IReadOnlyList<string>? targets;
    private int? hourly;
    private bool hourlyRead;
    private HashSet<string>? taken;
    private readonly Dictionary<bool, List<DeclineEntry>> ledgers = [];
    private string? responders;
    private PayAsk? ask;

    /// <summary>The tracker's rows; an absent tracker has none.</summary>
    public async Task<IReadOnlyList<string[]>> TrackerAsync(CancellationToken ct) =>
        tracker ??= TrackerCsvText.Parse(await TextAsync(MergePaths.Master, ct));

    /// <summary>BLACKLIST.md's rows.</summary>
    public async Task<Blacklist> BlacklistAsync(CancellationToken ct) =>
        blacklist ??= await TextAsync(Blacklist.File, ct) is { Length: > 0 } text ? Blacklist.Read(text) : Blacklist.None;

    /// <summary>The target words targeting-criteria.md names now; none when the file is not there, and class A then holds.</summary>
    public async Task<IReadOnlyList<string>> TargetsAsync(CancellationToken ct) =>
        targets ??= DeclineRules.TargetWords(await TextAsync(Targeting, ct));

    /// <summary>The W2 hourly figure standard-answers.md banks, or null.</summary>
    public async Task<int?> HourlyAsync(CancellationToken ct)
    {
        if (!hourlyRead)
        {
            hourly = DeclineRules.Hourly(await TextAsync(Answers, ct));
            hourlyRead = true;
        }
        return hourly;
    }

    /// <summary>His ask from FIT-NUMBERS.md, the hourly ask falling back to the W2 figure standard-answers.md banks; read once a pass.</summary>
    public async Task<PayAsk> AskAsync(CancellationToken ct) => ask ??= PayAsk.Read(await TextAsync(PayAsk.File, ct), await HourlyAsync(ct));

    /// <summary>responders.md's text, for the named-referral gate; empty when it is not there.</summary>
    public async Task<string> RespondersAsync(CancellationToken ct) => responders ??= await TextAsync(PoliteNoRules.Responders, ct);

    /// <summary>Every code link-tokens.csv and its spool hold, with the ones this pass minted.</summary>
    public async Task<HashSet<string>> TakenAsync(CancellationToken ct) => taken ??= await new LinkCodes(store).TakenAsync(ct);

    /// <summary>Every line of the mode's ledger, every day's file, read once a pass.</summary>
    /// <param name="on">True for the sent ledger, false for the would ledger.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<IReadOnlyList<DeclineEntry>> LedgerAsync(bool on, CancellationToken ct)
    {
        if (!ledgers.TryGetValue(on, out var ledger))
        {
            string folder = on ? DeclineLedger.SentFolder : DeclineLedger.WouldFolder;
            await store.EnsureFolderAsync(folder, ct);
            var text = new System.Text.StringBuilder();
            foreach (var file in (await store.ListFilesAsync(folder, ct)).Where(f => f.Name.EndsWith(".tsv", StringComparison.Ordinal)))
            {
                text.Append(await TextAsync($"{folder}/{file.Name}", ct)).Append('\n');
            }
            ledger = [.. DeclineLedger.Read(text.ToString())];
            ledgers[on] = ledger;
        }
        return ledger;
    }

    /// <summary>The sent ledger of the given days, for the settling; the pass reads no other day to settle.</summary>
    /// <param name="days">The Central days.</param>
    /// <param name="ct">The pass's cancellation.</param>
    public async Task<IReadOnlyList<DeclineEntry>> DaysAsync(IReadOnlyList<DateOnly> days, CancellationToken ct)
    {
        var text = new System.Text.StringBuilder();
        foreach (var day in days)
        {
            text.Append(await TextAsync(DeclineLedger.SentPath(day), ct)).Append('\n');
        }
        return DeclineLedger.Read(text.ToString());
    }

    /// <summary>A line this pass wrote, so the gates of a later decline in the same pass read it; and its code, taken.</summary>
    /// <param name="entry">The line.</param>
    public void Add(DeclineEntry entry)
    {
        foreach (var ledger in ledgers.Values)
        {
            ledger.Add(entry);
        }
        taken?.Add(entry.Code);
    }

    private async Task<string> TextAsync(string path, CancellationToken ct) =>
        await store.ExistsAsync(path, ct) ? TrackerCsvText.Decode(await store.ReadAsync(path, ct)) : string.Empty;
}
