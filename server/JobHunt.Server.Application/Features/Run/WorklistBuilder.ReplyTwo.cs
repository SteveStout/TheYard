namespace JobHunt.Server.Application.Features.Run;

/// <summary>The messages worklist's reading of a format 2 queue (ReplyQueueTwo).</summary>
public sealed partial class WorklistBuilder
{
    /// <summary>
    /// Sections B and C of a format 2 queue: an item with a draft becomes a candidate when its draft greets the person it
    /// names, an item the reply lane held is dropped with the lane's own reason, and a line the grammar does not read is
    /// named. Sections A and E are Steve's (warm replies and rejection reads) and never become a send. A held line in
    /// another section that points at section B is no hold on the person section B carries with a draft, and a held reason
    /// for a person whose only earlier outbound is the invite note never cites Rule 25 (LeftOut.FirstFollowUp). A "company unread"
    /// hold for a person whose profile was read (EmployerReads) reads the verdict instead: closed for good, the company read, or,
    /// at a hiring-signal or research company, SAMPLE 73 Version A written by the program. A drafted item's person is the tracker's,
    /// found by the Count the line cites (ReplyQueueTwo.Tracked), and its address the tracker's newest, else the employer read's.
    /// </summary>
    private async Task<Worklist> MessagesTwoAsync(string newest, string queue, DayReads reads, List<Candidate> candidates, IReadOnlyList<SequencePerson> sequence, int room, bool dry, CancellationToken ct)
    {
        var dropped = new List<Dropped>();
        var retired = await share.ExistsAsync(WritePolicy.RetiredTable, ct) ? LeftOut.Retired(await share.ReadAsync(WritePolicy.RetiredTable, ct)) : [];
        var employers = await share.ExistsAsync(EmployerReads.Path, ct) ? EmployerReads.Parse(await share.ReadAsync(EmployerReads.Path, ct)) : new Dictionary<string, EmployerRead>();
        var retiring = new List<string>();
        int earlier = 0;
        dropped.AddRange(ReplyQueueTwo.Unread(queue).Select(line => new Dropped($"{newest} section {line}", "holds text this program could not read as items; read it by hand")));
        var lines = ReplyQueueTwo.Lines(queue).Where(line => line.Section is "B" or "C").ToList();
        var carried = lines.Where(line => line.Section == "B" && line.Draft.Length > 0 && line.Person.Length > 0).Select(line => PersonGate.Name(line.Person)).ToHashSet(StringComparer.Ordinal);
        foreach (QueueLine read in lines)
        {
            if (read.Section != "B" && read.Held.Length > 0 && read.Person.Length > 0 && carried.Contains(PersonGate.Name(read.Person)) && LeftOut.PointsAtB(read.Held))
            {
                continue;
            }
            QueueLine line = read.Held.Length > 0 && read.Person.Length > 0 && reads.Gate.OnlyTheInvite(read.Person) ? read with { Held = LeftOut.FirstFollowUp(read.Held) } : read;
            if (line.Person.Length > 0 && EmployerReads.Unread(line.Held) && employers.TryGetValue(PersonGate.Name(line.Person), out EmployerRead? employer))
            {
                if (EmployerReads.Writes(employer))
                {
                    candidates.Add(new Candidate(line.Person, employer.Employer, WorkAction.Message, EmployerReads.VersionA(line.Person), employer.Profile, $"{EmployerReads.Path}, {line.Reference}", FollowUp: true));
                    continue;
                }
                line = line with { Held = EmployerReads.Held(employer) };
            }
            string name = line.Person.Length > 0 ? line.Person : line.Company;
            if (line.Held.Length > 0 && LeftOut.Permanent(line.Held))
            {
                if (retired.Contains(LeftOut.Key(name)))
                {
                    earlier++;
                }
                else if (!retiring.Any(r => r.StartsWith(LeftOut.Key(name) + "\t", StringComparison.Ordinal)))
                {
                    dropped.Add(new Dropped(name, $"retired, settled for good: held by the reply lane: {line.Held}"));
                    retiring.Add(LeftOut.Line(name, line.Held, reads.Day));
                }
                continue;
            }
            if (line.Held.Length > 0)
            {
                dropped.Add(new Dropped(name, $"held by the reply lane: {line.Held}"));
                continue;
            }
            if (!await share.ExistsAsync(line.Draft, ct))
            {
                dropped.Add(new Dropped(name, $"the draft file is missing: {line.Draft}"));
                continue;
            }
            string body = ReplyQueue.Body(await share.ReadAsync(line.Draft, ct));
            string first = ReplyQueue.Greeted(body);
            if (line.Person.Length > 0 && !line.Person.StartsWith(first + " ", StringComparison.OrdinalIgnoreCase))
            {
                dropped.Add(new Dropped(name, $"the draft greets {first}"));
                continue;
            }
            string company = line.Company.Length > 0 ? line.Company : reads.Gate.CompanyOf(line.Person);
            if (ReplyQueue.WhoIs(line.Person, first, company, reads.Rows) is not { } person)
            {
                dropped.Add(new Dropped(name, $"the draft greets {first}, and no one tracker person at {company} by that name gives a full name to check Rule 25 by"));
                continue;
            }
            string tracked = ReplyQueueTwo.Tracked(line.Reference, person, company, reads.Rows);
            string url = Profile(reads, tracked, company) is { Length: > 0 } address ? address : Read(employers, tracked) ?? Read(employers, person) ?? string.Empty;
            candidates.Add(new Candidate(tracked, company, WorkAction.Message, body, url, $"linkedin-queue.md {line.Section}, {line.Reference}, {line.Draft}", FollowUp: true,
                Queued: tracked == person ? string.Empty : person));
        }
        if (earlier > 0)
        {
            dropped.Add(new Dropped($"{earlier} people", $"retired on an earlier morning, each reason settled for good and kept in {WritePolicy.RetiredTable} beside the tracker row it cites"));
        }
        if (retiring.Count > 0 && !dry)
        {
            await share.AppendAsync(WritePolicy.RetiredTable, string.Concat(retiring), ct);
        }
        var (reconnects, passedOver) = await ReconnectAsync(reads, sequence, ct);
        candidates.AddRange(reconnects);
        dropped.AddRange(passedOver);
        Worklist list = await FinishAsync(candidates, reads, candidate => SequenceMessageGate(reads, candidate, sequence), room, dry, ct);
        return list with { Dropped = [.. dropped, .. list.Dropped] };
    }

    /// <summary>The profile address an employer read holds for the person (nightly/accept-employers.tsv), or null.</summary>
    private static string? Read(IReadOnlyDictionary<string, EmployerRead> employers, string person) =>
        employers.TryGetValue(PersonGate.Name(person), out EmployerRead? read) && ProfileLink().Match(read.Profile) is { Success: true } link ? "https://www." + link.Value : null;
}
