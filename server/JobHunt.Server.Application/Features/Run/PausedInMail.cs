namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// RULE 87's paused-room case (answer A3, "for a Tier 1 row while the room is paused"): when the week's invite count has
/// brought the invite room to 0 under the pause (Ceilings.InvitePause), no invite goes, and a tier 1 paired row (the poster
/// or the leader of an application scored 8 to 10, with its note naming the posting's title) goes as a Premium InMail
/// instead, inside the day's message and action room: an InMail counts as a message and an action (answer A7), never as an
/// invite. The row is built by the same builder and gates as any invite row (PersonGate, BLACKLIST.md and the rest stand)
/// and the lane reads its action as "inmail" in worklist.tsv; every other row stays queued, tiers 2 and 3 for the email leg.
/// </summary>
public static class PausedInMail
{
    /// <summary>True when the pause, and not the day's invite or action ceiling, has taken the invite room to 0.</summary>
    /// <param name="before">The day's counts before the run.</param>
    /// <param name="ceilings">The ceilings.</param>
    public static bool Paused(OutreachCounts before, Ceilings ceilings) => ceilings.InvitePause - 1 - before.InvitesWeek <= 0;

    /// <summary>True for a row paired with a tier 1 application whose note names a posting title the InMail's subject can carry.</summary>
    /// <param name="row">The worklist row.</param>
    public static bool Qualifies(WorkRow row) =>
        row.Action == WorkAction.Invite && row.Role.Length > 0 && row.Pair.Contains(" T1", StringComparison.Ordinal) && row.Pair.Contains("PAIRED:", StringComparison.Ordinal);

    /// <summary>The invite worklist: as it always was while there is invite room, the tier 1 paired rows as InMails while the pause holds it at 0.</summary>
    /// <param name="builder">The worklist builder.</param>
    /// <param name="links">The job link step, when the run has one.</param>
    /// <param name="reads">The morning's reads.</param>
    /// <param name="ceilings">The ceilings.</param>
    /// <param name="before">The day's counts before the run.</param>
    /// <param name="invitesRoom">Invites left today.</param>
    /// <param name="dry">True for a dry run.</param>
    /// <param name="ct">Stops the build.</param>
    public static async Task<Worklist> InvitesAsync(WorklistBuilder builder, JobLinks? links, DayReads reads, Ceilings ceilings, OutreachCounts before, int invitesRoom, bool dry, CancellationToken ct)
    {
        bool paused = invitesRoom == 0 && Paused(before, ceilings);
        Worklist built = await builder.InvitesAsync(reads, paused ? before.MessageRoom(ceilings, 0) : invitesRoom, dry, ct);
        if (links is not null)
        {
            built = await links.ApplyAsync(reads, Task.FromResult(built), await builder.CampaignRolesAsync(reads.Day, ct), ct);
        }
        return paused ? Restrict(built, before.InvitesWeek, ceilings.InvitePause) : built;
    }

    /// <summary>Keeps the tier 1 paired rows, marked InMail only; every other row stays queued with the pause as its reason.</summary>
    /// <param name="list">The invite worklist the builder and the job link step made.</param>
    /// <param name="week">The rolling seven days' invite count.</param>
    /// <param name="pause">The pause.</param>
    public static Worklist Restrict(Worklist list, int week, int pause)
    {
        var kept = list.Rows.Where(Qualifies).Select(row => row with { InMailOnly = true, Note = $"{(row.Note.Length > 0 ? row.Note + "; " : string.Empty)}invite room paused at {pause}, tier 1 goes as an InMail" }).ToList();
        var left = list.Rows.Where(row => !Qualifies(row)).Select(row => new Dropped($"{row.Person} {row.Company}".Trim(),
            $"over the day's room, stays queued (the invite room is paused: {week} invites in 7 days, the pause at {pause}; only a tier 1 paired row goes, as an InMail)")).ToList();
        return list with { Rows = kept, Texts = list.Texts.Where(text => kept.Any(row => row.Row == text.Key)).ToDictionary(), Dropped = [.. list.Dropped, .. left] };
    }
}
