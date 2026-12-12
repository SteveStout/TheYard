using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// What the invites lane leaves after its records, for the decision-maker campaign. The seat proof: every invite or InMail recorded with no
/// missing evidence has its profile, read live before the send, written back through leaders.py confirm as the seat's
/// source dated today, so a leaders-lane person held --unconfirmed gets a contact row the same morning; a row skipped
/// because the person moved is written back as moved, and the person is dropped. One "SEAT READ:" line each. The dead
/// browser: when the lane ends browser_down, or never starts because Chrome would not, every campaign row left unsent is
/// "linkedin=queued", and today's posted-contacts rows with an address are written again with FirstTouch "email", so the
/// 08:00 pass sends the Day 2 email without a Day 0. A skip that cannot change by tomorrow closes its queue block (one
/// "- Item N ... DROPPED" line, which QueueBlocks reads as closed, in a queue file the write policy lets the program
/// write): a person read as moved, whose new seat is a target only when a later queue names them, and a cold row (no role
/// cell) whose Connect asks for an email address, which no invite can reach and no InMail goes to; a paired row's email
/// gate is RULE 87's InMail and every other skip is carried as before. A dry run writes nothing and calls no helper.
/// </summary>
public static partial class InviteAfterword
{
    /// <summary>How long one person's confirm may run.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(2);

    /// <summary>Writes the seat reads, then the queued lines when the browser was down.</summary>
    /// <param name="share">The share.</param>
    /// <param name="seats">leaders.py confirm, or null where none is bound.</param>
    /// <param name="start">The invites lane's run.</param>
    /// <param name="list">Its worklist.</param>
    /// <param name="result">The model's result, or null.</param>
    /// <param name="sends">The sends recorded this run.</param>
    /// <param name="lines">The DONE note's lines.</param>
    /// <param name="ct">Stops the writes.</param>
    /// <returns>The rows closed in their queue, for the DONE note's left-out list.</returns>
    public static async Task<IReadOnlyList<Dropped>> WriteAsync(IShare share, ISeatProof? seats, LaneStart start, Worklist list, LaneResult? result, IReadOnlyList<SendRecord> sends, List<string> lines, CancellationToken ct)
    {
        if (start.Dry || start.Lane != Lane.Invites)
        {
            return [];
        }
        if (seats is not null)
        {
            foreach (SendRecord send in sends.Where(send => send.Missing.Count == 0 && send.Reported.ProfileUrl is { Length: > 0 }))
            {
                await ConfirmAsync(seats, new SeatRead(send.Reported.ProfileUrl!, start.Day, send.Reported.Person ?? send.Row.Person, send.Row.Company, false), lines, ct);
            }
            foreach (RowResult moved in (result?.Rows ?? []).Where(Moved))
            {
                WorkRow? row = list.Rows.FirstOrDefault(r => r.Row == moved.Row);
                string person = moved.Person is { Length: > 0 } named ? named : row?.Person ?? string.Empty;
                if (row is not null && person.Length > 0)
                {
                    await ConfirmAsync(seats, new SeatRead(moved.ProfileUrl ?? string.Empty, start.Day, person, row.Company, true), lines, ct);
                }
            }
        }
        if (result is { StopCondition: "browser_down" })
        {
            var sent = sends.Select(send => send.Row.Row).ToHashSet();
            await QueueAsync(share, start.Day, [.. list.Rows.Where(row => !sent.Contains(row.Row))], lines, ct);
        }
        return await CloseAsync(share, start.Day, list, result, lines, ct);
    }

    /// <summary>True when a held reason is the browser being down: Chrome would not start, or the probe after a freeze failed.</summary>
    /// <param name="held">Why the lane did not run.</param>
    public static bool BrowserDown(string held) =>
        held.Contains("Chrome would not start", StringComparison.Ordinal) || held.Contains("browser probe after it failed", StringComparison.Ordinal);

    /// <summary>
    /// The dead browser's half: one "linkedin=queued" line for each row left unsent, then today's posted-contacts rows with
    /// an address written again with FirstTouch "email", one line each.
    /// </summary>
    /// <param name="share">The share.</param>
    /// <param name="day">The Central day.</param>
    /// <param name="unsent">The rows the browser never reached; empty when the lane did not start.</param>
    /// <param name="lines">The DONE note's lines.</param>
    /// <param name="ct">Stops the writes.</param>
    public static async Task QueueAsync(IShare share, DateOnly day, IReadOnlyList<WorkRow> unsent, List<string> lines, CancellationToken ct)
    {
        lines.AddRange(unsent.Select(row => $"linkedin=queued: {row.Person}, {row.Company}; the browser was down."));
        string path = CampaignContacts.PostedFile(day);
        string today = await share.ExistsAsync(path, ct) ? await share.ReadAsync(path, ct) : string.Empty;
        IReadOnlyList<string> email = CampaignContacts.EmailFirst(today);
        if (email.Count == 0)
        {
            lines.Add("linkedin=queued: no posted contact of today has an address, so no Day 2 email goes without its Day 0.");
            return;
        }
        string head = today.Length == 0 ? CampaignContacts.Header + "\n" : today.EndsWith('\n') ? string.Empty : "\n";
        await share.AppendAsync(path, head + string.Concat(email.Select(row => row + "\n")), ct);
        lines.AddRange(email.Select(row => row.Split('\t')).Select(cells => $"linkedin=queued: {cells[5]}, {cells[0]}; first_touch=email written to {path}, so the 08:00 pass sends the Day 2 email."));
    }

    private static bool Moved(RowResult row) =>
        row.Outcome == "skipped" && row.Reason?.Contains("moved", StringComparison.OrdinalIgnoreCase) == true;

    /// <summary>Why a skipped row's queue block closes for good, or null when the row is carried.</summary>
    private static string? Closes(RowResult result, WorkRow row) =>
        Moved(result) ? $"moved ({OneLine(result.Reason!)})"
        : result.Outcome is "skipped" or "blocked" && row.Role.Length == 0 && EmailGate().IsMatch(result.Reason ?? string.Empty) ? "Connect asks for an email address and the row has no role cell, so no InMail"
        : null;

    /// <summary>
    /// Closes each queue block whose row was skipped for good with one "- Item N ... DROPPED" line in its queue file, and
    /// gives the closed rows for the left-out list; a row out of a file the program may not write stays carried, named.
    /// </summary>
    private static async Task<IReadOnlyList<Dropped>> CloseAsync(IShare share, DateOnly day, Worklist list, LaneResult? result, List<string> lines, CancellationToken ct)
    {
        var closed = new List<Dropped>();
        var ends = (result?.Rows ?? [])
            .Select(answer => (Answer: answer, Row: list.Rows.FirstOrDefault(row => row.Row == answer.Row)))
            .Where(end => end.Row is not null && end.Row.Source.StartsWith("QUEUE-", StringComparison.Ordinal) && end.Row.Source.Contains(':') && Closes(end.Answer, end.Row) is not null);
        foreach (var file in ends.GroupBy(end => end.Row!.Source[..end.Row.Source.LastIndexOf(':')], StringComparer.Ordinal))
        {
            string path = $"linkedin-proof/{file.Key}";
            if (!WritePolicy.Allowed(path) || !await share.ExistsAsync(path, ct))
            {
                lines.AddRange(file.Select(end => $"NOT CLOSED: {Who(end.Answer, end.Row!)}, {end.Row!.Company}: {(Moved(end.Answer) ? "moved" : "email-gated")}, but the program may not write {path}, so the row stays carried."));
                continue;
            }
            IReadOnlyList<QueueBlock> blocks = QueueBlocks.All(file.Key, await share.ReadAsync(path, ct));
            var text = new StringBuilder();
            foreach ((RowResult answer, WorkRow? row) in file)
            {
                if (blocks.FirstOrDefault(block => block.Source == row!.Source) is not { } block)
                {
                    continue;
                }
                string why = Closes(answer, row!)!, who = Who(answer, row!);
                text.Append(CultureInfo.InvariantCulture, $"- Item {block.Number} ({(who.Length > 0 ? who + ", " : string.Empty)}{row!.Company}): DROPPED, {why}, closed by the 6 AM program {day:yyyy-MM-dd} so it is not offered again\n");
                closed.Add(new Dropped($"{who} {row.Company}".Trim(), $"{why}; closed in its queue ({file.Key} item {block.Number}), not offered again"));
            }
            if (text.Length > 0)
            {
                await share.AppendAsync(path, "\n" + text, ct);
            }
        }
        return closed;
    }

    private static string Who(RowResult answer, WorkRow row) => row.Person.Length > 0 ? row.Person : OneLine(answer.Person ?? string.Empty);

    private static string OneLine(string text) => string.Join(' ', text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)).Trim();

    [GeneratedRegex(@"\bconnect\b.*\be-?mail\b|\be-?mail[- ]gated\b", RegexOptions.IgnoreCase)]
    private static partial Regex EmailGate();

    private static async Task ConfirmAsync(ISeatProof seats, SeatRead read, List<string> lines, CancellationToken ct)
    {
        string answer;
        using (var limit = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            limit.CancelAfter(Limit);
            try
            {
                answer = await seats.ConfirmAsync(read, limit.Token);
            }
            catch (Exception failure) when (failure is OperationCanceledException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                answer = $"leaders.py confirm stopped: {failure.GetType().Name}";
            }
        }
        lines.Add($"SEAT READ: {read.Person}, {read.Company}: {read.Mark}; {answer.Trim()}.");
    }
}
