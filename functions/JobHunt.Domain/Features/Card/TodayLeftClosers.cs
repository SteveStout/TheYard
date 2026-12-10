using System.Globalization;
using System.Text.RegularExpressions;

namespace JobHunt.Domain.Features.Card;

/// <summary>
/// The three closers of a Left for you item that asks nothing any more (items close "when their date passes or a send or
/// booking supersedes them"): the day it was scoped to is over, a send of his has overtaken the draft it asks him to
/// send, or the call it asks him to confirm is booked. The card of Thu Dec 10 still printed all three: "today's 6 AM
/// invites" from a lane closed the day before, the LinkedIn draft to Poonm after the email to Shoaib on the same role,
/// and the MeridianLink draft after the call it held back on was accepted. TodayLeft draws what is left.
/// </summary>
public static partial class TodayLeftClosers
{
    /// <summary>
    /// The day's sections less what a later day, a send or a booking has overtaken, and one "lane (why)" for each lane
    /// that lost blocks. A block
    /// whose asked day is over goes alone; a replydraft lane's section goes whole once a send of his, or a call booked
    /// with the company, is on record after the lane closed, because every block of it is about that one draft. Each
    /// closer fires only on a positive match, so a block nothing overtakes stays printed. The card stops printing them;
    /// the bullets stay in LEFT-FOR-STEVE.md for the bookkeeping run to move, as a ClosedRoad bullet does.
    /// </summary>
    /// <param name="shown">The day's sections, each with the blocks the card would print.</param>
    /// <param name="inputs">The card's inputs: its time, the tracker, the reply queue, the drafts the last card listed, the calendar.</param>
    public static (IReadOnlyList<(LeftSection Section, IReadOnlyList<string> Blocks)> Open, IReadOnlyList<string> Ended) Closers(
        IReadOnlyList<(LeftSection Section, IReadOnlyList<string> Blocks)> shown, TodayInputs inputs)
    {
        var open = new List<(LeftSection, IReadOnlyList<string>)>();
        var ended = new List<string>();
        foreach (var (section, blocks) in shown)
        {
            var drafted = Drafted(section, inputs);
            string? whole = drafted is null ? null : SentSince(section, blocks, drafted, inputs) ?? BookedSince(section, blocks, drafted, inputs);
            var kept = whole is null ? blocks.Where(b => !DatePassed(b, section.Closed, inputs.At)).ToList() : [];
            if (kept.Count < blocks.Count)
            {
                var day = blocks.Select(b => AskedDay(b, section.Closed)).FirstOrDefault(d => d is not null);
                ended.Add(string.Create(CultureInfo.InvariantCulture, $"{section.Lane} ({whole ?? $"the day it asked about, {day:ddd M/d}, is over"})"));
            }
            open.Add((section, kept));
        }
        return (open, ended);
    }

    /// <summary>
    /// The Central day a block's ask is scoped to: the first day a sentence that asks him something (one that opens with,
    /// or after "and", "or", "then" or "please" carries, say, tell, pick, choose, confirm, reply, answer or decide) names ("today",
    /// "tonight", "this morning", "tomorrow", a weekday, or a date), read from the day its lane closed; null when no
    /// asking sentence names one. "Say 'rerun the 6 AM lanes today'" in a lane closed Wed 12/9 is Wed 12/9, though the
    /// same block names Thu 12/10 as its fallback.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <param name="closed">When its lane closed, Central.</param>
    public static DateOnly? AskedDay(string block, DateTime closed)
    {
        foreach (string sentence in Sentence().Split(block).Where(s => Ask().IsMatch(s)))
        {
            foreach (Match m in DayWord().Matches(sentence))
            {
                if (Resolve(m, DateOnly.FromDateTime(closed)) is { } day)
                {
                    return day;
                }
            }
        }
        return null;
    }

    /// <summary>The date closer: whether the day a block's ask is scoped to (<see cref="AskedDay"/>) is over by the card's Central day.</summary>
    /// <param name="block">The block.</param>
    /// <param name="closed">When its lane closed, Central.</param>
    /// <param name="at">The card's time, Central.</param>
    public static bool DatePassed(string block, DateTime closed, DateTime at) => AskedDay(block, closed) is { } day && day < DateOnly.FromDateTime(at);

    /// <summary>
    /// The send closer: why a replydraft lane's "say send" is overtaken, or null. A send of his after the lane closed, on
    /// the tracker first (the same thread, the same address, the same person, or the same role at the same company: an
    /// email to Shoaib on the Artizent role overtook the LinkedIn draft to Poonm on it), then in the reply queue's own
    /// words for that person ("answered, Steve's ... 12/9 4:08 PM").
    /// </summary>
    private static string? SentSince(LeftSection section, IReadOnlyList<string> blocks, LeftDraft drafted, TodayInputs inputs)
    {
        if (!blocks.Any(b => SaySend().IsMatch(b)))
        {
            return null;
        }
        var companies = drafted.Companies.SelectMany(c => Words(c, CompanyStop)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var role = drafted.Roles.Select(r => Words(Prefixes().Replace(r, string.Empty), RoleStop)).FirstOrDefault(w => w.Count > 0) ?? [];
        foreach (var row in inputs.Tracker.Where(r => r.Length >= 7 && TodayDrafts.SentSince(r, section.Closed)))
        {
            string about = row[2] + " " + row[6];
            if (drafted.Threads.Any(t => row[6].Contains(t, StringComparison.Ordinal))
                || drafted.Addresses.Any(a => a.Contains('@', StringComparison.Ordinal) && !ReplySender.IsRelay(a) && row[5].Contains(a, StringComparison.OrdinalIgnoreCase))
                || drafted.People.Any(p => p.Length > 0 && row[1].Contains(p, StringComparison.OrdinalIgnoreCase))
                || (role.Count > 0 && companies.Any(c => about.Contains(c, StringComparison.OrdinalIgnoreCase)) && role.All(w => about.Contains(w, StringComparison.OrdinalIgnoreCase))))
            {
                return $"a send of yours since, Count {row[0]}";
            }
        }
        return drafted.Items.Select(i => QueueSent().Match(i.Held)).Where(m => m.Success).Any(m => SentAt(m, section.Closed) > section.Closed)
            ? "a send of yours since, in the reply queue" : null;
    }

    /// <summary>
    /// The booking closer: why a replydraft lane's ask about a call is overtaken, or null. A calendar event created or
    /// last changed after the lane closed with someone on it from the company the draft is to, by the address's domain or
    /// one the blocks name (an accepted 12:00 PM MeridianLink call overtook the draft that did not confirm it).
    /// </summary>
    private static string? BookedSince(LeftSection section, IReadOnlyList<string> blocks, LeftDraft drafted, TodayInputs inputs)
    {
        if (!blocks.Any(b => CallAsk().IsMatch(b) && CallWord().IsMatch(b)))
        {
            return null;
        }
        var keys = drafted.Addresses.Where(a => a.Contains('@', StringComparison.Ordinal) && !ReplySender.IsRelay(a))
            .Concat(blocks.SelectMany(b => Domain().Matches(b).Select(m => m.Value))).Select(a => CompanyKey.Of(a.ToLowerInvariant()))
            .Where(k => k.Length > 0 && !PersonalDomains.All.Contains(k)).ToHashSet(StringComparer.Ordinal);
        var booked = inputs.Bookings.Where(b => b.Updated > section.Closed && b.Attendees.Any(a => keys.Contains(CompanyKey.Of(a)))).OrderBy(b => b.At).FirstOrDefault();
        return booked is null ? null : string.Create(CultureInfo.InvariantCulture, $"the call is booked since, {booked.At:ddd M/d h:mm tt}");
    }

    // Who a replydraft-<id> lane drafted for: the REPLY DRAFT lines and tracker rows that carry its message id, and the
    // reply queue's items for those people; null for any other lane.
    private static LeftDraft? Drafted(LeftSection section, TodayInputs inputs)
    {
        if (DraftLane().Match(section.Lane) is not { Success: true } lane)
        {
            return null;
        }
        string id = lane.Groups[1].Value;
        var lines = TodayDrafts.Carried(inputs.Previous + "\n" + inputs.Listed).Where(l => l.Contains(id, StringComparison.Ordinal)).Select(TodayDrafts.Read).OfType<TodayDraft>().ToList();
        var rows = inputs.Tracker.Where(r => r.Length >= 7 && r[6].Contains(id, StringComparison.Ordinal)).ToList();
        var people = lines.Select(d => d.Person).Concat(rows.Select(r => r[1].Trim())).Where(p => p.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var items = TodayParts.Items(inputs.Queue).Where(i => i.Person.Length > 0 && people.Contains(i.Person, StringComparer.OrdinalIgnoreCase)).ToList();
        return new LeftDraft(people, [.. lines.Select(d => d.Address), .. rows.Select(r => r[5].Trim())], [.. items.Select(i => i.Company), .. rows.Select(r => r[2])],
            [.. lines.Select(d => d.Subject)], [.. items.Select(i => Thread().Match(i.Reference)).Where(m => m.Success).Select(m => m.Value)], items);
    }

    private sealed record LeftDraft(IReadOnlyList<string> People, IReadOnlyList<string> Addresses, IReadOnlyList<string> Companies,
        IReadOnlyList<string> Roles, IReadOnlyList<string> Threads, IReadOnlyList<TodayItem> Items);

    private static readonly HashSet<string> CompanyStop = new(StringComparer.OrdinalIgnoreCase)
    {
        "client", "end", "firm", "named", "company", "partner", "partners", "group", "inc", "llc", "corp", "technologies", "technology", "solutions",
        "consulting", "services", "staffing", "talent", "acquisition", "recruiter", "technical", "software", "contract", "remote", "lead", "role",
    };

    private static readonly HashSet<string> RoleStop = new(StringComparer.OrdinalIgnoreCase)
    {
        "remote", "role", "position", "opportunity", "full", "time", "hybrid", "onsite", "contract", "urgent", "requirement", "hiring", "open", "your", "with", "from", "about", "steven",
    };

    // The words of four letters or more a name is known by, less the common ones.
    private static List<string> Words(string text, HashSet<string> stop) =>
        [.. WordOf().Matches(text).Select(m => m.Value).Where(w => !stop.Contains(w)).Distinct(StringComparer.OrdinalIgnoreCase)];

    // The day a day word names, from the day the lane closed; a date more than 45 days off is not a day (a count like 6/14).
    private static DateOnly? Resolve(Match m, DateOnly from)
    {
        if (m.Groups["md"].Success)
        {
            var parts = m.Groups["md"].Value.Split('/');
            int month = int.Parse(parts[0], CultureInfo.InvariantCulture), day = int.Parse(parts[1], CultureInfo.InvariantCulture);
            return new[] { from.Year, from.Year + 1, from.Year - 1 }.Where(y => month is >= 1 and <= 12 && day >= 1 && day <= DateTime.DaysInMonth(y, month))
                .Select(y => new DateOnly(y, month, day)).Where(d => Math.Abs(d.DayNumber - from.DayNumber) <= 45).Select(d => (DateOnly?)d).FirstOrDefault();
        }
        if (m.Groups["wd"].Success)
        {
            var dow = Enum.GetValues<DayOfWeek>().First(d => d.ToString().StartsWith(m.Groups["wd"].Value, StringComparison.Ordinal));
            return from.AddDays(((int)dow - (int)from.DayOfWeek + 7) % 7);
        }
        return m.Groups["tomorrow"].Success ? from.AddDays(1) : from;
    }

    // The reply queue's "answered, Steve's ... 12/9 4:08 PM" read in the year of the lane's close.
    private static DateTime SentAt(Match m, DateTime closed) =>
        DateTime.TryParseExact($"{closed.Year}/{m.Groups["mo"].Value}/{m.Groups["d"].Value} {m.Groups["t"].Value} {m.Groups["ap"].Value.ToUpperInvariant()}", "yyyy/M/d h:mm tt",
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : DateTime.MinValue;

    [GeneratedRegex(@"(?<=[.!?])\s+")]
    private static partial Regex Sentence();

    [GeneratedRegex(@"(?:^[\s*\-\d.()]*|\b(?:and|or|then|please) )(?:say|tell|pick|choose|confirm|reply|answer|decide)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Ask();

    [GeneratedRegex(@"(?<today>(?i:\btoday\b|\btonight\b|\bthis (?:morning|afternoon|evening)\b))|(?<tomorrow>(?i:\btomorrow\b))|\b(?<wd>Mon|Tue|Wed|Thu|Fri|Sat|Sun)(?:day|sday|nesday|rsday|urday)?\b\.?(?: (?<md>\d{1,2}/\d{1,2})\b)?|(?<![\d/])(?<md>\d{1,2}/\d{1,2})(?![\d/])")]
    private static partial Regex DayWord();

    [GeneratedRegex(@"\bsay ""?send\b", RegexOptions.IgnoreCase)]
    private static partial Regex SaySend();

    [GeneratedRegex(@"\b(confirm|schedul|book|reschedul)\w*", RegexOptions.IgnoreCase)]
    private static partial Regex CallAsk();

    [GeneratedRegex(@"\b(call|interview|meeting|screen)\b|\b\d{1,2}:\d{2}\b", RegexOptions.IgnoreCase)]
    private static partial Regex CallWord();

    [GeneratedRegex(@"\b[a-z0-9-]+(?:\.[a-z0-9-]+)*\.(?:com|net|org|io|co|ai|us)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Domain();

    [GeneratedRegex(@"^replydraft-([0-9a-f]{16})$")]
    private static partial Regex DraftLane();

    [GeneratedRegex(@"(?<=thread: \w+ )[0-9a-f]{16}")]
    private static partial Regex Thread();

    [GeneratedRegex(@"[A-Za-z][A-Za-z&]{3,}")]
    private static partial Regex WordOf();

    [GeneratedRegex(@"^(?:\s*(?:re|fwd?|message replied):\s*)+", RegexOptions.IgnoreCase)]
    private static partial Regex Prefixes();

    [GeneratedRegex(@"answered, Steve's [^;]{0,40}?(?<mo>\d{1,2})/(?<d>\d{1,2}) (?<t>\d{1,2}:\d{2}) ?(?<ap>AM|PM)")]
    private static partial Regex QueueSent();
}
