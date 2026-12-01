using Microsoft.AspNetCore.Http.HttpResults;
using TheYard.Application.Features.Admin.Cloud;
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure.Features.Admin.Foreman;

namespace TheYard.Api.Features.Admin.Foreman;

/// <summary>
/// The Foreman (ADR: The Foreman, a place to start) (ADR: The Foreman gets a model): one page that observes and explains,
/// read from the Admin tab's own cards, with a nightly agent that writes the likely cause and code that checks every
/// sentence of it. It suggests and never acts.
/// </summary>
public sealed class Module : IModule
{
    /// <summary>Registers the page, the night and, where the mode says, the model.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The host's configuration.</param>
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // #region foreman-wiring
        var identity = HostIdentity.From(configuration);
        string mode = ForemanMode.Of(configuration["Foreman:Mode"], identity.OnAppService, StoreChoice.DefaultKey(configuration) == StoreKeys.Relational);
        services.AddSingleton<IForemanStore>(provider => new EfForemanStore(() => provider.GetRequiredService<RelationalContexts>().Quiet));
        if (mode == ForemanMode.Recorded)
        {
            // The browser suite's servers and a local check: one golden night, no network, run at once.
            services.AddSingleton(provider => new RecordedNight(GoldenCase.Read(ForemanMode.RecordedPath(provider.GetRequiredService<HostPaths>().RepoRoot)),
                provider.GetRequiredService<BuildInfo>().Version, TimeProvider.System, configuration["Foreman:Account"] ?? "", configuration["Foreman:Deployment"] ?? ""));
            services.AddScoped<IForemanReadings>(provider => provider.GetRequiredService<RecordedNight>());
            services.AddSingleton<IForemanSources>(provider => provider.GetRequiredService<RecordedNight>());
            services.AddSingleton<IForemanTraces>(provider => provider.GetRequiredService<RecordedNight>());
            services.AddSingleton<IForemanPriceList>(provider => provider.GetRequiredService<RecordedNight>());
            services.AddSingleton<IForemanHosted>(provider => provider.GetRequiredService<RecordedNight>());
            services.AddSingleton<IReasoner>(provider => GoldenCase.Read(ForemanMode.RecordedPath(provider.GetRequiredService<HostPaths>().RepoRoot)).Reasoner());
        }
        else
        {
            services.AddScoped<IForemanReadings>(provider => new ForemanReadings(
                provider.GetRequiredService<ICloudCards>(), provider.GetRequiredService<IIncidentsReader>(), provider.GetRequiredService<BuildInfo>(), provider.GetRequiredService<HostStart>(), TimeProvider.System));
            services.AddScoped<IForemanSources>(provider => new ForemanSources(
                provider.GetRequiredService<ICloudCards>(), provider.GetRequiredService<IIncidentsReader>(), provider.GetRequiredService<ICodeRegions>(), provider.GetRequiredService<HostPaths>().RepoRoot));
            string clientId = AzureIds.ClientId(configuration);
            services.AddSingleton<IForemanTraces>(provider => new WorkspaceTraces(provider.GetRequiredService<ITraceSpans>()));
            // The Hosted tile reads the resource with the site's identity, which holds Reader on its resource group.
            string account = $"/subscriptions/{AzureIds.SubscriptionId(configuration)}/resourceGroups/{configuration["Azure:Resources:Group"]}/providers/Microsoft.CognitiveServices/accounts/{configuration["Foreman:Account"]}";
            services.AddSingleton<IForemanHosted>(provider => new FoundryHosted(provider.GetRequiredService<IAzureReads>(), account, configuration["Foreman:Deployment"] ?? "",
                configuration["Foreman:SitePrincipalId"] ?? "", TimeProvider.System));
            if (mode == ForemanMode.Off)
            {
                services.AddSingleton<OffNight>();
                services.AddSingleton<IForemanPriceList>(provider => provider.GetRequiredService<OffNight>());
                services.AddSingleton<IReasoner>(provider => provider.GetRequiredService<OffNight>());
            }
            else
            {
                services.AddSingleton<IForemanPriceList>(_ => new RetailPriceList(TimeProvider.System, TimeSpan.FromSeconds(30)));
                // The site's own identity, by its client id, the way the document store signs in; local sign-in is off on the resource.
                services.AddSingleton<IReasoner>(_ => AgentReasoner.Create(new Uri(configuration["Foreman:Endpoint"] ?? throw new InvalidOperationException("Foreman:Endpoint is not configured.")),
                    configuration["Foreman:Deployment"] ?? throw new InvalidOperationException("Foreman:Deployment is not configured."),
                    CosmosConnection.CredentialFor(CosmosConnection.ManagedIdentity, clientId), AgentReasoner.FoundryScope, TelemetrySampling.ForemanSource));
            }
        }
        services.AddSingleton<IForemanEvaluated>(provider => new ScoreFiles(Path.GetDirectoryName(provider.GetRequiredService<HostPaths>().DataPath)!));
        services.AddSingleton<IForemanGrades>(provider => new EfForemanGrades(() => provider.GetRequiredService<RelationalContexts>().Quiet));
        services.AddScoped(provider => new ForemanNightPages(provider.GetRequiredService<IForemanStore>(), provider.GetRequiredService<IForemanTraces>(),
            new ForemanPageReads(provider.GetRequiredService<IForemanHosted>(), provider.GetRequiredService<IForemanEvaluated>(), provider.GetRequiredService<IForemanGrades>()), TimeProvider.System));
        services.AddScoped(provider => new GradeForemanFindingHandler(provider.GetRequiredService<IForemanGrades>(), TimeProvider.System));
        services.AddScoped(provider => new ReadForemanHandler(provider.GetRequiredService<IForemanReadings>(), provider.GetRequiredService<ForemanNightPages>()));
        services.AddScoped(provider => new RunForemanNightHandler(
            new ForemanNightParts(provider.GetRequiredService<IForemanReadings>(), provider.GetRequiredService<IForemanSources>(), provider.GetRequiredService<IReasoner>(), provider.GetRequiredService<IForemanPriceList>()),
            provider.GetRequiredService<IForemanStore>(), TimeProvider.System));
        if (mode != ForemanMode.Off)
        {
            services.AddSingleton(provider => new ForemanNightly(RunsIn(provider.GetRequiredService<IServiceScopeFactory>()), TimeProvider.System,
                mode == ForemanMode.Recorded ? TimeSpan.Zero : ForemanNightly.LiveWait, provider.GetRequiredService<ILogger<ForemanNightly>>()));
            services.AddHostedService(provider => provider.GetRequiredService<ForemanNightly>());
        }
        // #endregion foreman-wiring
    }

    /// <summary>A night, run in a scope of its own, so each tick reads through fresh readers.</summary>
    /// <param name="scopes">The host's scopes.</param>
    public static Func<CancellationToken, Task<ForemanRunResult>> RunsIn(IServiceScopeFactory scopes) => async cancellation =>
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<RunForemanNightHandler>().HandleAsync(new RunForemanNightCommand(false), cancellation);
    };

    /// <summary>Maps the page, its markdown and the operator's run.</summary>
    /// <param name="app">The built host's routes.</param>
    public void Map(IEndpointRouteBuilder app)
    {
        // #region foreman-endpoint
        // Public like the cards it reads: the page holds nothing the Admin tab does not already show.
        app.MapGet("/api/admin/foreman", Page)
            .WithName("GetForeman")
            .WithTags("Admin")
            .WithSummary("The Foreman's page: the newest night's, with the agent's checked sentences and its trace, or rung 0's computed now");
        app.MapGet("/api/admin/foreman.md", Markdown)
            .WithName("GetForemanMarkdown")
            .WithTags("Admin")
            .WithSummary("The Foreman's page as markdown");
        // The operator's run: tonight's night again, inside its three attempts, behind the operator's key.
        app.MapPost("/api/admin/foreman/run", Run)
            .WithName("RunForeman")
            .WithTags("Admin")
            .WithSummary("Runs tonight's night again, inside its three attempts; the operator's key only");
        // A person's grade of one sentence, and the graded findings the grades script turns into golden cases; the operator's key only.
        app.MapPost("/api/admin/foreman/findings/{id:int}/grade", Grade)
            .WithName("GradeForemanFinding")
            .WithTags("Admin")
            .WithSummary("Grades one of the agent's kept sentences: agree, wrong with the real cause, or not an incident; the operator's key only");
        app.MapGet("/api/admin/foreman/grades", Grades)
            .WithName("GetForemanGrades")
            .WithTags("Admin")
            .WithSummary("Every graded finding by its newest grade, with its night's page, for scripts/foreman_grades.py; the operator's key only");
        // #endregion foreman-endpoint
    }

    /// <summary>A grade as the card sends it.</summary>
    /// <param name="Verdict">agree, wrong or not_incident.</param>
    /// <param name="RealCause">The real cause, for wrong.</param>
    public sealed record GradeWire(string? Verdict, string? RealCause);

    private static async Task<IResult> Grade(int id, HttpContext http, AdminKey adminKey, GradeForemanFindingHandler handler, CancellationToken cancellation)
    {
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Results.Problem(detail: $"Send the operator's key in {AdminKey.HeaderName}.", statusCode: 401, title: "The key is missing or wrong");
        }
        GradeWire? wire;
        try
        {
            wire = await http.Request.ReadFromJsonAsync<GradeWire>(ForemanNights.Json, cancellation);
        }
        catch (System.Text.Json.JsonException)
        {
            wire = null;
        }
        var result = await handler.HandleAsync(new GradeForemanFindingCommand(id, wire?.Verdict, wire?.RealCause), cancellation);
        return result.Problem switch
        {
            null => TypedResults.Ok(result),
            "finding" => Results.Problem(detail: $"No kept sentence has the id {id}.", statusCode: 404, title: "No such finding"),
            "cause" => Results.Problem(detail: "A wrong grade carries the real cause, at most 400 characters.", statusCode: 400, title: "The real cause is missing or too long"),
            _ => Results.Problem(detail: "The verdict is agree, wrong or not_incident.", statusCode: 400, title: "The verdict could not be read"),
        };
    }

    private static async Task<IResult> Grades(HttpContext http, AdminKey adminKey, IForemanGrades grades, CancellationToken cancellation) =>
        adminKey.IsPresentedBy(http.Request)
            ? TypedResults.Ok(await grades.GradedAsync(cancellation))
            : Results.Problem(detail: $"Send the operator's key in {AdminKey.HeaderName}.", statusCode: 401, title: "The key is missing or wrong");

    private static async Task<Ok<ForemanPage>> Page(ReadForemanHandler handler, CancellationToken cancellation) =>
        TypedResults.Ok(await handler.HandleAsync(new ReadForemanQuery(), cancellation));

    private static async Task<ContentHttpResult> Markdown(ReadForemanHandler handler, CancellationToken cancellation) =>
        TypedResults.Text((await handler.HandleAsync(new ReadForemanQuery(), cancellation)).Markdown, "text/markdown");

    private static async Task<IResult> Run(HttpContext http, AdminKey adminKey, RunForemanNightHandler handler, CancellationToken cancellation)
    {
        if (!adminKey.IsPresentedBy(http.Request))
        {
            return Results.Problem(detail: $"Send the operator's key in {AdminKey.HeaderName}.", statusCode: 401, title: "The key is missing or wrong");
        }
        return TypedResults.Ok(await handler.HandleAsync(new RunForemanNightCommand(true), cancellation));
    }
}

/// <summary>Which Foreman this process runs: off, live (the model, on App Service only) or recorded (one golden night).</summary>
public static class ForemanMode
{
    /// <summary>No night runs; the page is rung 0's computed on the request, or the newest kept night.</summary>
    public const string Off = "off";

    /// <summary>The model, nightly, in the process on App Service whose default store is SQL.</summary>
    public const string Live = "live";

    /// <summary>One golden night with no network: the browser suite's servers and a local check.</summary>
    public const string Recorded = "recorded";

    /// <summary>The mode this process runs: live only on App Service with SQL as its default store; recorded never on App Service.</summary>
    /// <param name="configured">Foreman:Mode.</param>
    /// <param name="onAppService">Whether the process runs on App Service.</param>
    /// <param name="sqlDefault">Whether its default store is the relational one.</param>
    public static string Of(string? configured, bool onAppService, bool sqlDefault) => configured switch
    {
        Recorded when onAppService => throw new InvalidOperationException("Foreman:Mode recorded is for the browser suite and a local check, never App Service."),
        Recorded => Recorded,
        Live when onAppService && sqlDefault => Live,
        _ => Off,
    };

    /// <summary>The golden night recorded mode reads.</summary>
    /// <param name="repoRoot">The repository's root.</param>
    public static string RecordedPath(string repoRoot) => Path.Combine(repoRoot, "tests", "foreman", "golden", "night-recorded.json");
}
