using System.Diagnostics;
using System.Net;
using System.Text;
using TheYard.Api.Features.Admin.Cloud;
using TheYard.Api.Features.Admin.Foreman;
using TheYard.Application.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure.Features.Admin.Foreman;

namespace TheYard.Tests;

/// <summary>
/// What the night reads besides the cards (ADR: The Foreman gets a model): the price list by its three exact meters,
/// the trace's spans as steps, the mode a process runs, the recorded night, and the sampler that keeps every Foreman
/// span. The price list is answered by a hand-written handler and the workspace by hand-written rows: no network.
/// </summary>
public sealed class ForemanReadersTests
{
    private const string PriceAnswer = """
        {"Items":[
          {"meterName":"GPT 5 Mini Inpt Glbl 1M Tokens","retailPrice":0.25,"type":"Consumption"},
          {"meterName":"GPT 5 Mini outpt Glbl 1M Tokens","retailPrice":2.0,"type":"Consumption"},
          {"meterName":"GPT 5 Mini cchd Inpt Glbl 1M Tokens","retailPrice":0.025,"type":"Consumption"},
          {"meterName":"GPT 5 Mini Inpt Glbl 1M Tokens","retailPrice":9.99,"type":"Reservation"}],"Count":4}
        """;

    private sealed class Answers(params (HttpStatusCode Status, string Body)[] answers) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!.ToString());
            var (status, body) = answers[Math.Min(Asked.Count - 1, answers.Length - 1)];
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    [Fact]
    public void The_three_meters_are_read_by_their_exact_names_and_a_reservation_row_is_not_a_price()
    {
        Assert.Equal(new ForemanPrices(0.25m, 0.025m, 2.0m, 7), RetailPriceList.Parse(PriceAnswer, 7));
        Assert.Null(RetailPriceList.Parse("""{"Items":[{"meterName":"GPT 5 Mini Inpt Glbl 1M Tokens","retailPrice":0.25,"type":"Consumption"}]}""", 7));
        Assert.Null(RetailPriceList.Parse("{}", 7));
        string address = Uri.UnescapeDataString(RetailPriceList.Address);
        Assert.Contains("meterName eq 'GPT 5 Mini cchd Inpt Glbl 1M Tokens'", address, StringComparison.Ordinal);
        Assert.DoesNotContain("contains(", address, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_429_is_tried_again_and_three_failures_answer_nothing()
    {
        var answers = new Answers((HttpStatusCode.TooManyRequests, ""), (HttpStatusCode.OK, PriceAnswer));
        using (OutboundHttp.RouteTo(answers))
        {
            var prices = await new RetailPriceList(TimeProvider.System, TimeSpan.Zero).ReadAsync(CancellationToken.None);
            Assert.Equal(2.0m, prices!.Out);
        }
        Assert.Equal(2, answers.Asked.Count);

        var refused = new Answers((HttpStatusCode.TooManyRequests, ""));
        using (OutboundHttp.RouteTo(refused))
        {
            Assert.Null(await new RetailPriceList(TimeProvider.System, TimeSpan.Zero).ReadAsync(CancellationToken.None));
        }
        Assert.Equal(3, refused.Asked.Count);
    }

    private sealed class Spans(params TraceSpan[] spans) : ITraceSpans
    {
        public string? Asked { get; private set; }

        public Task<IReadOnlyList<TraceSpan>> SpansAsync(string operationId, IReadOnlyList<string> properties, CancellationToken cancellation)
        {
            Asked = operationId;
            return spans.Length == 1 && spans[0].Name == "throw" ? throw new HttpRequestException("403") : Task.FromResult<IReadOnlyList<TraceSpan>>(spans);
        }
    }

    private static TraceSpan Span(string name, double ms, string input = "", string output = "", string argument = "") =>
        new(name, ms, new Dictionary<string, string> { ["gen_ai.usage.input_tokens"] = input, ["gen_ai.usage.output_tokens"] = output, ["foreman.argument"] = argument });

    [Fact]
    public async Task A_runs_spans_become_model_turns_with_tokens_and_tools_with_their_argument()
    {
        var spans = new Spans(Span("invoke_agent Foreman", 41000), Span("chat foreman-mini", 5912.4, "2000", "410"), Span("execute_tool ReadCard", 200, argument: "share"),
            Span("execute_tool ReadFailures", 400), Span("chat foreman-mini", 7400, "x"));
        var trace = await new WorkspaceTraces(spans).ReadAsync("7C1E52A07C1E52A07C1E52A07C1E52A0", CancellationToken.None);
        Assert.True(trace.Available);
        Assert.Equal("7c1e52a07c1e52a07c1e52a07c1e52a0", spans.Asked);
        Assert.Equal(
            [new ForemanTraceStep("Model turn", 5912, 2410), new ForemanTraceStep("Tool: ReadCard share", 200, null), new ForemanTraceStep("Tool: ReadFailures", 400, null), new ForemanTraceStep("Model turn", 7400, 0)],
            trace.Steps);
    }

    [Fact]
    public async Task A_trace_id_that_is_not_one_is_never_sent_to_the_workspace()
    {
        var spans = new Spans();
        var trace = await new WorkspaceTraces(spans).ReadAsync("recorded'; drop", CancellationToken.None);
        Assert.False(trace.Available);
        Assert.Equal("This run kept no trace id the workspace can be asked for.", trace.Note);
        Assert.Null(spans.Asked);
    }

    [Fact]
    public async Task A_trace_not_ingested_yet_or_a_workspace_that_does_not_answer_says_so()
    {
        var empty = await new WorkspaceTraces(new Spans()).ReadAsync(new string('a', 32), CancellationToken.None);
        Assert.StartsWith("Application Insights has not shown this run's spans yet", empty.Note, StringComparison.Ordinal);
        var refused = await new WorkspaceTraces(new Spans(Span("throw", 0))).ReadAsync(new string('a', 32), CancellationToken.None);
        Assert.Equal("Application Insights did not answer (HttpRequestException).", refused.Note);
    }

    [Fact]
    public async Task The_span_query_asks_by_operation_for_plain_property_names_only()
    {
        string kusto = InsightsSpans.Kusto("7c1e52a07c1e52a07c1e52a07c1e52a0", WorkspaceTraces.Properties);
        Assert.StartsWith("AppDependencies | where OperationId == '7c1e52a07c1e52a07c1e52a07c1e52a0'", kusto, StringComparison.Ordinal);
        Assert.Contains("P2 = tostring(Properties['foreman.argument'])", kusto, StringComparison.Ordinal);
        var spans = new InsightsSpans(new AzureMetrics("none", configured: false), "/w");
        await Assert.ThrowsAsync<ArgumentException>(() => spans.SpansAsync("recorded", [], CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => spans.SpansAsync(new string('a', 32), ["x']) | evil"], CancellationToken.None));
    }

    [Theory]
    [InlineData("live", true, true, "live")]
    [InlineData("live", true, false, "off")]
    [InlineData("live", false, true, "off")]
    [InlineData("recorded", false, false, "recorded")]
    [InlineData(null, true, true, "off")]
    [InlineData("off", true, true, "off")]
    public void The_model_runs_live_only_on_app_service_with_sql_as_its_store(string? configured, bool onAppService, bool sql, string mode) =>
        Assert.Equal(mode, ForemanMode.Of(configured, onAppService, sql));

    [Fact]
    public void Recorded_mode_is_never_chosen_on_app_service() =>
        Assert.Throws<InvalidOperationException>(() => ForemanMode.Of("recorded", true, true));

    [Fact]
    public async Task The_recorded_night_answers_every_port_from_its_golden_file()
    {
        var golden = GoldenCase.Read(ForemanMode.RecordedPath(Repo.Root()));
        var night = new RecordedNight(golden, "1.0.5.224", TimeProvider.System);
        Assert.Equal(14, (await night.CardsAsync(CancellationToken.None)).Count);
        Assert.Contains("11,004", await night.CardAsync("share", CancellationToken.None), StringComparison.Ordinal);
        Assert.StartsWith("# INC-001", await night.RecordAsync("INC-001", CancellationToken.None), StringComparison.Ordinal);
        Assert.Null(await night.RecordAsync("ADR-999", CancellationToken.None));
        Assert.Equal(10, (await night.ReadAsync("recorded", CancellationToken.None)).Steps.Count);
        Assert.Equal(ForemanPrices.Known.Out, (await ((IForemanPriceList)night).ReadAsync(CancellationToken.None))!.Out);
        Assert.Equal("1.0.5.224", night.Build().Version);
        Assert.Equal(6, golden.Calls.Count);
    }

    [Fact]
    public void Every_span_of_the_foremans_source_is_kept_by_the_sampler()
    {
        using var listener = new ActivityListener { ShouldListenTo = _ => true, Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded };
        ActivitySource.AddActivityListener(listener);
        using var foreman = new ActivitySource(TelemetrySampling.ForemanSource);
        using var other = new ActivitySource("TheYard.Other");
        int kept = 0, otherKept = 0;
        for (int i = 0; i < 30; i++)
        {
            using var span = foreman.StartActivity("execute_tool ReadCard", ActivityKind.Internal)!;
            new TelemetrySampling().OnEnd(span);
            kept += span.Recorded ? 1 : 0;
            using var plain = other.StartActivity("call", ActivityKind.Internal)!;
            new TelemetrySampling().OnEnd(plain);
            otherKept += plain.Recorded ? 1 : 0;
        }
        Assert.Equal(30, kept);
        Assert.True(otherKept < 30);
    }
}
