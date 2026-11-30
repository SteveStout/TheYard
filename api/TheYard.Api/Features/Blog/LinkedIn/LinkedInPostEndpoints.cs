using System.Text.Json;
using TheYard.Application.Features.Blog;

namespace TheYard.Api.Features.Blog.LinkedIn;

/// <summary>
/// A blog post's LinkedIn parts (ADR: LinkedIn posting through the self-serve API), every route behind the operator's
/// key: save the text, save the carousel PDF, the dry run, publish with the dry run's hash, and settle an outcome nobody
/// saw. Saving and the dry run never call LinkedIn; publish is called only on the operator's "Post that" in a chat.
/// </summary>
public static class LinkedInPostEndpoints
{
    private static readonly JsonSerializerOptions WireFormat = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    /// <summary>The text parts as a chat sends them.</summary>
    /// <param name="FeedText">The feed text, before escaping.</param>
    /// <param name="FirstComment">The first comment, plain.</param>
    /// <param name="DocumentTitle">The carousel's title, 58 characters at most.</param>
    /// <param name="TagsPeople">True when the post tags a person.</param>
    public sealed record PartsBody(string? FeedText, string? FirstComment, string? DocumentTitle, bool? TagsPeople);

    /// <summary>Publish's body.</summary>
    /// <param name="BodyHash">The dry run's hash.</param>
    public sealed record PublishBody(string? BodyHash);

    /// <summary>What a chat saw on the live post.</summary>
    /// <param name="Outcome">posted, not_posted, comment_added or comment_missing.</param>
    /// <param name="Urn">The post's urn, for posted.</param>
    public sealed record SettleBody(string? Outcome, string? Urn);

    /// <summary>Maps the five post routes.</summary>
    /// <param name="app">The built host's routes.</param>
    public static IEndpointRouteBuilder MapLinkedInPosts(this IEndpointRouteBuilder app)
    {
        // #region linkedin-post-endpoints
        const string Root = "/api/admin/blog/posts/{slug}/linkedin";
        app.MapPost(Root, Save)
            .WithName("SaveLinkedInParts").WithTags("Admin")
            .WithSummary("Saves a blog post's feed text, first comment, document title and whether it tags a person; sends nothing; the operator's key only")
            .Produces(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapPost(Root + "/carousel", Carousel)
            .WithName("SaveLinkedInCarousel").WithTags("Admin")
            .WithSummary("Saves a blog post's carousel: one PDF of 20 MB at most, its page count read from the file; the operator's key only")
            .Produces(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapPost(Root + "/dryrun", DryRun)
            .WithName("DryRunLinkedIn").WithTags("Admin")
            .WithSummary("The exact post and comment a publish would send, every reason it would stop now, and the hash publish needs; sends nothing")
            .Produces(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapPost(Root + "/publish", Publish)
            .WithName("PublishLinkedIn").WithTags("Admin")
            .WithSummary("Uploads the carousel, makes the post, links the blog post and adds the first comment, each once, for the dry run's hash; the operator's key only")
            .Produces(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound).Produces(StatusCodes.Status409Conflict).ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        app.MapPost(Root + "/settle", Settle)
            .WithName("SettleLinkedIn").WithTags("Admin")
            .WithSummary("Records what a chat saw on the live post after a call whose answer never came back; the operator's key only")
            .Produces(StatusCodes.Status200OK).ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        // #endregion linkedin-post-endpoints
        return app;
    }

    private static async Task<IResult> Save(string slug, HttpContext http, AdminKey adminKey, SaveLinkedInPostHandler handler, CancellationToken cancellation)
    {
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Locked();
        }
        if (await Body<PartsBody>(http, cancellation) is not { } body)
        {
            return Results.Problem(detail: "The body is JSON: feed_text, first_comment, document_title, tags_people.", statusCode: 400, title: "The LinkedIn parts could not be read");
        }
        return Answer(await handler.HandleAsync(new SaveLinkedInPostCommand(slug, body.FeedText ?? "", body.FirstComment, body.DocumentTitle, body.TagsPeople ?? false), cancellation));
    }

    private static async Task<IResult> Carousel(string slug, HttpContext http, AdminKey adminKey, SaveLinkedInCarouselHandler handler, CancellationToken cancellation)
    {
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Locked();
        }
        using var file = new MemoryStream();
        await http.Request.Body.CopyToAsync(file, cancellation);
        return Answer(await handler.HandleAsync(new SaveLinkedInCarouselCommand(slug, file.ToArray(), http.Request.ContentType), cancellation));
    }

    private static async Task<IResult> DryRun(string slug, HttpContext http, AdminKey adminKey, DryRunLinkedInHandler handler, CancellationToken cancellation)
    {
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Locked();
        }
        var (run, refused) = await handler.HandleAsync(new DryRunLinkedInQuery(slug), cancellation);
        return run is null ? Answer(refused!) : Results.Text(LinkedInWire.DryRun(run).ToJsonString(), "application/json; charset=utf-8");
    }

    private static async Task<IResult> Publish(string slug, HttpContext http, AdminKey adminKey, PublishLinkedInHandler handler, BlogAnswers answers, CancellationToken cancellation)
    {
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Locked();
        }
        var body = await Body<PublishBody>(http, cancellation);
        var done = await handler.HandleAsync(new PublishLinkedInCommand(slug, body?.BodyHash), cancellation);
        if (done.Refused is { } refused)
        {
            return Answer(refused);
        }
        answers.Clear();
        var wire = new Dictionary<string, object?>
        {
            ["url"] = done.Url,
            ["share_urn"] = done.ShareUrn,
            ["comment"] = done.Comment,
            ["sentence"] = done.Sentence,
            ["steps"] = done.Steps.Select(s => new Dictionary<string, object> { ["step"] = s.Key, ["at"] = s.Value }).ToList(),
        };
        if (done.Refusals.Count == 0)
        {
            return Results.Json(wire, WireFormat);
        }
        wire["reason"] = done.Refusals[0];
        wire["refusals"] = LinkedInWire.Refusals(done.Refusals);
        return Results.Json(wire, WireFormat, statusCode: 409);
    }

    private static async Task<IResult> Settle(string slug, HttpContext http, AdminKey adminKey, SettleLinkedInHandler handler, BlogAnswers answers, CancellationToken cancellation)
    {
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Locked();
        }
        var body = await Body<SettleBody>(http, cancellation);
        var done = await handler.HandleAsync(new SettleLinkedInCommand(slug, body?.Outcome, body?.Urn), cancellation);
        if (done.Outcome == "kept")
        {
            answers.Clear();
        }
        return Answer(done);
    }

    /// <summary>The key's refusal, word for word the post save's.</summary>
    private static IResult Locked() =>
        Results.Problem(detail: $"Send the operator's key in {AdminKey.HeaderName}.", statusCode: 401, title: "The key is missing or wrong");

    /// <summary>A write's answer: kept, or its problem with the status that names it.</summary>
    private static IResult Answer(LinkedInWrite done) => done.Outcome switch
    {
        "kept" => Results.Json(new Dictionary<string, bool> { ["saved"] = true }, WireFormat),
        "wrong" => Results.Problem(detail: done.Detail, statusCode: 400, title: "The LinkedIn parts could not be kept"),
        "missing" => Results.Problem(detail: done.Detail, statusCode: 404, title: "No such post"),
        "unavailable" => Results.Problem(detail: done.Detail, statusCode: 503, title: "LinkedIn posting cannot keep this now"),
        _ => Results.Problem(detail: done.Detail, statusCode: 409, title: "Nothing changed"),
    };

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
