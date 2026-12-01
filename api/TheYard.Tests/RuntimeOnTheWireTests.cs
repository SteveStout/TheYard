using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TheYard.Tests;

/// <summary>
/// The runtime is said on the wire, so a roll onto a new .NET is read off the live site rather than inferred from the
/// commit: /api/version answers <c>framework</c>, snake_case like every field, read from the process, and the
/// OpenAPI document describes it like the rest of BuildInfo (ADR: Moving to .NET 11 in four ships, G2). The deploy's
/// verify prints the same field, and the live gate of the move reads it on both names.
/// </summary>
public sealed class RuntimeOnTheWireTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task The_version_route_names_the_runtime_answering()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var response = await _client.GetAsync("/api/version", stop.Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(stop.Token));

        string? framework = body.RootElement.GetProperty("framework").GetString();
        Assert.Equal(RuntimeInformation.FrameworkDescription, framework);
        Assert.StartsWith(".NET " + Environment.Version.Major + ".", framework, StringComparison.Ordinal);
        // The two fields every reader already parses are still there, under their names.
        Assert.True(body.RootElement.TryGetProperty("version", out _));
        Assert.True(body.RootElement.TryGetProperty("commit", out _));
    }

    [Fact]
    public async Task The_document_describes_the_runtime_field()
    {
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var document = JsonDocument.Parse(await _client.GetStringAsync(ApiDocument.DocumentRoute, stop.Token));

        var properties = document.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(nameof(BuildInfo)).GetProperty("properties");
        Assert.False(string.IsNullOrWhiteSpace(properties.GetProperty("framework").GetProperty("description").GetString()));
    }
}
