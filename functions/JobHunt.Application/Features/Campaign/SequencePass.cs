using System.Globalization;
using System.Text;

namespace JobHunt.Application.Features.Campaign;

/// <summary>One row of campaign.SequenceTouch: a person's verified touch, numbered in the order they went.</summary>
public sealed record SequenceTouchRow(string PersonKey, string CompanyKey, string? RoleTitle, int TouchNo, string Channel, DateTimeOffset SentAt, int? TrackerCount);

/// <summary>campaign.SequenceTouch: replaced whole on each sequence pass, rebuildable from the tracker and EmailsSent at any time.</summary>
public interface ISequenceBook
{
    /// <summary>Replaces every row with these.</summary>
    Task ReplaceAsync(IReadOnlyList<SequenceTouchRow> rows, CancellationToken ct);
}

/// <summary>One person as the day's file carries them for the 06:00 program.</summary>
public sealed record SequenceLine(string PersonKey, string Name, string Company, string? RoleTitle, int TouchCount, DateOnly LastTouchAt, SequenceAnswer Answer, string ThreadUrl)
{
    /// <summary>The whole LinkedIn follow-up the 06:00 program sends as written, empty when none is due (ColdFollowUp).</summary>
    public string FollowUpText { get; init; } = string.Empty;
}

/// <summary>
/// How the box lanes learn where each campaign person stands (RULE 25 as amended 12/5): in the 5 o'clock Central hour, or any
/// later hour of the day while the day's file is missing, the Function writes campaign/sequence-&lt;day&gt;.tsv (as .tmp, then
/// renamed): one row a person whose first touch named a role (a Track A or posted lead) with a sequence open, or closed in the
/// last thirty days, with Sequence's answer for the day. It fills campaign.SequenceTouch from the same touches. The 06:00
/// program reads the file and holds no copy of the rules.
/// </summary>
public sealed class SequencePass(ILeadStore leads, IEmailLog log, ISequenceBook book, IMergeStore store, TimeProvider time)
{
    /// <summary>The Central hour the day's file is written in.</summary>
    public const int Hour = 5;

    /// <summary>The pass's log, one line a pass.</summary>
    public const string Log = "campaign/sequence.log";

    /// <summary>The file's header, the columns by name.</summary>
    public const string Header = "PersonKey\tName\tCompany\tRoleTitle\tTouchCount\tLastTouchAt\tState\tDue\tThreadUrl\tReason\tFollowUpText";

    /// <summary>COLDFOLLOWUP as the pass reads it from the share switches; set by RunAsync, and by a test.</summary>
    public string Cold { get; init; } = string.Empty;

    /// <summary>The day's file on the share.</summary>
    public static string File(DateOnly day) => string.Create(CultureInfo.InvariantCulture, $"campaign/sequence-{day:yyyy-MM-dd}.tsv");

    /// <summary>Whether a pass is due: the 5 o'clock Central hour or later, and the day's file not written yet.</summary>
    public static bool Due(DateTimeOffset utcNow, bool written) => CentralClock.Local(utcNow).Hour >= Hour && !written;

    /// <summary>A person's key: the company's key, a slash, the name lower-cased with single spaces.</summary>
    public static string PersonKey(string companyKey, string name) =>
        companyKey.Trim().ToLowerInvariant() + "/" + string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).ToLowerInvariant();

    /// <summary>Every campaign person and their touches on one day, from the open leads, the real emails and the tracker.</summary>
    /// <param name="open">The open leads.</param>
    /// <param name="real">The real emails of the window.</param>
    /// <param name="master">The tracker's rows.</param>
    /// <param name="today">The Central day.</param>
    /// <param name="posted">
    /// The posted contacts of the window (nightly/posted-contacts-&lt;date&gt;.tsv): a person reached on LinkedIn only, with no
    /// lead because PostedFeed emails one person a company, is in a sequence too, and is read from the tracker alone.
    /// </param>
    public static (IReadOnlyList<SequenceLine> Lines, IReadOnlyList<SequenceTouchRow> Touches) Read(
        IReadOnlyList<LeadRecord> open, IReadOnlyList<LoggedEmail> real, IReadOnlyList<string[]> master, DateOnly today, IReadOnlyList<PostedContact>? posted = null, bool cold = false)
    {
        var lines = new Dictionary<string, SequenceLine>(StringComparer.Ordinal);
        var touches = new Dictionary<string, IReadOnlyList<SequenceTouchRow>>(StringComparer.Ordinal);
        // Each person under the tracker's name (DaySeven.Tracked), so the 06:00 program's reads by name find their rows and
        // a lead and a posted contact the two spell otherwise are one line.
        var people = open.Where(l => l.Track == 'A' && !string.IsNullOrWhiteSpace(l.ContactName)).Select(l => DaySeven.Tracked(l, master)).ToList();
        var named = people.Select(l => PersonKey(l.Company.Key, l.ContactName)).ToHashSet(StringComparer.Ordinal);
        people.AddRange((posted ?? []).Select(p => p.Contact).Where(c => !string.IsNullOrWhiteSpace(c.ContactName)).Select(c => DaySeven.Tracked(LinkedInOnly(c), master))
            .Where(l => named.Add(PersonKey(l.Company.Key, l.ContactName))));
        foreach (var lead in people)
        {
            var facts = DaySeven.Facts(lead, real, master);
            if (facts.Touches.Count == 0)
            {
                continue;
            }
            var last = facts.Touches.Max(t => t.Day);
            var answer = cold ? Sequence.NextCold(facts, today) : Sequence.Next(facts, today);
            string key = PersonKey(lead.Company.Key, lead.ContactName);
            if ((answer.State == Sequence.Closed && today.DayNumber - last.DayNumber > Sequence.QuietDays)
                || (lines.TryGetValue(key, out var had) && had.TouchCount >= Sequence.Recent(facts.Touches, today)))
            {
                continue;
            }
            var first = DaySeven.First(lead, real);
            string thread = first?.ThreadId is { Length: > 0 } id ? "https://mail.google.com/mail/u/0/#all/" + id
                : master.Where(row => DaySeven.Person(row, lead) && row[5].Contains("linkedin.com/", StringComparison.OrdinalIgnoreCase)).Select(row => row[5].Trim()).LastOrDefault() ?? "";
            lines[key] = new SequenceLine(key, lead.ContactName, lead.CompanyName, lead.RoleTitle, Sequence.Recent(facts.Touches, today), last, answer, thread);
            touches[key] = [.. facts.Touches.Select((t, i) => new SequenceTouchRow(key, lead.Company.Key, lead.RoleTitle, i + 1, t.Channel,
                t.At ?? Noon(t.Day), t.TrackerCount))];
        }
        return ([.. lines.Values.OrderBy(l => l.PersonKey, StringComparer.Ordinal)], [.. touches.Values.SelectMany(t => t)]);
    }

    /// <summary>A posted contact with no lead, as the sequence reads a person: no id, no address, its role named.</summary>
    private static LeadRecord LinkedInOnly(TrackAContact c) => new()
    {
        Id = 0,
        Company = new CompanyRecord(0, c.CompanyKey, null, [c.Company], "Unknown", null, null, 0, false),
        Track = 'A',
        CompanyName = c.Company,
        RoleTitle = c.RoleTitle,
        WhatTheyDo = "",
        FirstName = c.FirstName,
        ContactName = c.ContactName,
        ContactTitle = c.ContactTitle,
        FirstSeen = DateOnly.MinValue,
        CreatedAt = DateTimeOffset.MinValue,
    };

    /// <summary>The file's text: the header, then one tab-separated row a person; tabs and line breaks in a cell become spaces.</summary>
    public static string Text(IReadOnlyList<SequenceLine> lines)
    {
        var text = new StringBuilder(Header).Append('\n');
        foreach (var l in lines)
        {
            text.AppendJoin('\t', new[] { l.PersonKey, l.Name, l.Company, l.RoleTitle ?? "", l.TouchCount.ToString(CultureInfo.InvariantCulture), l.LastTouchAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                l.Answer.State, l.Answer.Due, l.ThreadUrl, l.Answer.Reason ?? "", l.FollowUpText.Replace("\n", "\\n", StringComparison.Ordinal) }.Select(Cell)).Append('\n');
        }
        return text.ToString();
    }

    /// <summary>Runs one pass: the file written whole and renamed, the table replaced; answers its line.</summary>
    public async Task<string> RunAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var today = DateOnly.FromDateTime(CentralClock.Local(now));
        var open = await leads.OpenAsync(ct);
        var real = (await log.SinceAsync(today.AddDays(-(Sequence.QuietDays + Sequence.WindowDays + 1)), ct)).Where(e => !e.Shadow).ToList();
        var master = TrackerCsvText.Parse(TrackerCsvText.Decode(await store.ReadAsync(MergePaths.Master, ct)))
            .Where(row => row.Length >= 7 && int.TryParse(row[0].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out _)).ToList();
        var posted = new List<PostedContact>();
        for (int back = 0; back <= Sequence.QuietDays + Sequence.WindowDays; back++)
        {
            string file = PostedContacts.File(today.AddDays(-back));
            if (await store.ExistsAsync(file, ct))
            {
                posted.AddRange(PostedContacts.Parse(TrackerCsvText.Decode(await store.ReadAsync(file, ct))).Rows);
            }
        }
        string cold = Cold.Length > 0 ? Cold : ColdFollowUp.Mode((await ShareSwitchFile.ReadAsync(store, ct)).Text);
        var (read, touches) = Read(open, real, master, today, posted, cold is "on" or "shadow");
        var (lines, coldLine) = await ColdLines.FillAsync(store, read, master, today, cold, time.GetUtcNow(), ct);
        string path = File(today);
        await store.EnsureFolderAsync("campaign", ct);
        await store.WriteAsync(path + ".tmp", new UTF8Encoding(false).GetBytes(Text(lines)), ct);
        await store.ReplaceAsync(path + ".tmp", path, ct);
        await book.ReplaceAsync(touches, ct);
        int Count(Func<SequenceLine, bool> test) => lines.Count(test);
        return string.Create(CultureInfo.InvariantCulture,
            $"sequence: {lines.Count} people, {Count(l => l.Answer.State == Sequence.Open)} open, {Count(l => l.Answer.Due == Sequence.Email)} due by email, {Count(l => l.Answer.Due == Sequence.LinkedIn)} due on LinkedIn, {Count(l => l.Answer.State == Sequence.Closed)} closed, {touches.Count} touches{coldLine} | {path}");
    }

    /// <summary>A LinkedIn touch's time when its row gives only the day: 12:00 UTC, the 6 or 7 o'clock Central hour the 06:00 program sends in.</summary>
    private static DateTimeOffset Noon(DateOnly day) => new(day.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);

    private static string Cell(string value) => value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
}
