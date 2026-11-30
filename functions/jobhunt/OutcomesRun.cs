using System.Net;
using JobHunt.Application.Features.Outcomes;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace JobHunt.Functions;

// #region summary
/// <summary>
/// Runs one step of the outcomes pass on request, so a backfill does not wait for the hourly clock: plan, worklist or
/// ingest, each the same code the timer runs, each answering its own counts. It sends nothing and writes no tracker row.
/// </summary>
// #endregion summary
/// <remarks>
/// POST /api/outcomes/run?step=plan|worklist|ingest&amp;max=&lt;n&gt; with the function key. plan reads at most max tracker
/// rows (1,000 by default); worklist and ingest read at most max Gmail messages (100 by default and at most). In shadow
/// only plan runs, and writes outcomes/plan-shadow.tsv; worklist and ingest need OUTCOMES=on.
/// </remarks>
public sealed class OutcomesRun(IMergeStore store, IHttpClientFactory http, TimeProvider time, ILogger<OutcomesRun> log)
{
    /// <summary>One call: the step read, the switch checked, the step run and its line answered.</summary>
    [Function("OutcomesRun")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "outcomes/run")] HttpRequestData request,
        CancellationToken ct)
    {
        var run = new RunLine("OutcomesRun", time.GetUtcNow());
        try
        {
            var query = System.Web.HttpUtility.ParseQueryString(request.Url.Query);
            string step = (query["step"] ?? string.Empty).Trim().ToLowerInvariant();
            if (step is not ("plan" or "worklist" or "ingest"))
            {
                run.Came("blocked", "bad_query");
                return await AnswerAsync(request, HttpStatusCode.BadRequest, "step=plan|worklist|ingest is required", ct);
            }
            var mode = OutcomesTimer.Mode(Environment.GetEnvironmentVariable("OUTCOMES"));
            if (mode == OutcomeMode.Off || (mode == OutcomeMode.Shadow && step != "plan"))
            {
                run.Came("blocked", "switch");
                return await AnswerAsync(request, HttpStatusCode.Conflict, $"OUTCOMES is {mode.ToString().ToLowerInvariant()}: {step} does not run", ct);
            }
            if (OutcomesTimer.Parts(store, http, time) is not { } parts)
            {
                run.Came("blocked", "no_settings");
                return await AnswerAsync(request, HttpStatusCode.Conflict, "CAMPAIGN_SQL or the Google settings are not set", ct);
            }
            string line = step switch
            {
                "plan" => await parts.Pass.PlanAsync(mode, OutcomesTimer.Max(query["max"], OutcomePass.PlanMax, OutcomePass.PlanMax), ct),
                "worklist" => await parts.Pass.WorklistAsync(OutcomesTimer.Max(query["max"], OutcomePass.ReadMax, OutcomePass.ReadMax), ct),
                _ => await parts.Ingest.RunAsync(OutcomesTimer.Max(query["max"], OutcomePass.ReadMax, OutcomePass.ReadMax), ct),
            };
            run.Came(line.StartsWith("unchanged", StringComparison.Ordinal) ? "unchanged" : "success", step);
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

    private static async Task<HttpResponseData> AnswerAsync(HttpRequestData request, HttpStatusCode status, string text, CancellationToken ct)
    {
        var response = request.CreateResponse(status);
        response.Headers.Add("Content-Type", "text/plain; charset=utf-8");
        response.Headers.Add("Cache-Control", "no-store");
        await response.WriteStringAsync(text, ct);
        return response;
    }
}
