using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using Azure.Core;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure.Features.Admin.Foreman;

namespace TheYard.Tests;

/// <summary>
/// The Agent Framework adapter (ADR: The Foreman gets a model) over a hand-written HTTP transport that answers as the
/// deployment would: no network, no model, no Azure (RULE 79). It proves the agent calls a tool the model asks for,
/// counts its turns and its tokens across them, sends the managed identity's bearer token and never a key, and asks
/// for low reasoning effort, a JSON answer and the output cap.
/// </summary>
public sealed class AgentReasonerTests
{
    private const string ToolTurn = """
        {"id":"a","object":"chat.completion","created":1,"model":"gpt-5-mini","choices":[{"index":0,"message":{"role":"assistant","content":null,"tool_calls":[{"id":"call_1","type":"function","function":{"name":"ReadCard","arguments":"{\"key\":\"share\"}"}}]},"finish_reason":"tool_calls"}],"usage":{"prompt_tokens":100,"completion_tokens":20,"total_tokens":120,"prompt_tokens_details":{"cached_tokens":40}}}
        """;

    private const string AnswerTurn = """
        {"id":"b","object":"chat.completion","created":2,"model":"gpt-5-mini","choices":[{"index":0,"message":{"role":"assistant","content":"{\"claims\":[],\"confidence\":\"low\"}"},"finish_reason":"stop"}],"usage":{"prompt_tokens":300,"completion_tokens":50,"total_tokens":350,"prompt_tokens_details":{"cached_tokens":100}}}
        """;

    private sealed class Deployment(params string[] answers) : HttpMessageHandler
    {
        private int _next;

        public List<(string Authorization, string Body)> Sent { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sent.Add((request.Headers.Authorization?.ToString() ?? "", await request.Content!.ReadAsStringAsync(cancellationToken)));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answers[Math.Min(_next++, answers.Length - 1)], Encoding.UTF8, "application/json") };
        }
    }

    private sealed class Identity : TokenCredential
    {
        public List<string> Scopes { get; } = [];

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            Scopes.AddRange(requestContext.Scopes);
            return new AccessToken("identity-token", DateTimeOffset.UtcNow.AddHours(1));
        }

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            ValueTask.FromResult(GetToken(requestContext, cancellationToken));
    }

    private sealed class Sources : IForemanSources
    {
        public Task<string?> CardAsync(string key, CancellationToken cancellation) => Task.FromResult<string?>("The job-hunt share | red | 30,448");

        public Task<string> FailuresAsync(TimeSpan window, CancellationToken cancellation) => Task.FromResult("");

        public Task<string?> RecordAsync(string number, CancellationToken cancellation) => Task.FromResult<string?>(null);

        public Task<string?> SourceAsync(string path, string region, CancellationToken cancellation) => Task.FromResult<string?>(null);
    }

    [Fact]
    public async Task A_run_calls_the_tool_the_model_asks_for_and_adds_its_turns_and_tokens()
    {
        var deployment = new Deployment(ToolTurn, AnswerTurn);
        var identity = new Identity();
        var reasoner = AgentReasoner.Create(new Uri("https://foundry.test/openai/v1/"), "foreman-mini", identity, AgentReasoner.FoundryScope, "TheYard.Foreman.Tests",
            new HttpClientPipelineTransport(new HttpClient(deployment)));
        var tools = new ForemanToolbox(new Sources(), ["share"], TimeProvider.System);

        var answer = await reasoner.ReasonAsync(new ReasonerAsk("2026-11-30", ForemanInstructions.Standing, "the night"), tools, CancellationToken.None);

        Assert.Equal("{\"claims\":[],\"confidence\":\"low\"}", answer.Text);
        Assert.Equal((400L, 140L, 70L, 2, 0), (answer.TokensIn, answer.TokensCached, answer.TokensOut, answer.Turns, answer.Retries));
        Assert.Equal(("ReadCard", "share"), (Assert.Single(tools.Calls).Tool, tools.Calls[0].Argument));
        Assert.Equal(2, deployment.Sent.Count);
        Assert.All(deployment.Sent, sent => Assert.Equal("Bearer identity-token", sent.Authorization));
        Assert.Contains(AgentReasoner.FoundryScope, identity.Scopes);
        Assert.Contains("\"tool_call_id\":\"call_1\"", deployment.Sent[1].Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_run_asks_for_low_effort_a_json_answer_the_output_cap_and_the_four_tools()
    {
        var deployment = new Deployment(AnswerTurn);
        var reasoner = AgentReasoner.Create(new Uri("https://foundry.test/openai/v1/"), "foreman-mini", new Identity(), AgentReasoner.CognitiveScope, "TheYard.Foreman.Tests",
            new HttpClientPipelineTransport(new HttpClient(deployment)));

        await reasoner.ReasonAsync(new ReasonerAsk("2026-11-30", ForemanInstructions.Standing, "the night"), new ForemanToolbox(new Sources(), ["share"], TimeProvider.System), CancellationToken.None);

        string body = Assert.Single(deployment.Sent).Body;
        Assert.Contains("\"reasoning_effort\":\"low\"", body, StringComparison.Ordinal);
        Assert.Contains("\"json_object\"", body, StringComparison.Ordinal);
        Assert.Contains("\"max_completion_tokens\":4000", body, StringComparison.Ordinal);
        Assert.Contains("\"model\":\"foreman-mini\"", body, StringComparison.Ordinal);
        foreach (string tool in new[] { "ReadCard", "ReadFailures", "ReadRecord", "ReadSource" })
        {
            Assert.Contains($"\"name\":\"{tool}\"", body, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_counters_count_what_they_see()
    {
        var turns = new TurnCounter();
        Assert.Equal(0, turns.Count);
        Assert.Equal(0, new TryCounter().Count);
    }
}
