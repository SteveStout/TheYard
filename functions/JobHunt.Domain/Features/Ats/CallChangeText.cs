using System.Globalization;

namespace JobHunt.Domain.Features.Ats;

/// <summary>One call change as the watch tells it.</summary>
/// <param name="Verdict">What the message did to the call.</param>
/// <param name="Name">Who wrote it.</param>
/// <param name="Company">Their company.</param>
/// <param name="Address">Their address.</param>
/// <param name="ThreadId">The Gmail thread.</param>
/// <param name="Sentences">Their first two sentences.</param>
/// <param name="At">When it was received.</param>
/// <param name="MessageId">The Gmail message, which the tracker row names so the outcomes pass can admit it.</param>
public sealed record CallChangeNotice(CallChangeVerdict Verdict, string Name, string Company, string Address, string ThreadId, string Sentences, DateTimeOffset At, string MessageId = "");

/// <summary>
/// The call watch's words: the mail to Steve's own address, the line on dispatch/CALL-CHANGES.md the card prints, and
/// the tracker row. The mail tells, it never asks: what happened, their own words, the thread, what was retired.
/// </summary>
public static class CallChangeText
{
    /// <summary>The card file, newest first, seven days kept.</summary>
    public const string Path = "dispatch/CALL-CHANGES.md";

    /// <summary>The days the file keeps.</summary>
    public const int KeepDays = 7;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>The mail's subject: CALL CANCELLED or CALL MOVED, who, where, and the call as the calendar had it.</summary>
    /// <param name="n">The change.</param>
    public static string Subject(CallChangeNotice n) =>
        $"CALL {(n.Verdict.Class == CallChange.Cancelled ? "CANCELLED" : "MOVED")}: {n.Name}, {n.Company}, {CallChange.When(n.Verdict.Call)}";

    /// <summary>The mail's text.</summary>
    /// <param name="n">The change.</param>
    /// <param name="retired">One line for each draft retired or named, and each reminder left on the calendar.</param>
    public static string Body(CallChangeNotice n, IReadOnlyList<string> retired) =>
        $"{Subject(n)}\n\nTheir words: \"{n.Sentences}\"\n\nGmail thread {n.ThreadId}, received {CentralClock.Local(n.At).ToString("ddd M/d h:mm tt", Inv)} Central.\n\n"
        + (n.Verdict.Class == CallChange.Cancelled ? "Prep for this call stops and no day-before note goes out. " : "Prep moves to the new time once the thread names it. ")
        + "The reply pass writes the answer as a draft in that thread for your send.\n\n"
        + (retired.Count == 0 ? "Retired: nothing; no draft to them was waiting.\n" : "Retired:\n" + string.Concat(retired.Select(r => $"- {r}\n")))
        + "\nThe call watch wrote this to J:\\dispatch\\CALL-CHANGES.md. Nothing waits on a reply.\n";

    /// <summary>The card file's line: its Central time, then the subject, their words, the thread and what was retired.</summary>
    /// <param name="n">The change.</param>
    /// <param name="retired">What was retired.</param>
    /// <param name="shadow">True in shadow, when nothing was mailed or deleted.</param>
    public static string Line(CallChangeNotice n, IReadOnlyList<string> retired, bool shadow) =>
        $"{CentralClock.Local(n.At).ToString("yyyy-MM-dd HH:mm", Inv)} CST | {Subject(n)}. \"{n.Sentences}\" Thread {n.ThreadId}."
        + (retired.Count == 0 ? string.Empty : " " + string.Join(" ", retired.Select(r => r.TrimEnd('.') + ".")))
        + (shadow ? " (CALL_WATCH shadow: not mailed, nothing deleted)" : string.Empty);

    /// <summary>The file with a new line on top and lines older than <see cref="KeepDays"/> dropped.</summary>
    /// <param name="file">The file as it stands, or empty.</param>
    /// <param name="line">The new line.</param>
    /// <param name="now">Now.</param>
    public static string Prepend(string file, string line, DateTimeOffset now)
    {
        var kept = Lines(file).Where(l => Age(l, now) is { } age && age <= TimeSpan.FromDays(KeepDays));
        return "> RULES FIRST: read systemRules.md before acting on this file (MASTER RULE: if stuck or a tech glitch happens, retry, then reread the .md rules).\n\n"
            + "# CALL CHANGES: a booked call an email cancelled or moved, newest first (the reply pass's call watch; the card prints 72 hours)\n\n"
            + string.Concat(new[] { line }.Concat(kept).Select(l => $"- {l}\n"));
    }

    /// <summary>The tracker row through the spool: person, company, what happened, the day, the address, their words, the thread and the message.</summary>
    /// <param name="n">The change.</param>
    public static string[] Row(CallChangeNotice n) =>
        [n.Name, n.Company, $"Email received: call {n.Verdict.Class}", CentralClock.Local(n.At).ToString("M/d/yyyy", Inv), n.Address,
            $"\"{n.Sentences}\" Gmail thread {n.ThreadId}." + (n.MessageId.Length > 0 ? $" Gmail message {n.MessageId}." : string.Empty)];

    /// <summary>The company a tracker row gives the address, else its work domain's first label.</summary>
    /// <param name="address">The sender.</param>
    /// <param name="tracker">The tracker's rows (Count, Person, Company, Communication, Date, Phone/Email, ...).</param>
    public static string Company(string address, IReadOnlyList<string[]> tracker)
    {
        string? row = tracker.LastOrDefault(r => r.Length >= 6 && r[5].Contains(address, StringComparison.OrdinalIgnoreCase) && r[2].Trim().Length > 0)?[2].Trim();
        return row ?? (CompanyKey.Of(address) is { Length: > 0 } key ? key.Split('.')[0] : "no company");
    }

    private static IEnumerable<string> Lines(string file) =>
        (file ?? string.Empty).Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.StartsWith("- ", StringComparison.Ordinal)).Select(l => l[2..]);

    private static TimeSpan? Age(string line, DateTimeOffset now) =>
        line.Length >= 16 && DateTime.TryParseExact(line[..16], "yyyy-MM-dd HH:mm", Inv, DateTimeStyles.None, out var at) ? CentralClock.Local(now) - at : null;
}
