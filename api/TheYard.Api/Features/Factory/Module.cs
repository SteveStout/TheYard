using TheYard.Application.Features.Factory;
using TheYard.Domain.Features.Factory;
using TheYard.Infrastructure.Cosmos.Features.Factory;

namespace TheYard.Api.Features.Factory;

/// <summary>
/// The software factory (ADR: The software factory is a page of its own): where the public lanes are kept, the keeper
/// that reads them back once at start, the gate's files, the three handlers and the three routes. A private lane never
/// reaches this slice (ADR: A lane is private until it is marked public).
/// </summary>
public sealed class Module : IModule
{
    /// <summary>Registers the log, the keeper, the two ledgers, the page check and the handlers.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The host's configuration; the slice reads none.</param>
    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        // #region factory-wiring
        // Kept in the plan container where there is a document store, in this process's memory where there is none,
        // which is what the tests run on.
        services.AddSingleton<IFactoryLog>(provider => provider.GetRequiredService<DocumentStore>().Store is { } store
            ? new CosmosFactoryLog(store)
            : new MemoryFactoryLog("kept in this process's memory, so the factory's lanes end with it; the document store is not configured here"));
        services.AddSingleton(provider => new FactoryKeeper(provider.GetRequiredService<IFactoryLog>()));
        services.AddSingleton<IFactoryReader>(provider => provider.GetRequiredService<FactoryKeeper>());
        services.AddSingleton<IFactoryLedger>(provider => new FactoryLedgerFile(Path.GetDirectoryName(provider.GetRequiredService<HostPaths>().DataPath)!));
        services.AddScoped(provider => new KeepFactoryReadingHandler(provider.GetRequiredService<FactoryKeeper>(), TimeProvider.System));
        services.AddScoped(provider => new ReadFactoryHandler(provider.GetRequiredService<IFactoryReader>(), provider.GetRequiredService<IFactoryLedger>(), TimeProvider.System));
        // The gates and every release's card, read from the same data folder (ADR: The factory page leads with the gates).
        services.AddSingleton<IGateLedger>(provider => new GateLedgerFile(Path.GetDirectoryName(provider.GetRequiredService<HostPaths>().DataPath)!));
        services.AddSingleton<IPageCheck>(provider => new PageCheckReading(provider.GetService<PageStatusRunner>()));
        services.AddScoped(provider =>
        {
            var build = provider.GetRequiredService<BuildInfo>();
            return new ReadReleasesHandler(provider.GetRequiredService<IGateLedger>(), provider.GetRequiredService<IPageCheck>(), new GateLive(build.Version, build.Commit), TimeProvider.System);
        });
        // #endregion factory-wiring
    }

    /// <summary>Maps the slice's three routes.</summary>
    /// <param name="app">The built host's routes.</param>
    public void Map(IEndpointRouteBuilder app) => app.MapFactoryEndpoints();
}
