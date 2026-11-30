using System.Net.Http.Json;
using System.Text.Json;
using JobHunt.Application.Features.Outcomes;
using JobHunt.Domain.Features.Outcomes;

namespace JobHunt.Infrastructure.Features.Outcomes;

/// <summary>
/// The outcome tabs on Steve's Sheet over the Sheets API (the same sign-in and Sheet id the mirror uses), for exactly the
/// three names OutcomeTabs.Names lists. Any other name, Sheet1 first, is refused before a request is built, so this
/// adapter can never touch the tabs the mirror and Steve own. A new tab is added after the last one, so Sheet1 keeps its
/// place and its id.
/// </summary>
public sealed class GoogleOutcomeTabs(IHttpClientFactory http, GoogleCredentials google, string sheetId) : IOutcomeTabs
{
    private const string Api = "https://sheets.googleapis.com/v4/spreadsheets";

    /// <inheritdoc />
    public async Task EnsureAsync(string tab, CancellationToken ct)
    {
        Allowed(tab);
        using var client = await google.ClientAsync(http, ct);
        using var answer = await client.GetAsync($"{Api}/{sheetId}?fields=sheets.properties(title,index)", ct);
        answer.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(ct));
        var titles = json.RootElement.GetProperty("sheets").EnumerateArray().Select(s => s.GetProperty("properties").GetProperty("title").GetString()).ToList();
        if (titles.Contains(tab))
        {
            return;
        }
        using var add = await client.PostAsync($"{Api}/{sheetId}:batchUpdate",
            JsonContent.Create(new { requests = new[] { new { addSheet = new { properties = new { title = tab, index = titles.Count } } } } }), ct);
        add.EnsureSuccessStatusCode();
    }

    /// <inheritdoc />
    public async Task ReplaceAsync(string tab, IReadOnlyList<IReadOnlyList<string>> grid, CancellationToken ct)
    {
        Allowed(tab);
        using var client = await google.ClientAsync(http, ct);
        using var clear = await client.PostAsync($"{Api}/{sheetId}/values/{Uri.EscapeDataString(Range(tab))}:clear", JsonContent.Create(new { }), ct);
        clear.EnsureSuccessStatusCode();
        using var put = await client.PutAsync($"{Api}/{sheetId}/values/{Uri.EscapeDataString($"'{tab}'!A1")}?valueInputOption=RAW",
            JsonContent.Create(new { range = $"'{tab}'!A1", majorDimension = "ROWS", values = grid }), ct);
        put.EnsureSuccessStatusCode();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<IReadOnlyList<string>>> ReadAsync(string tab, CancellationToken ct)
    {
        Allowed(tab);
        using var client = await google.ClientAsync(http, ct);
        using var answer = await client.GetAsync($"{Api}/{sheetId}/values/{Uri.EscapeDataString(Range(tab))}?majorDimension=ROWS", ct);
        answer.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await answer.Content.ReadAsStringAsync(ct));
        return json.RootElement.TryGetProperty("values", out var values)
            ? [.. values.EnumerateArray().Select(row => (IReadOnlyList<string>)[.. row.EnumerateArray().Select(cell => cell.ValueKind == JsonValueKind.String ? cell.GetString() ?? "" : cell.ToString())])]
            : [];
    }

    /// <summary>Throws for any tab but the three the outcomes pass owns.</summary>
    public static void Allowed(string tab)
    {
        if (!OutcomeTabs.Names.Contains(tab, StringComparer.Ordinal))
        {
            throw new ArgumentOutOfRangeException(nameof(tab), tab, "the outcomes pass writes only Opportunities, Reasons and Stats");
        }
    }

    /// <summary>The whole tab as an A1 range, quoted.</summary>
    public static string Range(string tab) => $"'{tab}'!A:Z";
}
