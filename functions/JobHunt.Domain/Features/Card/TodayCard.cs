using System.Globalization;
using System.Text;

namespace JobHunt.Domain.Features.Card;

/// <summary>
/// The one card Steve reads (PLAN-AUTOHUNT rung 4): J:\TODAY.md, rewritten whole at 7:30 Central by the Function with
/// no model and mailed to him. In order: the CRITICAL sends with their full text, the essays the 6 AM run submitted,
/// the replies with each draft in full, the calls in the next 72 hours with their must-answers, the lanes, what closed
/// lanes left for him, the walls (Mondays, or when a human there has replied), one decision, the reply drafts (TodayDrafts) and the
/// rejection reads carried forward. The DARK lines of NOT-WORKING.md lead it, under the title, and beside them the calls an email cancelled or moved in the last 72 hours (CALL-CHANGES.md). Anything he has answered (ANSWERED.md) and any draft with a DO-NOT-SEND note beside it is never
/// shown. Capped at 15 minutes, held there by a fold ladder (TodayFold) spent a rung at a time. The replies hold only what needs his
/// word (TodayHandled), oldest first (TodayHistory), each led by its red flag verdict and fit line (TodayReplies); a
/// decision left for him prints once (TodayLeft), and the proposed lanes are one count that asks nothing.
/// </summary>
public static class TodayCard
{
    /// <summary>The card on the share.</summary>
    public const string Path = "TODAY.md";

    /// <summary>The hiring signal's one line, which the pounce's hourly tick writes (HiringSignal.Path).</summary>
    public const string SignalPath = "nightly/hiring-signal.md";

    /// <summary>The day's sent email reconnects, the network log's NetworkFiles.SentPath, held equal by ReconnectSendTests.</summary>
    public static string ReconnectsPath(DateOnly day) => $"networklog/sent/{day:yyyy-MM-dd}.tsv";

    /// <summary>Where the dark-lane alarm writes its lines, which the card reads first (the watch's WatchDark.Path).</summary>
    public const string NotWorkingPath = "dispatch/NOT-WORKING.md";

    /// <summary>A landed fix's line while it waits on its proof run (check_empty_runs.py writes and settles it).</summary>
    public const string WaitingPath = "dispatch/NOT-WORKING-waiting.md";

    /// <summary>
    /// "Fixed, waiting on a run: server6am invites (Wed 12/09 06:00 CST), campaign (Wed 12/09 08:00 CST)" from
    /// NOT-WORKING-waiting.md's "WAITING: &lt;what&gt;. Fix: ... Proof: &lt;run&gt;." lines, or null when none waits.
    /// </summary>
    /// <param name="waiting">NOT-WORKING-waiting.md, or empty.</param>
    public static string? WaitingLine(string waiting)
    {
        var named = new List<string>();
        foreach (string line in (waiting ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')))
        {
            int fix = line.IndexOf(". Fix: ", StringComparison.Ordinal), proof = line.IndexOf(" Proof: ", StringComparison.Ordinal);
            int cst = proof < 0 ? -1 : line.IndexOf(" CST", proof, StringComparison.Ordinal);
            if (line.StartsWith("WAITING: ", StringComparison.Ordinal) && fix > 9 && cst > proof)
            {
                named.Add($"{line[9..fix]} ({line[(proof + 8)..(cst + 4)]})");
            }
        }
        return named.Count == 0 ? null : "Fixed, waiting on a run: " + string.Join(", ", named);
    }

    /// <summary>The reconnects that did not send twice, the network log's NetworkFiles.NotWorking, held equal by ReconnectSendTests.</summary>
    public const string ReconnectNotWorkingPath = "networklog/not-working.tsv";

    /// <summary>
    /// The NOT WORKING lines of the network log's not-working file, one a line of the last seven days, in RULE 77's shape:
    /// what failed, what was tried, and the one thing that needs Steve.
    /// </summary>
    /// <param name="text">The file's text.</param>
    /// <param name="today">The card's Central day.</param>
    public static IReadOnlyList<string> ReconnectNotWorking(string text, DateOnly today) =>
        [.. (text ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r').Split('\t')).Where(f => f.Length >= 3
            && DateOnly.TryParseExact(f[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) && today.DayNumber - day.DayNumber is >= 0 and < 7)
            .Select(f => $"NOT WORKING: reconnect to {f[1]}, {(f[2].Length > 0 ? f[2] : "no company")} did not send twice. Tried: the send and one retry. Needs you: send the draft in that thread, or delete it.")];

    /// <summary>The word a dark-lane line opens with (the watch's DarkLanes.Prefix), held equal by DarkLaneTests.</summary>
    public const string DarkPrefix = "DARK: ";

    /// <summary>The DARK lines of NOT-WORKING.md, in the file's order.</summary>
    /// <param name="notWorking">The file's text.</param>
    public static IReadOnlyList<string> DarkLines(string notWorking) =>
        [.. (notWorking ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith(DarkPrefix, StringComparison.Ordinal))];

    /// <summary>The minutes of his time the card may take.</summary>
    public const int CapMinutes = 15;

    /// <summary>The words a minute the cap is counted at.</summary>
    public const int WordsAMinute = 200;

    /// <summary>The line every .md on the share opens with.</summary>
    public const string RulesFirst = "> RULES FIRST: read systemRules.md before acting on this file (MASTER RULE: if stuck or a tech glitch happens, retry, then reread the .md rules).";

    /// <summary>The subject the mail carries, which triage keeps in the inbox.</summary>
    /// <param name="at">The card's time.</param>
    public static string Subject(DateTime at) => "TODAY, " + at.ToString("ddd M/d", CultureInfo.InvariantCulture);

    /// <summary>The subject with the count of high-value roles waiting on him, so his phone shows it (RULE 76 check 8).</summary>
    /// <param name="inputs">What the card is drawn from.</param>
    public static string Subject(TodayInputs inputs) => Subject(inputs.At) + TodayUnblock.SubjectTail(inputs.Unblock);

    /// <summary>
    /// The card's text, folded rung by rung (TodayFold.Rungs, least value first) until the whole card reads in
    /// <see cref="CapMinutes"/> or less, and no further, so a thin day keeps its detail. Only a card still over the cap
    /// with every rung spent says so. On 12/10 the one fold there was left the card at 4,423 words, 22 minutes.
    /// </summary>
    /// <param name="inputs">What it is drawn from.</param>
    public static string Render(TodayInputs inputs)
    {
        var folded = new List<string>();
        string card = Draw(inputs, 0, folded);
        for (int rung = 1; rung <= TodayFold.Rungs.Count && Minutes(card) > CapMinutes; rung++)
        {
            // A rung that takes nothing off this card is not named in its header.
            if (Words(Draw(inputs, rung, folded)) < Words(card))
            {
                folded.Add(TodayFold.Rungs[rung - 1]);
            }
            card = Draw(inputs, rung, folded);
        }
        return card;
    }

    /// <summary>The card with the first <paramref name="rung"/> rungs of TodayFold.Rungs spent and none named in its header.</summary>
    /// <param name="inputs">What it is drawn from.</param>
    /// <param name="rung">How many rungs to spend, 0 for none.</param>
    public static string Draw(TodayInputs inputs, int rung) => Draw(inputs, rung, []);

    /// <summary>Minutes to read a text at <see cref="WordsAMinute"/>, at least one.</summary>
    /// <param name="text">The text.</param>
    public static int Minutes(string text) => Math.Max(1, (int)Math.Ceiling(Words(text) / (double)WordsAMinute));

    private static int Words(string text) => text.Split((char[])[' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>Every draft path the card may show: the queue's, the ones its held items keep, and the ones the carried rejection reads name.</summary>
    /// <param name="queue">The reply queue.</param>
    /// <param name="previous">TODAY.md before this card.</param>
    public static IReadOnlyList<string> DraftPaths(string queue, string previous) =>
        [.. TodayParts.Items(queue).Select(TodayReplies.Kept).Concat(TodayReads.Carried(previous).Select(TodayReads.DraftOf)).Where(p => p.Length > 0).Distinct(StringComparer.Ordinal)];

    private static string Draw(TodayInputs inputs, int rung, IReadOnlyList<string> folded)
    {
        var answered = TodayParts.Answered(inputs.Answered);
        var items = TodayParts.Items(inputs.Queue).Where(i => Shown(i, inputs, answered)).ToList();
        var everyLeft = TodayParts.Left(inputs.LeftForSteve, inputs.At).Where(s => s.Closed <= inputs.At).ToList();
        var left = everyLeft.Where(s => s.Closed > inputs.At.AddDays(-1)).ToList();
        var critical = left.SelectMany(s => s.Blocks.Where(Critical).Select(b => (s.Lane, Block: b))).Where(c => !TodayParts.IsAnswered(c.Block, answered)).ToList();
        var decisions = TodayLeft.Decisions(everyLeft, answered);
        var reads = TodayReads.Rebuild(inputs, items.Where(i => i.Section == "E").ToList(), answered);
        var body = new StringBuilder();

        body.Append("## CRITICAL sends\n\n");
        var sectionA = TodayHistory.Oldest(inputs, [.. items.Where(i => i.Section == "A")]);
        var handled = sectionA.Where(i => TodayHandled.Is(inputs, i)).ToList();
        var replies = sectionA.Where(i => !TodayHandled.Is(inputs, i)).ToList();
        var sends = TodayReplies.Sends(inputs, replies);
        TodayReplies.Critical(body, inputs, sends, rung);
        foreach (var (lane, block) in critical)
        {
            body.Append(block).Append(CultureInfo.InvariantCulture, $" ({lane})\n");
        }
        int asks = reads.Count(r => r.Contains("CRITICAL", StringComparison.Ordinal));
        if (asks > 0)
        {
            body.Append(CultureInfo.InvariantCulture, $"- {asks} feedback {(asks == 1 ? "ask" : "asks")}, each in full under Rejection reads at the end.\n");
        }
        if (sends.Count == 0 && critical.Count == 0 && asks == 0)
        {
            body.Append("- None.\n");
        }

        if (inputs.EssaysPath is not null)
        {
            body.Append(CultureInfo.InvariantCulture, $"\n## Essays the 6 AM run submitted ({inputs.EssaysPath})\n\n");
            body.Append(string.Join("\n", TodayParts.Lines(inputs.Essays).Where(l => !l.StartsWith("> RULES FIRST", StringComparison.Ordinal))).Trim()).Append('\n');
        }

        body.Append(CultureInfo.InvariantCulture, $"\n## Replies ({inputs.QueuePath ?? "no reply run of the day wrote a queue"}, section A)\n\n");
        TodayReplies.Draw(body, inputs, replies, handled, rung);

        body.Append("\n## Calls in the next 72 hours (Google Calendar; must-answers from NOTES-<COMPANY>.md)\n\n");
        Bullets(body, inputs.Calls, "No interview or call on the calendar in the next 72 hours.");

        body.Append(CultureInfo.InvariantCulture, $"\n## The lanes (dispatch/STATUS.md, {TodayParts.Written(inputs.Status) ?? "no time line"})\n\n");
        Bullets(body, TodayParts.Lanes(inputs.Status), "Nothing running, held or proposed.");

        body.Append("\n## Left for you by lanes that closed in the last 24 hours (dispatch/LEFT-FOR-STEVE.md)\n\n");
        TodayLeft.Draw(body, [.. left.Select(s => (s, (IReadOnlyList<string>)[.. s.Blocks.Where(b => !Critical(b) && !TodayParts.IsAnswered(b, answered) && !TodayLeft.ClosedRoad(b))]))], decisions, inputs, rung >= TodayFold.Quiet);

        bool monday = inputs.At.DayOfWeek == DayOfWeek.Monday;
        var walls = TodayParts.Bullets(inputs.Walls).Where(w => (monday || w.Contains("replied", StringComparison.OrdinalIgnoreCase)) && !TodayParts.IsAnswered(w, answered)).ToList();
        if (monday || walls.Count > 0)
        {
            body.Append(CultureInfo.InvariantCulture, $"\n## Walls (dispatch/WALLS.md; {(monday ? "Monday, the whole list" : "only where a human has replied")})\n\n");
            Bullets(body, walls, "None.");
        }

        body.Append("\n## One decision (dispatch/DECISION.md)\n\n");
        Bullets(body, TodayParts.Bullets(inputs.Decision).Where(d => !TodayParts.IsAnswered(d, answered)).Take(1).ToList(), "None.");

        TodayDrafts.Draw(body, TodayDrafts.Shown(inputs, answered, sectionA), rung >= TodayFold.Drafts);
        body.Append("\n## Rejection reads\n\n");
        Bullets(body, [], reads.Count == 0 ? "None." : null);
        foreach (string read in reads)
        {
            body.Append(read).Append('\n');
        }
        // The reply screen's tally closes the card: what was held back, by company and reason, and nothing to answer.
        if (TodayScreened.Line(inputs.Screened) is { } screened)
        {
            body.Append('\n').Append(screened).Append('\n');
        }
        if (TodayDeclines.Line(inputs.Declines) is { } declined)
        {
            body.Append('\n').Append(declined).Append('\n');
        }

        string text = body.ToString();
        var head = new StringBuilder();
        head.Append(RulesFirst).Append("\n\n");
        head.Append(CultureInfo.InvariantCulture, $"# TODAY, {inputs.At:dddd M/d}\n\n");
        // RULE 86 item 5: what each sending lane sent, against its cap, is the first line, ahead of everything else.
        head.Append(inputs.SentYesterday).Append("\n\n");
        // A lane the watch reads as dark, with work due or a hold on it, comes next, and beside it a booked call an email
        // cancelled or moved in the last 72 hours, so nothing built for the old call reads as live.
        foreach (string line in inputs.Dark.Concat(inputs.CallChanges))
        {
            head.Append(line).Append('\n');
        }
        if (inputs.Dark.Count + inputs.CallChanges.Count > 0)
        {
            head.Append('\n');
        }
        string top = head.ToString();
        head.Clear();
        // RULE 77 check 4: what the heal ladder could not fix is the first thing he reads, as information; then RULE 76
        // check 8's roles only he can unblock.
        var notWorking = TodayLinkedIn.NotWorking(inputs.NotWorking, inputs.LinkedIn);
        if (notWorking.Count > 0 || inputs.Waiting is not null)
        {
            // Broken first, then one line for the fixes that landed and wait on the run that proves them.
            head.Append("## NOT WORKING (dispatch/NOT-WORKING.md)\n\n").Append(string.Concat(notWorking.Select(l => $"- {l}\n")));
            head.Append(inputs.Waiting is null ? string.Empty : $"{(notWorking.Count > 0 ? "\n" : string.Empty)}{inputs.Waiting}\n").Append('\n');
        }
        head.Append(TodayLinkedIn.Section(inputs.LinkedIn));
        head.Append(TodayUnblock.FromList(inputs.UnblockList) ?? TodayUnblock.Section(inputs.Unblock)).Append(WeekCard.Section(inputs.FollowUps));
        if (inputs.Funnel.Length > 0)
        {
            head.Append(inputs.Funnel).Append("\n\n");
        }
        if (inputs.Signal.Length > 0)
        {
            head.Append(inputs.Signal).Append("\n\n");
        }
        // The reconnects that sent themselves this morning: who, where, and when, so a reply is no surprise.
        var sent = inputs.Reconnects.Split('\n').Select(l => l.Split('\t')).Where(c => c.Length >= 3 && c[1].Length > 0).ToList();
        if (sent.Count > 0)
        {
            head.Append(CultureInfo.InvariantCulture, $"## Reconnects sent ({sent.Count})\n\nFrom {ReconnectsPath(DateOnly.FromDateTime(inputs.At))}, sent by the 6 AM network pass in RECONNECT-v2.\n\n");
            foreach (var c in sent)
            {
                head.Append(CultureInfo.InvariantCulture, $"- {c[1]}, {(c[2].Length > 0 ? c[2] : "no company")}, sent {c[0]}\n");
            }
            head.Append('\n');
        }
        // The minutes are the whole card's, this line's own words with them, the same count Render holds to the cap.
        string rest = head.Append(text).ToString();
        string Said(int m) => string.Create(CultureInfo.InvariantCulture,
            $"Written {inputs.At:HH:mm} Central by the job hunt's Function, no model; each heading names the file it was read from. About {m} {(m == 1 ? "minute" : "minutes")} to read{TodayDrafts.Claim(folded)}{(m > CapMinutes ? $", over the {CapMinutes}-minute cap" : string.Empty)}.\n\n");
        return top + Said(Minutes(top + Said(Minutes(top + rest)) + rest)) + rest;
    }

    private static bool Shown(TodayItem item, TodayInputs inputs, IReadOnlyList<string> answered)
    {
        if (TodayParts.IsAnswered(item.Who + " " + item.Held, answered) || inputs.DoNotSend.Contains(item.Draft))
        {
            return false;
        }
        if (item.Draft.Length == 0)
        {
            return true;
        }
        return !inputs.Drafts.TryGetValue(item.Draft, out string? text) || !TodayParts.IsAnswered(text, answered);
    }

    private static bool Critical(string block) => block.TrimStart('-', ' ', '*').StartsWith("CRITICAL", StringComparison.Ordinal);

    private static void Bullets(StringBuilder body, IReadOnlyList<string> lines, string? none)
    {
        foreach (string line in lines)
        {
            body.Append("- ").Append(line).Append('\n');
        }
        if (lines.Count == 0 && none is not null)
        {
            body.Append("- ").Append(none).Append('\n');
        }
    }
}
