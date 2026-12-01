// The Foreman's schema through EF Core (ADR: The Foreman gets a model): Azure SQL Database on App Service, SQLite in
// development and the browser suite. The night's row is the lease: the insert of a night that already has a row fails on
// its key, and a retake is one conditional update, so two processes never run the same night.
using Microsoft.EntityFrameworkCore;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure.Shared.Stores;

namespace TheYard.Infrastructure.Features.Admin.Foreman;

// #region foreman-ef-store
/// <summary>The kept nights, read at call time from the relational store's contexts.</summary>
/// <param name="contexts">The relational store's context factory, or null while the store is not attached.</param>
public sealed class EfForemanStore(Func<IDbContextFactory<YardDbContext>?> contexts) : IForemanStore
{
    private IDbContextFactory<YardDbContext> Contexts => contexts() ?? throw new InvalidOperationException("The relational store is not attached.");

    /// <inheritdoc />
    public async Task<ForemanRun?> RunAsync(DateOnly night, CancellationToken cancellation)
    {
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        var row = await db.Set<ForemanRunRow>().AsNoTracking().SingleOrDefaultAsync(run => run.Night == night, cancellation);
        return row is null ? null : Read(row);
    }

    /// <inheritdoc />
    public async Task<bool> StartAsync(ForemanRun run, CancellationToken cancellation)
    {
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        db.Add(Write(run, new ForemanRunRow { Status = run.Status, Version = run.Version }));
        try
        {
            await db.SaveChangesAsync(cancellation);
            return true;
        }
        catch (DbUpdateException)
        {
            // The night already has a row: another process or another tick holds the lease.
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<bool> RetakeAsync(ForemanRun run, CancellationToken cancellation)
    {
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        int taken = await db.Set<ForemanRunRow>()
            .Where(row => row.Night == run.Night && row.Attempt == run.Attempt - 1)
            .ExecuteUpdateAsync(set => set
                .SetProperty(row => row.Attempt, run.Attempt)
                .SetProperty(row => row.Status, run.Status)
                .SetProperty(row => row.StartedMs, run.StartedMs)
                .SetProperty(row => row.FinishedMs, (long?)null)
                .SetProperty(row => row.Version, run.Version)
                .SetProperty(row => row.Note, (string?)null), cancellation);
        return taken == 1;
    }

    /// <inheritdoc />
    public async Task FinishAsync(ForemanRun run, IReadOnlyList<ForemanFinding> findings, CancellationToken cancellation)
    {
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        var row = await db.Set<ForemanRunRow>().SingleAsync(kept => kept.Night == run.Night, cancellation);
        Write(run, row);
        var old = await db.Set<ForemanFindingRow>().Where(finding => finding.Night == run.Night).Select(finding => finding.Id).ToListAsync(cancellation);
        bool graded = old.Count > 0 && await db.Set<ForemanGradeRow>().AnyAsync(grade => old.Contains(grade.FindingId), cancellation);
        if (!graded)
        {
            // A night a person already graded keeps its sentences; a retake only rewrites the page.
            await db.Set<ForemanFindingRow>().Where(finding => finding.Night == run.Night).ExecuteDeleteAsync(cancellation);
            db.AddRange(findings.Select(finding => new ForemanFindingRow { Night = run.Night, Ordinal = finding.Ordinal, Text = finding.Text, CitationsJson = finding.CitationsJson, Kept = finding.Kept }));
        }
        await db.SaveChangesAsync(cancellation);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ForemanRun>> RecentAsync(int nights, CancellationToken cancellation)
    {
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        var rows = await db.Set<ForemanRunRow>().AsNoTracking().OrderByDescending(run => run.Night).Take(nights).ToListAsync(cancellation);
        return [.. rows.Select(Read)];
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ForemanFinding>> FindingsAsync(DateOnly night, CancellationToken cancellation)
    {
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        var rows = await db.Set<ForemanFindingRow>().AsNoTracking().Where(finding => finding.Night == night).OrderBy(finding => finding.Ordinal).ToListAsync(cancellation);
        return [.. rows.Select(row => new ForemanFinding(row.Id, row.Ordinal, row.Text, row.CitationsJson, row.Kept))];
    }

    /// <inheritdoc />
    public async Task<ForemanPrices?> PricesAsync(CancellationToken cancellation)
    {
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        var row = await db.Set<ForemanPriceRow>().AsNoTracking().SingleOrDefaultAsync(price => price.Id == 1, cancellation);
        return row is null ? null : new ForemanPrices(row.PriceIn, row.PriceCached, row.PriceOut, row.ReadMs);
    }

    /// <inheritdoc />
    public async Task KeepPricesAsync(ForemanPrices prices, CancellationToken cancellation)
    {
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        var row = await db.Set<ForemanPriceRow>().SingleOrDefaultAsync(price => price.Id == 1, cancellation);
        if (row is null)
        {
            row = new ForemanPriceRow { Id = 1 };
            db.Add(row);
        }
        (row.PriceIn, row.PriceCached, row.PriceOut, row.ReadMs) = (prices.In, prices.Cached, prices.Out, prices.ReadMs);
        await db.SaveChangesAsync(cancellation);
    }

    private static ForemanRun Read(ForemanRunRow row) => new(row.Night, row.Attempt, row.Status, row.StartedMs, row.FinishedMs, row.Version, row.TokensIn, row.TokensCached, row.TokensOut,
        row.ToolCalls, row.Retries, new ForemanPrices(row.PriceIn, row.PriceCached, row.PriceOut, 0), row.TraceId, row.PageJson, row.Note);

    private static ForemanRunRow Write(ForemanRun run, ForemanRunRow row)
    {
        row.Night = run.Night;
        row.Attempt = run.Attempt;
        row.Status = run.Status;
        row.StartedMs = run.StartedMs;
        row.FinishedMs = run.FinishedMs;
        row.Version = run.Version.Length <= 40 ? run.Version : run.Version[..40];
        (row.TokensIn, row.TokensCached, row.TokensOut, row.ToolCalls, row.Retries) = (run.TokensIn, run.TokensCached, run.TokensOut, run.ToolCalls, run.Retries);
        (row.PriceIn, row.PriceCached, row.PriceOut) = (run.Prices.In, run.Prices.Cached, run.Prices.Out);
        row.TraceId = run.TraceId;
        row.PageJson = run.PageJson;
        row.Note = run.Note is { Length: > 400 } note ? note[..400] : run.Note;
        return row;
    }
}
// #endregion foreman-ef-store
