using System.Text.Json;
using JobHunt.Domain.Features.Watch;

namespace JobHunt.Application.Features.Watch;

/// <summary>
/// W17's public media address: one GET of Jellyfin's public System/Info by the box's public name, from the Function, so
/// the watch sees the address the way a television outside the house does. The route is public JSON and the GET carries
/// no key; <see cref="WatchJudge.MediaAddress"/> judges what it answered.
/// </summary>
public static class MediaAddressWatch
{
    /// <summary>The public media address's unauthenticated server information.</summary>
    public const string Info = "https://media.stevenstout.biz/System/Info/Public";

    /// <summary>Reads the address once and judges it; an address that did not answer within the web port's time fails.</summary>
    /// <param name="web">The watch's public reads.</param>
    /// <param name="ct">Stops the read.</param>
    public static async Task<WatchResult> ReadAsync(IWatchWeb web, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(web);
        using JsonDocument? info = await web.GetAsync(Info, ct);
        return info is null || info.RootElement.ValueKind != JsonValueKind.Object
            ? WatchJudge.MediaAddress(null, null)
            : WatchJudge.MediaAddress(Text(info.RootElement, "ProductName") ?? string.Empty, Text(info.RootElement, "Version"));
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
