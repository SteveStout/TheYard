using System.Text.Json;
using System.Text.RegularExpressions;
using Azure.Identity;
using Microsoft.Agents.AI;
using OpenAI.Chat;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure.Features.Admin.Foreman;

// The Foreman's model, measured from a runner (ADR: The Foreman gets a model). The smoke is one model call that must
// answer one word: it proves the sign-in, the role, the endpoint and the deployment's name before anything depends on
// them. It runs as the signed-in Azure CLI principal, the deploy identity in foreman-eval.yml; there is no key.
//
//   dotnet run --project api/TheYard.Experiment -- foreman-smoke
//   dotnet run --project api/TheYard.Experiment -- foreman-eval
//
// The eval runs every golden case under tests/foreman/golden against the deployment, one case at a time, up to three
// runs a case and passed on two, graded by code, and writes data/foreman-score.json with the table in the job summary.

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

    /// <summary>Every golden case against the deployment; writes data/foreman-score.json and the job summary's table.</summary>
    /// <param name="repoRoot">The repository's root.</param>
    internal static async Task<int> EvalAsync(string repoRoot)
    {
        var reasoner = AgentReasoner.Create(Endpoint, Deployment, new AzureCliCredential(), AgentReasoner.FoundryScope, "TheYard.Foreman.Eval");
        var cases = new List<CaseScore>();
        foreach (string file in ForemanEval.Cases(repoRoot))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            var score = await ForemanEval.ScoreAsync(name, GoldenCase.Read(file), (golden, cancellation) => ForemanEval.RunOnceAsync(golden, reasoner, cancellation), CancellationToken.None);
            Console.WriteLine($"{name}: {(score.Passed ? "passed" : "failed")} ({string.Join(" ", score.Runs.Select(run => run ? "pass" : "fail"))}) {string.Join("; ", score.Why)}");
            cases.Add(score);
        }
        string bicep = await File.ReadAllTextAsync(Path.Combine(repoRoot, "infra", "foundry.bicep"));
        string model = $"{Regex.Match(bicep, @"name: '(gpt[^']+)'").Groups[1].Value} {Regex.Match(bicep, @"version: '([^']+)'").Groups[1].Value}";
        long runId = long.TryParse(Environment.GetEnvironmentVariable("GITHUB_RUN_ID"), out long id) ? id : 0;
        string runUrl = $"{Environment.GetEnvironmentVariable("GITHUB_SERVER_URL") ?? "https://github.com"}/{Environment.GetEnvironmentVariable("GITHUB_REPOSITORY") ?? "SteveStout/TheYard"}/actions/runs/{runId}";
        var result = new ForemanScore(cases.Count(score => score.Passed), cases.Count, cases, model, Deployment, runId, runUrl,
            DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), ForemanEval.InputsHash(repoRoot));
        string path = Path.Combine(repoRoot, "data", "foreman-score.json");
        await File.WriteAllTextAsync(path, JsonSerializer.Serialize(result, new JsonSerializerOptions(ForemanNights.Json) { WriteIndented = true }) + "\n");
        Console.WriteLine($"{result.Passed} of {result.Total} passed; wrote {path}");
        if (Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY") is { Length: > 0 } summary)
        {
            await File.AppendAllTextAsync(summary, $"## Foreman eval: {result.Passed} of {result.Total}\n\n| Case | Runs | Passed | Why |\n| --- | --- | --- | --- |\n"
                + string.Concat(cases.Select(score => $"| {score.Name} | {string.Join(" ", score.Runs.Select(run => run ? "pass" : "fail"))} | {(score.Passed ? "yes" : "no")} | {string.Join("; ", score.Why).Replace("|", "/", StringComparison.Ordinal)} |\n"))
                + $"\nInputs hash `{result.InputsHash}`, model {model}, deployment {Deployment}.\n");
        }
        return 0;
    }
}
