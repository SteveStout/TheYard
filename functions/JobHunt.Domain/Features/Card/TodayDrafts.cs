using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Card;

/// <summary>One REPLY DRAFT line the reply drafter appended to TODAY.md, read back.</summary>
/// <param name="Text">The line as written.</param>
/// <param name="At">When the message it answers came in, Central.</param>
/// <param name="Address">The person's address.</param>
/// <param name="Subject">The message's subject.</param>
public sealed record TodayDraft(string Text, DateTime At, string Address, string Subject);

/// <summary>
/// The card's reply drafts, under their own heading before the rejection reads: each REPLY DRAFT line the drafter
/// (ReplyDraft.Item) appended to the end of TODAY.md, which on 11/29 sat under "Rejection reads", 55 of them back to
/// 11/12. A line is listed for seven days from the message it answers, never once a tracker row records a send of
/// Steve's to the same address after it, never to a job board, an ATS, a marketing host or a system (ReplySender), and
/// never once he has answered it. Over the card's cap the list folds to its count and the newest five. The whole list is
/// also kept at <see cref="Path"/>, so a draft folded off one card is still carried by the next. The card only stops
/// listing a draft; the draft sweep (DraftSweepPass) deletes a dead one in Gmail when the Function placed it and nobody
/// edited it.
/// </summary>
public static partial class TodayDrafts
{
    /// <summary>The card's heading for them.</summary>
    public const string Heading = "## Reply drafts";

    /// <summary>How each line opens.</summary>
    public const string Prefix = "- REPLY DRAFT ";

    /// <summary>The whole list beside the card, rewritten with it each morning.</summary>
    public const string Path = "inbox-pass/reply-drafts/card-list.md";

    /// <summary>The drafts a folded card still prints in full.</summary>
    public const int Newest = 5;

    /// <summary>How long a draft is listed, from the message it answers.</summary>
    public static readonly TimeSpan Age = TimeSpan.FromDays(7);

    /// <summary>Whether a block is a REPLY DRAFT line.</summary>
    /// <param name="block">The block.</param>
    public static bool Is(string block) => block.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>The REPLY DRAFT lines under this heading or the rejection reads, in file order, once each.</summary>
    /// <param name="text">TODAY.md before this card, and the list kept beside it.</param>
    public static IReadOnlyList<string> Carried(string text)
    {
        string? heading = null;
        var lines = new List<string>();
        foreach (string line in TodayParts.Lines(text))
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                heading = line.Trim();
            }
            else if (Is(line) && (heading is Heading or TodayReads.Heading) && !lines.Contains(line, StringComparer.Ordinal))
            {
                lines.Add(line);
            }
        }
        return lines;
    }

    /// <summary>A line read back, or null when it does not read (it is then listed as it stands).</summary>
    /// <param name="line">The line.</param>
    public static TodayDraft? Read(string line)
    {
        var m = Line().Match(line);
        if (!m.Success || !DateTime.TryParseExact(m.Groups["at"].Value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at))
        {
            return null;
        }
        string who = m.Groups["who"].Value;
        var angled = Angled().Match(who);
        return new TodayDraft(line, at, (angled.Success ? angled.Groups[1].Value : who).Trim().ToLowerInvariant(), m.Groups["subject"].Value);
    }

    /// <summary>The lines this card lists, oldest first.</summary>
    /// <param name="inputs">The card's inputs.</param>
    /// <param name="answered">The answered phrases.</param>
    public static IReadOnlyList<string> Shown(TodayInputs inputs, IReadOnlyList<string> answered) =>
        [.. Carried(inputs.Previous + "\n" + inputs.Listed)
            .Where(l => !TodayParts.IsAnswered(l, answered))
            .Select(l => (Line: l, Draft: Read(l)))
            .Where(d => d.Draft is null || (d.Draft.At >= inputs.At - Age && ReplySender.Of(d.Draft.Address, d.Draft.Subject) is null && !SentAfter(d.Draft, inputs.Tracker)))
            .OrderBy(d => d.Draft?.At ?? DateTime.MinValue)
            .Select(d => d.Line)];

    /// <summary>
    /// Whether a tracker row records a send of Steve's to the draft's address after the message it answers. The send's
    /// time is the one the row writes after "sent" ("Sent 5:04 PM CST 11/28"), else its [TID:] stamp, which is when the row
    /// was logged and so no earlier than the send, else its date, a day later. His 17:04 reply to Emily O'Connell on 11/28
    /// (Count 3951) answers her 16:43 message even though it went in another thread; his 7:34 AM send to Megan Coleman on
    /// 11/24, logged at 08:12 (Count 3872), does not answer her 7:45 AM reply to it.
    /// </summary>
    /// <param name="draft">The draft.</param>
    /// <param name="tracker">The tracker's rows.</param>
    public static bool SentAfter(TodayDraft draft, IReadOnlyList<string[]> tracker) =>
        draft.Address.Contains('@', StringComparison.Ordinal) && tracker.Any(r => r.Length >= 7
            && r[5].Contains(draft.Address, StringComparison.OrdinalIgnoreCase) && Sent().IsMatch(r[6]) && !NotSent().IsMatch(r[6])
            && SentAt(r, draft.At.Year) is { } sent && (sent.Timed ? sent.At > draft.At : sent.At.Date > draft.At.Date));

    // The send's Central time from a row, and whether the time of day is known or only the date.
    private static (DateTime At, bool Timed)? SentAt(string[] row, int year)
    {
        if (SentTime().Match(row[6]) is { Success: true } m
            && DateTime.TryParseExact($"{year}/{m.Groups["mo"].Value}/{m.Groups["d"].Value} {m.Groups["t"].Value} {m.Groups["ap"].Value.ToUpperInvariant()}", "yyyy/M/d h:mm tt", CultureInfo.InvariantCulture, DateTimeStyles.None, out var said))
        {
            return (said, true);
        }
        if (Tid().Match(row[6]) is { Success: true } tid)
        {
            return (CentralClock.Local(new DateTimeOffset(DateTime.ParseExact(tid.Groups[1].Value, "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture), TimeSpan.Zero)), true);
        }
        return DateTime.TryParse(row[4], CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.None, out var day) ? (day.Date, false) : null;
    }

    /// <summary>Draws the section, folded to the count and the newest five when the card is over its cap; true when it folded.</summary>
    /// <param name="body">The card.</param>
    /// <param name="shown">The lines (<see cref="Shown"/>).</param>
    /// <param name="fold">Whether the card is over its cap.</param>
    public static bool Draw(StringBuilder body, IReadOnlyList<string> shown, bool fold)
    {
        body.Append('\n').Append(Heading).Append("\n\n");
        bool folded = fold && shown.Count > Newest;
        if (shown.Count == 0)
        {
            body.Append("- None.\n");
        }
        if (folded)
        {
            body.Append(CultureInfo.InvariantCulture, $"- {shown.Count} reply drafts from the last {Age.Days} days; the newest {Newest} are below, the other {shown.Count - Newest} wait in their Gmail threads or DONE notes ({Path}).\n");
        }
        foreach (string line in folded ? shown.Skip(shown.Count - Newest) : shown)
        {
            body.Append(line).Append('\n');
        }
        return folded;
    }

    /// <summary>The whole list this card lists, as kept beside it at <see cref="Path"/>.</summary>
    /// <param name="inputs">The card's inputs.</param>
    public static string Kept(TodayInputs inputs) =>
        TodayCard.RulesFirst + "\n\n" + Heading + "\n\n" + string.Concat(Shown(inputs, TodayParts.Answered(inputs.Answered)).Select(l => l + "\n"));

    /// <summary>The header's words on what folded, naming only what did; empty when nothing did.</summary>
    /// <param name="held">Whether the held replies folded to one line.</param>
    /// <param name="drafts">Whether the reply drafts folded.</param>
    public static string Claim(bool held, bool drafts)
    {
        string what = string.Join(" and ", new[] { held ? "the held replies" : "", drafts ? "the reply drafts" : "" }.Where(w => w.Length > 0));
        return what.Length == 0 ? string.Empty : $", {what} folded to stay near the {TodayCard.CapMinutes}-minute cap";
    }

    [GeneratedRegex(@"^- REPLY DRAFT (?<at>\d{4}-\d{2}-\d{2} \d{2}:\d{2}): (?<who>.+?), ""(?<subject>.*)"": ")]
    private static partial Regex Line();

    [GeneratedRegex(@"<([^<>@\s]+@[^<>\s]+)>\s*$")]
    private static partial Regex Angled();

    [GeneratedRegex(@"\bsent\b", RegexOptions.IgnoreCase)]
    private static partial Regex Sent();

    [GeneratedRegex(@"\b(not|never|be|un)[ -]?sent\b|\bunsent\b", RegexOptions.IgnoreCase)]
    private static partial Regex NotSent();

    [GeneratedRegex(@"\bsent\b.{0,80}?\b(?<t>\d{1,2}:\d{2}) ?(?<ap>AM|PM) C[SD]T,? (?<mo>\d{1,2})/(?<d>\d{1,2})\b", RegexOptions.IgnoreCase)]
    private static partial Regex SentTime();

    [GeneratedRegex(@"\[TID:(\d{8}-\d{6})Z")]
    private static partial Regex Tid();
}
