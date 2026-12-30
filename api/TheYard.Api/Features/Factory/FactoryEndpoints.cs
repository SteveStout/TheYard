// The factory page's routes (ADR: The software factory is a page of its own): the box agent posts its public
// lanes and its private count about once a minute behind the operator's key, on a route of its own so a bad field
// cannot cost the box card its reading, the page reads its whole reading anonymously, and once a visit it reads every
// release's gate card (ADR: The factory page leads with the gates). The key is checked before
// the body is read; the wire has a place for each field the rule names and no other, so the rest is dropped unread.
using System.Text.Json;
using System.Text.Json.Serialization;
using TheYard.Application.Features.Factory;
using TheYard.Domain.Features.Factory;

namespace TheYard.Api.Features.Factory;

/// <summary>Maps and answers the factory's routes.</summary>
public static class FactoryEndpoints
{
    /// <summary>The wire, snake_case both ways, the review as a word.</summary>
    public static readonly JsonSerializerOptions WireFormat = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    /// <summary>A reading of the box as it is posted: the public lanes, at most fifty kept, how many private lanes run, and how many lanes building this site run.</summary>
    /// <param name="Lanes">The public lanes.</param>
    /// <param name="PrivateRunning">The private lanes running.</param>
    /// <param name="TheyardRunning">The lanes building this site running, public or private: a count and nothing else.</param>
    public sealed record SnapshotWire(IReadOnlyList<FactoryLanePost>? Lanes, int PrivateRunning, int? TheyardRunning = null);

    /// <summary>Maps the three routes.</summary>
    /// <param name="app">The built host's routes.</param>
    public static void MapFactoryEndpoints(this IEndpointRouteBuilder app)
    {
        // #region factory-endpoints
        app.MapPost(RequestRecorder.FactorySnapshot, SnapshotPost)
            .WithName("PostFactorySnapshot")
            .WithTags("Factory")
            .WithSummary("Keep one reading of the software factory's public lanes, behind the operator's key")
            .Produces<FactoryKept>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);
        app.MapGet(RequestRecorder.FactoryRead, Read)
            .WithName("GetFactory")
            .WithTags("Factory")
            .WithSummary("The software factory: running lanes, the four figures, the listed versions by day, and one lane by ?lane=")
            .Produces<FactoryAnswer>(StatusCodes.Status200OK);
        app.MapGet(Releases, ReadReleases)
            .WithName("GetFactoryReleases")
            .WithTags("Factory")
            .WithSummary("Every release's gate card and every stopped run, read once a visit: ?before=<version> for older cards, ?release=<version>, ?run=<id>")
            .Produces<GateReleasesView>(StatusCodes.Status200OK);
        // #endregion factory-endpoints
    }

    /// <summary>Where the page reads the gates and every release (ADR: The factory page leads with the gates).</summary>
    public const string Releases = "/api/factory/releases";

    /// <summary>Keeps one reading: 401 without the key, 400 when the body is not a reading, 200 with what was kept and dropped.</summary>
    internal static async Task<IResult> SnapshotPost(HttpContext http, AdminKey adminKey, KeepFactoryReadingHandler keep, CancellationToken cancellation)
    {
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Results.Problem(detail: $"Send the operator's key in {AdminKey.HeaderName}.", statusCode: 401, title: "The key is missing or wrong");
        }
        SnapshotWire? wire;
        try
        {
            wire = await JsonSerializer.DeserializeAsync<SnapshotWire>(http.Request.Body, WireFormat, cancellation);
        }
        catch (JsonException)
        {
            wire = null;
        }
        if (wire is null)
        {
            return Results.Problem(detail: "The body is one factory reading as JSON: lanes and private_running.", statusCode: 400, title: "The reading could not be read");
        }
        var kept = await keep.HandleAsync(new KeepFactoryReadingCommand(wire.Lanes ?? [], wire.PrivateRunning, wire.TheyardRunning), cancellation);
        return Results.Json(kept, WireFormat);
    }

    /// <summary>The page's reading over ?window=7d|30d|all (7d when missing), with ?lane= answered beside it; ?part=busy is the In progress tag's read, with no cards and no days.</summary>
    internal static async Task<IResult> Read(HttpContext http, ReadFactoryHandler read, CancellationToken cancellation)
    {
        string? window = http.Request.Query["window"].FirstOrDefault();
        string? lane = http.Request.Query["lane"].FirstOrDefault();
        bool busy = http.Request.Query["part"].FirstOrDefault() == "busy";
        var answer = await read.HandleAsync(new ReadFactoryQuery(window, string.IsNullOrWhiteSpace(lane) ? null : lane, busy), cancellation);
        http.Response.Headers.CacheControl = "no-cache";
        return Results.Json(answer, WireFormat);
    }

    /// <summary>The gates and the releases: the newest page of cards, or ?count= of them before ?before=, with ?release= and ?run= answered beside them.</summary>
    internal static async Task<IResult> ReadReleases(HttpContext http, ReadReleasesHandler read, CancellationToken cancellation)
    {
        var query = http.Request.Query;
        string? Word(string name) => query[name].FirstOrDefault() is { Length: > 0 and <= 40 } word ? word : null;
        int? count = int.TryParse(Word("count"), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int n) ? n : null;
        long? run = long.TryParse(Word("run"), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long id) ? id : null;
        var answer = await read.HandleAsync(new ReadReleasesQuery(Word("before"), count, Word("release"), run), cancellation);
        http.Response.Headers.CacheControl = "no-cache";
        return Results.Json(answer, WireFormat);
    }
}
