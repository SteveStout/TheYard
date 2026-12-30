// The two numbers the store log needs from any response, its charge and its status, and the SDK's diagnostics a slow
// one is explained from. Its own file because the store's wrapper reads every response through it, whatever the SDK's type.
using Microsoft.Azure.Cosmos;

namespace TheYard.Infrastructure.Cosmos.Shared.Stores;

/// <summary>What one response cost, in request units and as a status code, read off whichever response type the SDK answered with.</summary>
/// <param name="Charge">What the response cost, in request units.</param>
/// <param name="Status">The HTTP status code of the response.</param>
/// <param name="Diagnostics">The SDK's diagnostics for the response, read only when the operation was slow (CosmosAttempts).</param>
public readonly record struct Cost(double Charge, int Status, CosmosDiagnostics? Diagnostics = null);
