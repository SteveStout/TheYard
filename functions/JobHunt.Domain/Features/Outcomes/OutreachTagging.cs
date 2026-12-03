namespace JobHunt.Domain.Features.Outcomes;

/// <summary>
/// RULE 87's tag (OutreachArms.Derive, the only code that sets it) on every opportunity that has an application row: read
/// once when it has none yet, and again each pass for <see cref="RetagDays"/> days after the application, since the paired
/// touch and the campaign's email follow it. An opportunity with no application keeps a null arm. Part of the outcomes plan.
/// </summary>
public static class OutreachTagging
{
    /// <summary>How many days back an application's tag is read again: a touch of the next seven days can still make it late.</summary>
    public const int RetagDays = 8;

    /// <summary>Writes the tag onto each opportunity it changes and marks that opportunity changed.</summary>
    /// <param name="opportunities">The opportunities by key.</param>
    /// <param name="linked">Each linked tracker Count and the key of its opportunity.</param>
    /// <param name="rows">The master's rows as read.</param>
    /// <param name="master">The master's cells.</param>
    /// <param name="emails">The campaign's real sends that name an application's Count.</param>
    /// <param name="today">The Central day.</param>
    public static void Apply(IReadOnlyDictionary<string, OpportunityDraft> opportunities, IReadOnlyDictionary<int, string> linked, IReadOnlyList<OutcomeRow> rows,
        IReadOnlyList<string[]> master, IReadOnlyList<PairedEmail> emails, DateOnly today)
    {
        var applications = rows.Where(r => r.Day is not null && linked.ContainsKey(r.Count) && r.IsApplication)
            .GroupBy(r => linked[r.Count], StringComparer.Ordinal).ToList();
        if (applications.Count == 0)
        {
            return;
        }
        var touchRows = master.Where(r => r.Length >= 7 && (r[6].Contains("PAIRED:", StringComparison.Ordinal) || r[6].Contains("EMAIL SENT", StringComparison.Ordinal))).ToList();
        foreach (var group in applications)
        {
            var opp = opportunities[group.Key];
            var mine = group.OrderBy(r => r.Count).ToList();
            if (opp.OutreachArm is not null && mine[^1].Day < today.AddDays(-RetagDays))
            {
                continue;
            }
            var tags = mine.Select(r => OutreachArms.Derive([.. r.Cells], touchRows, emails)).ToList();
            var tag = tags.FirstOrDefault(t => t.OutreachArm == OutreachArms.Plus) ?? tags.FirstOrDefault(t => t.MatchTier is not null) ?? tags[0];
            if (opp.MatchScore != tag.MatchScore || opp.MatchTier != tag.MatchTier || opp.OutreachArm != tag.OutreachArm || opp.PairedAt != tag.PairedAt
                || opp.PairedTrackerCount != tag.PairedTrackerCount || opp.PairedLate != tag.PairedLate || opp.BumpDue != tag.BumpDue)
            {
                (opp.MatchScore, opp.MatchTier, opp.OutreachArm, opp.PairedAt, opp.PairedTrackerCount, opp.PairedLate, opp.BumpDue) =
                    (tag.MatchScore, tag.MatchTier, tag.OutreachArm, tag.PairedAt, tag.PairedTrackerCount, tag.PairedLate, tag.BumpDue);
                opp.Changed = true;
            }
        }
    }
}
