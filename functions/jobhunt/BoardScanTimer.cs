using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace JobHunt.Functions;

// #region summary
/// <summary>
/// Reads every public job board on the watchlist at 1 AM Central, once a day: the boards inbox imported first, the
/// postings seeded once, then one keyless request a company, every posting kept as a row with its history, then
/// every employer page careerpages.tsv names, kept the same way as employer-page rows. In the carry hours, 2 to 5 AM,
/// it reads on from the boards the 1 AM scan left at its budget, and only those.
/// </summary>
// #endregion summary
/// <remarks>
/// Every hour on the hour (UTC); acts in the 1 o'clock hour Central (CentralClock.IsScanHour) and in the carry hours
/// (CentralClock.IsCarryHour), where it runs the board scan alone over the boards not read since 1 AM and writes a
/// "scan carry: " line, or nothing and unchanged nothing_left when the night has read them all. It needs
/// CAMPAIGN_SQL, the database's connection string, managed identity and no secret; without it the pass is blocked
/// and says so. Its line goes to campaign/pass.log in the shape the send's line had, "scan: " and the scan's counts
/// with its seconds. A board whose writes still fail on the third try (a statement past its timeout, tried again 5 s then
/// 15 s later) is skipped and named on the line, and the scan goes on; the run fails only when every board was skipped
/// or the scan throws, which is logged and written as FAILED, and the hour ends. No model runs here.
/// </remarks>
public sealed class BoardScanTimer(IMergeStore store, IHttpClientFactory http, TimeProvider time, ILogger<BoardScanTimer> log)
{
    /// <summary>One firing: in the 1 o'clock hour Central the inbox, the seed and the scan; any other hour nothing.</summary>
    [Function("BoardScan")]
    public async Task RunAsync([TimerTrigger("0 0 * * * *")] TimerInfo timer, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var run = new RunLine("BoardScan", now, [0]);
        try
        {
            bool carry = CentralClock.IsCarryHour(now);
            if (!CentralClock.IsScanHour(now) && !carry)
            {
                run.Came("unchanged", "not_the_hour");
                return;
            }
            string? sql = Environment.GetEnvironmentVariable("CAMPAIGN_SQL");
            if (string.IsNullOrWhiteSpace(sql))
            {
                run.Came("blocked", "no_database");
                log.LogWarning("board scan blocked: CAMPAIGN_SQL is not set");
                return;
            }
            var database = new SqlCampaignStore(sql);
            var postings = new SqlPostingBook(sql);
            if (carry)
            {
                await CarryAsync(run, database, postings, now, ct);
                return;
            }
            string imported = await new BoardImport(store, postings, time).RunAsync(ct);
            string seeded = await new PostingsSeed(store, postings).RunAsync(ct);
            string scan = await CampaignSendTimer.GuardedScanAsync(token => new BoardScan(database, new PublicBoardReader(http), time, postings).RunAsync(token), time, log, ct);
            string pages = await CampaignSendTimer.GuardedScanAsync(token => new CareerPageScan(store, new PublicPageReader(http), new PublicBoardReader(http), postings, time).RunAsync(token), time, log, ct);
            var local = CentralClock.Local(time.GetUtcNow());
            await store.EnsureFolderAsync("campaign", ct);
            await store.AppendAsync(CampaignSend.PassLog, TrackerCsvText.Encode($"{local:yyyy-MM-dd HH:mm:ss} scan: {scan} | boards: {imported} | {seeded} | {pages}\r\n"), ct);
            log.LogInformation("board scan: {Scan} | {Imported} | {Seeded} | {Pages}", scan, imported, seeded, pages);
            string outcome = Outcome(scan);
            run.Came(outcome, outcome == "blocked" ? "no_postings" : "scanned");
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

    /// <summary>A scan line's outcome, the 1 AM line's and a carry line's alike: FAILED first, then postings blocked, else success.</summary>
    /// <param name="scan">The scan's line.</param>
    public static string Outcome(string scan) =>
        scan.StartsWith("FAILED", StringComparison.Ordinal) ? "failed" : scan.Contains("postings blocked: no_postings", StringComparison.Ordinal) ? "blocked" : "success";

    /// <summary>One carry hour: the scan over the boards the night has not read, its line when there were any.</summary>
    private async Task CarryAsync(RunLine run, SqlCampaignStore database, SqlPostingBook postings, DateTimeOffset now, CancellationToken ct)
    {
        string scan = await CampaignSendTimer.GuardedScanAsync(token => new BoardScan(database, new PublicBoardReader(http), time, postings) { Since = CentralClock.ScanStart(now) }.RunAsync(token), time, log, ct);
        if (scan.StartsWith("0 of ", StringComparison.Ordinal))
        {
            run.Came("unchanged", "nothing_left");
            return;
        }
        await store.EnsureFolderAsync("campaign", ct);
        await store.AppendAsync(CampaignSend.PassLog, TrackerCsvText.Encode($"{CentralClock.Local(time.GetUtcNow()):yyyy-MM-dd HH:mm:ss} scan carry: {scan}\r\n"), ct);
        log.LogInformation("board scan carry: {Scan}", scan);
        string outcome = Outcome(scan);
        run.Came(outcome, outcome == "blocked" ? "no_postings" : "carried");
    }
}
