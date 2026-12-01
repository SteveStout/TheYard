// The Foreman's model rung on Microsoft Agent Framework (ADR: The Foreman gets a model), in the shape of the framework's
// own samples at dotnet-1.28.0: an OpenAI chat client over the Foundry deployment's /openai/v1/ endpoint with a bearer
// token for the managed identity, then AsAIAgent, then AsBuilder().UseOpenTelemetry(sourceName). Local sign-in is off on
// the resource, so there is no key to hold; prompts and answers are never logged, names, times and token counts are.
using System.ClientModel.Primitives;
using System.Diagnostics;
using Azure.Core;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Infrastructure.Features.Admin.Foreman;

// #region foreman-agent
/// <summary>The agent over the Foundry deployment.</summary>
/// <param name="chat">The deployment's chat client.</param>
/// <param name="tries">Counts every try the client's pipeline sends, so a retried turn shows.</param>
/// <param name="sourceName">The OpenTelemetry source the run's spans carry; the host's tracer adds it.</param>
public sealed class AgentReasoner(ChatClient chat, TryCounter tries, string sourceName) : IReasoner
{
    /// <summary>The token scope the framework's sample names for a Foundry resource.</summary>
    public const string FoundryScope = "https://ai.azure.com/.default";

    /// <summary>The scope a Cognitive Services resource has always taken, for when the first is refused.</summary>
    public const string CognitiveScope = "https://cognitiveservices.azure.com/.default";

    /// <summary>The agent over one deployment, signed in with a token credential.</summary>
    /// <param name="endpoint">The resource's OpenAI endpoint with /openai/v1/.</param>
    /// <param name="deployment">The deployment's name.</param>
    /// <param name="credential">The identity's credential; the managed identity's on App Service.</param>
    /// <param name="scope">The token's scope.</param>
    /// <param name="sourceName">The OpenTelemetry source.</param>
    /// <param name="transport">The transport, or null for the network; a test hands in its own.</param>
    public static AgentReasoner Create(Uri endpoint, string deployment, TokenCredential credential, string scope, string sourceName, PipelineTransport? transport = null)
    {
        var tries = new TryCounter();
        return new AgentReasoner(Chat(endpoint, deployment, credential, scope, tries, transport), tries, sourceName);
    }

    /// <summary>The deployment's chat client, signed in with a bearer token: what the agent and the smoke both call.</summary>
    /// <param name="endpoint">The resource's OpenAI endpoint with /openai/v1/.</param>
    /// <param name="deployment">The deployment's name.</param>
    /// <param name="credential">The identity's credential.</param>
    /// <param name="scope">The token's scope.</param>
    /// <param name="tries">Counts every try the pipeline sends.</param>
    /// <param name="transport">The transport, or null for the network.</param>
    public static ChatClient Chat(Uri endpoint, string deployment, TokenCredential credential, string scope, TryCounter tries, PipelineTransport? transport = null)
    {
        var options = new OpenAIClientOptions { Endpoint = endpoint };
        if (transport is not null)
        {
            options.Transport = transport;
        }
        options.AddPolicy(tries, PipelinePosition.PerTry);
        // The constructor that takes a token policy is marked for evaluation in OpenAI 2.14.0; it is the one the
        // framework's sample calls, and the only way in to a resource whose keys are off.
#pragma warning disable OPENAI001
        return new OpenAIClient(new BearerTokenPolicy(credential, scope), options).GetChatClient(deployment);
#pragma warning restore OPENAI001
    }

    /// <inheritdoc />
    public async Task<ReasonerAnswer> ReasonAsync(ReasonerAsk ask, ForemanToolbox tools, CancellationToken cancellation)
    {
        using var cap = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        cap.CancelAfter(TimeSpan.FromSeconds(ForemanCaps.Seconds));
        var turns = new TurnCounter();
        AIAgent agent = chat.AsAIAgent(
                new ChatClientAgentOptions
                {
                    Name = ForemanInstructions.Name,
                    ChatOptions = new ChatOptions
                    {
                        Instructions = ask.Instructions,
                        Tools = ForemanFunctions.For(tools),
                        MaxOutputTokens = ForemanCaps.OutputTokens,
                        Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Low },
                        ResponseFormat = Microsoft.Extensions.AI.ChatResponseFormat.Json,
                    },
                },
                clientFactory: inner => inner.AsBuilder()
                    .UseFunctionInvocation(configure: invoking => invoking.MaximumIterationsPerRequest = ForemanCaps.Turns)
                    .UseOpenTelemetry(sourceName: sourceName)
                    .Use(next => turns.Wrap(next))
                    .Build())
            .AsBuilder()
            .UseOpenTelemetry(sourceName: sourceName)
            .Build();

        using var source = new ActivitySource(sourceName);
        using var night = source.StartActivity($"foreman night {ask.Night}");
        int before = tries.Count;
        var response = await agent.RunAsync(ask.Prompt, cancellationToken: cap.Token);
        var usage = response.Usage;
        long cached = usage?.CachedInputTokenCount ?? 0;
        return new ReasonerAnswer(
            response.Text,
            usage?.InputTokenCount ?? 0,
            cached,
            usage?.OutputTokenCount ?? 0,
            turns.Count,
            Math.Max(0, tries.Count - before - turns.Count),
            night?.TraceId.ToHexString() ?? Activity.Current?.TraceId.ToHexString());
    }
}

/// <summary>Counts the tries the client's pipeline sends, a retried request counting each try.</summary>
public sealed class TryCounter : PipelinePolicy
{
    private int _count;

    /// <summary>Tries sent so far.</summary>
    public int Count => Volatile.Read(ref _count);

    /// <inheritdoc />
    public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        Interlocked.Increment(ref _count);
        ProcessNext(message, pipeline, currentIndex);
    }

    /// <inheritdoc />
    public override ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
    {
        Interlocked.Increment(ref _count);
        return ProcessNextAsync(message, pipeline, currentIndex);
    }
}

/// <summary>Counts the model turns one run takes: each request the function loop sends is one.</summary>
public sealed class TurnCounter
{
    private int _count;

    /// <summary>Turns so far.</summary>
    public int Count => Volatile.Read(ref _count);

    /// <summary>Wraps a client so each response it gives counts a turn.</summary>
    /// <param name="next">The client the turn goes to.</param>
    public IChatClient Wrap(IChatClient next) => new Counting(next, this);

    private sealed class Counting(IChatClient inner, TurnCounter counter) : DelegatingChatClient(inner)
    {
        /// <inheritdoc />
        public override Task<ChatResponse> GetResponseAsync(IEnumerable<Microsoft.Extensions.AI.ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref counter._count);
            return base.GetResponseAsync(messages, options, cancellationToken);
        }

        /// <inheritdoc />
        public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<Microsoft.Extensions.AI.ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref counter._count);
            return base.GetStreamingResponseAsync(messages, options, cancellationToken);
        }
    }
}
// #endregion foreman-agent
