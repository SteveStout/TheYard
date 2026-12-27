using System.Net;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace JobHunt.Functions;

// #region summary
/// <summary>
/// Writes the one card, TODAY.md at the share's root, at 7:30 Central every day, and mails it to Steve's own address
/// from his own Gmail, the token the campaign sends with. No model runs here.
/// </summary>
// #endregion summary
/// <remarks>
/// At 30 past every hour (UTC clock); acts only in the 7 o'clock hour Central (CentralClock.IsTodayHour), once a day:
/// a day whose line in nightly/today-card.log already says "mailed" is left as it was. TODAY_CARD picks the mode:
/// unset or "on" writes the card and mails it, "write" writes it and mails nothing, "off" does neither. Unset is on
/// so that a template redeploy that drops the setting cannot silently stop the card. The mail goes to one fixed
/// address, his own (TodayMail.To), and to nobody else. POST /api/today/hand-run with the function key runs the same
/// write and mail at any hour, for a hand run. One line a run goes to nightly/today-card.log. Each tick first asks
/// FunnelTimer for the day before's funnel line, so the card's week line includes it.
/// </remarks>
public sealed class TodayCardTimer(IMergeStore store, IHttpClientFactory http, TimeProvider time, ILogger<TodayCardTimer> log)
{
    /// <summary>The card's log on the share.</summary>
    public const string Log = "nightly/today-card.log";

    /// <summary>
    /// Where the card is written whole before it is put in place: its own name, not MergePaths.Temp's, which FunnelTimer's
    /// splice of the week line writes through, so neither writer can put the other's bytes in place.
    /// </summary>
    public const string Staged = TodayCard.Path + ".card-tmp";

    /// <summary>The hourly tick: in the 7 o'clock hour Central, once a day, writes the card and mails it unless the switch says otherwise.</summary>
    [Function("TodayCard")]
    public async Task RunAsync([TimerTrigger("0 30 * * * *")] TimerInfo timer, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        await FunnelTimer.DailyAsync(store, time, log, ct);
        var run = new RunLine("TodayCard", now, [30]);
        try
        {
            string mode = Mode(Environment.GetEnvironmentVariable("TODAY_CARD"));
            if (mode == "off" || !CentralClock.IsTodayHour(now))
            {
                run.Came("unchanged", mode == "off" ? "switch_off" : "not_the_hour");
                return;
            }
            if (await MailedTodayAsync(store, CentralClock.Local(now), ct))
            {
                run.Came("unchanged", "mailed_already");
                return;
            }
            string line = await WriteAsync(store, new TodayCardSource(store, http, time), mode == "on" ? Sender(await NoEmailDayGate.ReadAsync(store, ct)) : null, time, "07:30", ct, LabelsAsync);
            run.Count("written", 1).Count("mailed", mode == "on" ? 1 : 0).Came("success", mode);
            log.LogInformation("today card: {Line}", line);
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

    /// <summary>The hand run: the same write and mail at any hour, answered with the log line.</summary>
    [Function("TodayCardHandRun")]
    public async Task<HttpResponseData> HandRunAsync(
        [HttpTrigger(AuthorizationLevel.Function, "post", Route = "today/hand-run")] HttpRequestData request,
        CancellationToken ct)
    {
        var run = new RunLine("TodayCardHandRun", time.GetUtcNow());
        try
        {
            string line = await WriteAsync(store, new TodayCardSource(store, http, time), Sender(await NoEmailDayGate.ReadAsync(store, ct)), time, "hand run", ct, LabelsAsync);
            run.Count("written", 1).Count("mailed", 1).Came("success", "hand");
            var response = request.CreateResponse(HttpStatusCode.OK);
            response.Headers.Add("Content-Type", "text/plain; charset=utf-8");
            response.Headers.Add("Cache-Control", "no-store");
            await response.WriteStringAsync(line, ct);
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

    /// <summary>
    /// Draws the card, writes its CARD-MORE.md when it moved its reading there (TodayCard.Split), replaces TODAY.md whole, keeps its reply-draft list beside it (TodayDrafts.Path), mails it when a sender is given, reads the sent message's Gmail labels
    /// back when a reader is given (SENT is the Sent folder, INBOX is his inbox receiving it), and logs one line; the
    /// line is the answer. A mail that fails after the write leaves the card written and its log line saying so, then throws.
    /// </summary>
    public static async Task<string> WriteAsync(IMergeStore store, TodayCardSource source, IMailSender? sender, TimeProvider time, string kind, CancellationToken ct, Func<string, CancellationToken, Task<string>>? labels = null)
    {
        var inputs = await source.ReadAsync(ct);
        var rendered = TodayCard.Split(inputs);
        string card = rendered.Card;
        byte[] bytes = TrackerCsvText.Encode(card);
        // Both files are written whole before either is put in place, so a write that fails leaves the card and the reading it
        // names as they were; the reading a card past its cap moved goes in first, so the line that names it never points at nothing.
        string morePath = TodayCard.MorePath(DateOnly.FromDateTime(inputs.At));
        if (rendered.More is { } more)
        {
            await store.EnsureFolderAsync(morePath[..morePath.LastIndexOf('/')], ct);
            await store.WriteAsync(MergePaths.Temp(morePath), TrackerCsvText.Encode(more), ct);
        }
        await store.WriteAsync(Staged, bytes, ct);
        if (rendered.More is not null)
        {
            await store.ReplaceAsync(MergePaths.Temp(morePath), morePath, ct);
        }
        await store.ReplaceAsync(Staged, TodayCard.Path, ct);
        // The whole reply-draft list, so a draft the card folded away is still carried by the next one.
        await store.EnsureFolderAsync(ReplyDraft.Folder, ct);
        await store.WriteAsync(TodayDrafts.Path, TrackerCsvText.Encode(TodayDrafts.Kept(inputs)), ct);
        string head = $"{CentralClock.Local(time.GetUtcNow()):yyyy-MM-dd HH:mm:ss} {kind}: written {bytes.Length} B, {TodayCard.Minutes(card)} min{(rendered.More is null ? string.Empty : ", reading moved to " + TodayCard.MorePath(DateOnly.FromDateTime(inputs.At)))}";
        string line;
        if (sender is null)
        {
            line = head + ", not mailed (TODAY_CARD=write)";
        }
        else
        {
            try
            {
                var sent = await sender.SendAsync(new OutgoingMail(TodayMail.To, TodayCard.Subject(inputs), card, TodayMail.Html(card)), ct);
                line = $"{head}, mailed to {TodayMail.To}, gmail {sent.MessageId} thread {sent.ThreadId}";
                if (labels is not null)
                {
                    line += ", labels " + await labels(sent.MessageId, ct);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                await store.AppendAsync(Log, TrackerCsvText.Encode($"{head}, mail FAILED: {ex.GetType().Name}\r\n"), ct);
                throw;
            }
        }
        await store.AppendAsync(Log, TrackerCsvText.Encode(line + "\r\n"), ct);
        return line;
    }

    /// <summary>Whether the log holds a line for this Central day, from the timer, that says the card was mailed.</summary>
    public static async Task<bool> MailedTodayAsync(IShareReader store, DateTime local, CancellationToken ct)
    {
        if (!await store.ExistsAsync(Log, ct))
        {
            return false;
        }
        string day = local.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        return TodayParts.Lines(TrackerCsvText.Decode(await store.ReadAsync(Log, ct)))
            .Any(l => l.StartsWith(day, StringComparison.Ordinal) && l.Contains(" 07:30: ", StringComparison.Ordinal) && l.Contains(", mailed to ", StringComparison.Ordinal));
    }

    /// <summary>The switch's value: "write" and "off", any case, and everything else, unset included, "on".</summary>
    public static string Mode(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "off" => "off",
        "write" => "write",
        _ => "on",
    };

    /// <summary>The sent message's label ids, read with the same token the card was sent with.</summary>
    private Task<string> LabelsAsync(string id, CancellationToken ct) =>
        SentLabelsAsync(new GmailHttp(http, GoogleCredentials.FromEnvironment()!, time), id, ct);

    /// <summary>
    /// A sent message's label ids as Gmail holds them, read through <see cref="GmailHttp"/> (its slot and its rate retry),
    /// or why they were not read.
    /// </summary>
    /// <param name="gmail">The Gmail requests.</param>
    /// <param name="id">The sent message's id.</param>
    /// <param name="ct">The cancellation token.</param>
    public static async Task<string> SentLabelsAsync(GmailHttp gmail, string id, CancellationToken ct)
    {
        try
        {
            using var json = await gmail.GetAsync($"{GmailHttp.Api}/messages/{id}?format=minimal", ct);
            return string.Join(",", json.RootElement.GetProperty("labelIds").EnumerateArray().Select(l => l.GetString()).Order(StringComparer.Ordinal));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            return $"not read ({ex.GetType().Name})";
        }
    }

    /// <summary>The card's sender behind the no-email-day gate: the card goes to his own address, so it passes on every day.</summary>
    private IMailSender Sender(NoEmailDays days) =>
        GoogleCredentials.FromEnvironment() is { } google
            ? new NoEmailDayGate(new GmailSender(http, google, time), days, time, TodayMail.To)
            : throw new InvalidOperationException("the Google settings are not set, so the card cannot be mailed");
}
