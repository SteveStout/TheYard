namespace JobHunt.Server.Application.Features.Run;

/// <summary>The reconnect source on the messages worklist (ReconnectFile).</summary>
public sealed partial class WorklistBuilder
{
    /// <summary>
    /// Up to three message candidates from the reconnect file, behind every candidate the morning already has, so the accept
    /// follow-ups and the Day 7 rows go first: none when the switch is off or the file is missing, and every day of the week; the network
    /// rows only while the switch file also says "reconnect-network: on", and the peers among them (staff engineers and architects,
    /// rank 4) only while it also says "reconnect-peers: on". A person
    /// the tracker already names, one the messages gate holds, one in a campaign sequence, and a company with a reconnect in the
    /// last 30 days are passed over for the next person, and each one passed over is named with its reason (a gate that passed the
    /// only eligible person over as a former employer once left the run saying only "Nothing on the worklist"); the messages gate
    /// lets this note reach <see cref="ReconnectFile.FormerAllowed"/>. The same gates run again on the row in FinishAsync.
    /// </summary>
    private async Task<(IReadOnlyList<Candidate> Rows, IReadOnlyList<Dropped> Passed)> ReconnectAsync(DayReads reads, IReadOnlyList<SequencePerson> sequence, CancellationToken ct)
    {
        string? switches = await share.ExistsAsync(ReconnectFile.SwitchPath, ct) ? await share.ReadAsync(ReconnectFile.SwitchPath, ct) : null;
        if (!ReconnectFile.On(switches) || !await share.ExistsAsync(ReconnectFile.Path, ct))
        {
            return ([], []);
        }
        bool network = ReconnectFile.NetworkOn(switches);
        var people = ReconnectFile.Parse(await share.ReadAsync(ReconnectFile.Path, ct), ReconnectFile.PeersOn(switches)).Where(person => network || person.Source != ReconnectFile.Network).ToList();
        var passed = new List<Dropped>();
        string? Refuse(ReconnectPerson person)
        {
            string? why = (reads.Gate.OnAnyRow(person.Person) ? "on the tracker already" : null)
                ?? reads.Gate.Blacklisted(person.Person, person.Company, person.Profile)
                ?? reads.Gate.Message(person.Person, person.Company, ReconnectFile.FormerAllowed)
                ?? SequenceFile.Message(sequence, person.Person, person.Company)
                ?? ReconnectFile.Recent(person.Company, reads.Rows, reads.Day);
            if (why is not null)
            {
                passed.Add(new Dropped($"{person.Person}, {person.Company}", $"reconnect passed over: {why}"));
            }
            return why;
        }
        IReadOnlyList<Candidate> rows = [.. ReconnectFile.Pick(people, Refuse).Select(person => new Candidate(person.Person, person.Company, WorkAction.Message, ReconnectFile.Text(person), person.Profile,
            ReconnectFile.Source(person), Pair: ReconnectFile.Mark, FollowUp: true))];
        return (rows, passed);
    }
}
