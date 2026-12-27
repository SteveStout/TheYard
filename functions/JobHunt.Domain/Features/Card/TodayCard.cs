using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Card;

/// <summary>
/// The one card Steve reads (PLAN-AUTOHUNT rung 4): J:\TODAY.md, rewritten whole at 7:30 Central by the Function with
/// no model and mailed to him. Under the SENT YESTERDAY line, the DARK lines of NOT-WORKING.md and the calls an email
/// cancelled or moved in the last 72 hours (CALL-CHANGES.md), it runs in three parts (TodayDraw): first what needs him,
/// each with its control (the NOT WORKING lines whose "Needs you:" is not nothing, the unblock list, the follow-ups, the
/// CRITICAL sends, the replies, the calls, what closed lanes left for him, the walls, one decision, the reply drafts and the
/// feedback asks); then one health line a nightly process (TodayHealth); then the reading (the NOT WORKING lines that need
/// nothing, the media ones as one line, the funnel, the signal, the reconnects, the essays, the lanes, the rejection reads
/// that ask nothing and the tallies). Anything he has answered (ANSWERED.md) and any draft with a DO-NOT-SEND note beside it
/// is never shown. Capped at 15 minutes (<see cref="Split"/>). The replies hold only what needs his
/// word (TodayHandled), oldest first (TodayHistory), each led by its red flag verdict and fit line (TodayReplies); a
/// decision left for him prints once (TodayLeft), and the proposed lanes are one count that asks nothing. An interview
/// day's card is the interview, the health lines and what expires that day (TodayInterview).
/// </summary>
public static partial class TodayCard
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
    /// The card's text (<see cref="Split"/>'s card), for a caller that writes no CARD-MORE.md.
    /// </summary>
    /// <param name="inputs">What it is drawn from.</param>
    public static string Render(TodayInputs inputs) => Split(inputs).Card;

    /// <summary>
    /// The card and, when it has one, its CARD-MORE.md. The cap is enforced, not reported: a card past
    /// <see cref="CapMinutes"/> moves everything after what needs him and the health lines to <see cref="MorePath"/> and
    /// ends with one line naming it; then the fold ladder (TodayFold.Rungs, least value first) is spent rung by rung until
    /// it reads in the cap, and no further; a card still past it moves its oldest lanes' Left for you notes there too,
    /// one lane at a time, and its last line says so. An interview day's card always moves the reading (TodayInterview).
    /// </summary>
    /// <param name="inputs">What it is drawn from.</param>
    public static TodayRendered Split(TodayInputs inputs)
    {
        var folded = new List<string>();
        bool split = TodayInterview.Is(inputs);
        var card = Draw(inputs, 0, folded, split);
        if (!split && Minutes(card.Card) > CapMinutes)
        {
            split = true;
            card = Draw(inputs, 0, folded, split);
        }
        for (int rung = 1; rung <= TodayFold.Rungs.Count && Minutes(card.Card) > CapMinutes; rung++)
        {
            // A rung that takes nothing off this card is not named in its header.
            if (Words(Draw(inputs, rung, folded, split).Card) < Words(card.Card))
            {
                folded.Add(TodayFold.Rungs[rung - 1]);
            }
            card = Draw(inputs, rung, folded, split);
        }
        // Still past the cap with every rung spent: the oldest lanes' Left for you notes move too, one lane at a time.
        int lanes = TodayDraw.Parts(inputs, TodayFold.Rungs.Count).Lanes;
        for (int keep = lanes - 1; split && keep >= 0 && Minutes(card.Card) > CapMinutes; keep--)
        {
            card = Draw(inputs, TodayFold.Rungs.Count, folded, split, keep);
        }
        return card;
    }

    /// <summary>The card with the first <paramref name="rung"/> rungs of TodayFold.Rungs spent, nothing moved and none named in its header.</summary>
    /// <param name="inputs">What it is drawn from.</param>
    /// <param name="rung">How many rungs to spend, 0 for none.</param>
    public static string Draw(TodayInputs inputs, int rung) => Draw(inputs, rung, [], false).Card;

    /// <summary>Where a card past its cap puts what is only for reading: nightly/&lt;day&gt;/CARD-MORE.md.</summary>
    /// <param name="day">The card's Central day.</param>
    public static string MorePath(DateOnly day) => $"nightly/{day:yyyy-MM-dd}/CARD-MORE.md";

    /// <summary>The pointer's opening on a card that moved only reading.</summary>
    public const string MoreReading = "More for reading, none of it needs you today";

    /// <summary>The pointer's opening on a card that moved older Left for you notes as well.</summary>
    public const string MoreLeft = "More: the older Left for you notes, then the reading";

    /// <summary>
    /// The CARD-MORE.md a card's own pointer names, as a path from the share's root, or null when it has none: only a line
    /// that opens with <see cref="MoreReading"/> or <see cref="MoreLeft"/> counts, the last when there are several, so a
    /// note on the card that names an older CARD-MORE.md is never taken for it.
    /// </summary>
    /// <param name="card">A card's text.</param>
    public static string? MoreOf(string card) =>
        MoreLine().Matches(card ?? string.Empty).LastOrDefault() is { } m
            && DateOnly.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? MorePath(day) : null;

    /// <summary>Minutes to read a text at <see cref="WordsAMinute"/>, at least one.</summary>
    /// <param name="text">The text.</param>
    public static int Minutes(string text) => Math.Max(1, (int)Math.Ceiling(Words(text) / (double)WordsAMinute));

    private static int Words(string text) => text.Split((char[])[' ', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries).Length;

    /// <summary>Every draft path the card may show: the queue's, the ones its held items keep, and the ones the carried rejection reads name.</summary>
    /// <param name="queue">The reply queue.</param>
    /// <param name="previous">TODAY.md before this card.</param>
    public static IReadOnlyList<string> DraftPaths(string queue, string previous) =>
        [.. TodayParts.Items(queue).Select(TodayReplies.Kept).Concat(TodayReads.Carried(previous).Select(TodayReads.DraftOf)).Where(p => p.Length > 0).Distinct(StringComparer.Ordinal)];

    private static TodayRendered Draw(TodayInputs inputs, int rung, IReadOnlyList<string> folded, bool split, int keep = int.MaxValue)
    {
        var body = TodayDraw.Parts(inputs, rung, keep);
        var day = DateOnly.FromDateTime(inputs.At);
        var head = new StringBuilder();
        head.Append(RulesFirst).Append("\n\n");
        head.Append(CultureInfo.InvariantCulture, $"# TODAY, {inputs.At:dddd M/d}\n\n");
        // RULE 86 item 5: what each sending lane sent, against its cap, is the first line, ahead of everything else.
        head.Append(inputs.SentYesterday).Append("\n\n");
        // A lane the watch reads as dark, with work due or a hold on it, comes next, and beside it a booked call an email
        // cancelled or moved in the last 72 hours, so nothing built for the old call reads as live.
        head.Append(string.Concat(inputs.Dark.Concat(inputs.CallChanges).Select(l => l + "\n")));
        head.Append(inputs.Dark.Count + inputs.CallChanges.Count > 0 ? "\n" : string.Empty);
        string top = head.ToString();
        var card = new StringBuilder(TodayInterview.HeldFrom(inputs) is { } held ? held + "\n\n" : string.Empty);
        string more = body.Moved + body.Rest;
        if (TodayInterview.Is(inputs))
        {
            // An interview day: the interview, the health lines, and only what expires today; the rest waits a day.
            card.Append(TodayInterview.Section(inputs)).Append(Health(inputs)).Append(TodayDraw.ExpiresToday).Append("\n\n");
            card.Append(body.Expiring.Count == 0 ? "- Nothing else expires today.\n" : string.Concat(body.Expiring.Select(e => $"- {e.TrimStart('-', ' ')}\n")));
            card.Append('\n').Append(TodayInterview.HeldLine([.. body.Needs.Where(c => c.Asks).Select(c => c.Name)])).Append("\n\n");
            more = "## Held for tomorrow's card\n\n" + string.Concat(body.Needs.Select(c => c.Text)) + "\n" + more;
        }
        else
        {
            card.Append(string.Concat(body.Needs.Select(c => c.Text))).Append('\n').Append(Health(inputs));
        }
        string moreText = $"{RulesFirst}\n\n# CARD MORE, {inputs.At:dddd M/d}: what the 07:30 card moved here, for reading\n\n{more}";
        if (split)
        {
            string what = body.Moved.Length == 0 ? MoreReading : MoreLeft;
            card.Append(CultureInfo.InvariantCulture, $"{what}: J:\\nightly\\{day:yyyy-MM-dd}\\CARD-MORE.md (about {Minutes(more)} minutes).\n");
        }
        else
        {
            card.Append(more);
        }
        // The minutes are the whole card's, this line's own words with them, the same count Render holds to the cap.
        string rest = card.ToString();
        string Said(int m) => string.Create(CultureInfo.InvariantCulture,
            $"Written {inputs.At:HH:mm} Central by the job hunt's Function, no model; each heading names the file it was read from. About {m} {(m == 1 ? "minute" : "minutes")} to read{TodayDrafts.Claim(folded)}{(m > CapMinutes ? $", over the {CapMinutes}-minute cap" : string.Empty)}.\n\n");
        return new TodayRendered(top + Said(Minutes(top + Said(Minutes(top + rest)) + rest)) + rest, split ? moreText : null);
    }

    /// <summary>The health lines' section (TodayHealth), or empty when they were not read.</summary>
    private static string Health(TodayInputs inputs) => inputs.Health is null
        ? string.Empty
        : $"{TodayHealth.Heading}\n\n{string.Concat(TodayHealth.Lines(inputs.Health, inputs.At).Select(l => $"- {l}\n"))}\n";

    [GeneratedRegex(@"^(?:" + MoreReading + "|" + MoreLeft + @"): J:\\nightly\\(\d{4}-\d{2}-\d{2})\\CARD-MORE\.md \(about \d+ minutes?\)\.", RegexOptions.Multiline)]
    private static partial Regex MoreLine();
}

/// <summary>The card and the CARD-MORE.md it moved its reading to, null when it moved nothing.</summary>
/// <param name="Card">TODAY.md's text.</param>
/// <param name="More">CARD-MORE.md's text, or null.</param>
public sealed record TodayRendered(string Card, string? More);
