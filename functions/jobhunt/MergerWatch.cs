using System.Globalization;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using JobHunt.Domain.Features.Watch;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace JobHunt.Functions;

// #region summary
/// <summary>
/// Answers whether the tracker merger is keeping up, in counts and ages only (how many lane files wait, how many
/// past five and ten minutes, how old merge.log is), the switches by name, and whether today is a no-email day with
/// the day of the next campaign send the gate lets through, the watch's newest W19 reading, and the campaign's cold
/// follow-up switches with each recent day's sends inside and outside the cap, for the Admin tab's cards; the files it reads
/// are dispatch/NO-EMAIL-DAYS.txt, with the mail gate's own reader, dispatch/SWITCHES.md, with the send pass's own reader,
/// and dispatch/watch/function-code.tsv.
/// </summary>
// #endregion summary
/// <remarks>
/// GET /api/merger/health: whether the tracker merger is keeping up, as five numbers (MergerHealth).
/// The Admin tab's nightly card reads it once a minute. It is anonymous because the site holds no
/// key to this app and gets none: the answer is counts and ages only, the same figures the card
/// shows the public, and it lists two folders and reads no file but dispatch/NO-EMAIL-DAYS.txt, whose dates it answers
/// as two fields only (no_email_today, next_email_day) so the campaign card holds on a listed day, and the watch's W19
/// line (function_code: its word, the two commits and the read time), so the card shows the code the Function runs
/// beside main's functions code. The campaign card's split is cold_followup and cold_every_day, as the send pass reads
/// them, and sent_days, counted from the campaign database's real sends by CampaignRules.Capped, the rule the pass's own
/// cap keeps; a count that fails leaves sent_days out and the rest stands. It sends nothing and changes no switch. It also names the
/// commit the running build was published from, so a deploy can prove the new code is the code answering
/// rather than only that the publish step exited zero, which a warm instance of the old build would also
/// let it believe (ADR-098).
/// </remarks>
public sealed class MergerWatch(IMergeStore store, TimeProvider time, ILogger<MergerWatch> log)
{
    [Function("MergerHealth")]
    public async Task<HttpResponseData> RunAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "merger/health")] HttpRequestData request,
        CancellationToken ct)
    {
        var run = new RunLine("MergerHealth", time.GetUtcNow());
        MergerHealth health;
        (bool? Today, string? Next) mail;
        JsonObject? code;
        CampaignSplit campaign;
        try
        {
            health = await MergerHealth.ReadAsync(store, time.GetUtcNow(), ct);
            mail = await MailDaysAsync(store, time.GetUtcNow(), ct);
            code = await CodeAsync(store, ct);
            string? sql = Environment.GetEnvironmentVariable("CAMPAIGN_SQL");
            campaign = await CampaignAsync(store, string.IsNullOrWhiteSpace(sql) ? null : new SqlCampaignStore(sql).SinceAsync, time.GetUtcNow(), ct);
            run.Count("waiting", health.Waiting).Count("past_5", health.WaitingOver5).Count("past_10", health.WaitingOver10);
            if (health.LogAgeSeconds is { } age)
            {
                run.Count("newest_log_age_s", age);
            }
        }
        catch (Exception ex) when (Cancelled(ex, ct))
        {
            // The invocation was cancelled before the share answered: the host is draining this instance, or the
            // invocation ran out of time. Nothing was read, so nothing is answered, and the run is blocked rather than
            // failed, because a failed run is what the dead Function alert mails about and nothing here is dead.
            run.Came("blocked", "cancelled");
            return request.CreateResponse(HttpStatusCode.NoContent);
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
        var response = request.CreateResponse(HttpStatusCode.OK);
        response.Headers.Add("Content-Type", "application/json; charset=utf-8");
        response.Headers.Add("Cache-Control", "no-store");
        await response.WriteStringAsync(Answer(health, mail, code, campaign).ToJsonString(), ct);
        return response;
    }

    /// <summary>The route's answer: the merger's counts, the switches, the commit, the runtime, and the two no-email-day fields, null when the file did not read.</summary>
    /// <param name="health">The merger's counts and ages.</param>
    /// <param name="mail">Whether today is listed and the next send's day, from <see cref="MailDaysAsync"/>.</param>
    /// <param name="code">The watch's newest W19 reading, from <see cref="CodeAsync"/>; null when there is none.</param>
    /// <param name="campaign">The cold follow-up switches and the sent days, from <see cref="CampaignAsync"/>; null leaves the three fields out.</param>
    public static JsonObject Answer(MergerHealth health, (bool? Today, string? Next) mail, JsonObject? code = null, CampaignSplit? campaign = null)
    {
        var answer = JsonSerializer.SerializeToNode(health)!.AsObject();
        answer["switches"] = JsonSerializer.SerializeToNode(Switches());
        answer["commit"] = Commit;
        // The runtime answering, read from the process: a zip built for one .NET on an app set to another does not
        // start, so the deploy reads this beside the commit (ADR: Moving to .NET 11 in four ships, G2).
        answer["framework"] = RuntimeInformation.FrameworkDescription;
        answer["no_email_today"] = mail.Today;
        answer["next_email_day"] = mail.Next;
        answer["function_code"] = code;
        if (campaign is not null)
        {
            answer["cold_followup"] = campaign.ColdFollowUp;
            answer["cold_every_day"] = campaign.ColdEveryDay;
            if (campaign.Days is { } days)
            {
                answer["sent_days"] = new JsonArray([.. days.Select(day => (JsonNode)new JsonObject
                {
                    ["day"] = day.Day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ["capped"] = day.Capped,
                    ["outside_cap"] = day.OutsideCap,
                })]);
            }
        }
        return answer;
    }

    /// <summary>
    /// The campaign card's split: COLDFOLLOWUP and COLD_EVERY_DAY read from the share as the send pass reads them
    /// (ShareSwitchFile, ColdFollowUp), and the last sixty days' real sends inside and outside the cap (SentDays). A count
    /// that fails, or no database, leaves the days null; the switches stand.
    /// </summary>
    /// <param name="share">The job-hunt folder.</param>
    /// <param name="since">The campaign's send log, read from a Central day on; null when CAMPAIGN_SQL is not set.</param>
    /// <param name="now">The moment, UTC.</param>
    /// <param name="ct">Stops the read.</param>
    public static async Task<CampaignSplit> CampaignAsync(IShareReader share, Func<DateOnly, CancellationToken, Task<IReadOnlyList<LoggedEmail>>>? since, DateTimeOffset now, CancellationToken ct)
    {
        var (switches, _) = await ShareSwitchFile.ReadAsync(share, ct);
        string mode = ColdFollowUp.Mode(switches);
        IReadOnlyList<SentDay>? days = null;
        if (since is not null)
        {
            try
            {
                days = await SentDays.ReadAsync(since, mode, DateOnly.FromDateTime(CentralClock.Local(now)), ct);
            }
            catch (Exception ex) when (!Cancelled(ex, ct))
            {
                days = null;
            }
        }
        return new CampaignSplit(mode, ColdFollowUp.EveryDay(switches), days);
    }

    /// <summary>
    /// The watch's newest W19 line (<see cref="FunctionCode.Row"/>) as the route answers it: word, running, main and read,
    /// null when the watch has written none or the line is not that shape.
    /// </summary>
    /// <param name="share">The job-hunt folder.</param>
    /// <param name="ct">Stops the read.</param>
    public static async Task<JsonObject?> CodeAsync(IMergeStore share, CancellationToken ct)
    {
        if (!await share.ExistsAsync(FunctionCode.File, ct))
        {
            return null;
        }
        string[] cells = TrackerCsvText.Decode(await share.ReadAsync(FunctionCode.File, ct)).TrimEnd('\n', '\r').Split('\t');
        return cells.Length == 4 ? new JsonObject { ["word"] = cells[0], ["running"] = cells[1], ["main"] = cells[2], ["read"] = cells[3] } : null;
    }

    /// <summary>
    /// The no-email days as the campaign card reads them, from the mail gate's own reader and file
    /// (<see cref="NoEmailDayGate.ReadAsync"/>, dispatch/NO-EMAIL-DAYS.txt): whether today, in Central, is listed, and the
    /// day of the next 8 o'clock send the gate lets through, yyyy-MM-dd: today while its send is still ahead, else the first
    /// day after it the file does not list. Both are null when the file is missing or would not read, so an unread file
    /// never quiets the card's alarm.
    /// </summary>
    /// <param name="share">The job-hunt folder.</param>
    /// <param name="now">The moment, UTC.</param>
    /// <param name="ct">Stops the read.</param>
    public static async Task<(bool? Today, string? Next)> MailDaysAsync(IShareReader share, DateTimeOffset now, CancellationToken ct)
    {
        var days = await NoEmailDayGate.ReadAsync(share, ct);
        if (!days.Read)
        {
            return (null, null);
        }
        var local = CentralClock.Local(now);
        var today = DateOnly.FromDateTime(local);
        var day = local.Hour < CentralClock.CampaignHour ? today : today.AddDays(1);
        for (int i = 0; i < 732 && days.Listed(day); i++)
        {
            day = day.AddDays(1);
        }
        return (days.Listed(today), days.Listed(day) ? null : day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    /// <summary>The commit this build was published from, stamped by <c>dotnet publish -p:SourceRevisionId</c>; null when none was.</summary>
    public static string? Commit { get; } = CommitOf(typeof(MergerWatch).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    /// <summary>The commit in an informational version, the part after its plus sign; null when there is none.</summary>
    /// <param name="informational">The assembly's informational version, such as 1.0.0+3f2a.</param>
    public static string? CommitOf(string? informational) =>
        informational?.IndexOf('+', StringComparison.Ordinal) is int plus and >= 0 && plus < informational.Length - 1 ? informational[(plus + 1)..] : null;

    /// <summary>The processes' switches, by name, as the app's settings hold them: names and words only, never another setting.</summary>
    public static readonly IReadOnlyList<string> SwitchNames = ["ATS_SWEEP", "LEADS", "LEADS_LIST", "TRIAGE", "REPLY_ON_HUMAN", "MERGER", "APPENDS", "TRACKER_SQL", "NIGHTLY_ANY_HOUR", "SHEET_MIRROR", "DAILY_CARD", "TODAY_CARD", "FUNNEL", "EMAIL_CAMPAIGN", "NETWORK_LOG", "NETWORK_LOG_ANY_HOUR", "NETWORK_SEND", "CAMPAIGN_SQL", "FRESH", "POUNCE", "POUNCE_RUN", "WATCH", "OUTCOMES", "OUTCOME_SHEET", "REPLY_SCREEN", "CALL_WATCH", "REPLY_DECLINE", "LINKEDIN_DECLINE", "LOWBALL_REPLY", "MARK_READ_ON_DECLINE", "LINKEDIN_INBOX_READ", "DRAFT_SWEEP"];

    /// <summary>The switches whose process runs when the setting is not there at all, so unset reads "on" for them.</summary>
    public static readonly IReadOnlyList<string> OnWhenUnset = ["TODAY_CARD", "FUNNEL", "FRESH", "POUNCE"];

    /// <summary>
    /// Each switch's value, "off" when it is not set ("on" for the ones in OnWhenUnset); a value that is not one plain word
    /// reads "set". NETWORK_SEND reads as the network pass reads it: "on", else "shadow", unset included; REPLY_SCREEN,
    /// CALL_WATCH, REPLY_DECLINE, LINKEDIN_DECLINE, LOWBALL_REPLY, MARK_READ_ON_DECLINE, LINKEDIN_INBOX_READ and DRAFT_SWEEP read as the reply pass reads them, the same way.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Switches() => SwitchNames.ToDictionary(
        name => name,
        name => name == "NETWORK_SEND" ? (NetworkLogTimer.Send(Environment.GetEnvironmentVariable(name)) == SendMode.On ? "on" : "shadow")
            : name == ReplyScreen.Setting ? ReplyScreen.Mode(Environment.GetEnvironmentVariable(name))
            : name == CallChange.Setting ? CallChange.Mode(Environment.GetEnvironmentVariable(name))
            : name is DeclineLedger.Setting or DeclineLedger.LinkedInSetting or ReplyDeclines.LowballSetting or DeclineLedger.MarkSetting or InboxRead.Setting ? DeclineLedger.Mode(Environment.GetEnvironmentVariable(name))
            : name == DraftSweep.Setting ? DraftSweep.Mode(Environment.GetEnvironmentVariable(name))
            : (Environment.GetEnvironmentVariable(name) ?? (OnWhenUnset.Contains(name) ? "on" : "off")).Trim().ToLowerInvariant() is var v && v.Length is > 0 and <= 12 && v.All(char.IsLetter) ? v : "set",
        StringComparer.Ordinal);

    /// <summary>True when a read stopped because the invocation itself was cancelled, not because the share failed.</summary>
    /// <param name="ex">What the read threw.</param>
    /// <param name="ct">The invocation's cancellation, which the host signals when it drains the instance or times the run out.</param>
    public static bool Cancelled(Exception ex, CancellationToken ct) => ex is OperationCanceledException && ct.IsCancellationRequested;
}

/// <summary>The campaign's split as the health route answers it.</summary>
/// <param name="ColdFollowUp">COLDFOLLOWUP: on, shadow or off.</param>
/// <param name="ColdEveryDay">COLD_EVERY_DAY: whether cold mail goes on a listed day.</param>
/// <param name="Days">The last sixty days' sends inside and outside the cap; null when the count failed or no database is set.</param>
public sealed record CampaignSplit(string ColdFollowUp, bool ColdEveryDay, IReadOnlyList<SentDay>? Days);
