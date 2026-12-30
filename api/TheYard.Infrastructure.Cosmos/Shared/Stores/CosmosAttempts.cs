// Where a slow point operation's time went, read off the SDK's diagnostics: the attempts it sent, the ones answered 429,
// how long each took and whether one waited for a connection to open. The diagnostics are the SDK's whole account of the
// call, addresses, activity ids, session tokens and the document's id among it, and the store log is a public page, so
// this keeps four numbers and a flag and nothing else (ADR-102, the addendum on one sample of a hundred).
using System.Globalization;
using System.Text.Json;
using Microsoft.Azure.Cosmos;
using TheYard.Application.Shared.Stores;

namespace TheYard.Infrastructure.Cosmos.Shared.Stores;

/// <summary>Reads a short, public account of a slow point operation's attempts off the SDK's diagnostics.</summary>
public static class CosmosAttempts
{
    /// <summary>
    /// A point operation slower than this many milliseconds is explained. A typical point read takes about 40 ms across
    /// the two regions and the latency line is 250, so this catches the calls that move the line, and few others; writing
    /// the SDK's text out costs more than the call it describes, so a fast one is never read.
    /// </summary>
    public const int SlowMs = 150;

    /// <summary>The account of a point operation slower than <see cref="SlowMs"/>; null for any other, or when the diagnostics say nothing this reads.</summary>
    /// <param name="kind">The operation's kind, one of <see cref="StoreOperationKind"/>.</param>
    /// <param name="elapsed">How long the operation took, end to end.</param>
    /// <param name="diagnostics">The SDK's diagnostics for it, from the response or the exception.</param>
    public static StoreAttempts? For(string kind, TimeSpan elapsed, CosmosDiagnostics? diagnostics) =>
        diagnostics is not null && elapsed.TotalMilliseconds > SlowMs
            && kind is StoreOperationKind.PointRead or StoreOperationKind.PointWrite or StoreOperationKind.PointDelete
            ? Read(diagnostics.ToString())
            : null;

    /// <summary>
    /// The attempts in the SDK's diagnostics text: each direct-mode store response and each gateway call for a
    /// document, in the order they were written; null when the text is not JSON or holds neither.
    /// </summary>
    /// <param name="json">The diagnostics as the SDK writes them.</param>
    public static StoreAttempts? Read(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var found = new List<(double Ms, bool Throttled, bool Opened)>();
            Walk(document.RootElement, found);
            return found.Count == 0
                ? null
                : new StoreAttempts(
                    found.Count,
                    found.Count(attempt => attempt.Throttled),
                    [.. found.Select(attempt => (long)Math.Round(attempt.Ms, MidpointRounding.AwayFromZero))],
                    found.Any(attempt => attempt.Opened));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Every attempt under an element, depth first, so the trace's own order is the order they were sent.</summary>
    private static void Walk(JsonElement element, List<(double Ms, bool Throttled, bool Opened)> found)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                Walk(item, found);
            }

            return;
        }

        if (element.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (var property in element.EnumerateObject())
        {
            bool attempts = property.Name is "StoreResponseStatistics" or "HttpResponseStats";
            if (attempts && property.Value.ValueKind == JsonValueKind.Array)
            {
                found.AddRange(property.Value.EnumerateArray().Where(IsDocument).Select(Attempt));
            }
            else
            {
                Walk(property.Value, found);
            }
        }
    }

    /// <summary>Whether an attempt went for a document, rather than for the partition map or an address beside it.</summary>
    private static bool IsDocument(JsonElement attempt) =>
        attempt.ValueKind == JsonValueKind.Object
        && (!attempt.TryGetProperty("ResourceType", out var type) || type.ValueKind != JsonValueKind.String || type.GetString() == "Document");

    /// <summary>One attempt: its milliseconds, whether it was answered 429, and whether it waited for a connection to open.</summary>
    private static (double Ms, bool Throttled, bool Opened) Attempt(JsonElement attempt)
    {
        double ms = attempt.TryGetProperty("DurationInMs", out var duration) && duration.TryGetDouble(out double d) ? d
            : Instant(attempt, "StartTimeUTC") is { } start && Instant(attempt, "EndTimeUTC") is { } end ? (end - start).TotalMilliseconds
            : 0;
        var status = attempt.TryGetProperty("StoreResult", out var result) && result.ValueKind == JsonValueKind.Object && result.TryGetProperty("StatusCode", out var inner) ? inner
            : attempt.TryGetProperty("StatusCode", out var outer) ? outer
            : default;
        bool throttled = status.ValueKind switch
        {
            JsonValueKind.Number => status.TryGetInt32(out int code) && code == 429,
            JsonValueKind.String => status.GetString() is "TooManyRequests" or "429",
            _ => false,
        };
        return (ms, throttled, Opened(attempt));
    }

    /// <summary>Whether anything under an attempt says it waited for a connection to be made, as the direct transport writes it.</summary>
    private static bool Opened(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Object => element.EnumerateObject().Any(property =>
            property.Name == "waitforConnectionInit"
                ? property.Value.ValueKind == JsonValueKind.True || string.Equals(property.Value.ToString(), "True", StringComparison.OrdinalIgnoreCase)
                : Opened(property.Value)),
        JsonValueKind.Array => element.EnumerateArray().Any(Opened),
        // Some versions write the transport's timeline as JSON text inside a string.
        JsonValueKind.String => element.GetString() is { } text && text.Contains("\"waitforConnectionInit\":\"True\"", StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    /// <summary>A timestamp of an attempt, or null when it has none.</summary>
    private static DateTimeOffset? Instant(JsonElement attempt, string name) =>
        attempt.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(value.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at) ? at : null;
}
