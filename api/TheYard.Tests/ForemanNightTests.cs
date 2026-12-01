using System.Text.Json;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure.Features.Admin.Foreman;

namespace TheYard.Tests;

/// <summary>
/// One night of the Foreman (ADR: The Foreman gets a model): the lease, the retake inside three attempts, the $4.00
/// stop, a failed run, a quiet night and a night the check admits, each on hand-written fakes at the ports. Nothing here
/// calls the model, Azure, the price list or a database (RULE 79).
/// </summary>
public sealed class ForemanNightTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Night = new(2026, 12, 1);

    private const string Answer = """
        {"claims":[
          {"text":"The share read 30,448 transactions.","citations":[{"kind":"card","id":"share","quote":"30,448"}]},
          {"text":"Transactions peaked at 11,004 at 02:00.","citations":[{"kind":"row","id":"ReadCard share","quote":"02:00 11,004"}]},
          {"text":"The sweep listed the folder on every pass.","citations":[{"kind":"record","id":"INC-001","quote":"listed the folder"}]},
          {"text":"It was 9 times the median.","citations":[{"kind":"card","id":"share","quote":"6x"}]}],
         "confidence":"high"}
        """;

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Store : IForemanStore
    {
        public Dictionary<DateOnly, ForemanRun> Runs { get; } = [];

        public List<ForemanFinding> Findings { get; } = [];

        public ForemanPrices? Prices { get; set; }

        public Task<ForemanRun?> RunAsync(DateOnly night, CancellationToken cancellation) => Task.FromResult(Runs.GetValueOrDefault(night));

        public Task<bool> StartAsync(ForemanRun run, CancellationToken cancellation) => Task.FromResult(Runs.TryAdd(run.Night, run));

        public Task<bool> RetakeAsync(ForemanRun run, CancellationToken cancellation)
        {
            bool taken = Runs.TryGetValue(run.Night, out var kept) && kept.Attempt == run.Attempt - 1;
            if (taken)
            {
                Runs[run.Night] = run;
            }
            return Task.FromResult(taken);
        }

        public Task FinishAsync(ForemanRun run, IReadOnlyList<ForemanFinding> findings, CancellationToken cancellation)
        {
            Runs[run.Night] = run;
            Findings.Clear();
            Findings.AddRange(findings.Select((finding, at) => finding with { Id = 100 + at }));
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ForemanRun>> RecentAsync(int nights, CancellationToken cancellation) =>
            Task.FromResult<IReadOnlyList<ForemanRun>>([.. Runs.Values.OrderByDescending(run => run.Night).Take(nights)]);

        public Task<IReadOnlyList<ForemanFinding>> FindingsAsync(DateOnly night, CancellationToken cancellation) => Task.FromResult<IReadOnlyList<ForemanFinding>>(Findings);

        public Task<ForemanPrices?> PricesAsync(CancellationToken cancellation) => Task.FromResult(Prices);

        public Task KeepPricesAsync(ForemanPrices prices, CancellationToken cancellation)
        {
            Prices = prices;
            return Task.CompletedTask;
        }
    }

    private sealed class Readings(params ForemanCard[] cards) : IForemanReadings
    {
        public Task<IReadOnlyList<ForemanCard>> CardsAsync(CancellationToken cancellation) => Task.FromResult<IReadOnlyList<ForemanCard>>(cards);

        public Task<ForemanFailures> FailuresAsync(CancellationToken cancellation) => Task.FromResult(new ForemanFailures(true, null, []));

        public ForemanBuild Build() => new("1.0.5.224", Now.ToUnixTimeMilliseconds() - 7_200_000, Now.ToUnixTimeMilliseconds());
    }

    private sealed class Sources : IForemanSources
    {
        public Task<string?> CardAsync(string key, CancellationToken cancellation) => Task.FromResult<string?>("by hour: 01:00 9,120; 02:00 11,004");

        public Task<string> FailuresAsync(TimeSpan window, CancellationToken cancellation) => Task.FromResult("No failures in the window.");

        public Task<string?> RecordAsync(string number, CancellationToken cancellation) =>
            Task.FromResult<string?>(number == "INC-001" ? "# INC-001: The share that billed for looking\n\nThe sweep listed the folder on every pass." : null);

        public Task<string?> SourceAsync(string path, string region, CancellationToken cancellation) => Task.FromResult<string?>(null);
    }

    private sealed class PriceList(ForemanPrices? prices) : IForemanPriceList
    {
        public Task<ForemanPrices?> ReadAsync(CancellationToken cancellation) => Task.FromResult(prices);
    }

    private sealed class Throws : IReasoner
    {
        public Task<ReasonerAnswer> ReasonAsync(ReasonerAsk ask, ForemanToolbox tools, CancellationToken cancellation) => throw new HttpRequestException("refused");
    }

    private static readonly ForemanCard[] Moved =
    [
        new("share", "The job-hunt share", "red", "30,448", "6x the week's median"),
        new("blob", "The blob service", "fine", "25 MB", null),
    ];

    private static (RunForemanNightHandler Handler, Store Store) Night_(IReasoner reasoner, ForemanPrices? prices = null, params ForemanCard[] cards)
    {
        var store = new Store();
        var parts = new ForemanNightParts(new Readings(cards.Length == 0 ? Moved : cards), new Sources(), reasoner, new PriceList(prices ?? ForemanPrices.Known with { ReadMs = Now.ToUnixTimeMilliseconds() }));
        return (new RunForemanNightHandler(parts, store, new Clock(Now)), store);
    }

    private static RecordedReasoner Recorded(string answer = Answer) => new(answer, [new("ReadCard", ["share"]), new("ReadRecord", ["INC-001"])], (18_240, 6_000, 2_410));

    private static ForemanPage Page(Store store) => JsonSerializer.Deserialize<ForemanPage>(store.Runs[Night].PageJson!, ForemanNights.Json)!;

    [Fact]
    public async Task A_night_the_check_admits_keeps_its_page_its_tokens_and_every_sentence()
    {
        var (handler, store) = Night_(Recorded());
        var result = await handler.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);

        Assert.Equal(("2026-12-01", "done"), (result.Night, result.Status));
        var run = store.Runs[Night];
        Assert.Equal((1, "done", 18_240L, 2, "recorded"), (run.Attempt, run.Status, run.TokensIn, run.ToolCalls, run.TraceId));
        var page = Page(store);
        Assert.Equal("2026-12-01", page.Night);
        Assert.Equal(("medium", 3, 1), (page.Agent!.Confidence, page.Agent.SourcesChecked, page.Agent.Dropped));
        Assert.Equal([1, 2, 3], page.Agent.Claims.Select(claim => claim.Id));
        Assert.Contains("1. The share read 30,448 transactions.", page.Markdown, StringComparison.Ordinal);
        Assert.Equal([true, true, true, false], store.Findings.Select(finding => finding.Kept));
        Assert.Empty(page.CouldNotRead);
    }

    [Fact]
    public async Task A_night_with_under_three_sources_opens_with_rung_0s_sentence_as_its_lead()
    {
        var answer = """{"claims":[{"text":"The share read 30,448 transactions.","citations":[{"kind":"card","id":"share","quote":"30,448"}]}],"confidence":"high"}""";
        var (handler, store) = Night_(Recorded(answer));
        await handler.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        var agent = Page(store).Agent!;
        Assert.Equal("low", agent.Confidence);
        Assert.StartsWith("No cause with confidence.", agent.Lead, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_night_where_no_sentence_holds_keeps_rung_0s_cause_and_says_why()
    {
        var (handler, store) = Night_(Recorded("""{"claims":[{"text":"It broke.","citations":[]}],"confidence":"high"}"""));
        var result = await handler.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        var page = Page(store);
        Assert.Null(page.Agent);
        Assert.Equal("The agent: no sentence held, so the cause is code's (sentence 1: no citation resolves).", Assert.Single(page.CouldNotRead));
        Assert.Equal("sentence 1: no citation resolves", result.Note);
    }

    [Fact]
    public async Task An_answer_that_is_not_json_is_named_under_what_it_could_not_read()
    {
        var (handler, store) = Night_(Recorded("I think the share is busy."));
        await handler.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        Assert.Contains("the answer was not in the shape asked for", Page(store).CouldNotRead[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_second_tick_on_a_night_that_ran_does_nothing()
    {
        var (handler, store) = Night_(Recorded());
        await handler.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        var again = await handler.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        Assert.Equal("kept", again.Status);
        Assert.Equal(1, store.Runs[Night].Attempt);
    }

    [Fact]
    public async Task The_operator_runs_it_again_inside_three_attempts_and_the_fourth_is_spent()
    {
        var (handler, store) = Night_(Recorded());
        await handler.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        Assert.Equal("done", (await handler.HandleAsync(new RunForemanNightCommand(true), CancellationToken.None)).Status);
        Assert.Equal("done", (await handler.HandleAsync(new RunForemanNightCommand(true), CancellationToken.None)).Status);
        Assert.Equal("spent", (await handler.HandleAsync(new RunForemanNightCommand(true), CancellationToken.None)).Status);
        Assert.Equal(3, store.Runs[Night].Attempt);
    }

    [Fact]
    public async Task A_run_that_throws_is_failed_with_its_reason_and_taken_again_on_the_next_tick()
    {
        var (handler, store) = Night_(new Throws());
        var failed = await handler.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        Assert.Equal(("failed", "The run failed: HttpRequestException."), (failed.Status, failed.Note));
        Assert.Equal("failed", store.Runs[Night].Status);
        Assert.Equal("failed", (await handler.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None)).Status);
        Assert.Equal(2, store.Runs[Night].Attempt);
    }

    [Theory]
    [InlineData("running", 1, 11, false, true)]
    [InlineData("running", 1, 9, false, false)]
    [InlineData("failed", 2, 0, false, true)]
    [InlineData("failed", 3, 0, false, false)]
    [InlineData("done", 1, 60, false, false)]
    [InlineData("done", 1, 60, true, true)]
    [InlineData("skipped", 2, 60, true, true)]
    public void A_night_is_taken_again_only_when_cut_off_failed_or_asked_for_inside_three_attempts(string status, int attempt, int minutesAgo, bool again, bool taken)
    {
        var kept = new ForemanRun(Night, attempt, status, 0, null, "v", 0, 0, 0, 0, 0, ForemanPrices.Known, null, null, null);
        Assert.Equal(taken, RunForemanNightHandler.Retakeable(kept, again, minutesAgo * 60_000L));
    }

    [Fact]
    public async Task At_four_dollars_in_the_month_the_night_skips_the_model_and_says_so()
    {
        var (stopped, kept) = Night_(new Throws());
        kept.Runs[new DateOnly(2026, 11, 30)] = new ForemanRun(new DateOnly(2026, 11, 30), 1, "done", 0, 1, "v", 0, 0, 1_000_000, 0, 0, ForemanPrices.Known, null, null, null);
        kept.Runs[new DateOnly(2026, 12, 2)] = new ForemanRun(new DateOnly(2026, 12, 2), 1, "done", 0, 1, "v", 0, 0, 2_000_000, 0, 0, ForemanPrices.Known, null, null, null);
        var result = await stopped.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        Assert.Equal("skipped", result.Status);
        Assert.Equal("The model: skipped, because the month's model cost reached $4.00 and the stop is $4.00.", result.Note);
        Assert.Equal(result.Note, Page(kept).CouldNotRead[^1]);
    }

    [Fact]
    public async Task A_price_list_that_does_not_answer_uses_the_last_good_read_and_the_page_says_how_old()
    {
        var (handler, store) = Night_(Recorded(), null);
        var none = new ForemanNightParts(new Readings(Moved), new Sources(), Recorded(), new PriceList(null));
        store.Prices = new ForemanPrices(0.3m, 0.03m, 2.5m, Now.ToUnixTimeMilliseconds() - 2 * 86_400_000L);
        await new RunForemanNightHandler(none, store, new Clock(Now)).HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        Assert.Equal(2.5m, store.Runs[Night].Prices.Out);
        Assert.Contains("more than a day old", Page(store).CouldNotRead[0], StringComparison.Ordinal);

        var (_, empty) = Night_(Recorded());
        await new RunForemanNightHandler(none, empty, new Clock(Now)).HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        Assert.Equal(ForemanPrices.Known.Out, empty.Runs[Night].Prices.Out);
        Assert.Contains("reckoned at the prices this build carries", Page(empty).CouldNotRead[0], StringComparison.Ordinal);
        Assert.NotNull(handler);
    }

    [Theory]
    [InlineData("2026-12-01T07:59:00Z", "2026-11-30")]
    [InlineData("2026-12-01T08:00:00Z", "2026-12-01")]
    [InlineData("2026-07-01T06:59:00Z", "2026-06-30")]
    [InlineData("2026-07-01T07:00:00Z", "2026-07-01")]
    public void The_night_is_the_central_date_of_the_newest_two_oclock_passed(string now, string night) =>
        Assert.Equal(DateOnly.Parse(night, System.Globalization.CultureInfo.InvariantCulture), ForemanNights.NightOf(DateTimeOffset.Parse(now, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void A_months_cost_counts_only_its_own_nights()
    {
        ForemanRun Run(int month, long tokensOut) => new(new DateOnly(2026, month, 5), 1, "done", 0, 1, "v", 0, 0, tokensOut, 0, 0, ForemanPrices.Known, null, null, null);
        Assert.Equal(3m, ForemanNights.MonthCost([Run(11, 1_000_000), Run(11, 500_000), Run(10, 9_000_000)], new DateOnly(2026, 11, 30)));
    }

    [Fact]
    public async Task The_page_reads_the_newest_kept_night_with_finding_ids_and_its_trace()
    {
        var (handler, store) = Night_(Recorded());
        await handler.HandleAsync(new RunForemanNightCommand(false), CancellationToken.None);
        var pages = new ForemanNightPages(store, new Traces(), new ForemanPageReads(new NoHosted(), new NoScore(), new NoGrades()), new Clock(Now));
        var page = await pages.NewestAsync(CancellationToken.None);
        Assert.Equal([100, 101, 102], page!.Agent!.Claims.Select(claim => claim.Id));
        Assert.Equal("recorded", page.Trace!.TraceId);
        var read = await new ReadForemanHandler(new Readings(Moved), pages).HandleAsync(new ReadForemanQuery(), CancellationToken.None);
        Assert.Equal("2026-12-01", read.Night);
    }

    [Fact]
    public async Task With_no_kept_night_or_a_store_that_throws_the_page_is_rung_0s_computed_now()
    {
        Assert.Null(await new ForemanNightPages(new Store(), new Traces(), new ForemanPageReads(new NoHosted(), new NoScore(), new NoGrades()), new Clock(Now)).NewestAsync(CancellationToken.None));
        Assert.Null(await new ForemanNightPages(new Broken(), new Traces(), new ForemanPageReads(new NoHosted(), new NoScore(), new NoGrades()), new Clock(Now)).NewestAsync(CancellationToken.None));
        var page = await new ReadForemanHandler(new Readings(Moved), new ForemanNightPages(new Broken(), new Traces(), new ForemanPageReads(new NoHosted(), new NoScore(), new NoGrades()), new Clock(Now))).HandleAsync(new ReadForemanQuery(), CancellationToken.None);
        Assert.Null(page.Night);
        Assert.StartsWith("No cause with confidence.", page.Cause, StringComparison.Ordinal);
    }

    [Fact]
    public void The_what_happened_sentence_leaves_out_none_unread()
    {
        var page = ForemanPages.Compose(Moved, new ForemanFailures(true, null, []), new ForemanBuild("v", 0, Now.ToUnixTimeMilliseconds()));
        Assert.Contains("1 of 2 Cloud infrastructure cards read red and 0 amber; ", page.What, StringComparison.Ordinal);
        Assert.DoesNotContain("unread", page.What, StringComparison.Ordinal);
    }

    private sealed class NoHosted : IForemanHosted
    {
        public Task<ForemanHosted?> HostedAsync(CancellationToken cancellation) => throw new HttpRequestException("403");
    }

    private sealed class NoGrades : IForemanGrades
    {
        public Task<bool> GradeAsync(int findingId, string verdict, string? realCause, long atMs, CancellationToken cancellation) => Task.FromResult(false);

        public Task<ForemanGraded> CountsAsync(CancellationToken cancellation) => Task.FromResult(new ForemanGraded(0, 0, 0, 0, 0));

        public Task<IReadOnlyList<ForemanGradedFinding>> GradedAsync(CancellationToken cancellation) => Task.FromResult<IReadOnlyList<ForemanGradedFinding>>([]);
    }

    private sealed class NoScore : IForemanEvaluated
    {
        public ForemanEvaluated? Evaluated() => null;
    }

    private sealed class Traces : IForemanTraces
    {
        public Task<ForemanTrace> ReadAsync(string traceId, CancellationToken cancellation) => Task.FromResult(new ForemanTrace(traceId, true, null, [new ForemanTraceStep("Model turn", 5900, 2410)]));
    }

    private sealed class Broken : IForemanStore
    {
        public Task<ForemanRun?> RunAsync(DateOnly night, CancellationToken cancellation) => throw new InvalidOperationException();

        public Task<bool> StartAsync(ForemanRun run, CancellationToken cancellation) => throw new InvalidOperationException();

        public Task<bool> RetakeAsync(ForemanRun run, CancellationToken cancellation) => throw new InvalidOperationException();

        public Task FinishAsync(ForemanRun run, IReadOnlyList<ForemanFinding> findings, CancellationToken cancellation) => throw new InvalidOperationException();

        public Task<IReadOnlyList<ForemanRun>> RecentAsync(int nights, CancellationToken cancellation) => throw new InvalidOperationException("not attached");

        public Task<IReadOnlyList<ForemanFinding>> FindingsAsync(DateOnly night, CancellationToken cancellation) => throw new InvalidOperationException();

        public Task<ForemanPrices?> PricesAsync(CancellationToken cancellation) => throw new InvalidOperationException();

        public Task KeepPricesAsync(ForemanPrices prices, CancellationToken cancellation) => throw new InvalidOperationException();
    }
}
