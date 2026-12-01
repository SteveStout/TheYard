// A person's grades of the agent's findings (ADR: The Foreman gets a model, rung 4), in schema foreman. A grade only adds
// a row; a finding's newest grade is the one counted, so a person who changes their mind changes the count.
using Microsoft.EntityFrameworkCore;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure.Shared.Stores;

namespace TheYard.Infrastructure.Features.Admin.Foreman;

// #region foreman-ef-grades
/// <summary>The grades, read at call time from the relational store's contexts.</summary>
/// <param name="contexts">The relational store's context factory, or null while the store is not attached.</param>
public sealed class EfForemanGrades(Func<IDbContextFactory<YardDbContext>?> contexts) : IForemanGrades
{
    private IDbContextFactory<YardDbContext> Contexts => contexts() ?? throw new InvalidOperationException("The relational store is not attached.");

    /// <inheritdoc />
    public async Task<bool> GradeAsync(int findingId, string verdict, string? realCause, long atMs, CancellationToken cancellation)
    {
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        if (!await db.Set<ForemanFindingRow>().AnyAsync(finding => finding.Id == findingId && finding.Kept, cancellation))
        {
            return false;
        }
        db.Add(new ForemanGradeRow { FindingId = findingId, Verdict = verdict, RealCause = realCause, AtMs = atMs });
        await db.SaveChangesAsync(cancellation);
        return true;
    }

    /// <inheritdoc />
    public async Task<ForemanGraded> CountsAsync(CancellationToken cancellation)
    {
        var newest = await Newest(cancellation);
        return new ForemanGraded(newest.Count, newest.Count(grade => grade.Verdict == "agree"), newest.Count(grade => grade.Verdict == "wrong"), newest.Count(grade => grade.Verdict == "not_incident"), 0);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ForemanGradedFinding>> GradedAsync(CancellationToken cancellation)
    {
        var newest = await Newest(cancellation);
        var ids = newest.Select(grade => grade.FindingId).ToList();
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        var findings = await db.Set<ForemanFindingRow>().AsNoTracking().Where(finding => ids.Contains(finding.Id)).ToDictionaryAsync(finding => finding.Id, cancellation);
        var nights = findings.Values.Select(finding => finding.Night).Distinct().ToList();
        var pages = await db.Set<ForemanRunRow>().AsNoTracking().Where(run => nights.Contains(run.Night)).ToDictionaryAsync(run => run.Night, run => run.PageJson, cancellation);
        return [.. newest.Where(grade => findings.ContainsKey(grade.FindingId)).OrderByDescending(grade => grade.AtMs).Select(grade =>
        {
            var finding = findings[grade.FindingId];
            return new ForemanGradedFinding(finding.Id, finding.Night.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), finding.Text, finding.CitationsJson,
                grade.Verdict, grade.RealCause, grade.AtMs, pages.GetValueOrDefault(finding.Night));
        })];
    }

    private async Task<List<ForemanGradeRow>> Newest(CancellationToken cancellation)
    {
        await using var db = await Contexts.CreateDbContextAsync(cancellation);
        var grades = await db.Set<ForemanGradeRow>().AsNoTracking().ToListAsync(cancellation);
        return [.. grades.GroupBy(grade => grade.FindingId).Select(group => group.OrderByDescending(grade => grade.Id).First())];
    }
}
// #endregion foreman-ef-grades
