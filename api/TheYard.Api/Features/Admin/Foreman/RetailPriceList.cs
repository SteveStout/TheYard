// The price of a token (ADR: The Foreman gets a model): the Azure Retail Prices API's three meters for the deployment,
// filtered by their exact names. A filter on part of the name returns the priority tier, which would overstate every
// night by 1.8 times. The API answers 429 to quick repeat calls, so a night reads it once with three spaced tries.
using System.Text.Json;
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Api.Features.Admin.Foreman;

// #region foreman-prices
/// <summary>The three meters, read from the public price list.</summary>
/// <param name="clock">The clock the tries are spaced on and the read is stamped by.</param>
/// <param name="spacing">The wait between tries.</param>
public sealed class RetailPriceList(TimeProvider clock, TimeSpan spacing) : IForemanPriceList
{
    /// <summary>The three meters, input, cached input and output, on Global Standard.</summary>
    public static readonly (string In, string Cached, string Out) Meters = ("GPT 5 Mini Inpt Glbl 1M Tokens", "GPT 5 Mini cchd Inpt Glbl 1M Tokens", "GPT 5 Mini outpt Glbl 1M Tokens");

    /// <summary>The read, one filter for the three meters in the resource's region.</summary>
    public static string Address =>
        "https://prices.azure.com/api/retail/prices?$filter=" + Uri.EscapeDataString(
            $"armRegionName eq 'westus3' and (meterName eq '{Meters.In}' or meterName eq '{Meters.Cached}' or meterName eq '{Meters.Out}')");

    /// <inheritdoc />
    public async Task<ForemanPrices?> ReadAsync(CancellationToken cancellation)
    {
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                using var http = OutboundHttp.Client(TimeSpan.FromSeconds(20));
                using var response = await http.GetAsync(Address, cancellation);
                if (response.IsSuccessStatusCode && Parse(await response.Content.ReadAsStringAsync(cancellation), clock.GetUtcNow().ToUnixTimeMilliseconds()) is { } prices)
                {
                    return prices;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !cancellation.IsCancellationRequested)
            {
                // A try that does not answer is the next try's to make.
            }
            if (attempt < 3)
            {
                await Task.Delay(spacing, clock, cancellation);
            }
        }
        return null;
    }

    /// <summary>The three prices from the API's answer, or null when any meter is missing.</summary>
    /// <param name="json">The answer.</param>
    /// <param name="readMs">When it was read.</param>
    public static ForemanPrices? Parse(string json, long readMs)
    {
        using var answer = JsonDocument.Parse(json);
        if (!answer.RootElement.TryGetProperty("Items", out var items) || items.ValueKind != JsonValueKind.Array)
        {
            return null;
        }
        var prices = items.EnumerateArray()
            .Where(item => item.TryGetProperty("type", out var type) && type.GetString() == "Consumption")
            .GroupBy(item => item.GetProperty("meterName").GetString() ?? "")
            .ToDictionary(group => group.Key, group => group.First().GetProperty("retailPrice").GetDecimal());
        return prices.TryGetValue(Meters.In, out decimal input) && prices.TryGetValue(Meters.Cached, out decimal cached) && prices.TryGetValue(Meters.Out, out decimal output)
            ? new ForemanPrices(input, cached, output, readMs)
            : null;
    }
}
// #endregion foreman-prices
