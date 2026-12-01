using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure;
using TheYard.Infrastructure.Features.Admin.Foreman;

namespace TheYard.Tests;

/// <summary>
/// A person's grades (ADR: The Foreman gets a model, rung 4): the three verdicts, the real cause a wrong one carries, a
/// grade only of a kept sentence, the newest grade of a finding counted once, and the graded findings the script reads,
/// on hand-written fakes and on a SQLite file thrown away with the test; and both routes refuse anybody without the key.
/// </summary>
public sealed class ForemanGradeTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"theyard-grades-{Guid.NewGuid():N}.db");

    private YardConnection Connection => new(YardProvider.Sqlite, $"Data Source={_file};Pooling=False");

    private sealed class Grades : IForemanGrades
    {
        public List<(int Id, string Verdict, string? Cause)> Kept { get; } = [];

        public Task<bool> GradeAsync(int findingId, string verdict, string? realCause, long atMs, CancellationToken cancellation)
        {
            if (findingId != 7)
            {
                return Task.FromResult(false);
            }
            Kept.Add((findingId, verdict, realCause));
            return Task.FromResult(true);
        }

        public Task<ForemanGraded> CountsAsync(CancellationToken cancellation) => Task.FromResult(new ForemanGraded(Kept.Count, 0, 0, 0, 0));

        public Task<IReadOnlyList<ForemanGradedFinding>> GradedAsync(CancellationToken cancellation) => Task.FromResult<IReadOnlyList<ForemanGradedFinding>>([]);
    }

    [Theory]
    [InlineData("agree", null, true, null)]
    [InlineData("not_incident", null, true, null)]
    [InlineData("wrong", "the sweep ran twice", true, null)]
    [InlineData("wrong", null, false, "cause")]
    [InlineData("wrong", "  ", false, "cause")]
    [InlineData("maybe", null, false, "verdict")]
    [InlineData(null, null, false, "verdict")]
    public async Task A_grade_is_one_of_three_verdicts_and_a_wrong_one_carries_the_real_cause(string? verdict, string? cause, bool kept, string? problem)
    {
        var grades = new Grades();
        var result = await new GradeForemanFindingHandler(grades, TimeProvider.System).HandleAsync(new GradeForemanFindingCommand(7, verdict, cause), CancellationToken.None);
        Assert.Equal(new GradeResult(kept, problem), result);
        Assert.Equal(kept ? 1 : 0, grades.Kept.Count);
    }

    [Fact]
    public async Task A_real_cause_past_400_characters_or_a_finding_that_is_not_there_is_refused()
    {
        var grades = new Grades();
        var handler = new GradeForemanFindingHandler(grades, TimeProvider.System);
        Assert.Equal(new GradeResult(false, "cause"), await handler.HandleAsync(new GradeForemanFindingCommand(7, "wrong", new string('c', 401)), CancellationToken.None));
        Assert.Equal(new GradeResult(false, "finding"), await handler.HandleAsync(new GradeForemanFindingCommand(8, "agree", null), CancellationToken.None));
        Assert.Equal(new GradeResult(true, null), await handler.HandleAsync(new GradeForemanFindingCommand(7, "agree", "kept only for wrong"), CancellationToken.None));
        Assert.Null(grades.Kept.Single().Cause);
    }

    [Fact]
    public async Task On_the_store_a_finding_is_counted_once_by_its_newest_grade_and_a_dropped_one_cannot_be_graded()
    {
        using (var db = new YardDbContext(Connection.Options()))
        {
            db.Database.Migrate();
            var night = new DateOnly(2026, 12, 1);
            db.Add(new ForemanRunRow { Night = night, Attempt = 1, Status = "done", Version = "v", PageJson = "{\"readings\":[]}" });
            db.AddRange(new ForemanFindingRow { Night = night, Ordinal = 1, Text = "kept", CitationsJson = "[]", Kept = true },
                new ForemanFindingRow { Night = night, Ordinal = 2, Text = "dropped", CitationsJson = "[]", Kept = false });
            db.SaveChanges();
        }
        var grades = new EfForemanGrades(() => new PlainFactory(Connection));
        Assert.True(await grades.GradeAsync(1, "wrong", "the sweep", 100, CancellationToken.None));
        Assert.True(await grades.GradeAsync(1, "agree", null, 200, CancellationToken.None));
        Assert.False(await grades.GradeAsync(2, "agree", null, 300, CancellationToken.None));
        Assert.False(await grades.GradeAsync(99, "agree", null, 300, CancellationToken.None));

        Assert.Equal(new ForemanGraded(1, 1, 0, 0, 0), await grades.CountsAsync(CancellationToken.None));
        var graded = Assert.Single(await grades.GradedAsync(CancellationToken.None));
        Assert.Equal((1, "2026-12-01", "kept", "agree", "{\"readings\":[]}"), (graded.FindingId, graded.Night, graded.Text, graded.Verdict, graded.PageJson));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_file);
    }

    private sealed class PlainFactory(YardConnection connection) : IDbContextFactory<YardDbContext>
    {
        public YardDbContext CreateDbContext() => new(connection.Options());
    }
}

/// <summary>The two grade routes, served by the host: both refuse anybody without the operator's key.</summary>
public sealed class ForemanGradeRouteTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    [Covers("POST", "/api/admin/foreman/findings/{id}/grade", 401)]
    [Covers("GET", "/api/admin/foreman/grades", 401)]
    public async Task Both_grade_routes_refuse_anybody_without_the_key()
    {
        using var client = factory.CreateClient();
        var grade = await client.PostAsJsonAsync("/api/admin/foreman/findings/1/grade", new { verdict = "agree" });
        Assert.Equal(HttpStatusCode.Unauthorized, grade.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/foreman/grades")).StatusCode);
    }
}
