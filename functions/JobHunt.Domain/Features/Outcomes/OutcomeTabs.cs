using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// The three Sheet tabs and the stats file, drawn from the views (ADR: Outcomes and reasons: the model proposes rows, code
/// admits them): Opportunities (newest first contact first), Reasons (one row a reason) and Stats (the headline, the pulls
/// themselves, the counts by month, the coverage), every time as Central text. The headline counts last-minute pulls and
/// all pulls after a booked call in the current month and the five before it, at High or Medium confidence only, and names
/// the reason they most often gave. Pure: the refresh hashes what this draws and writes only what changed.
/// </summary>
public static class OutcomeTabs
{
    /// <summary>The three tabs the pass may write, and no other.</summary>
    public static readonly IReadOnlyList<string> Names = ["Opportunities", "Reasons", "Stats"];

    /// <summary>The Opportunities tab's header.</summary>
    public static readonly IReadOnlyList<string> OpportunityHeader = ["Company", "Agency", "Role", "Req", "Source", "First contact", "Stage", "Outcome", "Closed", "Primary reason", "Reason category", "Quote", "Evidence", "Booked call", "Pulled at", "Lead hours", "Lead bucket", "Last minute", "Tracker Counts", "Match score", "Match tier", "Outreach arm", "Paired at", "Paired tracker Count", "Paired late", "Bump due"];

    /// <summary>The Reasons tab's header.</summary>
    public static readonly IReadOnlyList<string> ReasonHeader = ["Company", "Role", "Reason code", "Category", "Stated by", "Quote", "Evidence kind", "Evidence", "Primary", "Confidence", "Captured"];

    /// <summary>The Opportunities tab, header first.</summary>
    public static List<IReadOnlyList<string>> Opportunities(OutcomeReport report) =>
        [OpportunityHeader, .. report.Opportunities.OrderByDescending(o => o.FirstContact).ThenBy(o => o.Company, StringComparer.Ordinal).Select(o => (IReadOnlyList<string>)
        [
            o.Company, o.Agency ?? "", o.Role ?? "", o.Req ?? "", o.Source ?? "", CentralText.Day(o.FirstContact), o.Stage, o.Outcome, CentralText.At(o.ClosedAt),
            o.ReasonCode ?? "", o.ReasonCategory ?? "", o.Quote ?? "", o.Evidence ?? "", CentralText.At(o.BookedCall), CentralText.At(o.PulledAt),
            CentralText.Hours(o.LeadMinutes), LeadTime.Bucket(o.LeadMinutes) ?? "", o.LastMinute ? "yes" : "", o.Counts ?? "",
            o.MatchScore is { } score ? Num(score) : "", o.MatchTier is { } tier ? Num(tier) : "", OutreachArms.Words(o.OutreachArm), CentralText.At(o.PairedAt),
            o.PairedTrackerCount is { } paired ? Num(paired) : "", o.PairedLate ? "yes" : "", o.BumpDue is { } bump ? CentralText.Day(bump) : "",
        ])];

    /// <summary>The Reasons tab, header first.</summary>
    public static List<IReadOnlyList<string>> Reasons(OutcomeReport report) =>
        [ReasonHeader, .. report.Reasons.OrderByDescending(r => r.Captured).ThenBy(r => r.Company, StringComparer.Ordinal).Select(r => (IReadOnlyList<string>)
        [
            r.Company, r.Role ?? "", r.Code, r.Category, r.StatedBy, r.Quote ?? "", r.EvidenceKind, r.Evidence, r.Primary ? "yes" : "", r.Confidence, CentralText.At(r.Captured),
        ])];

    /// <summary>The window the headline counts: the first day of the month five months back, through today, Central.</summary>
    public static (DateOnly From, DateOnly Through) Window(DateOnly today) => (new DateOnly(today.Year, today.Month, 1).AddMonths(-5), today);

    /// <summary>The pulls of a booked call in the window at High or Medium, and those last minute among them.</summary>
    public static (List<OpportunityView> AfterBooking, List<OpportunityView> LastMinute) Pulls(OutcomeReport report, DateOnly today)
    {
        var (from, through) = Window(today);
        var after = report.Opportunities.Where(o => o.PulledAfterBooking && o.Confidence is "High" or "Medium" && o.PulledAt is { } p
            && DateOnly.FromDateTime(OutcomeClock.Local(p)) is var day && day >= from && day <= through).OrderBy(o => o.PulledAt).ToList();
        return (after, [.. after.Where(o => o.LastMinute)]);
    }

    /// <summary>The one line for Steve: "Last-minute pulls in 6 months: N (all pulls after a booked call: M). Top reason: X."</summary>
    public static string Headline(OutcomeReport report, DateOnly today)
    {
        var (after, last) = Pulls(report, today);
        return string.Create(CultureInfo.InvariantCulture, $"Last-minute pulls in 6 months: {last.Count} (all pulls after a booked call: {after.Count}). Top reason: {TopReason(report, today)}.");
    }

    /// <summary>The primary reason most of the pulls after a booked call gave; under three of those, the top among every pull too, each named.</summary>
    public static string TopReason(OutcomeReport report, DateOnly today)
    {
        var (after, _) = Pulls(report, today);
        string Top(IEnumerable<OpportunityView> rows) => rows.Where(o => o.ReasonCode is not null).GroupBy(o => o.ReasonCode!).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => $"{g.Key} ({g.Count()})").FirstOrDefault() ?? "none";
        if (after.Count >= 3)
        {
            return Top(after);
        }
        var (from, through) = Window(today);
        var pulls = report.Opportunities.Where(o => o.OutcomeCode == "PULLED_BY_THEM" && o.Confidence is "High" or "Medium" && o.PulledAt is { } p && DateOnly.FromDateTime(OutcomeClock.Local(p)) is var d && d >= from && d <= through);
        return $"{Top(after)} among pulls after a booked call; {Top(pulls)} among all pulls by them";
    }

    /// <summary>The Stats tab: the refresh line, then four blocks, each with its own header row and a blank row between.</summary>
    public static List<IReadOnlyList<string>> Stats(OutcomeReport report, DateTimeOffset now)
    {
        var today = DateOnly.FromDateTime(OutcomeClock.Local(now));
        var (after, last) = Pulls(report, today);
        var (from, _) = Window(today);
        int noCall = report.Opportunities.Count(o => o.OutcomeCode == "PULLED_BY_THEM" && !o.PulledAfterBooking && o.Confidence is "High" or "Medium" && o.PulledAt is { } p && DateOnly.FromDateTime(OutcomeClock.Local(p)) >= from);
        var grid = new List<IReadOnlyList<string>>
        {
            new[] { $"Refreshed {CentralText.At(now)} Central, through tracker Count {report.ThroughCount.ToString(CultureInfo.InvariantCulture)}" },
            new[] { Headline(report, today) },
            Array.Empty<string>(),
            new[] { $"Last 6 months ({CentralText.Day(from)} to {CentralText.Day(today)})", "Count" },
            new[] { "Last-minute pulls (72 hours or less)", Num(last.Count) },
            new[] { "All pulls after a booked call", Num(after.Count) },
            new[] { "Top reason", TopReason(report, today) },
            new[] { "Pulls with no booked call", Num(noCall) },
            new[] { "Held out at Low confidence", Num(report.Opportunities.Count(o => o.OutcomeCode == "PULLED_BY_THEM" && o.Confidence == "Low")) },
            Array.Empty<string>(),
            new[] { "Company", "Role", "Stage", "Pulled at", "Booked call", "Lead hours", "Lead bucket", "Last minute", "Primary reason", "Quote", "Evidence" },
        };
        grid.AddRange(after.Select(o => (IReadOnlyList<string>)[o.Company, o.Role ?? "", o.Stage, CentralText.At(o.PulledAt), CentralText.At(o.BookedCall), CentralText.Hours(o.LeadMinutes), LeadTime.Bucket(o.LeadMinutes) ?? "", o.LastMinute ? "yes" : "", o.ReasonCode ?? "", o.Quote ?? "", o.Evidence ?? ""]));
        grid.Add([]);
        grid.Add(["Month", "Outcome", "Stage", "Reason category", "Reason", "Opportunities", "Pulled after booking", "Last minute"]);
        grid.AddRange(report.Stats.OrderByDescending(s => s.Month).ThenBy(s => s.Outcome, StringComparer.Ordinal).ThenBy(s => s.Stage, StringComparer.Ordinal).ThenBy(s => s.Reason ?? "", StringComparer.Ordinal)
            .Select(s => (IReadOnlyList<string>)[CentralText.Month(s.Month), s.Outcome, s.Stage, s.Category ?? "", s.Reason ?? "", Num(s.Opportunities), Num(s.PulledAfterBooking), Num(s.LastMinute)]));
        grid.Add([]);
        grid.Add(["Coverage", "Tracker rows"]);
        grid.AddRange(report.Coverage.OrderBy(c => c.Kind, StringComparer.Ordinal).Select(c => (IReadOnlyList<string>)[c.Kind, Num(c.Rows)]));
        return grid;
    }

    /// <summary>The stats file: the rules line, the refresh line, the headline, then the Stats tab's blocks as markdown tables.</summary>
    public static string StatsFile(OutcomeReport report, DateTimeOffset now)
    {
        var grid = Stats(report, now);
        var text = new StringBuilder("> RULES FIRST: read systemRules.md before acting on this file (MASTER RULE: if stuck or a tech glitch happens, retry, then reread the .md rules).\n\n");
        text.Append("# OUTCOME-STATS: how the job hunt's opportunities ended, and why\n\n");
        text.Append(Headline(report, DateOnly.FromDateTime(OutcomeClock.Local(now)))).Append("\n\n").Append(grid[0][0]).Append(". Written by the Function's outcomes pass; the same numbers are on the Sheet's Stats tab.\n");
        foreach (var block in Blocks(grid.Skip(3)))
        {
            text.Append('\n').Append("| ").Append(string.Join(" | ", block[0].Select(Cell))).Append(" |\n|").Append(string.Concat(block[0].Select(_ => " --- |"))).Append('\n');
            foreach (var row in block.Skip(1))
            {
                text.Append("| ").Append(string.Join(" | ", row.Select(Cell))).Append(" |\n");
            }
        }
        return text.ToString();
    }

    /// <summary>A lower-case hex SHA-256 of grids, cell by cell, so equal grids hash equal and nothing else does.</summary>
    public static string Hash(params IEnumerable<IReadOnlyList<string>>[] grids)
    {
        var text = new StringBuilder();
        foreach (var grid in grids)
        {
            foreach (var row in grid)
            {
                text.Append(string.Join('\u001F', row)).Append('\u001E');
            }
            text.Append('\u001D');
        }
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    /// <summary>A grid as the Sheet hands it back: each row's trailing empty cells and the trailing empty rows dropped.</summary>
    public static List<List<string>> Trimmed(IEnumerable<IReadOnlyList<string>> grid)
    {
        var rows = grid.Select(r => r.Reverse().SkipWhile(c => c.Length == 0).Reverse().ToList()).ToList();
        while (rows.Count > 0 && rows[^1].Count == 0)
        {
            rows.RemoveAt(rows.Count - 1);
        }
        return rows;
    }

    private static IEnumerable<List<IReadOnlyList<string>>> Blocks(IEnumerable<IReadOnlyList<string>> rows)
    {
        var block = new List<IReadOnlyList<string>>();
        foreach (var row in rows)
        {
            if (row.Count == 0)
            {
                if (block.Count > 0)
                {
                    yield return block;
                }
                block = [];
                continue;
            }
            block.Add(row);
        }
        if (block.Count > 0)
        {
            yield return block;
        }
    }

    private static string Cell(string value) => value.Replace("|", "/", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);

    private static string Num(int n) => n.ToString(CultureInfo.InvariantCulture);
}
