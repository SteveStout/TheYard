using System.Text;
using JobHunt.Application.Features.Outcomes;
using JobHunt.Domain.Features.Outcomes;

namespace JobHunt.Functions.Tests;

/// <summary>
/// The outcomes pass's fakes (RULE 79, ADR-141): the tables in memory, written by key the way the SQL statements write
/// them; the share as a dictionary of paths that records every write; and an inbox of invented messages. Nothing here
/// opens a database, a folder on disk or Gmail.
/// </summary>
public sealed class MemoryOutcomeStore : IOutcomeStore
{
    /// <summary>The opportunities by key.</summary>
    public Dictionary<string, OpportunityDraft> Opportunities { get; } = new(StringComparer.Ordinal);

    /// <summary>The links by Count.</summary>
    public Dictionary<int, EventLink> Events { get; } = [];

    /// <summary>The reasons.</summary>
    public List<ReasonRow> Reasons { get; } = [];

    /// <summary>The primary reason of each opportunity, by key.</summary>
    public Dictionary<string, ReasonRow> Primaries { get; } = new(StringComparer.Ordinal);

    /// <summary>The staged lines by file and number, with their verdicts.</summary>
    public Dictionary<(string Batch, int Line), (string Payload, string Verdict, string? Why)> Staged { get; } = [];

    /// <summary>The watermark.</summary>
    public int Watermark { get; set; }

    /// <summary>The campaign's real sends that name an application's Count.</summary>
    public List<PairedEmail> PairedEmails { get; } = [];

    /// <summary>How many writes of any kind were made.</summary>
    public int Writes { get; private set; }

    /// <inheritdoc />
    public Task<OutcomeSnapshot> ReadAsync(CancellationToken ct) =>
        Task.FromResult(new OutcomeSnapshot([.. Opportunities.Values.Select(Copy)], [.. Events.Values], [.. Reasons], Watermark, [.. PairedEmails]));

    /// <inheritdoc />
    public Task WritePlanAsync(OutcomePlan plan, DateTimeOffset at, CancellationToken ct)
    {
        Write(plan.Touched, plan.Events, plan.Reasons, plan.Primaries.Values);
        Watermark = Math.Max(Watermark, plan.PlannedThrough);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task MarkAsync(IReadOnlyCollection<string> keys, string state, DateTimeOffset at, CancellationToken ct)
    {
        Writes++;
        foreach (string key in keys.Where(Opportunities.ContainsKey))
        {
            Opportunities[key].ModelState = state;
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task StageAsync(string batch, IReadOnlyList<StagedLine> lines, DateTimeOffset at, CancellationToken ct)
    {
        Writes++;
        foreach (var line in lines)
        {
            Staged.TryAdd((batch, line.Line), (line.Payload, "pending", null));
        }
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task AdmitAsync(string batch, IReadOnlyList<(StagedLine Line, Admission Verdict)> judged, DateTimeOffset at, CancellationToken ct)
    {
        var admitted = judged.Where(j => j.Verdict.Admitted).Select(j => j.Verdict).ToList();
        Write([.. admitted.Select(a => a.Updated!)], [.. admitted.SelectMany(a => a.Links)], [.. admitted.SelectMany(a => a.Reasons)], admitted.Select(a => a.Primary).OfType<ReasonRow>());
        foreach (var (line, verdict) in judged)
        {
            Staged[(batch, line.Line)] = (line.Payload, verdict.Admitted ? "admitted" : "refused", verdict.Why);
        }
        return Task.CompletedTask;
    }

    /// <summary>What ReportAsync answers; a test sets it.</summary>
    public OutcomeReport Report { get; set; } = new([], [], [], [], 0, null, null);

    /// <summary>The hashes saved, newest last.</summary>
    public List<(string? Sheet, string? Stats)> Hashes { get; } = [];

    /// <inheritdoc />
    public Task<OutcomeReport> ReportAsync(CancellationToken ct) => Task.FromResult(Report);

    /// <inheritdoc />
    public Task SaveHashesAsync(string? sheetHash, string? statsHash, DateTimeOffset at, CancellationToken ct)
    {
        Hashes.Add((sheetHash, statsHash));
        Report = Report with { SheetHash = sheetHash, StatsHash = statsHash };
        return Task.CompletedTask;
    }

    private void Write(IEnumerable<OpportunityDraft> opps, IEnumerable<EventLink> events, IEnumerable<ReasonRow> reasons, IEnumerable<ReasonRow> primaries)
    {
        Writes++;
        foreach (var opp in opps)
        {
            if (Opportunities.TryGetValue(opp.Key, out var old))
            {
                opp.StageId = Math.Max(opp.StageId, old.StageId);
                opp.PulledAt = old.PulledAt ?? opp.PulledAt;
                if (old.PulledAt is not null)
                {
                    opp.PulledEventAt = old.PulledEventAt;
                    opp.PulledEventSource = old.PulledEventSource;
                }
            }
            Opportunities[opp.Key] = Copy(opp);
        }
        foreach (var link in events)
        {
            Events.TryAdd(link.TrackerCount, link);
        }
        foreach (var reason in reasons.Where(r => !Reasons.Any(x => x.OpportunityKey == r.OpportunityKey && x.ReasonCode == r.ReasonCode && x.EvidenceRef == r.EvidenceRef)))
        {
            Reasons.Add(reason);
        }
        foreach (var primary in primaries)
        {
            Primaries[primary.OpportunityKey] = primary;
        }
    }

    private static OpportunityDraft Copy(OpportunityDraft o) => new()
    {
        Id = o.Id ?? 1, Key = o.Key, Company = o.Company, CompanyKey = o.CompanyKey, Agency = o.Agency, RoleTitle = o.RoleTitle,
        RoleKey = OpportunityKeys.RoleOf(o.Key, o.RoleTitle, o.CompanyKey), ReqId = o.ReqId, Source = o.Source, FirstContact = o.FirstContact,
        LastEvent = o.FirstContact, StageId = o.StageId, OutcomeTypeId = o.OutcomeTypeId, OutcomeAt = o.OutcomeAt, NextEventAt = o.NextEventAt,
        PulledAt = o.PulledAt, PulledEventAt = o.PulledEventAt, PulledEventSource = o.PulledEventSource, ModelState = o.ModelState, BatchId = o.BatchId,
        MatchScore = o.MatchScore, MatchTier = o.MatchTier, OutreachArm = o.OutreachArm, PairedAt = o.PairedAt, PairedTrackerCount = o.PairedTrackerCount,
        PairedLate = o.PairedLate, BumpDue = o.BumpDue,
    };
}

/// <summary>The share as a dictionary of paths; every write, append and move is recorded so a test can say what was touched.</summary>
public sealed class MemoryShare : IMergeStore
{
    /// <summary>Every file by path.</summary>
    public Dictionary<string, byte[]> Files { get; } = new(StringComparer.Ordinal);

    /// <summary>Every path written, appended to or moved to, in order.</summary>
    public List<string> Touched { get; } = [];

    /// <summary>A file's text.</summary>
    public string Text(string path) => Encoding.UTF8.GetString(Files[path]);

    /// <summary>Puts a file in place without recording it as touched.</summary>
    public MemoryShare Put(string path, string text)
    {
        Files[path] = Encoding.UTF8.GetBytes(text);
        return this;
    }

    /// <inheritdoc />
    public Task<bool> ExistsAsync(string path, CancellationToken ct) => Task.FromResult(Files.ContainsKey(path));

    /// <inheritdoc />
    public Task<byte[]> ReadAsync(string path, CancellationToken ct) => Task.FromResult(Files[path]);

    /// <inheritdoc />
    public Task<MergeEntry?> StatAsync(string path, CancellationToken ct) =>
        Task.FromResult(Files.TryGetValue(path, out var b) ? new MergeEntry(path[(path.LastIndexOf('/') + 1)..], DateTimeOffset.UnixEpoch, b.Length) : null);

    /// <inheritdoc />
    public Task<IReadOnlyList<MergeEntry>> ListFilesAsync(string folder, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<MergeEntry>>([.. Files.Where(f => f.Key.StartsWith(folder + "/", StringComparison.Ordinal) && !f.Key[(folder.Length + 1)..].Contains('/'))
            .Select(f => new MergeEntry(f.Key[(folder.Length + 1)..], DateTimeOffset.UnixEpoch, f.Value.Length))]);

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ListFoldersAsync(string folder, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);

    /// <inheritdoc />
    public Task EnsureFolderAsync(string folder, CancellationToken ct) => Task.CompletedTask;

    /// <inheritdoc />
    public Task WriteAsync(string path, byte[] bytes, CancellationToken ct)
    {
        Touched.Add(path);
        Files[path] = bytes;
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ReplaceAsync(string tempPath, string path, CancellationToken ct)
    {
        Touched.Add(path);
        Files[path] = Files[tempPath];
        Files.Remove(tempPath);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task MoveAsync(string path, string destination, CancellationToken ct)
    {
        Touched.Add(destination);
        Files[destination] = Files[path];
        Files.Remove(path);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task AppendAsync(string path, byte[] bytes, CancellationToken ct)
    {
        Touched.Add(path);
        Files[path] = [.. Files.GetValueOrDefault(path, []), .. bytes];
        return Task.CompletedTask;
    }
}

/// <summary>An inbox of invented messages, counting each read.</summary>
public sealed class MemoryOutcomeInbox(params InboxMessage[] messages) : IInboxReader
{
    /// <summary>How many messages were read.</summary>
    public int Reads { get; private set; }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> FindAsync(MailSearch search, int max, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([.. messages.Select(m => m.Id)]);

    /// <inheritdoc />
    public Task<InboxMessage> ReadAsync(string id, CancellationToken ct)
    {
        Reads++;
        return Task.FromResult(messages.FirstOrDefault(m => m.Id == id) ?? throw new InvalidOperationException("no message " + id));
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<string>> ThreadSendersAsync(string threadId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<string>>([.. messages.Where(m => m.ThreadId == threadId).Select(m => m.From)]);
}

/// <summary>The Sheet's outcome tabs in memory, counting every call, and able to hand back a different grid once.</summary>
public sealed class MemoryOutcomeTabs : IOutcomeTabs
{
    /// <summary>Each tab's grid by name.</summary>
    public Dictionary<string, List<IReadOnlyList<string>>> Tabs { get; } = new(StringComparer.Ordinal);

    /// <summary>Every call, as "ensure Stats", "replace Stats", "read Stats".</summary>
    public List<string> Calls { get; } = [];

    /// <summary>When set, the next read of this tab answers one cell changed.</summary>
    public string? CorruptNextRead { get; set; }

    /// <inheritdoc />
    public Task EnsureAsync(string tab, CancellationToken ct)
    {
        Calls.Add("ensure " + tab);
        Tabs.TryAdd(tab, []);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task ReplaceAsync(string tab, IReadOnlyList<IReadOnlyList<string>> grid, CancellationToken ct)
    {
        Calls.Add("replace " + tab);
        Tabs[tab] = [.. grid];
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(string tab, CancellationToken ct)
    {
        Calls.Add("read " + tab);
        var grid = Tabs[tab].ToList();
        if (CorruptNextRead == tab)
        {
            CorruptNextRead = null;
            grid[0] = ["changed"];
        }
        return Task.FromResult<IReadOnlyList<IReadOnlyList<string>>>(grid);
    }
}
