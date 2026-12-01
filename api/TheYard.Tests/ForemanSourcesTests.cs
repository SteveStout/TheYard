using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TheYard.Api.Features.Admin.Foreman;
using TheYard.Application.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Tests;

/// <summary>
/// What the agent's tools read in the site (ADR: The Foreman gets a model): a card through the cards' own reader, the
/// failures as rows, a record or an incident from this build's docs folder, and a region through the live samples'
/// reader, which refuses what the docs refuse; and the night service's tick, which runs the night through a scope.
/// Every port is a hand-written fake; the records read are this repository's own files.
/// </summary>
public sealed class ForemanSourcesTests
{
    private sealed class Cards : ICloudCards
    {
        public bool Knows(string key) => key is "share" or "blob";

        public Task<CloudReport> ReadAsync(string key, string? window, CancellationToken cancellation) =>
            Task.FromResult(new CloudReport(window ?? "", ["24h", "7d", "30d"], true, null, 0, 30, $"card {key}", null, null, [], [], null!, [], null!));
    }

    private sealed class Incidents(FailuresRead read) : IIncidentsReader
    {
        public TimeSpan? Asked { get; private set; }

        public string IncidentsIndex() => "";

        public Task<FailuresRead> FailuresAsync(TimeSpan window, CancellationToken cancellation)
        {
            Asked = window;
            return Task.FromResult(read);
        }
    }

    private sealed class Regions : ICodeRegions
    {
        public string Read(string path, string region) =>
            path.StartsWith("api/", StringComparison.Ordinal) ? $"```csharp\n// {region}\n```" : $"*Sample unavailable: `{path}` is outside the allowed roots.*";
    }

    private static readonly long Newest = new DateTimeOffset(2026, 11, 30, 5, 10, 0, TimeSpan.Zero).ToUnixTimeMilliseconds();

    private static ForemanSources Sources(FailuresRead? failures = null) =>
        new(new Cards(), new Incidents(failures ?? new FailuresRead(true, null, 0, [])), new Regions(), Repo.Root());

    [Fact]
    public async Task A_card_is_its_24_hour_report_as_snake_case_json_and_an_unknown_one_is_nothing()
    {
        string? card = await Sources().CardAsync("share", CancellationToken.None);
        Assert.Contains("\"window\":\"24h\"", card, StringComparison.Ordinal);
        Assert.Contains("card share", card, StringComparison.Ordinal);
        Assert.Null(await Sources().CardAsync("box", CancellationToken.None));
    }

    [Fact]
    public async Task The_failures_are_a_row_a_line_with_the_newest_in_central_time()
    {
        var incidents = new Incidents(new FailuresRead(true, null, 0, [new FailureRow("app-theyard-ss", "exception", "System.TimeoutException", "GET /api/vehicles", 2, Newest)]));
        string read = await new ForemanSources(new Cards(), incidents, new Regions(), Repo.Root()).FailuresAsync(TimeSpan.FromDays(1), CancellationToken.None);
        Assert.Equal("role | what | where | count | newest, Central\napp-theyard-ss | System.TimeoutException | GET /api/vehicles | 2 | Sun 29 Nov 23:10\n", read);
        Assert.Equal(TimeSpan.FromDays(1), incidents.Asked);
    }

    [Fact]
    public async Task No_failures_or_no_reading_each_say_so_in_a_sentence()
    {
        Assert.Equal("No failures in the window.", await Sources().FailuresAsync(TimeSpan.FromHours(1), CancellationToken.None));
        Assert.Equal("Application Insights was not read: no role", await Sources(new FailuresRead(false, "no role", 0, [])).FailuresAsync(TimeSpan.FromHours(1), CancellationToken.None));
    }

    [Fact]
    public async Task A_record_and_an_incident_are_read_whole_from_this_builds_docs()
    {
        Assert.StartsWith("# ADR: The Foreman, a place to start", await Sources().RecordAsync("ADR-121", CancellationToken.None), StringComparison.Ordinal);
        Assert.StartsWith("# INC-001", await Sources().RecordAsync("INC-001", CancellationToken.None), StringComparison.Ordinal);
        Assert.Null(await Sources().RecordAsync("ADR-999", CancellationToken.None));
    }

    [Fact]
    public async Task A_region_is_read_through_the_live_samples_reader_and_its_refusal_is_nothing()
    {
        Assert.Contains("// foreman-check", await Sources().SourceAsync("api/x.cs", "foreman-check", CancellationToken.None), StringComparison.Ordinal);
        Assert.Null(await Sources().SourceAsync("appsettings.json", "keys", CancellationToken.None));
    }

    [Fact]
    public async Task The_markdown_carries_the_agents_sentences_with_their_sources_and_the_nights_gaps()
    {
        var page = ForemanPages.Compose([new ForemanCard("share", "The job-hunt share", "red", "30,448", null)], new ForemanFailures(true, null, []), new ForemanBuild("v", 0, Newest));
        var agent = new ForemanAgentView("low", 1, 0, page.Cause, [new ForemanClaimView(1, "The share read 30,448.", [new ForemanCite("card", "The job-hunt share, 30,448")])]);
        var night = ForemanPages.WithAgent(page, "2026-11-30", agent, ["The price list: not read."]);
        Assert.Contains("## The likely cause\n\nWritten by the agent, confidence low, 1 source checked.", night.Markdown, StringComparison.Ordinal);
        Assert.Contains("1. The share read 30,448. (card: The job-hunt share, 30,448)", night.Markdown, StringComparison.Ordinal);
        Assert.EndsWith("## What it could not read\n\n- The price list: not read.\n", night.Markdown, StringComparison.Ordinal);
        Assert.Equal(("2026-11-30", agent), (night.Night, night.Agent));

        var none = ForemanPages.WithAgent(page, "2026-11-30", null, []);
        Assert.EndsWith("Nothing: every card, Application Insights and the model answered.\n", none.Markdown, StringComparison.Ordinal);
        Assert.Contains($"## The likely cause\n\n{page.Cause}\n\n", none.Markdown, StringComparison.Ordinal);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task A_tick_runs_the_night_through_a_scope_of_its_own()
    {
        var store = new Kept();
        var services = new ServiceCollection();
        services.AddScoped(_ => new RunForemanNightHandler(
            new ForemanNightParts(new Readings(), new Nothing(), new OffNight(), new OffNight()), store, TimeProvider.System));
        await using var provider = services.BuildServiceProvider();
        var nightly = new ForemanNightly(Module.RunsIn(provider.GetRequiredService<IServiceScopeFactory>()), TimeProvider.System, TimeSpan.Zero, NullLogger<ForemanNightly>.Instance);

        var first = await nightly.TickAsync(CancellationToken.None);
        Assert.Equal("failed", first!.Status);
        Assert.Equal("The run failed: InvalidOperationException.", first.Note);
        Assert.Equal("failed", Assert.Single(store.Runs).Status);
        Assert.Equal(TimeSpan.FromMinutes(10), ForemanNightly.LiveWait);
    }

    private sealed class Readings : IForemanReadings
    {
        public Task<IReadOnlyList<ForemanCard>> CardsAsync(CancellationToken cancellation) => Task.FromResult<IReadOnlyList<ForemanCard>>([new ForemanCard("blob", "The blob service", "fine", "25 MB", null)]);

        public Task<ForemanFailures> FailuresAsync(CancellationToken cancellation) => Task.FromResult(new ForemanFailures(true, null, []));

        public ForemanBuild Build() => new("v", 0, Newest);
    }

    private sealed class Nothing : IForemanSources
    {
        public Task<string?> CardAsync(string key, CancellationToken cancellation) => Task.FromResult<string?>(null);

        public Task<string> FailuresAsync(TimeSpan window, CancellationToken cancellation) => Task.FromResult("");

        public Task<string?> RecordAsync(string number, CancellationToken cancellation) => Task.FromResult<string?>(null);

        public Task<string?> SourceAsync(string path, string region, CancellationToken cancellation) => Task.FromResult<string?>(null);
    }

    private sealed class Kept : IForemanStore
    {
        public List<ForemanRun> Runs { get; } = [];

        public Task<ForemanRun?> RunAsync(DateOnly night, CancellationToken cancellation) => Task.FromResult(Runs.LastOrDefault(run => run.Night == night));

        public Task<bool> StartAsync(ForemanRun run, CancellationToken cancellation)
        {
            Runs.Add(run);
            return Task.FromResult(true);
        }

        public Task<bool> RetakeAsync(ForemanRun run, CancellationToken cancellation) => Task.FromResult(false);

        public Task FinishAsync(ForemanRun run, IReadOnlyList<ForemanFinding> findings, CancellationToken cancellation)
        {
            Runs[^1] = run;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ForemanRun>> RecentAsync(int nights, CancellationToken cancellation) => Task.FromResult<IReadOnlyList<ForemanRun>>(Runs);

        public Task<IReadOnlyList<ForemanFinding>> FindingsAsync(DateOnly night, CancellationToken cancellation) => Task.FromResult<IReadOnlyList<ForemanFinding>>([]);

        public Task<ForemanPrices?> PricesAsync(CancellationToken cancellation) => Task.FromResult<ForemanPrices?>(null);

        public Task KeepPricesAsync(ForemanPrices prices, CancellationToken cancellation) => Task.CompletedTask;
    }
}
