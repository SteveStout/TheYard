namespace JobHunt.Server.Application.Features.Run;

/// <summary>The reconnect source on the messages worklist (ReconnectFile).</summary>
public sealed partial class WorklistBuilder
{
    /// <summary>
    /// Up to three message candidates from the reconnect file, behind every candidate the morning already has, so the accept
    /// follow-ups and the Day 7 rows go first: none when the switch is off, on a weekend, or when the file is missing. A person
    /// the tracker already names, one the messages gate holds, one in a campaign sequence, and a company with a reconnect in the
    /// last 30 days are passed over for the next person; the same gates run again on the row in FinishAsync.
    /// </summary>
    private async Task<IReadOnlyList<Candidate>> ReconnectAsync(DayReads reads, IReadOnlyList<SequencePerson> sequence, CancellationToken ct)
    {
        if (!ReconnectFile.Sends(reads.Day) || !await share.ExistsAsync(ReconnectFile.SwitchPath, ct) || !ReconnectFile.On(await share.ReadAsync(ReconnectFile.SwitchPath, ct))
            || !await share.ExistsAsync(ReconnectFile.Path, ct))
        {
            return [];
        }
        var people = ReconnectFile.Parse(await share.ReadAsync(ReconnectFile.Path, ct));
        string? Refuse(ReconnectPerson person) =>
            (reads.Gate.OnAnyRow(person.Person) ? "on the tracker already" : null)
            ?? reads.Gate.Blacklisted(person.Person, person.Company, person.Profile)
            ?? reads.Gate.Message(person.Person, person.Company)
            ?? SequenceFile.Message(sequence, person.Person, person.Company)
            ?? ReconnectFile.Recent(person.Company, reads.Rows, reads.Day);
        return [.. ReconnectFile.Pick(people, Refuse).Select(person => new Candidate(person.Person, person.Company, WorkAction.Message, ReconnectFile.Text(person), person.Profile,
            ReconnectFile.Source(person), Pair: ReconnectFile.Mark, FollowUp: true))];
    }
}
