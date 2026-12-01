using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace JobHunt.Functions;

// #region summary
/// <summary>
/// Replays the last 14 days of mail through the call watch's rule on request (CallWatchReplay), for the shadow week's
/// table: it reads the inbox and the calendar, writes the table to the share and answers it. It mails, deletes, rows
/// and queues nothing, whatever CALL_WATCH reads.
/// </summary>
// #endregion summary
/// <remarks>POST /api/callwatch/replay?ids=&lt;message id&gt;,... with the function key; ids are read whatever the searches find.</remarks>
public sealed class CallWatchReplayRun(IMergeStore store, IHttpClientFactory http, TimeProvider time, ILogger<CallWatchReplayRun> log)
{
    /// <summary>One replay and its table.</summary>
    [Function("CallWatchReplay")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "callwatch/replay")] HttpRequestData request,
        CancellationToken ct)
    {
        var run = new RunLine("CallWatchReplay", time.GetUtcNow());
        try
        {
            var response = request.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "text/plain; charset=utf-8");
            response.Headers.Add("Cache-Control", "no-store");
            if (GoogleCredentials.FromEnvironment() is not { } google)
            {
                run.Came("blocked", "no_gmail");
                response.StatusCode = HttpStatusCode.Conflict;
                await response.WriteStringAsync("the Google settings are not set", ct);
                return response;
            }
            var ids = (System.Web.HttpUtility.ParseQueryString(request.Url.Query)["ids"] ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(id => id.All(char.IsLetterOrDigit)).ToList();
            string table = await new CallWatchReplay(store, new GmailInbox(http, google, time), new GoogleCallCalendar(http, deleted: true)).RunAsync(time.GetUtcNow(), ids, ct);
            run.Came("success");
            await response.WriteStringAsync(table, ct);
            return response;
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
}
