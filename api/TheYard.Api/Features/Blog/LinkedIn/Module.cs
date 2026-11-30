using System.Security.Cryptography;
using System.Threading.RateLimiting;
using TheYard.Application.Features.Blog;
using TheYard.Infrastructure.Features.Blog;

namespace TheYard.Api.Features.Blog.LinkedIn;

/// <summary>
/// LinkedIn posting (ADR: LinkedIn posting through the self-serve API): the blog's LinkedIn parts, a slice inside the
/// blog's because it reads and writes blog posts. The connection, the connects in flight and each post's parts live in
/// the relational store beside the posts, whichever site a request arrived on; LinkedIn is one HTTP adapter. The app's
/// two values are LinkedIn:ClientId and LinkedIn:ClientSecret, filled at roll time; unset, every route says not set up.
/// </summary>
public sealed class Module : IModule
{
    /// <summary>The limiter policy on the two public connect routes.</summary>
    public const string Limit = "linkedin-connect";

    /// <summary>Registers the store, LinkedIn, the handlers and the limiter.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The host's configuration: the app's two values, the site's address, the signing key.</param>
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // #region linkedin-wiring
        string? id = configuration["LinkedIn:ClientId"], secret = configuration["LinkedIn:ClientSecret"];
        var app = new LinkedInApp(id, secret, CanonicalSite.From(configuration).Origin);
        // The token's seal is keyed from the session signing key, so the token needs no secret of its own; a process
        // with no configured key invents one, and so does this, and a token sealed by it ends with the process.
        string signing = TokenIssuer.ConfiguredKey(configuration["Auth:SigningKey"]) ?? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        services.AddSingleton<LinkedInStatusCache>();
        services.AddSingleton(provider => new LinkedInTools(app, new LinkedInTokenSeal(signing), TimeProvider.System,
            provider.GetRequiredService<LinkedInStatusCache>(), Task.Delay));
        services.AddSingleton<ILinkedInStore>(provider =>
        {
            var held = provider.GetRequiredService<RelationalContexts>();
            return new EfLinkedInStore(() => held.Contexts);
        });
        services.AddSingleton<ILinkedInReader>(provider => provider.GetRequiredService<ILinkedInStore>());
        services.AddSingleton<ILinkedInClient>(new HttpLinkedInClient(id ?? "", secret ?? ""));
        services.AddScoped(provider => new ReadLinkedInStatusHandler(provider.GetRequiredService<ILinkedInReader>(), provider.GetRequiredService<LinkedInTools>()));
        services.AddScoped(provider => new ReadLinkedInReminderHandler(provider.GetRequiredService<ILinkedInReader>(), provider.GetRequiredService<LinkedInTools>()));
        services.AddScoped(provider => new StartLinkedInConnectHandler(provider.GetRequiredService<ILinkedInStore>(), provider.GetRequiredService<LinkedInTools>()));
        services.AddScoped(provider => new FinishLinkedInConnectHandler(provider.GetRequiredService<ILinkedInStore>(), provider.GetRequiredService<ILinkedInClient>(), provider.GetRequiredService<LinkedInTools>()));
        services.AddScoped(provider => new SaveLinkedInPostHandler(provider.GetRequiredService<ILinkedInStore>(), provider.GetRequiredService<IBlogStore>(), provider.GetRequiredService<LinkedInTools>()));
        services.AddScoped(provider => new SaveLinkedInCarouselHandler(provider.GetRequiredService<ILinkedInStore>(), provider.GetRequiredService<IBlogStore>(), provider.GetRequiredService<IBlogImageWriter>(), provider.GetRequiredService<LinkedInTools>()));
        services.AddScoped(provider => new DryRunLinkedInHandler(provider.GetRequiredService<ILinkedInReader>(), provider.GetRequiredService<IBlogStore>(), provider.GetRequiredService<IBlogImageReader>(), provider.GetRequiredService<LinkedInTools>()));
        services.AddScoped(provider => new PublishLinkedInHandler(provider.GetRequiredService<ILinkedInStore>(), provider.GetRequiredService<IBlogStore>(), provider.GetRequiredService<IBlogImageReader>(), provider.GetRequiredService<ILinkedInClient>(), provider.GetRequiredService<LinkedInTools>()));
        services.AddScoped(provider => new SettleLinkedInHandler(provider.GetRequiredService<ILinkedInStore>(), provider.GetRequiredService<IBlogStore>(), provider.GetRequiredService<LinkedInTools>()));
        // Ten a minute per visitor on the public connect and callback: the address is the one UseForwardedHeaders wrote,
        // the visitor's and not the edge's, because the limiter runs after routing, below the forwarded headers.
        services.AddRateLimiter(limiter =>
        {
            limiter.AddPolicy(Limit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
            limiter.OnRejected = async (rejected, cancellation) =>
            {
                rejected.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
                rejected.HttpContext.Response.Headers.CacheControl = "no-store";
                await rejected.HttpContext.Response.WriteAsync("Too many tries from this address. Wait a minute, then open the link again.", cancellation);
            };
        });
        // #endregion linkedin-wiring
    }

    /// <summary>Maps the status, the connect routes, the reminder and the post routes.</summary>
    /// <param name="app">The built host's routes.</param>
    public void Map(IEndpointRouteBuilder app) => app.MapLinkedInConnect().MapLinkedInPosts();
}
