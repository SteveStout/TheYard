using System.Text.Json;
using TheYard.Application.Features.Blog;

namespace TheYard.Api.Features.Blog.LinkedIn;

/// <summary>
/// LinkedIn posting's connection routes (ADR: LinkedIn posting through the self-serve API): the card's public status,
/// the operator's keyed connect that pins his account, the public reconnect link and its callback, and the day-50
/// calendar file. The connect routes and the reminder answer no-store, so nothing at the edge or in a browser keeps them.
/// </summary>
public static class LinkedInEndpoints
{
    /// <summary>The pin cookie a keyed connect sets and the callback reads.</summary>
    public const string PinCookie = "__Host-li-state";

    private static readonly JsonSerializerOptions WireFormat = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    /// <summary>Maps the five connection routes.</summary>
    /// <param name="app">The built host's routes.</param>
    public static IEndpointRouteBuilder MapLinkedInConnect(this IEndpointRouteBuilder app)
    {
        // #region linkedin-endpoints
        app.MapGet("/api/linkedin/status", Status)
            .WithName("GetLinkedInStatus").WithTags("Admin")
            .WithSummary("Whether posts go to LinkedIn by its API now, the 60-day clock, and every sentence the LinkedIn posting card shows; never the token")
            .Produces<LinkedInWire.Status>(StatusCodes.Status200OK);

        app.MapGet("/api/admin/linkedin/connect", Connect)
            .WithName("ConnectLinkedIn").WithTags("Admin")
            .WithSummary("LinkedIn's authorize address for a connect that pins the account it comes back with; the operator's key only")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);

        app.MapGet("/api/linkedin/connect", Reconnect)
            .WithName("ReconnectLinkedIn").WithTags("Admin")
            .WithSummary("The one-tap reconnect: redirects to LinkedIn; only the pinned account's token is ever kept")
            .Produces(StatusCodes.Status302Found)
            .Produces(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(Module.Limit);

        app.MapGet("/api/linkedin/callback", Callback)
            .WithName("LinkedInCallback").WithTags("Admin")
            .WithSummary("Where LinkedIn sends the member back: keeps the token or nothing, then redirects to the card with the result")
            .Produces(StatusCodes.Status302Found)
            .Produces(StatusCodes.Status429TooManyRequests)
            .RequireRateLimiting(Module.Limit);

        app.MapGet("/api/linkedin/reminder.ics", Reminder)
            .WithName("GetLinkedInReminder").WithTags("Admin")
            .WithSummary("A calendar event on day 50 at 08:00 Central carrying the reconnect link")
            .Produces<string>(StatusCodes.Status200OK, "text/calendar")
            .ProducesProblem(StatusCodes.Status404NotFound);
        // #endregion linkedin-endpoints
        return app;
    }

    private static async Task<IResult> Status(ReadLinkedInStatusHandler handler, CancellationToken cancellation) =>
        Results.Json(LinkedInWire.Of(await handler.HandleAsync(new ReadLinkedInStatusQuery(), cancellation)), WireFormat);

    private static async Task<IResult> Connect(HttpContext http, AdminKey adminKey, SiteHosts hosts, StartLinkedInConnectHandler handler, CancellationToken cancellation)
    {
        NoStore(http);
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Results.Problem(detail: $"Send the operator's key in {AdminKey.HeaderName}.", statusCode: 401, title: "The key is missing or wrong");
        }
        // The name the visitor typed: behind the edge the Host header is the web app's own address, and the edge says
        // the visitor's name in its header, which SiteHosts reads only when it names a configured site.
        var start = await handler.HandleAsync(new StartLinkedInConnectCommand(true, hosts.Of(http) ?? http.Request.Host.Host), cancellation);
        if (start.Authorize is null)
        {
            return Results.Problem(detail: start.Refused, statusCode: 409, title: "LinkedIn cannot be connected now");
        }
        http.Response.Cookies.Append(PinCookie, start.Cookie!, new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = TimeSpan.FromMinutes(10),
        });
        return Results.Json(new Dictionary<string, string> { ["authorize_url"] = start.Authorize }, WireFormat);
    }

    private static async Task<IResult> Reconnect(HttpContext http, StartLinkedInConnectHandler handler, CancellationToken cancellation)
    {
        NoStore(http);
        var start = await handler.HandleAsync(new StartLinkedInConnectCommand(false, http.Request.Host.Host), cancellation);
        return Results.Redirect(start.Authorize ?? start.ReturnTo!);
    }

    private static async Task<IResult> Callback(HttpContext http, FinishLinkedInConnectHandler handler, CancellationToken cancellation)
    {
        NoStore(http);
        var query = http.Request.Query;
        string? cookie = http.Request.Cookies[PinCookie];
        if (cookie is not null)
        {
            http.Response.Cookies.Delete(PinCookie, new CookieOptions { Secure = true, Path = "/" });
        }
        string back = await handler.HandleAsync(new FinishLinkedInConnectCommand(query["code"], query["state"], query["error"], cookie), cancellation);
        return Results.Redirect(back);
    }

    private static async Task<IResult> Reminder(HttpContext http, ReadLinkedInReminderHandler handler, CancellationToken cancellation)
    {
        NoStore(http);
        return await handler.HandleAsync(new ReadLinkedInReminderQuery(), cancellation) is { } calendar
            ? Results.Text(calendar, "text/calendar; charset=utf-8")
            : Results.Problem(detail: "Nobody is connected to LinkedIn yet, so there is nothing to remind.", statusCode: 404, title: "No LinkedIn connection");
    }

    /// <summary>Nothing at the edge or in a browser may keep this answer.</summary>
    private static void NoStore(HttpContext http) => http.Response.Headers.CacheControl = "no-store";
}
