namespace TheYard.Application.Features.Admin.Foreman;

// #region foreman-wire
/// <summary>What the agent wrote, as code admitted it (ADR: The Foreman gets a model).</summary>
/// <param name="Confidence">high, medium or low, code's.</param>
/// <param name="SourcesChecked">Distinct sources behind the kept sentences.</param>
/// <param name="Dropped">Sentences the check dropped.</param>
/// <param name="Lead">Rung 0's computed sentence when confidence is low, so the kept sentences read as leads; null otherwise.</param>
/// <param name="Claims">The kept sentences.</param>
public sealed record ForemanAgentView(string Confidence, int SourcesChecked, int Dropped, string? Lead, IReadOnlyList<ForemanClaimView> Claims);

/// <summary>One kept sentence on the card.</summary>
/// <param name="Id">The finding's id, which a grade names.</param>
/// <param name="Text">The sentence.</param>
/// <param name="Citations">Its sources, a chip each.</param>
public sealed record ForemanClaimView(int Id, string Text, IReadOnlyList<ForemanCite> Citations);

/// <summary>Last night's trace, read back from the workspace by the run's trace id.</summary>
/// <param name="TraceId">The run's trace id.</param>
/// <param name="Available">False while the workspace has not ingested it or did not answer.</param>
/// <param name="Note">Why it is not available, or null.</param>
/// <param name="Steps">The run's spans in order.</param>
public sealed record ForemanTrace(string TraceId, bool Available, string? Note, IReadOnlyList<ForemanTraceStep> Steps);

/// <summary>One span of a run.</summary>
/// <param name="Name">Model turn, or Tool: and the tool's name and argument.</param>
/// <param name="Ms">How long it took.</param>
/// <param name="Tokens">Its tokens, for a model turn; null for a tool.</param>
public sealed record ForemanTraceStep(string Name, long Ms, long? Tokens);

/// <summary>The three proofs, drawn only when all three have a reading.</summary>
/// <param name="Hosted">Where the model runs.</param>
/// <param name="Evaluated">How it scored.</param>
/// <param name="Monitored">What last night took and cost.</param>
public sealed record ForemanProof(ForemanHosted Hosted, ForemanEvaluated Evaluated, ForemanMonitored Monitored);

/// <summary>The Hosted tile.</summary>
/// <param name="Model">The model's name.</param>
/// <param name="Account">The Foundry resource.</param>
/// <param name="Deployment">The deployment.</param>
/// <param name="SiteRoles">The roles the site's identity holds on the resource, read from Azure.</param>
/// <param name="Tone">fine, amber or red.</param>
public sealed record ForemanHosted(string Model, string Account, string Deployment, int SiteRoles, string Tone);

/// <summary>The Evaluated tile.</summary>
/// <param name="Passed">Golden cases passed.</param>
/// <param name="Total">Golden cases.</param>
/// <param name="Floor">The newest floor.</param>
/// <param name="RunId">The workflow run that scored it.</param>
/// <param name="RunUrl">Its address.</param>
/// <param name="Date">The day it ran, yyyy-MM-dd.</param>
/// <param name="Tone">fine at or over the floor, red under it.</param>
public sealed record ForemanEvaluated(int Passed, int Total, int Floor, long RunId, string RunUrl, string Date, string Tone);

/// <summary>The Monitored tile.</summary>
/// <param name="Seconds">How long last night's run took.</param>
/// <param name="Cost">What it cost, in dollars, from its tokens and the prices read that night.</param>
/// <param name="Tokens">Its tokens in and out.</param>
/// <param name="ToolCalls">Its tool calls.</param>
/// <param name="Retries">Its model turns retried.</param>
/// <param name="Nights">Cost per night, oldest first, the last 30 at most.</param>
/// <param name="Tone">fine, amber or red.</param>
public sealed record ForemanMonitored(double Seconds, decimal Cost, long Tokens, int ToolCalls, int Retries, IReadOnlyList<decimal> Nights, string Tone);

/// <summary>What a person graded.</summary>
/// <param name="Total">Findings graded.</param>
/// <param name="Agreed">Graded agree.</param>
/// <param name="Wrong">Graded wrong.</param>
/// <param name="NotIncident">Graded not an incident.</param>
/// <param name="Golden">Cases in the golden set.</param>
public sealed record ForemanGraded(int Total, int Agreed, int Wrong, int NotIncident, int Golden);
// #endregion foreman-wire
