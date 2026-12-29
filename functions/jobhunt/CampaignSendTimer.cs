using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace JobHunt.Functions;

// #region summary
/// <summary>
/// Sends the hiring-manager emails at 8 AM Central, seven days a week: the week's applications with a named person made
/// Track A leads first, then every open lead through the campaign's rules, the ones that pass ranked, Track A first, and
/// at most ten a day from the approved templates. In shadow it writes
/// what it would send and calls no mail service.
/// </summary>
// #endregion summary
/// <remarks>
/// Every hour on the hour (UTC); acts in the 8 o'clock hour Central (CentralClock.IsCampaignHour), so the
/// November clock change moves nothing, and again in the 12 and 16 o'clock hours when the day's pass log has no "sent of"
/// line (CentralClock.IsCatchUpHour, CampaignSend.CatchUpDue): a failed 8 o'clock pass is caught up the same day.
/// POSTED_SEND picks what happens to a posted lead, a decision maker for a posting with no application yet (PostedFeed):
/// "shadow" writes its would-send to campaign/shadow/, "on" sends it with the rest, anything else holds it and writes none. EMAIL_CAMPAIGN picks the mode: "shadow" writes the would-sends to
/// EmailsSent with Shadow = 1, "on" sends from Steve's Gmail five seconds apart, anything else is off.
/// CAMPAIGN_SQL is the database's connection string, managed identity and no secret; without it the pass is
/// blocked and says so. A trip row in campaign/switch.log (two bounces in a Central day) holds an "on" campaign in
/// shadow. FOLLOWUP_SEND picks what happens to a due Day 7 follow-up (DaySeven): "shadow" writes it to campaign/shadow/,
/// "on" sends it as a reply in the first email's thread, anything else holds it. NOROLE_EMAIL "on" sends a Track B lead's
/// first email at a company on the hiring-signal file as the no-role first touch (N v1); absent or anything else is off, and
/// when the app setting is absent the line "NOROLE_EMAIL: on" in J:\dispatch\SWITCHES.md's share switches turns it on.
/// WHATTHEYDO_FILL (the app setting, else the share line; absent is off) gives each named lead still waiting on its clause the
/// one another lead at its company carries, or one read from its home page (WhatTheyDoFill), before the send and again
/// before the second pass. From the 5 o'clock Central hour the day's
/// campaign/sequence-&lt;day&gt;.tsv is written once (SequencePass). One line a pass goes to campaign/pass.log on the share.
/// No model runs here (ADR-118).
/// </remarks>
public sealed class CampaignSendTimer(IMergeStore store, IHttpClientFactory http, TimeProvider time, ILogger<CampaignSendTimer> log)
{
    [Function("CampaignSend")]
    public async Task RunAsync([TimerTrigger("0 0 * * * *")] TimerInfo timer, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var run = new RunLine("CampaignSend", now, [0]);
        try
        {
            var mode = Mode(Environment.GetEnvironmentVariable("EMAIL_CAMPAIGN"));
            if (mode == CampaignMode.Off)
            {
                run.Came("unchanged", "switch_off");
                return;
            }
            await SequenceAsync(now, ct);
            if (!CentralClock.IsCampaignHour(now) && !(CentralClock.IsCatchUpHour(now) && CampaignSend.CatchUpDue(
                await store.ExistsAsync(CampaignSend.PassLog, ct) ? TrackerCsvText.Decode(await store.ReadAsync(CampaignSend.PassLog, ct)) : string.Empty,
                DateOnly.FromDateTime(CentralClock.Local(now)))))
            {
                run.Came("unchanged", "not_the_hour");
                return;
            }
            string? sql = Environment.GetEnvironmentVariable("CAMPAIGN_SQL");
            if (string.IsNullOrWhiteSpace(sql))
            {
                run.Came("blocked", "no_database");
                log.LogWarning("campaign blocked: CAMPAIGN_SQL is not set");
                return;
            }
            // Two bounces in a Central day hold the campaign in shadow until a person clears the row (ADR-118, Decision 4).
            bool tripped = await store.ExistsAsync(BounceTrip.SwitchLog, ct) && BounceTrip.Tripped(TrackerCsvText.Decode(await store.ReadAsync(BounceTrip.SwitchLog, ct)));
            if (tripped && mode == CampaignMode.On)
            {
                mode = CampaignMode.Shadow;
                log.LogWarning("campaign held in shadow: {SwitchLog} says two bounces in a day", BounceTrip.SwitchLog);
            }
            // Every real send passes the no-email-day gate, so a day Steve listed as no-email is kept by code: the pass sends nothing,
            // writes no_email_day on its run line, counts nothing against the day's cap, and the next open day sends.
            IMailSender sender = mode == CampaignMode.On
                ? GoogleCredentials.FromEnvironment() is { } google
                    ? new NoEmailDayGate(new GmailSender(http, google, time), await NoEmailDayGate.ReadAsync(store, ct), time, TodayMail.To)
                    : throw new InvalidOperationException("EMAIL_CAMPAIGN is on and the Google settings are not set")
                : new NoSender();
            var database = new SqlCampaignStore(sql);
            // The board scan runs in the 1 o'clock hour (BoardScanTimer); the send ranks Track B by what it wrote.
            const string scan = "scanned 01:00";
            // Track A first in the hour: the week's applications with a named person become leads before the send ranks them.
            string trackA = await new TrackAFeed(store, new SqlTrackABook(sql), new DohMxCheck(http), time).RunAsync(ct);
            // Then the posted leads, only while POSTED_SEND is shadow or on.
            var posted = Mode(Environment.GetEnvironmentVariable("POSTED_SEND"));
            if (posted != CampaignMode.Off)
            {
                trackA += " | " + await new PostedFeed(store, new SqlTrackABook(sql), new DohMxCheck(http), time).RunAsync(ct);
            }
            // The share switches (J:\dispatch\SWITCHES.md): NOROLE_EMAIL and WHATTHEYDO_FILL read there when no app setting is set.
            // A file that cannot be read reads as no line, says so on the pass line, and never stops the send.
            var (switches, switchNote) = await ShareSwitchFile.ReadAsync(store, ct);
            trackA += switchNote.Length > 0 ? " | " + switchNote : string.Empty;
            // Then a clause for each named lead still waiting on one (WhatTheyDoFill), so the send can take it this hour.
            var fillMode = WhatTheyDoFill.Mode(Environment.GetEnvironmentVariable(WhatTheyDoFill.Name), switches);
            string clauses = await FillAsync(sql, fillMode, ct);
            trackA += clauses.Length > 0 ? " | " + clauses : string.Empty;
            // Gmail's Sent settles a send that was recorded and then not known to have gone (CampaignSend.SettleAsync);
            // it is a read, so it is given whenever the Google settings are there, in shadow too.
            ISentSearch? sentBox = GoogleCredentials.FromEnvironment() is { } reader ? new GmailSender(http, reader, time) : null;
            // FOLLOWUP_SEND picks what happens to a Day 7 follow-up that is due (DaySeven): shadow writes it to campaign/shadow/, on sends it.
            var followUps = Mode(Environment.GetEnvironmentVariable("FOLLOWUP_SEND"));
            var leaders = new SqlLeaderBook(sql);
            var send = new CampaignSend(database, database, sender, store, time) { SentBox = sentBox, Posted = posted, FollowUpMode = followUps, Postings = leaders, NoRoleEmail = CampaignSend.NoRoleSwitch(Environment.GetEnvironmentVariable("NOROLE_EMAIL"), switches),
                // COLDFOLLOWUP and COLD_EVERY_DAY are share switches only; the thread read is Gmail's, a read.
                ColdFollowUps = new(ColdFollowUp.Mode(switches), ColdFollowUp.EveryDay(switches), GoogleCredentials.FromEnvironment() is { } threads ? new GmailSender(http, threads, time) : null) };
            var result = await send.RunAsync(mode, ct);
            // Fill to cap (ADR-118, the addendum on the fit line): the room left asks Hunter's domain search to name leaders behind
            // the finder's wall and month cap, and a row the send can take today goes in a second pass in the same hour.
            string fill = string.Empty;
            if (result.Room > 0 && HunterFinder.FromSetting(Environment.GetEnvironmentVariable(HunterFinder.Setting), http) is { } hunter)
            {
                fill = await LeaderSearchAsync(leaders, hunter, result.Room, ct);
                // A cold leader the search just wrote has no clause yet: with the fill on, it gets one before the second pass.
                string again = fillMode == CampaignMode.On && LeaderSearch.WroteAny(fill) ? await FillAsync(sql, fillMode, ct) : string.Empty;
                fill += again.Length > 0 ? " | " + again : string.Empty;
                if (LeaderSearch.WroteSendable(fill) || WhatTheyDoFill.MayHaveWritten(again))
                {
                    var second = await send.RunAsync(mode, ct);
                    fill += " | second pass: " + second.Line;
                    result = result with { Written = result.Written + second.Written, Emails = [.. result.Emails, .. second.Emails], Threads = result.Threads.Concat(second.Threads).ToDictionary() };
                }
                fill = " | " + fill;
            }
            var local = CentralClock.Local(time.GetUtcNow());
            await store.EnsureFolderAsync("campaign", ct);
            await store.AppendAsync(CampaignSend.PassLog, TrackerCsvText.Encode($"{local:yyyy-MM-dd HH:mm:ss} scan: {scan} | {trackA} | {result.Line}{fill}\r\n"), ct);
            log.LogInformation("campaign pass: {Line}", result.Line);
            var day = DateOnly.FromDateTime(local);
            string report = $"{CampaignReport.Folder}/{day:yyyy-MM-dd}.md";
            if (mode == CampaignMode.Shadow && (result.Written > 0 || !await store.ExistsAsync(report, ct)))
            {
                // The shadow week's morning report (ADR-118, Decision 7): private on the share, one a day, read each morning;
                // a second firing in the hour, which writes nothing, leaves the first report as it was.
                await store.EnsureFolderAsync(CampaignReport.Folder, ct);
                await store.WriteAsync(report, TrackerCsvText.Encode(CampaignReport.Write(day, result)), ct);
            }
            if (mode == CampaignMode.On && result.Written > 0)
            {
                // Every real send in Rule 46's block, on the share beside the pass log (rung 8).
                await store.AppendAsync(CampaignReport.SentLog, TrackerCsvText.Encode(CampaignReport.Sent(result)), ct);
                // The send-time row for each email's tagged code (the review, F17), beside make_ref.py's mint-time row.
                await store.EnsureFolderAsync(CampaignReport.LinkTokenSpool, ct);
                foreach (var (path, text) in CampaignReport.TokenRows(result, time.GetUtcNow()))
                {
                    await store.WriteAsync(path, TrackerCsvText.Encode(text), ct);
                }
            }
            run.Count("open", result.Open).Count("eligible", result.Eligible).Count(mode == CampaignMode.On ? "sent" : "written", result.Written)
                .Count("held", result.Held.Values.Sum()).Came(result.Came, mode == CampaignMode.On ? "on" : "shadow");
            if (result.Held.TryGetValue(NoEmailDayGate.Reason, out int heldToday))
            {
                run.Count(NoEmailDayGate.Reason, heldToday).Came("unchanged", NoEmailDayGate.Reason);
            }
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

    /// <summary>The domain search's part: a failure is logged and named on the line, and the send's own line still goes.</summary>
    private async Task<string> LeaderSearchAsync(SqlLeaderBook leaders, HunterFinder hunter, int room, CancellationToken ct)
    {
        try
        {
            return await new LeaderSearch(leaders, new WalledFinder(hunter, store, time, HunterFinder.Control), new DohMxCheck(http), store, time)
            {
                MonthCap = HunterFinder.MonthCapFrom(Environment.GetEnvironmentVariable(HunterFinder.CapSetting)),
            }.RunAsync(room, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogError(ex, "domain search failed; the send's line still goes");
            return $"domain search: FAILED: {ex.GetType().Name}";
        }
    }

    /// <summary>The WhatTheyDo fill's part: a failure is logged and named on the line, and the send still runs.</summary>
    private async Task<string> FillAsync(string sql, CampaignMode mode, CancellationToken ct)
    {
        if (mode == CampaignMode.Off)
        {
            return string.Empty;
        }
        try
        {
            var pages = new PublicPageReader(http) { Timeout = WhatTheyDoFill.PageCap };
            return await new WhatTheyDoFill(new SqlWhatTheyDoBook(sql), pages, store, time).RunAsync(mode, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogError(ex, "WhatTheyDo fill failed; the send runs without it");
            return $"whattheydo: FAILED: {ex.GetType().Name}";
        }
    }

    /// <summary>
    /// The day's sequence file for the 06:00 program (SequencePass): in the 5 o'clock Central hour, or the first later hour
    /// that finds it missing, written with campaign.SequenceTouch and its line appended to campaign/sequence.log. A failure is
    /// logged and the send's hour still runs.
    /// </summary>
    private async Task SequenceAsync(DateTimeOffset now, CancellationToken ct)
    {
        string? sql = Environment.GetEnvironmentVariable("CAMPAIGN_SQL");
        var day = DateOnly.FromDateTime(CentralClock.Local(now));
        if (string.IsNullOrWhiteSpace(sql) || !SequencePass.Due(now, await store.ExistsAsync(SequencePass.File(day), ct)))
        {
            return;
        }
        try
        {
            var database = new SqlCampaignStore(sql);
            string line = await new SequencePass(database, database, new SqlSequenceBook(sql), store, time).RunAsync(ct);
            await store.AppendAsync(SequencePass.Log, TrackerCsvText.Encode($"{CentralClock.Local(time.GetUtcNow()):yyyy-MM-dd HH:mm:ss} {line}\r\n"), ct);
            log.LogInformation("sequence pass: {Line}", line);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogError(ex, "sequence pass failed; the send runs without it");
        }
    }

    /// <summary>
    /// Runs the board scan and answers its part of the pass line with how long it took. A scan that throws is
    /// logged as an error and answered as "FAILED: the exception's type", so the send after it still runs; only a
    /// cancellation the host asked for (the Function stopping) goes on up.
    /// </summary>
    public static async Task<string> GuardedScanAsync(Func<CancellationToken, Task<string>> scan, TimeProvider time, ILogger log, CancellationToken ct)
    {
        long started = time.GetTimestamp();
        try
        {
            string line = await scan(ct);
            return $"{line}, {Seconds(time, started)} s";
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogError(ex, "board scan failed; the send runs without it");
            return $"FAILED: {ex.GetType().Name}, {Seconds(time, started)} s";
        }
    }

    private static string Seconds(TimeProvider time, long started) =>
        time.GetElapsedTime(started).TotalSeconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The switch's value as a mode: "on" and "shadow", any case, and everything else off.</summary>
    public static CampaignMode Mode(string? value) => (value ?? "").Trim().ToLowerInvariant() switch
    {
        "on" => CampaignMode.On,
        "shadow" => CampaignMode.Shadow,
        _ => CampaignMode.Off,
    };

    /// <summary>The sender shadow gets: it refuses, so a shadow path that reached it would fail loudly.</summary>
    private sealed class NoSender : IMailSender
    {
        public Task<SentMail> SendAsync(OutgoingMail mail, CancellationToken ct) => throw new InvalidOperationException("shadow never sends");
    }
}
