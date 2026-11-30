using System.Text.Json.Nodes;
using TheYard.Application.Features.Blog;

namespace TheYard.Api.Features.Blog.LinkedIn;

/// <summary>LinkedIn posting's answers on the wire, snake_case; never a token, a sub or a secret.</summary>
public static class LinkedInWire
{
    /// <summary>One reading of the card's table.</summary>
    /// <param name="Reading">The row's label.</param>
    /// <param name="Now">Its value now.</param>
    public sealed record Fact(string Reading, string Now);

    /// <summary>GET /api/linkedin/status.</summary>
    /// <param name="State">not_set_up, not_connected, connected, expiring or lapsed.</param>
    /// <param name="Tone">info, good, warn or bad.</param>
    /// <param name="Line">The sentence beside the pill.</param>
    /// <param name="Facts">The ten readings in order.</param>
    /// <param name="OperatorNote">The sentence under the operator's buttons.</param>
    /// <param name="Connected">True when posts go by the API now.</param>
    /// <param name="OwnerName">The pinned account's name.</param>
    /// <param name="ConnectedAt">The last connect's date.</param>
    /// <param name="ExpiresAt">The token's last day.</param>
    /// <param name="DaysLeft">Whole days left, rounded up.</param>
    /// <param name="ReconnectFrom">Day 50's date.</param>
    /// <param name="ReconnectUrl">The one-tap reconnect link.</param>
    /// <param name="IcsUrl">The day-50 calendar file.</param>
    /// <param name="ApiVersion">The LinkedIn API version, "2026-11".</param>
    public sealed record Status(
        string State, string Tone, string Line, IReadOnlyList<Fact> Facts, string OperatorNote, bool Connected, string? OwnerName,
        string? ConnectedAt, string? ExpiresAt, int? DaysLeft, string? ReconnectFrom, string ReconnectUrl, string IcsUrl, string ApiVersion);

    /// <summary>One refusal with its sentence.</summary>
    /// <param name="Reason">The code.</param>
    /// <param name="Sentence">The plain words.</param>
    public sealed record Refusal(string Reason, string Sentence);

    /// <summary>The status on the wire.</summary>
    /// <param name="status">The handler's status.</param>
    public static Status Of(LinkedInStatus status) => new(
        status.State, status.Tone, status.Line, [.. status.Facts.Select(f => new Fact(f.Key, f.Value))], status.OperatorNote, status.Connected,
        status.OwnerName, status.ConnectedAt, status.ExpiresAt, status.DaysLeft, status.ReconnectFrom, status.ReconnectUrl, status.IcsUrl, status.ApiVersion);

    /// <summary>Each refusal code with its sentence.</summary>
    /// <param name="reasons">The codes.</param>
    public static IReadOnlyList<Refusal> Refusals(IEnumerable<string> reasons) => [.. reasons.Select(r => new Refusal(r, LinkedInRefusals.Sentence(r)))];

    /// <summary>The dry run on the wire: the exact bodies, the refusals, the comment's route and the hash; it sent nothing.</summary>
    /// <param name="run">The handler's dry run.</param>
    public static JsonObject DryRun(LinkedInDryRun run) => new()
    {
        ["body"] = run.Body,
        ["commentary"] = run.Body["commentary"]?.DeepClone(),
        ["comment_text"] = run.Comment,
        ["document_title"] = run.Title,
        ["pages"] = run.Pages,
        ["refusals"] = new JsonArray([.. run.Refusals.Select(r => (JsonNode)new JsonObject { ["reason"] = r, ["sentence"] = LinkedInRefusals.Sentence(r) })]),
        ["first_comment"] = run.CommentPlan,
        ["body_hash"] = run.BodyHash,
        ["sent"] = "nothing: a dry run never calls LinkedIn",
    };
}
