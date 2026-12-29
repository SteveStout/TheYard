using System.Globalization;
using System.Text;

namespace JobHunt.Application.Features.Campaign;

/// <summary>
/// The LinkedIn follow-ups of the day's sequence file (SequencePass): each person due on LinkedIn gets the whole text the
/// 06:00 program sends as written, so the box holds no copy of the wording. With COLDFOLLOWUP off the text is the Day 7
/// one-liner as before; on, it is Steve's approved cold text with a new tagged code (ColdFollowUp), and the cold LinkedIn
/// people outside the campaign (ColdLinkedIn) are added as rows of their own; in shadow nothing is due, and the would-sends
/// go to campaign/shadow/coldfu-linkedin-&lt;day&gt;.md and the day's ledger.
/// </summary>
public static class ColdLines
{
    /// <summary>The never list followup7 keeps, read here too.</summary>
    public const string NeverPath = "dispatch/followup7/never.tsv";

    /// <summary>The shadow file for a day.</summary>
    public static string ShadowPath(DateOnly day) => string.Create(CultureInfo.InvariantCulture, $"{PostedFeed.ShadowFolder}/coldfu-linkedin-{day:yyyy-MM-dd}.md");

    /// <summary>The Day 7 one-liner, his approved wording, for COLDFOLLOWUP off.</summary>
    public static string OneLiner(string name, string role) =>
        $"{name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()}, following up on the {role.Trim()} role. Have you already filled it?\n\nSteve";

    /// <summary>The lines with their texts, and the pass line's part.</summary>
    public static async Task<(IReadOnlyList<SequenceLine> Lines, string Note)> FillAsync(IMergeStore store, IReadOnlyList<SequenceLine> lines, IReadOnlyList<string[]> master, DateOnly today, string cold, DateTimeOffset now, CancellationToken ct)
    {
        if (cold is not ("on" or "shadow"))
        {
            return ([.. lines.Select(l => l.Answer.Due == Sequence.LinkedIn && l.RoleTitle is { Length: > 0 } role ? l with { FollowUpText = OneLiner(l.Name, role) } : l)], string.Empty);
        }
        var never = ColdLinkedIn.NeverNames(await TextAsync(store, NeverPath, ct), await TextAsync(store, "BLACKLIST.md", ct));
        var blanks = ColdFollowUp.Blanks(await TextAsync(store, ColdFollowUp.BlanksPath, ct));
        var names = lines.Select(l => l.Name.Trim().ToLowerInvariant()).ToHashSet(StringComparer.Ordinal);
        var all = new List<(SequenceLine Line, string First)>();
        foreach (var line in lines)
        {
            all.Add((line, ColdFollowUp.First(line.Name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(), line.Name) ?? string.Empty));
        }
        foreach (var person in ColdLinkedIn.Due(master, today, never).Where(p => names.Add(p.Name.Trim().ToLowerInvariant())))
        {
            var answer = new SequenceAnswer(Sequence.Open, Sequence.LinkedIn, person.Day.AddDays(ColdFollowUp.FirstDay), null);
            all.Add((new SequenceLine("linkedin/" + person.Name.Trim().ToLowerInvariant(), person.Name, person.Company, person.Role ?? string.Empty, 2, person.Day, answer, person.Profile), person.First));
        }
        var taken = await new LinkCodes(store).TakenAsync(ct);
        var ledger = new List<string>();
        var shadowText = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"# Cold LinkedIn follow-up would-sends, {today:yyyy-MM-dd} (COLDFOLLOWUP=shadow, nothing queued)\n"));
        var output = new List<SequenceLine>();
        int queued = 0, shadowed = 0, held = 0;
        foreach (var (line, first) in all)
        {
            if (line.Answer.Due != Sequence.LinkedIn)
            {
                output.Add(line);
                continue;
            }
            string why = first.Length == 0 ? "first name missing or doubtful"
                : never.Contains(line.Name.Trim().ToLowerInvariant()) || never.Any(n => ApplicationCap.Same(n, line.Company)) ? "never list"
                : ColdHistory.EarlierOutbound(master, line.Name, line.Company, (line.Answer.DueOn ?? today).AddDays(-ColdFollowUp.FirstDay)) is { } earlier ? $"not our first message: an earlier touch went (Count {earlier})"
                : ColdHistory.CompanyEnded(master, [line.Company]) is { } ended ? $"the company rejected, closed or withdrew (Count {ended})" : string.Empty;
            string code = RefCodes.New(taken);
            string role = line.RoleTitle?.Trim() ?? string.Empty;
            string text = why.Length > 0 ? string.Empty : ColdFollowUp.Text(first, role.Length > 0 ? role : null, blanks.GetValueOrDefault(line.PersonKey) ?? ColdBlanks.None, code);
            if (why.Length == 0 && ColdFollowUp.Problems(text, code) is { Count: > 0 } problems)
            {
                why = "text check: " + string.Join(", ", problems);
            }
            string template = role.Length > 0 ? ColdFollowUp.RoleVersion : ColdFollowUp.NoRoleVersion;
            if (why.Length > 0)
            {
                held++;
                ledger.Add(ColdFollowUp.LedgerLine(today, "linkedin", "held", line.Name, line.Company, ColdFollowUp.HeldPrefix + why, line.ThreadUrl, "", template));
                output.Add(line with { Answer = new SequenceAnswer(Sequence.Open, Sequence.None, line.Answer.DueOn, ColdFollowUp.HeldPrefix + why) });
                continue;
            }
            if (cold == "shadow")
            {
                shadowed++;
                ledger.Add(ColdFollowUp.LedgerLine(today, "linkedin", "shadow", line.Name, line.Company, "would queue", line.ThreadUrl, code, template));
                shadowText.Append(CultureInfo.InvariantCulture, $"\n## {line.Company}: {line.Name}\n- Profile: {line.ThreadUrl}\n- Template: {template}\n\n{text}\n");
                output.Add(line with { Answer = new SequenceAnswer(Sequence.Open, Sequence.None, line.Answer.DueOn, "cold follow-up: shadow") });
                continue;
            }
            queued++;
            await new LinkCodes(store).SpoolAsync(code, line.Name, line.Company, "LinkedIn", line.ThreadUrl, ColdFollowUp.Lane, now, ct);
            ledger.Add(ColdFollowUp.LedgerLine(today, "linkedin", "queued", line.Name, line.Company, "", line.ThreadUrl, code, template));
            output.Add(line with { FollowUpText = text });
        }
        await ColdLedger.AppendAsync(store, today, ledger, ct);
        if (shadowed > 0)
        {
            await store.EnsureFolderAsync(PostedFeed.ShadowFolder, ct);
            await store.WriteAsync(ShadowPath(today), TrackerCsvText.Encode(shadowText.ToString()), ct);
        }
        return ([.. output.OrderBy(l => l.PersonKey, StringComparer.Ordinal)], string.Create(CultureInfo.InvariantCulture, $" | cold LinkedIn: {queued} queued, {shadowed} shadow, {held} held"));
    }

    private static async Task<string?> TextAsync(IMergeStore store, string path, CancellationToken ct) =>
        await store.ExistsAsync(path, ct) ? TrackerCsvText.Decode(await store.ReadAsync(path, ct)) : null;
}
