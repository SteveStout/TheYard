namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// The job link step of the invite worklist (JobLinkNote): run on the finished list, so the builder keeps its five
/// ports. The posting link finds the application and its live title; since the one-link invite note the note names the title
/// and carries only the tagged review link. A note is rebuilt when the tracker holds a submitted application at the person's company with a posting link
/// (Pairing.Submitted, on any channel: the program's own apply rows name the board, not "Application"), the board still
/// lists it, and the rebuilt note passes the same checks the queued one did and never says he applied; otherwise the
/// note is rebuilt without a posting (JobLinkNote.Cold), so every note leads with Check my work, and only a queued
/// note in a shape neither builder reads, or whose rebuild fails a check, goes out as it is. The application the row's queue block names wins, then today's, then the newest
/// of the week nobody has touched, then the newest ever. A row paired with an application of the last seven days carries
/// RULE 87's PAIRED marker for its tracker row, and when its note cannot fit under 300 with the title sentence it leaves
/// the list ("title does not fit in 300") for the next channel. A row the feed queued for one READY posting whose
/// application has not gone in names that posting the same way, with no PAIRED marker (RULE 87 item 1 as amended: the
/// touch never waits on the application); a posting its board no longer lists goes out with no role, as before. Each rebuilt row's expected count is the rebuilt note's,
/// and its role cell is the board's title: the subject of the InMail the lane sends when Connect asks for an email address.
/// </summary>
/// <param name="postings">The boards.</param>
/// <param name="prose">check_aiisms.py, which the rebuilt note passes like the queued one.</param>
public sealed class JobLinks(IPostingCheck postings, IProseCheck prose)
{
    /// <summary>The invite worklist with each note that can carry its job link rebuilt to carry it.</summary>
    /// <param name="reads">The morning's reads, for the tracker rows and the queue blocks.</param>
    /// <param name="building">The worklist as the builder made it.</param>
    /// <param name="ct">Stops the reads.</param>
    public Task<Worklist> ApplyAsync(DayReads reads, Task<Worklist> building, CancellationToken ct) =>
        ApplyAsync(reads, building, new Dictionary<string, CampaignRole>(), ct);

    /// <summary>
    /// The same, where a row no application pairs and whose person is one of the campaign's names the posting that person
    /// was found for: the approved DAY 0 card, "I saw your &lt;title&gt; posting and wanted to put a person behind the
    /// resume." with the one tagged link (JobLinkNote.DayZero). The title is the posting's own: the one its board gives
    /// today when the row's link is Greenhouse, Ashby or Lever, else the row's cell, never a guess. Its role cell stays
    /// empty, so the row is no paired touch and never turns into an InMail.
    /// </summary>
    /// <param name="reads">The morning's reads, for the tracker rows and the queue blocks.</param>
    /// <param name="building">The worklist as the builder made it.</param>
    /// <param name="roles">The campaign's people and the posting each was found for (CampaignContacts.Roles).</param>
    /// <param name="ct">Stops the reads.</param>
    public async Task<Worklist> ApplyAsync(DayReads reads, Task<Worklist> building, IReadOnlyDictionary<string, CampaignRole> roles, CancellationToken ct)
    {
        Worklist list = await building;
        var texts = list.Texts.ToDictionary();
        var rows = new List<WorkRow>();
        var dropped = new List<Dropped>(list.Dropped);
        var week = Pairing.Applications(reads.Rows, reads.Day);
        foreach (WorkRow row in list.Rows)
        {
            if (row.Action != WorkAction.Invite || !texts.TryGetValue(row.Row, out string? text))
            {
                rows.Add(row);
                continue;
            }
            QueueBlock? block = reads.Queues.FirstOrDefault(queued => queued.Source == row.Source);
            SentApplication? paired = Pairing.For(week, row.Company, block?.Posting ?? string.Empty, reads.Day);
            // A block the feed wrote for one posting pairs only with that posting's application (A21), never naming another
            // role at the company. When its form has not gone in, the note names that posting all the same, the day the role
            // is READY (RULE 87 item 1 as amended 12/17), while the board still lists it.
            bool named = block is { Posting.Length: > 0 };
            paired = named && paired is not null && !Pairing.SamePosting(block!.Posting, paired.Posting) ? null : paired;
            string? url = paired is not null ? (paired.Posting.Length > 0 ? paired.Posting : null) : named ? block!.Posting : Newest(reads, row.Company);
            (string? linked, bool noFit, string? title) = url is null ? (null, false, null) : await NoteAsync(text, url, ct);
            if (linked is not null)
            {
                texts[row.Row] = linked;
                rows.Add(row with { Expected = JobLinkNote.Expected(linked), Role = title!, Pair = paired is { Posting.Length: > 0 } ? Pairing.PairMark(paired.Posting, block?.Match ?? paired.Match) : string.Empty, Note = Pairing.LateNote(paired, reads.Day) });
            }
            else if (noFit && paired is { Posting.Length: > 0 })
            {
                texts.Remove(row.Row);
                dropped.Add(new Dropped($"{row.Person}, {row.Company}".Trim(' ', ','), $"{JobLinkNote.NoFit}; the paired touch goes to the next channel"));
            }
            else if (paired is null && await CampaignAsync(text, row, roles, ct) is { } day0)
            {
                texts[row.Row] = day0;
                rows.Add(row with { Expected = JobLinkNote.Expected(day0) });
            }
            else if (await ColdAsync(text, ct) is { } cold)
            {
                texts[row.Row] = cold;
                rows.Add(row with { Expected = JobLinkNote.Expected(cold) });
            }
            else
            {
                rows.Add(row);
            }
        }
        return list with { Rows = rows, Texts = texts, Dropped = dropped };
    }

    private async Task<string?> CampaignAsync(string text, WorkRow row, IReadOnlyDictionary<string, CampaignRole> roles, CancellationToken ct)
    {
        if (!roles.TryGetValue(CampaignContacts.Key(row.Person), out CampaignRole? found) || !ApplicationCap.Same(found.Company, row.Company))
        {
            return null;
        }
        string title = JobLinkNote.PostingUrl(found.Posting) is { } url && await postings.LiveTitleAsync(url, ct) is { Length: > 0 } live ? live : found.Role;
        return JobLinkNote.DayZero(text, title) is { } note
            && !JobLinkNote.SaysApplied(note, title) && TextCheck.Problems(note, invite: true).Count == 0 && await prose.CleanAsync(note, ct) ? note : null;
    }

    private async Task<string?> ColdAsync(string text, CancellationToken ct) =>
        JobLinkNote.Cold(text) is { } note && !JobLinkNote.SaysApplied(note) && TextCheck.Problems(note, invite: true).Count == 0 && await prose.CleanAsync(note, ct) ? note : null;

    private static string? Newest(DayReads reads, string company) => reads.Rows
        .Where(row => row.Length >= 7 && (Pairing.Submitted(row) || string.Equals(row[3].Trim(), "Application", StringComparison.OrdinalIgnoreCase)) && ApplicationCap.Same(row[2], company))
        .Select(row => JobLinkNote.PostingUrl(row[6])).LastOrDefault(found => found is not null);

    private async Task<(string? Note, bool NoFit, string? Title)> NoteAsync(string text, string url, CancellationToken ct)
    {
        if (!JobLinkNote.Readable(text) || await postings.LiveTitleAsync(url, ct) is not { Length: > 0 } title)
        {
            return (null, false, null);
        }
        string? note = JobLinkNote.Build(text, title);
        if (note is null)
        {
            return (null, true, title);
        }
        return !JobLinkNote.SaysApplied(note, title) && TextCheck.Problems(note, invite: true).Count == 0 && await prose.CleanAsync(note, ct) ? (note, false, title) : (null, false, title);
    }
}
