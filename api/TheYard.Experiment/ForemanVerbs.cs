using Azure.Identity;
using Microsoft.Agents.AI;
using OpenAI.Chat;
using TheYard.Infrastructure.Features.Admin.Foreman;

// The Foreman's model, measured from a runner (ADR: The Foreman gets a model). The smoke is one model call that must
// answer one word: it proves the sign-in, the role, the endpoint and the deployment's name before anything depends on
// them. It runs as the signed-in Azure CLI principal, the deploy identity in foreman-eval.yml; there is no key.
//
//   dotnet run --project api/TheYard.Experiment -- foreman-smoke

/// <summary>The Foreman's verbs.</summary>
internal static class ForemanVerbs
{
    /// <summary>The resource's OpenAI endpoint, unless Foreman__Endpoint names another.</summary>
    internal static Uri Endpoint => new(Environment.GetEnvironmentVariable("Foreman__Endpoint") ?? "https://foundry-theyard-ss.openai.azure.com/openai/v1/");

    /// <summary>The deployment, unless Foreman__Deployment names another.</summary>
    internal static string Deployment => Environment.GetEnvironmentVariable("Foreman__Deployment") ?? "foreman-mini";

    /// <summary>One call that must answer one word, tried with the framework's scope and then the older one.</summary>
    internal static async Task<int> SmokeAsync()
    {
        var credential = new AzureCliCredential();
        foreach (string scope in new[] { AgentReasoner.FoundryScope, AgentReasoner.CognitiveScope })
        {
            try
            {
                AIAgent agent = AgentReasoner.Chat(Endpoint, Deployment, credential, scope, new TryCounter())
                    .AsAIAgent(instructions: "Answer with exactly one word and nothing else.", name: "ForemanSmoke");
                var started = System.Diagnostics.Stopwatch.StartNew();
                var answer = await agent.RunAsync("Is the model reachable? Answer ready.");
                string text = answer.Text.Trim().TrimEnd('.');
                bool oneWord = text.Length > 0 && !text.Contains(' ', StringComparison.Ordinal);
                Console.WriteLine($"scope {scope}: answered \"{text}\" in {started.ElapsedMilliseconds} ms, {answer.Usage?.InputTokenCount ?? 0} tokens in, {answer.Usage?.OutputTokenCount ?? 0} out, deployment {Deployment}");
                if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
                {
                    await File.AppendAllTextAsync(summary, $"Foreman smoke: scope `{scope}`, deployment `{Deployment}`, answered `{text}` in {started.ElapsedMilliseconds} ms.\n");
                }
                return oneWord ? 0 : 1;
            }
            catch (System.ClientModel.ClientResultException ex) when (ex.Status is 401 or 403)
            {
                Console.WriteLine($"scope {scope}: refused with {ex.Status}");
            }
        }
        return 1;
    }
}
