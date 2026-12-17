using JobHunt.Application.Features.Outcomes;
using JobHunt.Infrastructure.Features.Outcomes;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace JobHunt.Functions;

// #region summary
/// <summary>
/// Reads the inbox every five minutes, from two past the hour so it never fires with the ATS sweep at :20 and :50, for a
/// message a person wrote on a job thread, one whose writer's address or work
/// domain a tracker row holds, and queues one dispatcher item for
/// each that writes a draft reply in Steve's voice to the share and one line on TODAY.md (ReplyDrafts). When POUNCE_RUN
/// says live it puts each written draft into its thread's Gmail drafts with the network log's draft writer, which has no
/// send. Then, live only, it places the requests sessions wrote to the drop folder outbox/drafts (DraftDropPass), each
/// once, with the same writer. The draft waits for Steve's own "send"; only a decided no in DECLINE-v2 sends itself, and
/// only with REPLY_DECLINE on (ReplyDeclines). Last, live only and at the first firing of each hour, the draft sweep
/// (DraftSweepPass) retires the Gmail drafts the Function placed itself that are dead and nobody edited.
/// </summary>
// #endregion summary
/// <remarks>
/// POUNCE_RUN picks the mode: "off" reads and writes nothing, "live" places the drafts in Gmail, anything else, unset
/// included, queues items whose draft stays on the share and in the DONE note. It needs the Gmail client settings the
/// ATS sweep uses; without them the pass is blocked and says so. No model runs here. Once jobhunt.ReplyDrafts exists on
/// the campaign's database (CAMPAIGN_SQL) the rows decide and the run line gains rows, mismatch and sql_error; until
/// then, and for a pass whose SQL fails, the files decide. Every run line says share_calls, the calls the pass made to
/// the share, so a pass that starts asking it for every file again is seen on the next line. REPLY_SCREEN picks the
/// reply screen's mode (ReplyScreen): "on" holds a screened message back and archives it; anything else, unset included,
/// is shadow, which writes what it would screen to inbox-pass/would-screen and changes nothing; the run line counts
/// screened or would_screen. CALL_WATCH picks the call watch's mode (CallWatchPass): "on" mails Steve's own address a
/// booked call an email cancelled or moved, deletes the Function's own untouched drafts to that person and rows it;
/// anything else, unset included, is shadow, which writes dispatch/CALL-CHANGES.md and the would-mail text only; the run
/// line counts call_changes or would_call_changes. REPLY_DECLINE picks the decided nos' mode (ReplyDeclines): "on", with
/// POUNCE_RUN live, sends a polite no the rules decide in DECLINE-v2 through the gated sender and reads it back in Sent;
/// anything else is shadow, which writes the would-send and drafts as before; the run line counts declined or
/// would_decline. LINKEDIN_DECLINE picks the LinkedIn half's mode the same way: "on", with POUNCE_RUN live, queues a
/// LinkedIn polite no in POLITENO-v1 for the box's sending lane (inbox-pass/linkedin-declines); anything else is shadow.
/// LOWBALL_REPLY adds the below-range replies (class B, LOWBALL-v2 on email, v1 on LinkedIn) on a channel that is on; anything else is shadow.
/// MARK_READ_ON_DECLINE marks the message an emailed no answered read and labels its thread "Polite no sent", after the send is read back;
/// anything else is shadow, which only logs what it would mark.
/// LINKEDIN_INBOX_READ picks the second LinkedIn source: "on", with POUNCE_RUN live, queues a decline-only item for an unread conversation the
/// box read and spooled (inbox-pass/linkedin-inbox); anything else is shadow, which lists it in inbox-pass/would-inbox; the run line counts inbox_queued or would_inbox.
/// DRAFT_SWEEP picks the sweep's mode (DraftSweep): "on" deletes a dead draft; anything else, unset
/// included, is shadow, which writes inbox-pass/would-retire/&lt;day&gt;.tsv and deletes nothing; the run line counts retired
/// or would_retire, kept, gone and sweep_failed on the hour's firing. With CALL_WATCH on, OUTCOMES on and CAMPAIGN_SQL set, a cancel whose
/// words say the role ended also drops one line in outcomes/inbox/ for the outcomes pass's next hourly ingest (OutcomeHandoff).
/// </remarks>
public sealed class ReplyDraftTimer(IMergeStore store, IHttpClientFactory http, TimeProvider time, ILogger<ReplyDraftTimer> log)
{
    /// <summary>Whether the table is there, asked once a process and once an hour while it is not.</summary>
    private static readonly ReplyDraftSwitch Table = new(TimeSpan.FromHours(1));

    /// <summary>Set once a pass with the rows on has given every open marker its row; that listing is needed once a process.</summary>
    private static bool backfilled;

    /// <summary>One firing: with the switch not off, one reply pass and its run line.</summary>
    [Function("ReplyDraft")]
    public async Task RunAsync([TimerTrigger("0 2-59/5 * * * *")] TimerInfo timer, CancellationToken ct)
    {
        var run = new RunLine("ReplyDraft", time.GetUtcNow());
        try
        {
            string mode = PounceHandoff.Mode(Environment.GetEnvironmentVariable("POUNCE_RUN"));
            if (mode == PounceHandoff.Off)
            {
                run.Came("unchanged", "switch_off");
                return;
            }
            if (GoogleCredentials.FromEnvironment() is not { } google)
            {
                run.Came("blocked", "no_gmail");
                return;
            }
            var gmailDrafts = mode == PounceHandoff.Live ? new GmailDrafts(http, google, time) : null;
            IReplyDraftWriter? drafts = gmailDrafts is null ? null : new ThreadDrafts(gmailDrafts);
            var (rows, probeError) = await RowsAsync(ct);
            var share = new CountingStore(store);
            var gmail = new GmailInbox(http, google, time);
            bool screenOn = ReplyScreen.Mode(Environment.GetEnvironmentVariable(ReplyScreen.Setting)) == ReplyScreen.On;
            // The call watch: on mails his own address through the card's sender behind the no-email-day gate (his own
            // address passes it) and deletes only with the live draft writer; shadow writes what it would do.
            bool watchOn = CallChange.Mode(Environment.GetEnvironmentVariable(CallChange.Setting)) == CallChange.On;
            var calls = new CallWatchPass(share, new GoogleCallCalendar(http), watchOn)
            {
                Mail = watchOn ? new NoEmailDayGate(new GmailSender(http, google, time), await NoEmailDayGate.ReadAsync(store, ct), time, HumanMail.Steve) : null,
                Drafts = gmailDrafts is null ? null : new WatchDrafts(gmailDrafts),
                Outcomes = watchOn ? Handoff(share) : null,
            };
            // A decided no sends only with the live draft writer too, through the same no-email-day gate; shadow is handed no sender.
            bool declineOn = DeclineLedger.Mode(Environment.GetEnvironmentVariable(DeclineLedger.Setting)) == DeclineLedger.On && gmailDrafts is not null;
            var sender = declineOn ? new GmailSender(http, google, time) : null;
            var declines = new ReplyDeclines(share, gmail, declineOn)
            {
                LinkedInOn = DeclineLedger.Mode(Environment.GetEnvironmentVariable(DeclineLedger.LinkedInSetting)) == DeclineLedger.On && gmailDrafts is not null,
                LowballOn = DeclineLedger.Mode(Environment.GetEnvironmentVariable(ReplyDeclines.LowballSetting)) == DeclineLedger.On,
                Mail = sender is null ? null : new NoEmailDayGate(sender, await NoEmailDayGate.ReadAsync(store, ct), time, HumanMail.Steve),
                SentBox = sender,
                Marks = sender is not null && DeclineLedger.Mode(Environment.GetEnvironmentVariable(DeclineLedger.MarkSetting)) == DeclineLedger.On ? new DeclineMarks(gmailDrafts!) : null,
            };
            bool inboxOn = DeclineLedger.Mode(Environment.GetEnvironmentVariable(InboxRead.Setting)) == DeclineLedger.On;
            var pass = await new ReplyDrafts(share, gmail, drafts, time) { InboxOn = inboxOn, Rows = rows, Backfill = rows is not null && !backfilled, ScreenOn = screenOn, Archive = gmail, Calls = calls, Declines = declines }.RunAsync(ct);
            backfilled |= rows is { Broken: false };
            // After the reply drafts are placed, the drop folder's requests, live only: one listing a pass.
            var drop = await new DraftDropPass(share, gmail, gmailDrafts is null ? null : new DropDrafts(gmailDrafts)).RunAsync(time.GetUtcNow(), ct);
            // Then the Function's own dead drafts, live only and once an hour: deleted with DRAFT_SWEEP on, else written as would-retire.
            bool sweepOn = DraftSweep.Mode(Environment.GetEnvironmentVariable(DraftSweep.Setting)) == DraftSweep.On;
            var sweep = gmailDrafts is not null && DraftSweep.Due(time.GetUtcNow())
                ? await new DraftSweepPass(share, gmail, new WatchDrafts(gmailDrafts), sweepOn) { Rows = rows }.RunAsync(time.GetUtcNow(), ct) : null;
            if (rows?.FirstError is { } failed)
            {
                log.LogWarning(failed, "reply drafts: a SQL call failed, so this firing decided from its files");
            }
            run.Count("share_calls", share.Calls).Count("read", pass.Read).Count("waiting", pass.Waiting).Count("queued", pass.Queued).Count("already", pass.Already).Count("placed", pass.Placed).Count("skipped", pass.Skipped).Count(screenOn ? "screened" : "would_screen", pass.Screened).Count(watchOn ? "call_changes" : "would_call_changes", pass.CallChanges).Count(declineOn ? "declined" : "would_decline", pass.Declined).Count("marked", declines.Marked).Count(inboxOn && drafts is not null ? "inbox_queued" : "would_inbox", pass.Inbox);
            if (gmailDrafts is not null)
            {
                run.Count("drop_placed", drop.Placed).Count("drop_refused", drop.Refused).Count("drop_deleted", drop.Deleted).Count("drop_wrapped", drop.Wrapped);
            }
            if (sweep is not null)
            {
                run.Count(sweepOn ? "retired" : "would_retire", sweep.Retired).Count("kept", sweep.Kept).Count("gone", sweep.Gone).Count("sweep_failed", sweep.Failed);
            }
            if (rows is not null || probeError > 0)
            {
                run.Count("rows", pass.Rows).Count("mismatch", pass.Mismatch).Count("sql_error", pass.SqlError + probeError);
            }
            run.Came(pass.Queued + pass.Placed + drop.Placed > 0 ? "success" : "unchanged");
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

    /// <summary>The rows beside the files when the table is there, and 1 when asking SQL failed; a failure never stops the pass.</summary>
    private async Task<(ReplyDraftLedger? Rows, int ProbeError)> RowsAsync(CancellationToken ct)
    {
        string? sql = Environment.GetEnvironmentVariable("CAMPAIGN_SQL");
        if (string.IsNullOrWhiteSpace(sql))
        {
            return (null, 0);
        }
        var table = new SqlReplyDraftRows(sql);
        try
        {
            return (await Table.PresentAsync(table.ReadyAsync, time.GetUtcNow(), ct) ? new ReplyDraftLedger(table) : null, 0);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogWarning(ex, "reply drafts: the rows' table could not be asked for; the pass runs on its files");
            return (null, 1);
        }
    }

    /// <summary>The outcomes pass's hand-off when OUTCOMES is on and CAMPAIGN_SQL is set; null otherwise, so a cancel waits for the daily model step.</summary>
    private WatchOutcomes? Handoff(IMergeStore share) =>
        OutcomesTimer.Mode(Environment.GetEnvironmentVariable("OUTCOMES")) == OutcomeMode.On && Environment.GetEnvironmentVariable("CAMPAIGN_SQL") is { Length: > 0 } sql
            ? new WatchOutcomes(new OutcomeHandoff(new SqlOutcomeStore(sql), share, time)) : null;

    /// <summary>The outcomes pass's hand-off as the call watch asks it: one line in outcomes/inbox/, or none.</summary>
    private sealed class WatchOutcomes(OutcomeHandoff handoff) : ICallOutcomes
    {
        /// <inheritdoc />
        public async Task<bool> CancelledAsync(InboxMessage message, bool booked, CancellationToken ct) => await handoff.CancelAsync(message, booked, ct) is not null;
    }

    /// <summary>The network log's draft writer as the reply pass asks it: one draft, its plain and HTML parts, into the thread, nothing sent.</summary>
    private sealed class ThreadDrafts(IDraftWriter drafts) : IReplyDraftWriter
    {
        /// <inheritdoc />
        public async Task<string> CreateDraftAsync(ThreadReply reply, ReplyMail mail, CancellationToken ct) =>
            (await drafts.CreateDraftAsync(new DraftMail(reply.Thread, reply.To, reply.Subject, mail.Text, mail.Html, Header(reply.InReplyTo), Header(reply.References)), ct)).DraftId;

        private static string? Header(string value) => value.Length == 0 ? null : value;
    }

    /// <summary>The network log's label and read mark as the decided nos ask them: one thread labelled, one message read, nothing sent or archived.</summary>
    private sealed class DeclineMarks(GmailDrafts drafts) : IDeclineMarks
    {
        /// <inheritdoc />
        public Task<bool> MarkAsync(string messageId, string threadId, string label, CancellationToken ct) => drafts.MarkAnsweredAsync(messageId, threadId, label, ct);
    }

    /// <summary>The network log's drafts as the call watch asks them: the list to a person, a read-back and a delete, nothing sent.</summary>
    private sealed class WatchDrafts(GmailDrafts drafts) : ICallDrafts
    {
        /// <inheritdoc />
        public async Task<IReadOnlyList<DraftSeen>> ToAsync(string address, CancellationToken ct) =>
            [.. (await drafts.DraftsToAsync(address, ct)).Select(d => new DraftSeen(d.DraftId, d.ThreadId, d.Snippet, d.At))];

        /// <inheritdoc />
        public Task<string?> ReadHtmlAsync(string draftId, CancellationToken ct) => drafts.ReadHtmlAsync(draftId, ct);

        /// <inheritdoc />
        public Task DeleteDraftAsync(string draftId, CancellationToken ct) => drafts.DeleteDraftAsync(draftId, ct);
    }

    /// <summary>The network log's draft writer as the drop folder asks it: a draft, its read-back and a delete, nothing sent.</summary>
    private sealed class DropDrafts(IDraftWriter drafts) : IDropDraftWriter
    {
        /// <inheritdoc />
        public Task<(string DraftId, string MessageId)> CreateDraftAsync(ThreadReply reply, ReplyMail mail, CancellationToken ct) =>
            drafts.CreateDraftAsync(new DraftMail(reply.Thread, reply.To, reply.Subject, mail.Text, mail.Html, Header(reply.InReplyTo), Header(reply.References)), ct);

        /// <inheritdoc />
        public Task<string?> ReadHtmlAsync(string draftId, CancellationToken ct) => drafts.ReadHtmlAsync(draftId, ct);

        /// <inheritdoc />
        public Task DeleteDraftAsync(string draftId, CancellationToken ct) => drafts.DeleteDraftAsync(draftId, ct);

        private static string? Header(string value) => value.Length == 0 ? null : value;
    }
}
