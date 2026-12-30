using System.Text.RegularExpressions;

namespace JobHunt.Server.Application.Features.Run;

/// <summary>A candidate with its text, before the cut.</summary>
/// <param name="Person">The person.</param>
/// <param name="Company">The company.</param>
/// <param name="Action">The action.</param>
/// <param name="Text">The drafted text, empty for an application.</param>
/// <param name="Url">The profile or posting URL.</param>
/// <param name="Source">Where it came from.</param>
/// <param name="Role">An application's posting title.</param>
/// <param name="Budget">True when its queue block carries the budget line, so its text may ask the timeline question.</param>
/// <param name="FollowUp">True for the reply lane's drafted follow-up after an accept, which SAMPLE 73's shape checks (TextCheck.FollowUpProblems).</param>
/// <param name="Pair">RULE 87's marker its tracker row ends on, empty for none.</param>
/// <param name="Remote">An application's READY row read as remote, null when unread.</param>
/// <param name="Sequence">True for the campaign's Day 7 follow-up (SequenceFile), built by code with no link, so no code is minted for it.</param>
/// <param name="Queued">The queue's name for the person when the tracker's differs (ReplyQueueTwo.Tracked), empty otherwise; the message gate reads both.</param>
public sealed record Candidate(string Person, string Company, WorkAction Action, string Text, string Url, string Source, string Role = "", bool Budget = false, bool FollowUp = false, string Pair = "", bool? Remote = null, bool Sequence = false, string Queued = "");

/// <summary>A lane's worklist: the rows, their texts, and what the gates left out.</summary>
/// <param name="Rows">The rows, cut to the day's room.</param>
/// <param name="Texts">Each row's text by its row number.</param>
/// <param name="Dropped">What was left out, with the gate's reason.</param>
/// <param name="Blockers">Postings behind an account wall, for the day's blockers list.</param>
public sealed record Worklist(IReadOnlyList<WorkRow> Rows, IReadOnlyDictionary<int, string> Texts, IReadOnlyList<Dropped> Dropped, IReadOnlyList<Posting> Blockers);

/// <summary>
/// Builds a lane's worklist from what is already drafted. Every text runs through the short checks and the proofread;
/// one that fails is dropped with a line and never fixed. The cut to the day's room happens before any code is minted,
/// so a row the lane will not reach spends nothing. A dry run mints nothing and carries a placeholder code. A text that
/// speaks of an application the tracker says is over waits for a person, and every application gets its own resume build
/// with the posting's title as its headline, a dry run's too, so a morning's first build is not its first proof. The
/// night's JOBS files are read before the older sweeps and the newest file first, so a posting two files both name
/// takes its title from the newest reading of the board. Invites are cut hottest first (HotRank), and a queue block's
/// profile address is the fallback when the tracker holds none for that person. A row BLACKLIST.md blocks is out first.
/// </summary>
/// <param name="share">The share.</param>
/// <param name="minter">make_ref.py.</param>
/// <param name="prose">check_aiisms.py.</param>
/// <param name="resumes">build_tailored_resume.py.</param>
/// <param name="config">The settings.</param>
public sealed partial class WorklistBuilder(IShare share, ICodeMinter minter, IProseCheck prose, IResumeBuilder resumes, ServerConfig config)
{
    private const string DryCode = "dryrun";
    private const string Placeholder = "[First name]";
    private const int NewestQueueDays = 4;

    /// <summary>The message worklist.</summary>
    /// <param name="reads">The morning's reads.</param>
    /// <param name="room">Messages left today.</param>
    /// <param name="dry">True for a dry run.</param>
    /// <param name="ct">Stops the build.</param>
    public async Task<Worklist> MessagesAsync(DayReads reads, int room, bool dry, CancellationToken ct)
    {
        var dropped = new List<Dropped>();
        var (fileDay, sequence) = await SequenceAsync(reads.Day, ct);
        var candidates = SequenceCandidates(sequence, reads, fileDay).Concat(reads.Queues.Where(block => block.Action == WorkAction.Message)
            .Select(block => new Candidate(block.Person, block.Company, WorkAction.Message, block.Text, Profile(reads, block.Person, block.Company) is { Length: > 0 } tracked ? tracked : block.Url, block.Source, Budget: block.Budget)))
            .ToList();
        if (await NewestReplyQueueAsync(reads.Day, ct) is { } newest)
        {
            string queue = await share.ReadAsync(newest, ct);
            if (ReplyQueueTwo.Is(queue))
            {
                return await MessagesTwoAsync(newest, queue, reads, candidates, sequence, room, dry, ct);
            }
            dropped.AddRange(ReplyQueue.Unread(queue).Select(section => new Dropped($"{newest} section {section}", "holds text this program could not read as items; read it by hand")));
            string? drafts = ReplyQueue.DraftFolder(queue);
            foreach (ReplyItem item in ReplyQueue.Items(queue))
            {
                string name = item.Person.Length > 0 ? item.Person : item.Company;
                string company = item.Company.Length > 0 ? item.Company : reads.Gate.CompanyOf(item.Person);
                string path = drafts is null || company.Length == 0 ? string.Empty : $"{drafts}/{ReplyQueue.DraftName(company)}";
                if (path.Length == 0 || !await share.ExistsAsync(path, ct))
                {
                    dropped.Add(new Dropped(name, "no drafted text"));
                    continue;
                }
                string body = ReplyQueue.Body(await share.ReadAsync(path, ct));
                string first = ReplyQueue.Greeted(body);
                if (item.Person.Length > 0 && !item.Person.StartsWith(first + " ", StringComparison.OrdinalIgnoreCase))
                {
                    dropped.Add(new Dropped(name, $"the draft greets {first}"));
                    continue;
                }
                string? person = ReplyQueue.WhoIs(item.Person, first, company, reads.Rows);
                if (person is null)
                {
                    dropped.Add(new Dropped(name, $"the draft greets {first}, and no one tracker person at {company} by that name gives a full name to check Rule 25 by"));
                    continue;
                }
                candidates.Add(new Candidate(person, company, WorkAction.Message, body, Profile(reads, person, company), $"{item.Source}, {path}", FollowUp: true));
            }
        }
        var (reconnects, passedOver) = await ReconnectAsync(reads, sequence, ct);
        candidates.AddRange(reconnects);
        dropped.AddRange(passedOver);
        Worklist list = await FinishAsync(candidates, reads, candidate => SequenceMessageGate(reads, candidate, sequence), room, dry, ct);
        return list with { Dropped = [.. dropped, .. list.Dropped] };
    }

    private async Task<string?> NewestReplyQueueAsync(DateOnly day, CancellationToken ct)
    {
        for (int back = 0; back < NewestQueueDays; back++)
        {
            string folder = RunSlot.DayFolder(day.AddDays(-back));
            foreach (string run in (await share.FoldersAsync(folder, "*-reply-*", ct)).Where(run => !run.EndsWith("-dry", StringComparison.Ordinal)).OrderDescending(StringComparer.Ordinal))
            {
                if (await share.ExistsAsync($"{run}/linkedin-queue.md", ct))
                {
                    return $"{run}/linkedin-queue.md";
                }
            }
        }
        return null;
    }

    private async Task<Worklist> FinishAsync(IEnumerable<Candidate> candidates, DayReads reads, Func<Candidate, string?> gate, int room, bool dry, CancellationToken ct)
    {
        var dropped = new List<Dropped>();
        var kept = new List<Candidate>();
        foreach (Candidate candidate in candidates)
        {
            string what = candidate.Person.Length > 0 ? $"{candidate.Person}, {candidate.Company}" : candidate.Company;
            string? reason = reads.Gate.Blacklisted(candidate.Person, candidate.Company, candidate.Url) ?? gate(candidate) ?? await TextReasonAsync(candidate, reads, ct);
            if (reason is not null)
            {
                dropped.Add(new Dropped(what, reason));
            }
            else if (kept.Any(other => (candidate.Person.Length > 0 && PersonGate.Name(other.Person) == PersonGate.Name(candidate.Person))
                || (candidate.Action == WorkAction.Invite && other.Action == WorkAction.Invite && (candidate.Person.Length == 0 || other.Person.Length == 0) && ApplicationCap.Same(other.Company, candidate.Company))))
            {
                dropped.Add(new Dropped(what, "already on this worklist"));
            }
            else
            {
                kept.Add(candidate);
            }
        }
        int limit = dry ? Math.Min(room, config.DryRows) : room;
        foreach (Candidate over in kept.Skip(Math.Max(0, limit)))
        {
            dropped.Add(new Dropped($"{over.Person} {over.Company}".Trim(), "over the day's room, stays queued"));
        }
        var rows = new List<WorkRow>();
        int builds = 0;
        var texts = new Dictionary<int, string>();
        foreach (Candidate candidate in kept.Take(Math.Max(0, limit)))
        {
            string code = TextCheck.Code(candidate.Text);
            if (code.Length == 0 && candidate.Action != WorkAction.Apply && !candidate.Sequence)
            {
                string who = candidate.Person.Length > 0 ? candidate.Person : $"Leader at {candidate.Company}, name found at send";
                string? minted = dry ? DryCode : await minter.MintAsync(who, candidate.Company, string.Empty, reads.Slot == RunSlot.Hour ? RegistryRows.Lane : reads.Slot, ct);
                if (minted is null)
                {
                    dropped.Add(new Dropped(candidate.Company, "make_ref.py failed, no code, stays queued"));
                    continue;
                }
                code = minted;
            }
            int number = rows.Count + 1;
            ResumeBuild? resume = null;
            if (candidate.Action == WorkAction.Apply)
            {
                // Numbered by builds, not rows: a failed build adds no row, and its docx and pdf stay in a folder of
                // their own for the morning's reader.
                builds++;
                string folder = share.Full($"{RunSlot.RunFolder(reads.Day, Lane.Apply, config.For(Lane.Apply).Model, dry, reads.Slot)}/resumes/{builds:00}");
                resume = await resumes.BuildAsync(candidate.Role, candidate.Company, folder, ct);
                if (resume.Failure is { } failure)
                {
                    dropped.Add(new Dropped($"{candidate.Company}, {candidate.Role}", $"the resume did not build, stays queued: {failure}"));
                    continue;
                }
            }
            string text = candidate.Text.Replace("[code]", code, StringComparison.Ordinal);
            string file = candidate.Action == WorkAction.Apply ? string.Empty : $"texts/{number:00}.txt";
            string avoid = candidate.Person.Length == 0 && candidate.Action == WorkAction.Invite ? string.Join("; ", reads.Gate.KnownAt(candidate.Company)) : string.Empty;
            rows.Add(new WorkRow(number, candidate.Person, candidate.Company, candidate.Action, file, code, candidate.Url, candidate.Source, avoid, candidate.Role, resume,
                candidate.Action == WorkAction.Apply ? 0 : JobLinkNote.Expected(text), candidate.Pair, candidate.Remote,
                Thread: candidate.Action == WorkAction.Message && candidate.Pair != ReconnectFile.Mark ? Thread(reads.Gate, candidate) : string.Empty));
            texts[number] = text;
        }
        return new Worklist(rows, texts, dropped, []);
    }

    /// <summary>
    /// A message row's thread cell: a cold follow-up names the one message of ours it follows (ColdNote), any other row the
    /// invite note when that is all this side sent (InviteNote). A sequence row with only the invite behind it is the second.
    /// </summary>
    private static string Thread(PersonGate gate, Candidate candidate) =>
        candidate.Sequence && gate.ColdThread(candidate.Person) is { Length: > 0 } cold ? cold : gate.InviteThread(candidate.Person);

    /// <summary>
    /// True when a tracker row's person may be the block's: the same name, or either side with none. A block's source is
    /// file and line, and a day's queue written again reuses its lines, so a sent block's source alone would close a new
    /// person's block on the same line; the person gate still stops a second touch of the same person.
    /// </summary>
    private static bool SamePerson(string tracked, string person)
    {
        (string row, string block) = (CampaignContacts.Key(tracked), CampaignContacts.Key(person));
        return row.Length == 0 || row == "na" || block.Length == 0 || row == block;
    }

    private async Task<string?> TextReasonAsync(Candidate candidate, DayReads reads, CancellationToken ct)
    {
        if (candidate.Action == WorkAction.Apply)
        {
            return null;
        }
        if (reads.Rows.Any(row => row.Length >= 7 && Regex.IsMatch(row[6], $@"Source {Regex.Escape(candidate.Source)}(?!\d)") && SamePerson(row[1], candidate.Person)))
        {
            return "this block already went out";
        }
        // A message's code stops it only from a row that records a send: the reply lane writes its draft's code on the
        // accept row, which is no message, and that alone dropped Ivan Batanov and Zach Schumacher on 12/1.
        string code = TextCheck.Code(candidate.Text);
        if (code.Length > 0 && reads.Rows.Any(row => row.Length >= 7 && row[6].Contains(code, StringComparison.Ordinal) && (candidate.Action != WorkAction.Message || TrackerKinds.Sent(row))))
        {
            return $"code {code} already on a tracker row that records a send";
        }
        var problems = candidate.Sequence ? TextCheck.SequenceProblems(candidate.Text)
            : candidate.FollowUp ? TextCheck.FollowUpProblems(candidate.Text) : TextCheck.Problems(candidate.Text, candidate.Action == WorkAction.Invite, candidate.Budget);
        if (problems.Count > 0)
        {
            return "text failed: " + string.Join(", ", problems);
        }
        // The Day 7 line names the posting's role and never an application ("following up on the X role"), so the closed-req
        // gate, which holds any text about a role it cannot tie to an application, does not read it: the Function's
        // Sequence ends the person's sequence on a closed posting before the file says they are due.
        if (!candidate.Sequence && reads.Gate.ClosedReq(candidate.Company, candidate.Text) is { } closed)
        {
            return closed;
        }
        return await prose.CleanAsync(candidate.Text, ct) ? null : "text failed check_aiisms.py";
    }

    private static string? Held(DayReads reads, Candidate candidate) =>
        reads.Holds.Holds(candidate.Person, candidate.Company) ? "held for Steve's yes (linkedin-proof/FEED-HOLD.md)" : null;

    private static string? MessageGate(DayReads reads, Candidate candidate) =>
        Held(reads, candidate) ?? reads.Gate.Message(candidate.Person, candidate.Company, candidate.Pair == ReconnectFile.Mark ? ReconnectFile.FormerAllowed : [])
            ?? (candidate.FollowUp ? reads.Gate.WroteIn(candidate.Person) : null);

    private static string Profile(DayReads reads, string person, string company) =>
        reads.Rows.Where(row => row.Length >= 7 && string.Equals(row[1].Trim(), person, StringComparison.OrdinalIgnoreCase) && ApplicationCap.Same(row[2], company))
            .Select(row => ProfileLink().Match(row[5] + " " + row[6]))
            .Where(match => match.Success).Select(match => "https://www." + match.Value).LastOrDefault() ?? string.Empty;

    [GeneratedRegex(@"linkedin\.com/in/[\w%-]+")]
    private static partial Regex ProfileLink();
}
