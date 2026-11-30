using System.Globalization;
using JobHunt.Application.Features.Outcomes;
using JobHunt.Infrastructure.Features.Outcomes;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace JobHunt.Functions;

// #region summary
/// <summary>
/// Keeps the job hunt's outcomes current every hour: plans the tracker rows above the watermark, writes the worklist for
/// what only a model can settle, and admits what a model step left in outcomes/inbox/ (ADR: Outcomes and reasons: the
/// model proposes rows, code admits them). It writes no tracker row.
/// </summary>
// #endregion summary
/// <remarks>
/// Hourly at minute 33 (UTC clock), clear of the merger's even minutes, the reply pass's fives, the ATS sweep's 20 and 50,
/// the Sheet mirror's 7, 22, 37 and 52 and the watch's 13, 28, 43 and 58. OUTCOMES picks the mode: "shadow" plans in
/// memory and writes outcomes/plan-shadow.tsv only, "on" writes the tables, anything else is off. It needs CAMPAIGN_SQL
/// and the Google settings; without them it says so and does nothing.
/// </remarks>
public sealed class OutcomesTimer(IMergeStore store, IHttpClientFactory http, TimeProvider time, ILogger<OutcomesTimer> log)
{
    /// <summary>The Gmail reads each of the worklist and the ingest may make in one hourly pass.</summary>
    public const int ReadsAPart = 50;

    /// <summary>One hourly pass: plan, then worklist and ingest when OUTCOMES is on, and the run line in every case.</summary>
    [Function("Outcomes")]
    public async Task RunAsync([TimerTrigger("0 33 * * * *")] TimerInfo timer, CancellationToken ct)
    {
        var run = new RunLine("Outcomes", time.GetUtcNow(), [33]);
        try
        {
            var mode = Mode(Environment.GetEnvironmentVariable("OUTCOMES"));
            if (mode == OutcomeMode.Off)
            {
                run.Came("unchanged", "switch_off");
                return;
            }
            if (Parts(store, http, time) is not { } parts)
            {
                run.Came("blocked", "no_settings");
                log.LogWarning("outcomes blocked: CAMPAIGN_SQL or the Google settings are not set");
                return;
            }
            string plan = await parts.Pass.PlanAsync(mode, OutcomePass.PlanMax, ct);
            RunLines.Counted(run, plan, ("planned", @"\bread (\d+)"), ("linked", @"\blinked (\d+)"), ("asked", @"\bask (\d+)"));
            if (mode == OutcomeMode.Shadow)
            {
                run.Came("planned");
                log.LogInformation("outcomes: {Line}", plan);
                return;
            }
            string worklist = await parts.Pass.WorklistAsync(ReadsAPart, ct);
            string ingest = await parts.Ingest.RunAsync(ReadsAPart, ct);
            RunLines.Counted(run, worklist + " " + ingest, ("worklisted", @"worklist \S+ opportunities (\d+)"), ("admitted", @"admitted (\d+)"), ("refused", @"refused (\d+)"));
            bool quiet = plan.StartsWith("unchanged", StringComparison.Ordinal) && worklist.StartsWith("unchanged", StringComparison.Ordinal) && ingest.StartsWith("unchanged", StringComparison.Ordinal);
            run.Came(quiet ? "unchanged" : "success");
            log.LogInformation("outcomes: {Plan} | {Worklist} | {Ingest}", plan, worklist, ingest);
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

    /// <summary>The mode an OUTCOMES value names: shadow, on, or off for anything else.</summary>
    public static OutcomeMode Mode(string? value) =>
        string.Equals(value?.Trim(), "on", StringComparison.OrdinalIgnoreCase) ? OutcomeMode.On
        : string.Equals(value?.Trim(), "shadow", StringComparison.OrdinalIgnoreCase) ? OutcomeMode.Shadow
        : OutcomeMode.Off;

    /// <summary>The pass's steps over the live adapters, or null when CAMPAIGN_SQL or the Google settings are missing.</summary>
    public static (OutcomePass Pass, OutcomeIngest Ingest)? Parts(IMergeStore store, IHttpClientFactory http, TimeProvider time)
    {
        string? sql = Environment.GetEnvironmentVariable("CAMPAIGN_SQL");
        if (string.IsNullOrWhiteSpace(sql) || GoogleCredentials.FromEnvironment() is not { } google)
        {
            return null;
        }
        var rows = new SqlOutcomeStore(sql);
        var inbox = new GmailInbox(http, google, time);
        return (new OutcomePass(rows, store, inbox, time), new OutcomeIngest(rows, store, inbox, time));
    }

    /// <summary>A max query value as a number inside its bounds, or the default.</summary>
    public static int Max(string? value, int fallback, int most) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n > 0 ? Math.Min(n, most) : fallback;
}
