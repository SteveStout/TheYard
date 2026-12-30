using System.Globalization;

namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// The invite worklist. A queue block whose person the tracker already shows invited is closed in its own queue file
/// the morning it is skipped for that reason (one "- Item N ... DROPPED" line, which QueueBlocks reads as closed), so the
/// next morning offers someone new instead of the same names: a live run only, and only in a queue file the write policy
/// lets the program write (the feed's QUEUE-hotmgr and QUEUE-pounce files). Every gate is the same as before. The order is
/// RULE 87's (Pairing.Rank): rows at a company with an application today first, the poster's before the leader's, then
/// the week's unpaired applications, then the campaign's decision makers (CampaignContacts: the people the
/// leaders lane found for a posting, applied or not), then the other cold rows hottest first (HotRank), so paired touches
/// take the room first and the campaign's come next, and the research list's companies (ResearchList, ResearchRows) last, each a
/// "[First name]" row the lane gives the leader it reads that morning, so a day with no postings still fills its room. A
/// research company that already holds a named person this week gets no row. No ceiling moves. A person the campaign's sequence file shows closed
/// (30 quiet days after the last touch) or at three touches in 14 days is left out (SequenceFile.Invite).
/// A paired block whose posting the jobs lane rejected (RejectedPostings) is left out too, so no note names a role the
/// lane turned down.
/// </summary>
public sealed partial class WorklistBuilder
{
    /// <summary>The invite worklist.</summary>
    /// <param name="reads">The morning's reads.</param>
    /// <param name="room">Invites left today.</param>
    /// <param name="dry">True for a dry run.</param>
    /// <param name="ct">Stops the build.</param>
    public async Task<Worklist> InvitesAsync(DayReads reads, int room, bool dry, CancellationToken ct)
    {
        var applications = Pairing.Applications(reads.Rows, reads.Day);
        var blocks = CampaignContacts.Order(Pairing.Rank(HotRank.Order(reads.Queues.Where(block => block.Action == WorkAction.Invite), reads.Rows, reads.Day), applications, reads.Day), applications, await CampaignAsync(reads.Day, ct), reads.Day);
        var (_, sequence) = await SequenceAsync(reads.Day, ct);
        var heading = blocks.ToDictionary(block => block.Source, block => block.Person, StringComparer.Ordinal);
        var research = await ResearchAsync(reads.Day, ct);
        var named = (await CampaignRolesAsync(reads.Day, ct)).Values.Select(role => role.Company).ToList();
        var rejected = await ApplyPostings.RejectedAsync(share, reads.Day, ct);
        var posting = blocks.Where(block => block.Posting.Length > 0).ToDictionary(block => block.Source, block => block.Posting, StringComparer.Ordinal);
        var candidates = blocks
            .Select(block => new Candidate(block.Text.Contains(Placeholder, StringComparison.OrdinalIgnoreCase) ? string.Empty : block.Person, block.Company, WorkAction.Invite, block.Text, block.Url, block.Source, Budget: block.Budget))
            .Concat(research.Select(company => new Candidate(string.Empty, company.Company, WorkAction.Invite, ResearchRows.Text(company), string.Empty, ResearchRows.Source(company))));
        var invited = new List<string>();
        Worklist list = await FinishAsync(candidates, reads, candidate =>
        {
            string? reason = Held(reads, candidate)
                ?? (posting.TryGetValue(candidate.Source, out string? link) && rejected.Holds(link) is { } turnedDown ? RejectedPostings.Reason(turnedDown) : null)
                ?? reads.Gate.Invite(candidate.Person, candidate.Company) ?? HeadingGate(reads, candidate, heading)
                ?? SequenceFile.Invite(sequence, candidate.Person.Length > 0 ? candidate.Person : heading.GetValueOrDefault(candidate.Source, string.Empty), candidate.Company)
                ?? (ResearchRows.Is(candidate.Source) ? NamedThisWeek(reads, candidate.Company, named) : null);
            if (reason is "already invited" || reason?.EndsWith(": already invited", StringComparison.Ordinal) == true)
            {
                invited.Add(candidate.Source);
            }
            return reason;
        }, room, dry, ct);
        if (!dry)
        {
            await CloseInvitedAsync(blocks, invited, reads.Day, ct);
        }
        return list with { Dropped = ResearchLeftOut(list.Dropped, research) };
    }

    /// <summary>The research list's companies usable today (ResearchList), none when the file is missing.</summary>
    private async Task<IReadOnlyList<ResearchCompany>> ResearchAsync(DateOnly day, CancellationToken ct) =>
        await share.ExistsAsync(ResearchList.Path, ct) ? ResearchList.Usable(await share.ReadAsync(ResearchList.Path, ct), day) : [];

    /// <summary>
    /// Why a research company gets no row today because it already holds a named person this week: a tracker row naming
    /// someone there in the last seven days, or a campaign contact of the week.
    /// </summary>
    private static string? NamedThisWeek(DayReads reads, string company, IReadOnlyList<string> campaign)
    {
        string[]? row = reads.Rows.LastOrDefault(row => row.Length >= 7 && ApplicationCap.Same(row[2], company) && PersonGate.Name(row[1]) is { Length: > 0 } name && name != "na"
            && !ApplicationCap.Same(row[1], company) && TrackerKinds.Day(row) is { } day && reads.Day.DayNumber - day.DayNumber is >= 0 and < CampaignContacts.Days);
        if (row is not null)
        {
            return $"the company already holds a named contact this week (Count {row[0].Trim()})";
        }
        return campaign.Any(named => ApplicationCap.Same(named, company)) ? "the company already holds a named contact this week (a campaign contact)" : null;
    }

    /// <summary>
    /// The left-out lines with the research companies' folded into one line a reason, so the DONE note names how many of
    /// the list waited and why without a line for each company.
    /// </summary>
    private static List<Dropped> ResearchLeftOut(IReadOnlyList<Dropped> dropped, IReadOnlyList<ResearchCompany> research)
    {
        var companies = research.Select(company => company.Company).ToHashSet(StringComparer.Ordinal);
        var kept = dropped.Where(line => !companies.Contains(line.What)).ToList();
        kept.AddRange(dropped.Where(line => companies.Contains(line.What)).GroupBy(line => line.Reason, StringComparer.Ordinal)
            .Select(group => new Dropped($"{group.Count()} research {(group.Count() == 1 ? "company" : "companies")} ({string.Join(", ", group.Select(line => line.What))})", $"{group.Key}; {ResearchList.Path} keeps them for another morning")));
        return kept;
    }

    /// <summary>Appends one closing line a block to each queue file the program may write.</summary>
    private async Task CloseInvitedAsync(IReadOnlyList<QueueBlock> blocks, IReadOnlyList<string> sources, DateOnly day, CancellationToken ct)
    {
        foreach (var file in blocks.Where(block => sources.Contains(block.Source, StringComparer.Ordinal)).GroupBy(block => block.Source[..block.Source.LastIndexOf(':')], StringComparer.Ordinal))
        {
            string path = $"linkedin-proof/{file.Key}";
            if (!WritePolicy.Allowed(path) || !await share.ExistsAsync(path, ct))
            {
                continue;
            }
            string lines = string.Concat(file.Select(block => string.Create(CultureInfo.InvariantCulture,
                $"- Item {block.Number} ({(block.Person.Length > 0 ? block.Person + ", " : string.Empty)}{block.Company}): DROPPED, already invited (the tracker shows the invite), closed by the 6 AM program {day:yyyy-MM-dd} so it is not offered again\n")));
            await share.AppendAsync(path, "\n" + lines, ct);
        }
    }

    /// <summary>The campaign's people: the leaders lane's feed blocks, its Track A rows and the posted contacts of the last week.</summary>
    private async Task<IReadOnlySet<string>> CampaignAsync(DateOnly day, CancellationToken ct)
    {
        (List<string> feeds, List<string> trackA, List<string> posted) = await CampaignFilesAsync(day, ct);
        return CampaignContacts.People(feeds, trackA, posted);
    }

    /// <summary>The posting each campaign person was found for (CampaignContacts.Roles), which the job link step names in a campaign invite.</summary>
    /// <param name="day">The Central day.</param>
    /// <param name="ct">Stops the reads.</param>
    public async Task<IReadOnlyDictionary<string, CampaignRole>> CampaignRolesAsync(DateOnly day, CancellationToken ct)
    {
        (List<string> feeds, List<string> trackA, List<string> posted) = await CampaignFilesAsync(day, ct);
        return CampaignContacts.Roles(feeds, trackA, posted);
    }

    /// <summary>The three kinds of campaign file of the last week, newest day first, read once a day per builder.</summary>
    private async Task<(List<string> Feeds, List<string> TrackA, List<string> Posted)> CampaignFilesAsync(DateOnly day, CancellationToken ct)
    {
        if (campaignFiles is { } held && held.Day == day)
        {
            return held.Files;
        }
        var feeds = new List<string>();
        var trackA = new List<string>();
        var posted = new List<string>();
        for (int back = 0; back < CampaignContacts.Days; back++)
        {
            DateOnly on = day.AddDays(-back);
            foreach ((string path, List<string> into) in new[] { (CampaignContacts.FeedFile(on), feeds), (CampaignContacts.TrackAFile(on), trackA), (CampaignContacts.PostedFile(on), posted) })
            {
                if (await share.ExistsAsync(path, ct))
                {
                    into.Add(await share.ReadAsync(path, ct));
                }
            }
        }
        campaignFiles = (day, (feeds, trackA, posted));
        return (feeds, trackA, posted);
    }

    private (DateOnly Day, (List<string> Feeds, List<string> TrackA, List<string> Posted) Files)? campaignFiles;

    private static string? HeadingGate(DayReads reads, Candidate candidate, IReadOnlyDictionary<string, string> heading) =>
        candidate.Person.Length == 0 && heading.TryGetValue(candidate.Source, out string? named) && named.Length > 0 && reads.Gate.Invite(named, candidate.Company) is { } why
            ? $"the heading names {named}: {why}"
            : null;
}
