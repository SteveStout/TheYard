using System.Text.Json;
using TheYard.Application.Features.Blog;

namespace TheYard.Api.Features.Blog;

/// <summary>
/// The Blog tags card's routes (ADR: Tags and synonyms are data): every tag and synonym with the card's sentences,
/// public like the rest of the Admin tab, and the operator's four writes behind the key, with the same key rule and
/// problem answers as the post save. A write works every post out again before it answers and drops the host's
/// kept answers, so the next read of the blog shows it with no release.
/// </summary>
public static class BlogTagEndpoints
{
    private static readonly JsonSerializerOptions WireFormat = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    /// <summary>Maps the card's five routes.</summary>
    /// <param name="app">The built host's routes.</param>
    public static IEndpointRouteBuilder MapBlogTags(this IEndpointRouteBuilder app)
    {
        // #region blog-tag-endpoints
        app.MapGet("/api/admin/blog/tags", Read)
            .WithName("GetBlogTags").WithTags("Admin")
            .WithSummary("Every tag and search synonym in order, each tag's posts, and the Blog tags card's sentences")
            .Produces<BlogTagWire.Report>(StatusCodes.Status200OK);

        app.MapPost("/api/admin/blog/tags", KeepTag)
            .WithName("SaveBlogTag").WithTags("Admin")
            .WithSummary("Adds a tag or replaces the one its label names, and works every post out again; the operator's key only")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapDelete("/api/admin/blog/tags/{key}", RemoveTag)
            .WithName("DeleteBlogTag").WithTags("Admin")
            .WithSummary("Removes a tag with every post's row of it, and works every post out again; the operator's key only")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapPost("/api/admin/blog/synonyms", KeepSynonym)
            .WithName("SaveBlogSynonym").WithTags("Admin")
            .WithSummary("Adds a search synonym or replaces the word's, and works every post out again; the operator's key only")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapDelete("/api/admin/blog/synonyms/{word}", RemoveSynonym)
            .WithName("DeleteBlogSynonym").WithTags("Admin")
            .WithSummary("Removes a search synonym, and works every post out again; the operator's key only")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        // #endregion blog-tag-endpoints
        return app;
    }

    /// <summary>A tag as the operator sends it.</summary>
    /// <param name="Label">What the chip shows.</param>
    /// <param name="Kind">topic or keyword.</param>
    /// <param name="Aliases">The words or two-word phrases that count as a mention.</param>
    /// <param name="Minimum">The mentions needed; null for 3.</param>
    /// <param name="CaseMatters">True when only capitals count.</param>
    /// <param name="After">The key or label of the tag it goes after; null to keep its place.</param>
    public sealed record TagWire(string? Label, string? Kind, IReadOnlyList<string>? Aliases, int? Minimum, bool? CaseMatters, string? After);

    /// <summary>A synonym as the operator sends it.</summary>
    /// <param name="Word">The word typed.</param>
    /// <param name="Terms">What it also finds.</param>
    /// <param name="StandInOnly">True when it is never matched as itself.</param>
    public sealed record SynonymWire(string? Word, IReadOnlyList<string>? Terms, bool? StandInOnly);

    private static async Task<IResult> Read(ReadBlogTagsHandler handler, CancellationToken cancellation)
    {
        var (report, unavailable) = await handler.HandleAsync(new ReadBlogTagsQuery(), cancellation);
        return Results.Json(BlogTagWire.Of(report, unavailable), WireFormat);
    }

    private static async Task<IResult> KeepTag(HttpContext http, AdminKey adminKey, KeepTagHandler handler, BlogAnswers answers, CancellationToken cancellation)
    {
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Locked();
        }
        if (await Body<TagWire>(http, cancellation) is not { } wire)
        {
            return Results.Problem(detail: "The body is one tag as JSON: label, kind, aliases, minimum, case_matters, after.", statusCode: 400, title: "The tag could not be read");
        }
        var done = await handler.HandleAsync(new KeepTagCommand(wire.Label ?? "", wire.Kind ?? "", wire.Aliases ?? [], wire.Minimum, wire.CaseMatters ?? false, wire.After), cancellation);
        return Answer(done, answers, "key", "The tag could not be kept", 400);
    }

    private static async Task<IResult> RemoveTag(string key, HttpContext http, AdminKey adminKey, RemoveTagHandler handler, BlogAnswers answers, CancellationToken cancellation) =>
        !adminKey.IsPresentedBy(http.Request) ? Locked()
            : Answer(await handler.HandleAsync(new RemoveTagCommand(key), cancellation), answers, "key", "No such tag", 404);

    private static async Task<IResult> KeepSynonym(HttpContext http, AdminKey adminKey, KeepSynonymHandler handler, BlogAnswers answers, CancellationToken cancellation)
    {
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Locked();
        }
        if (await Body<SynonymWire>(http, cancellation) is not { } wire)
        {
            return Results.Problem(detail: "The body is one synonym as JSON: word, terms, stand_in_only.", statusCode: 400, title: "The synonym could not be read");
        }
        var done = await handler.HandleAsync(new KeepSynonymCommand(wire.Word ?? "", wire.Terms ?? [], wire.StandInOnly ?? false), cancellation);
        return Answer(done, answers, "word", "The synonym could not be kept", 400);
    }

    private static async Task<IResult> RemoveSynonym(string word, HttpContext http, AdminKey adminKey, RemoveSynonymHandler handler, BlogAnswers answers, CancellationToken cancellation) =>
        !adminKey.IsPresentedBy(http.Request) ? Locked()
            : Answer(await handler.HandleAsync(new RemoveSynonymCommand(word), cancellation), answers, "word", "No such synonym", 404);

    /// <summary>The key's refusal, word for word the post save's.</summary>
    private static IResult Locked() =>
        Results.Problem(detail: $"Send the operator's key in {AdminKey.HeaderName}.", statusCode: 401, title: "The key is missing or wrong");

    /// <summary>A write's answer: what was kept and how many posts were worked out again, or its problem.</summary>
    private static IResult Answer(BlogVocabularyWrite done, BlogAnswers answers, string name, string refused, int status)
    {
        if (done.Kept is { } kept)
        {
            answers.Clear();
            return Results.Json(new Dictionary<string, object> { [name] = kept, ["derived"] = done.Derived }, WireFormat);
        }
        return done.Unavailable is { } reason
            ? Results.Problem(detail: reason, statusCode: 503, title: "The blog cannot keep tags now")
            : Results.Problem(detail: done.Wrong, statusCode: status, title: refused);
    }

    private static async Task<T?> Body<T>(HttpContext http, CancellationToken cancellation)
        where T : class
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<T>(http.Request.Body, WireFormat, cancellation);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
