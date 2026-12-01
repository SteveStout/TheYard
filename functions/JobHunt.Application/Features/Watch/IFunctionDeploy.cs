namespace JobHunt.Application.Features.Watch;

/// <summary>
/// The W19 heal's one write outside the share: starts deploy-function.yml for a commit on main, through the token the
/// Function already holds for repository_dispatch. It changes no app setting; the workflow deploys only a commit on main.
/// </summary>
public interface IFunctionDeploy
{
    /// <summary>Starts the deploy of a commit and answers GitHub's word, "dispatch deploy-function 204" when it was taken.</summary>
    /// <param name="sha">Main's functions commit.</param>
    /// <param name="ct">Stops the call.</param>
    Task<string> StartAsync(string sha, CancellationToken ct);
}
