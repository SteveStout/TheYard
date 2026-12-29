// The card's body in its two halves: what needs Steve, each part with its exact control, and what is only for reading.
// TodayCard puts the health lines between them and moves the reading half to CARD-MORE.md when the card passes its cap.
using System.Globalization;
using System.Text;

namespace JobHunt.Domain.Features.Card;

/// <summary>One part of the card that needs him: its name for the held line, its text, and whether it holds anything.</summary>
/// <param name="Name">What the held line calls it.</param>
/// <param name="Text">Its text, heading and all, or empty.</param>
/// <param name="Asks">Whether it holds anything he acts on.</param>
public sealed record TodayChunk(string Name, string Text, bool Asks);

/// <summary>The card's body: the parts that need him (<see cref="Needs"/>) and the part for reading only (<see cref="Rest"/>).</summary>
/// <param name="Needs">In the card's order: the NOT WORKING lines that need him, LinkedIn, the unblock list, the follow-ups, the CRITICAL sends, the replies, the calls, Left for you, the walls, the one decision, the reply drafts and the rejection reads that ask.</param>
/// <param name="Rest">The NOT WORKING lines that need nothing (the media ones as one line), the funnel, the hiring signal, the reconnects, the essays, the lanes, the rejection reads that ask nothing and the tallies.</param>
/// <param name="Expiring">The blocks among the parts that need him whose own words give today as their deadline.</param>
/// <param name="Lanes">How many lanes' Left for you sections have a block to show, to keep or move.</param>
/// <param name="Moved">The oldest Left for you sections moved past the cap, with their heading, or empty.</param>
public sealed record TodayBody(IReadOnlyList<TodayChunk> Needs, string Rest, IReadOnlyList<string> Expiring, int Lanes = 0, string Moved = "");

/// <summary>Draws the card's body from its inputs, a fold ladder rung at a time (TodayFold).</summary>
public static class TodayDraw
{
    /// <summary>The heading over the NOT WORKING lines that need nothing.</summary>
    public const string Informational = "## NOT WORKING, needs nothing from you (dispatch/NOT-WORKING.md)";

    /// <summary>The heading over the rejection reads that ask nothing, which TodayReads.Carried carries like the others.</summary>
    public const string QuietReads = TodayReads.Heading + ", asking nothing";

    /// <summary>The heading over an interview day's actions that expire that day, the last on its card.</summary>
    public const string ExpiresToday = "## Expires today";

    /// <summary>The heading over the Left for you sections a card still past its cap moved to CARD-MORE.md, oldest first.</summary>
    public const string MovedLeft = "## Left for you, moved here past the cap (dispatch/LEFT-FOR-STEVE.md)";

    /// <summary>The body with the first <paramref name="rung"/> rungs spent and only the newest <paramref name="keep"/> lanes' Left for you sections on the card.</summary>
    /// <param name="inputs">What it is drawn from.</param>
    /// <param name="rung">How many rungs of TodayFold.Rungs to spend.</param>
    /// <param name="keep">How many lanes' Left for you sections, newest first, stay on the card; the older ones move (<see cref="TodayBody.Moved"/>).</param>
    public static TodayBody Parts(TodayInputs inputs, int rung, int keep = int.MaxValue)
    {
        var answered = TodayParts.Answered(inputs.Answered);
        var items = TodayParts.Items(inputs.Queue).Where(i => Shown(i, inputs, answered)).ToList();
        var everyLeft = TodayParts.Left(inputs.LeftForSteve, inputs.At).Where(s => s.Closed <= inputs.At).ToList();
        var left = everyLeft.Where(s => s.Closed > inputs.At.AddDays(-TodayInterview.LeftDays(inputs))).ToList();
        var critical = left.SelectMany(s => s.Blocks.Where(Critical).Select(b => (s.Lane, Block: b))).Where(c => !TodayParts.IsAnswered(c.Block, answered)).ToList();
        var decisions = TodayLeft.Decisions(everyLeft, answered);
        var reads = TodayReads.Rebuild(inputs, items.Where(i => i.Section == "E").ToList(), answered);
        var asking = reads.Where(r => r.Contains("CRITICAL", StringComparison.Ordinal)).ToList();
        var (broken, nothing) = TodayMedia.Split(TodayLinkedIn.NotWorking(inputs.NotWorking, inputs.LinkedIn));
        var needs = new List<TodayChunk>();
        var body = new StringBuilder();

        if (broken.Count > 0)
        {
            needs.Add(new("NOT WORKING lines that need you", "## NOT WORKING (dispatch/NOT-WORKING.md)\n\n" + string.Concat(broken.Select(l => $"- {l}\n")) + "\n", true));
        }
        string linkedIn = TodayLinkedIn.Section(inputs.LinkedIn);
        needs.Add(new("the LinkedIn hookup", linkedIn, linkedIn.Length > 0));
        string unblock = TodayUnblock.FromList(inputs.UnblockList) ?? TodayUnblock.Section(inputs.Unblock);
        needs.Add(new("the unblock list", unblock, unblock.Length > 0));
        string followUps = WeekCard.Section(inputs.FollowUps);
        needs.Add(new("the follow-ups waiting on your tap", followUps, followUps.Length > 0));
        string cold = ColdCard.Section(inputs.ColdFollowUps, inputs.Tracker);
        needs.Add(new("the cold follow-ups", cold, cold.Length > 0));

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
        if (asking.Count > 0)
        {
            body.Append(CultureInfo.InvariantCulture, $"- {asking.Count} feedback {(asking.Count == 1 ? "ask" : "asks")}, each in full under Rejection reads below.\n");
        }
        bool any = sends.Count + critical.Count + asking.Count > 0;
        if (!any)
        {
            body.Append("- None.\n");
        }
        needs.Add(Take(body, $"the CRITICAL sends ({sends.Count + critical.Count})", any));

        body.Append(CultureInfo.InvariantCulture, $"\n## Replies ({inputs.QueuePath ?? "no reply run of the day wrote a queue"}, section A)\n\n");
        TodayReplies.Draw(body, inputs, replies, handled, rung);
        needs.Add(Take(body, $"the replies ({replies.Count})", replies.Count > 0));

        body.Append("\n## Calls in the next 72 hours (Google Calendar; must-answers from NOTES-<COMPANY>.md)\n\n");
        bool unread = TodayInterview.CalendarUnread(inputs.Calls);
        Bullets(body, [.. inputs.Calls.Select(c => unread ? $"{TodayInterview.Unread} ({c})" : c)], TodayInterview.Unread);
        needs.Add(Take(body, "the calls", inputs.Calls.Count > 0));

        body.Append("\n## Left for you by lanes that closed in the last 24 hours (dispatch/LEFT-FOR-STEVE.md)\n\n");
        var leftBlocks = left.Select(s => (s, (IReadOnlyList<string>)[.. s.Blocks.Where(b => !Critical(b) && !TodayParts.IsAnswered(b, answered) && !TodayLeft.ClosedRoad(b))])).ToList();
        // Only a lane with a block left to show counts, so the moved count is the notes he would have read.
        int cut = 0, kept = 0;
        for (int i = leftBlocks.Count - 1; i >= 0; i--)
        {
            if (leftBlocks[i].Item2.Count > 0 && ++kept > keep)
            {
                cut = i + 1;
                break;
            }
        }
        // Each part keeps its own closers, but a decision is settled across both, the card's lanes first: one closed as its
        // default is closed in the moved notes too, and one the card prints is not printed again under an older lane.
        var (open, ended) = TodayLeftClosers.Closers(leftBlocks[cut..], inputs);
        var (openMoved, endedMoved) = TodayLeftClosers.Closers(leftBlocks[..cut], inputs);
        var (sections, closed) = TodayLeft.Shown([.. open, .. openMoved], decisions);
        var older = openMoved.Select(o => o.Section).ToHashSet(ReferenceEqualityComparer.Instance);
        var shown = sections.Where(s => !older.Contains(s.Section)).ToList();
        var shownMoved = sections.Where(s => older.Contains(s.Section)).ToList();
        TodayLeft.Draw(body, shown, closed, ended, rung >= TodayFold.Quiet);
        var moved = new StringBuilder();
        if (cut > 0)
        {
            TodayLeft.Draw(moved, shownMoved, [], endedMoved, rung >= TodayFold.Quiet);
            // The count and the names are the lanes the moved part prints, so the line never names a note he will not find.
            var names = moved.ToString().Split('\n').Where(l => l.StartsWith("### ", StringComparison.Ordinal))
                .Select(l => l[4..(l.LastIndexOf(", closed ", StringComparison.Ordinal) is var at and > 4 ? at : l.Length)]).ToList();
            string listed = string.Join(", ", names.Take(5)) + (names.Count > 5 ? $" and {names.Count - 5} more" : string.Empty);
            body.Append(names.Count == 0 ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"- {names.Count} older lane {(names.Count == 1 ? "note" : "notes")} moved past the cap to CARD-MORE.md: {listed}.\n"));
            string drawn = moved.ToString();
            moved.Clear().Append(names.Count == 0 ? string.Empty : $"{MovedLeft}\n\n{drawn}\n");
        }
        needs.Add(Take(body, "Left for you", sections.Any(l => l.Blocks.Any(b => !TodayLeft.AsksNothing(b)))));

        // The whole list is Monday's; a Monday interview held it, so the Tuesday after shows it whole instead.
        bool heldMonday = TodayInterview.HeldYesterday(inputs) && inputs.At.AddDays(-1).DayOfWeek == DayOfWeek.Monday;
        bool monday = inputs.At.DayOfWeek == DayOfWeek.Monday || heldMonday;
        var walls = TodayParts.Bullets(inputs.Walls).Where(w => (monday || w.Contains("replied", StringComparison.OrdinalIgnoreCase)) && !TodayParts.IsAnswered(w, answered)).ToList();
        if (monday || walls.Count > 0)
        {
            body.Append(CultureInfo.InvariantCulture, $"\n## Walls (dispatch/WALLS.md; {(heldMonday ? "the whole list, held from Monday" : monday ? "Monday, the whole list" : "only where a human has replied")})\n\n");
            Bullets(body, walls, "None.");
            needs.Add(Take(body, "the walls", walls.Count > 0));
        }

        body.Append("\n## One decision (dispatch/DECISION.md)\n\n");
        var decision = TodayParts.Bullets(inputs.Decision).Where(d => !TodayParts.IsAnswered(d, answered)).Take(1).ToList();
        Bullets(body, decision, "None.");
        needs.Add(Take(body, "the one decision", decision.Count > 0));

        var drafts = TodayDrafts.Shown(inputs, answered, sectionA);
        TodayDrafts.Draw(body, drafts, rung >= TodayFold.Drafts);
        needs.Add(Take(body, $"the reply drafts ({drafts.Count})", drafts.Count > 0));
        if (asking.Count > 0)
        {
            body.Append('\n').Append(TodayReads.Heading).Append("\n\n").Append(string.Concat(asking.Select(r => r + "\n")));
            needs.Add(Take(body, $"the feedback asks ({asking.Count})", true));
        }

        // What expires is read from every part that needs him as the card draws it, so each block keeps its control; Left for
        // you is read as settled (nothing closed comes back, its closed lines need nothing), and the calls are the interview's own section.
        var needsText = needs.Where(c => c.Name is not ("Left for you" or "the calls")).Select(c => c.Text).SelectMany(t => t.Split('\n'));
        // A reply that points at its CRITICAL send is that send drawn twice, so only the send is read.
        var blocks = TodayParts.Blocks(needsText).Where(b => !b.StartsWith('#') && !b.Contains(" is CRITICAL send ", StringComparison.Ordinal))
            .Concat(sections.SelectMany(s => s.Blocks)).Distinct(StringComparer.Ordinal);
        var expiring = TodayInterview.Expiring(inputs, blocks);
        return new TodayBody(needs, Rest(inputs, nothing, [.. reads.Except(asking)]), expiring, leftBlocks.Count(l => l.Item2.Count > 0), moved.ToString());
    }

    private static string Rest(TodayInputs inputs, IReadOnlyList<string> nothing, IReadOnlyList<string> quietReads)
    {
        var rest = new StringBuilder();
        if (nothing.Count > 0 || inputs.Waiting is not null)
        {
            rest.Append(Informational).Append("\n\n").Append(string.Concat(nothing.Select(l => $"- {l}\n")));
            rest.Append(inputs.Waiting is null ? string.Empty : $"{(nothing.Count > 0 ? "\n" : string.Empty)}{inputs.Waiting}\n").Append('\n');
        }
        foreach (string line in new[] { inputs.Funnel, inputs.Signal }.Where(l => l.Length > 0))
        {
            rest.Append(line).Append("\n\n");
        }
        // The reconnects that sent themselves this morning: who, where, and when, so a reply is no surprise.
        var sent = inputs.Reconnects.Split('\n').Select(l => l.Split('\t')).Where(c => c.Length >= 3 && c[1].Length > 0).ToList();
        if (sent.Count > 0)
        {
            rest.Append(CultureInfo.InvariantCulture, $"## Reconnects sent ({sent.Count})\n\nFrom {TodayCard.ReconnectsPath(DateOnly.FromDateTime(inputs.At))}, sent by the 6 AM network pass in RECONNECT-v2.\n\n");
            rest.Append(string.Concat(sent.Select(c => $"- {c[1]}, {(c[2].Length > 0 ? c[2] : "no company")}, sent {c[0]}\n"))).Append('\n');
        }
        if (inputs.EssaysPath is not null)
        {
            rest.Append(CultureInfo.InvariantCulture, $"## Essays the 6 AM run submitted ({inputs.EssaysPath})\n\n");
            rest.Append(string.Join("\n", TodayParts.Lines(inputs.Essays).Where(l => !l.StartsWith("> RULES FIRST", StringComparison.Ordinal))).Trim()).Append("\n\n");
        }
        rest.Append(CultureInfo.InvariantCulture, $"## The lanes (dispatch/STATUS.md, {TodayParts.Written(inputs.Status) ?? "no time line"})\n\n");
        Bullets(rest, TodayParts.Lanes(inputs.Status), "Nothing running, held or proposed.");
        rest.Append('\n').Append(QuietReads).Append("\n\n");
        Bullets(rest, [], quietReads.Count == 0 ? "None." : null);
        rest.Append(string.Concat(quietReads.Select(r => r + "\n")));
        // The reply screen's tally closes the card: what was held back, by company and reason, and nothing to answer.
        foreach (string? line in new[] { TodayScreened.Line(inputs.Screened), TodayDeclines.Line(inputs.Declines) })
        {
            rest.Append(line is null ? string.Empty : $"\n{line}\n");
        }
        return rest.ToString();
    }

    private static TodayChunk Take(StringBuilder body, string name, bool asks)
    {
        string text = body.ToString();
        body.Clear();
        return new TodayChunk(name, text, asks);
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
