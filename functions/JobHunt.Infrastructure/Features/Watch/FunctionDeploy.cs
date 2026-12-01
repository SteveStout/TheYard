using System.Net.Http.Headers;
using System.Net.Http.Json;
using JobHunt.Application.Features.Watch;

namespace JobHunt.Infrastructure.Features.Watch;

/// <summary>
/// Starts deploy-function.yml for a commit by repository_dispatch, event "deploy-function" with the commit in its payload,
/// on NIGHTLY_GITHUB_TOKEN, the token the Function already holds for its other dispatches and the one kind of call it
/// may make (the nightly card's "allowed" row). No token answers a refusal, never an exception.
/// </summary>
/// <param name="http">The client factory.</param>
/// <param name="token">NIGHTLY_GITHUB_TOKEN as the host reads it; null or empty starts nothing.</param>
/// <param name="repo">The repository, owner/name.</param>
public sealed class FunctionDeploy(IHttpClientFactory http, string? token, string repo) : IFunctionDeploy
{
    /// <summary>The event deploy-function.yml listens for.</summary>
    public const string Event = "deploy-function";

    /// <inheritdoc />
    public async Task<string> StartAsync(string sha, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token))
        {
            return $"dispatch {Event} blocked: NIGHTLY_GITHUB_TOKEN is not set";
        }
        using var client = http.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(20);
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://api.github.com/repos/{repo}/dispatches")
        {
            Content = JsonContent.Create(new { event_type = Event, client_payload = new { sha } }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("theyard-watch", "1"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        using var response = await client.SendAsync(request, ct);
        return $"dispatch {Event} {(int)response.StatusCode}";
    }
}
