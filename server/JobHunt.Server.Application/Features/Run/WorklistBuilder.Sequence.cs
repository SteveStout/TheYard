namespace JobHunt.Server.Application.Features.Run;

/// <summary>The campaign's sequence on the messages and invites worklists (SequenceFile).</summary>
public sealed partial class WorklistBuilder
{
    /// <summary>
    /// The people of the newest sequence file: today's, else the newest of the two days before, else nobody, so a morning
    /// the Function wrote no file sends what it sent before the sequence existed.
    /// </summary>
    private async Task<(DateOnly Day, IReadOnlyList<SequencePerson> People)> SequenceAsync(DateOnly day, CancellationToken ct)
    {
        for (int back = 0; back <= SequenceFile.Days; back++)
        {
            string path = SequenceFile.For(day.AddDays(-back));
            if (await share.ExistsAsync(path, ct))
            {
                return (day.AddDays(-back), SequenceFile.Parse(await share.ReadAsync(path, ct)));
            }
        }
        return (day, []);
    }

    /// <summary>
    /// One message candidate a person the file says is due on LinkedIn: Steve's Day 7 line, built here by code, with the
    /// profile the tracker holds (else the file's own address). Its tracker row ends on SequenceFile.Mark.
    /// </summary>
    private static IEnumerable<Candidate> SequenceCandidates(IReadOnlyList<SequencePerson> people, DayReads reads, DateOnly fileDay) =>
        SequenceFile.DueOnLinkedIn(people).Select(person => new Candidate(person.Name, person.Company, WorkAction.Message,
            SequenceFile.FollowUp(person.Name, person.RoleTitle),
            Profile(reads, person.Name, person.Company) is { Length: > 0 } tracked ? tracked : person.ThreadUrl,
            $"{SequenceFile.For(fileDay)}, day 7", Pair: SequenceFile.Mark, Sequence: true));

    /// <summary>
    /// The messages gate with the sequence in it: the Day 7 row is held only by a hold for Steve, the company gates, the
    /// person writing in, or the follow-up already on the tracker; any other message to a person in the file is left out.
    /// A row whose queue named the person otherwise than the tracker passes the same gate under both names.
    /// </summary>
    private static string? SequenceMessageGate(DayReads reads, Candidate candidate, IReadOnlyList<SequencePerson> people)
    {
        if (!candidate.Sequence)
        {
            return MessageGate(reads, candidate) ?? SequenceFile.Message(people, candidate.Person, candidate.Company)
                ?? (candidate.Queued.Length > 0 ? SequenceMessageGate(reads, candidate with { Person = candidate.Queued, Queued = string.Empty }, people) : null);
        }
        string[]? sent = reads.Rows.FirstOrDefault(row => row.Length >= 7 && PersonGate.Name(row[1]) == PersonGate.Name(candidate.Person)
            && row[6].Contains(SequenceFile.Mark.Trim(), StringComparison.Ordinal) && TrackerKinds.Sent(row));
        return Held(reads, candidate) ?? reads.Gate.SequenceMessage(candidate.Person, candidate.Company)
            ?? (sent is null ? null : $"the Day 7 follow-up already went (Count {sent[0].Trim()})");
    }
}
