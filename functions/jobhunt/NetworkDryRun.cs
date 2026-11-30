using System.Globalization;
using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace JobHunt.Functions;

// #region summary
/// <summary>
/// Replays past days' email reconnects through the real guards, topic checks, render and checks, and says which would
/// send with NETWORK_SEND on and why each other is held. It sends nothing and drafts nothing.
/// </summary>
// #endregion summary
/// <remarks>
/// POST /api/network/dry-run?days=yyyy-MM-dd,yyyy-MM-dd&amp;as_of=morning|now with the function key. Each day must
/// have a would-sends index. The replay is built with no mail port and no draft port, reads rows without writing one,
/// and mints its codes in memory; it writes the report under networklog/dry-runs on the share, the HTML and text of
/// each would-send beside it, and one line a call to networklog/dry-runs.log, and answers the report's path and counts.
/// </remarks>
public sealed class NetworkDryRun(IMergeStore store, IHttpClientFactory http, TimeProvider time, ILogger<NetworkDryRun> log)
{
    /// <summary>The share's log of dry runs.</summary>
    public const string Log = "networklog/dry-runs.log";

    /// <summary>One call: the query read, the settings checked, the days replayed, the report written and its counts answered.</summary>
    [Function("NetworkDryRun")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "network/dry-run")] HttpRequestData request,
        CancellationToken ct)
    {
        var run = new RunLine("NetworkDryRun", time.GetUtcNow());
        try
        {
            var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
            if (Days(query["days"]) is not { Count: > 0 } days || AsOf(query["as_of"]) is not { } morning)
            {
                run.Came("blocked", "bad_query");
                return await AnswerAsync(request, HttpStatusCode.BadRequest, "days=<yyyy-MM-dd,...> and as_of=morning|now are required", ct);
            }
            string? sql = Environment.GetEnvironmentVariable("CAMPAIGN_SQL");
            if (string.IsNullOrWhiteSpace(sql) || GoogleCredentials.FromEnvironment() is not { } google)
            {
                run.Came("blocked", "no_settings");
                return await AnswerAsync(request, HttpStatusCode.Conflict, "CAMPAIGN_SQL or the Google settings are not set: nothing judged", ct);
            }
            foreach (var day in days)
            {
                if (!await store.ExistsAsync(NetworkFiles.WouldSendsIndex(day), ct))
                {
                    run.Came("blocked", "no_index");
                    return await AnswerAsync(request, HttpStatusCode.Conflict, $"{NetworkFiles.WouldSendsIndex(day)} is not on the share", ct);
                }
            }
            var result = await new ReconnectDryRun(new SqlConversationStore(sql), new GmailThreads(http, google, time), store).RunAsync(days, morning, time.GetUtcNow(), ct);
            int goes = result.Rows.Count(r => r.WouldSend);
            string line = $"{CentralClock.Local(time.GetUtcNow()):yyyy-MM-dd HH:mm:ss} dry run as_of={(morning ? "morning" : "now")} days={string.Join(',', days.Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)))} would_send={goes} held={result.Rows.Count - goes} report={result.Path}";
            await store.AppendAsync(Log, TrackerCsvText.Encode(line + "\n"), ct);
            run.Count("would_send", goes).Count("held", result.Rows.Count - goes).Came("success", morning ? "morning" : "now");
            return await AnswerAsync(request, HttpStatusCode.OK, line, ct);
        }
        catch (Exception ex)
        {
            run.Failed(ex);
            throw;
        }
        finally
        {
            RunLines.Write(log, run, time.GetUtcNow());
        }
    }

    /// <summary>The days of the query, comma separated, each yyyy-MM-dd; null when any is not a day.</summary>
    public static IReadOnlyList<DateOnly>? Days(string? value)
    {
        var days = new List<DateOnly>();
        foreach (string part in (value ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (!DateOnly.TryParseExact(part, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                return null;
            }
            days.Add(day);
        }
        return days;
    }

    /// <summary>as_of as a flag: true for morning, false for now, null for anything else.</summary>
    public static bool? AsOf(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "morning" => true,
        "now" => false,
        _ => null,
    };

    private static async Task<HttpResponseData> AnswerAsync(HttpRequestData request, HttpStatusCode status, string text, CancellationToken ct)
    {
        var response = request.CreateResponse(status);
        response.Headers.Add("Content-Type", "text/plain; charset=utf-8");
        response.Headers.Add("Cache-Control", "no-store");
        await response.WriteStringAsync(text, ct);
        return response;
    }
}
