namespace JobHunt.Server.Application.Features.Run;

/// <summary>Reads LinkedIn's sent-invitations page.</summary>
public interface ISentInvites
{
    /// <summary>The names on the page's cards, null when the page was not read.</summary>
    /// <param name="start">The invites lane that claimed the sends.</param>
    /// <param name="ct">Stops the read.</param>
    Task<IReadOnlyList<string>?> ReadAsync(LaneStart start, CancellationToken ct);
}

/// <summary>
/// The sent page, read by a short model run in the lane's own folder: the cards that show Withdraw, by name. A run that
/// gave no result or met a stop reads as not read, so the evidence check stands as it was.
/// </summary>
/// <param name="share">The share.</param>
/// <param name="claude">The CLI.</param>
/// <param name="config">The settings.</param>
public sealed class SentInvitesRead(IShare share, IClaudeCli claude, ServerConfig config) : ISentInvites
{
    /// <summary>The read's wall-clock limit, in minutes.</summary>
    public const int Minutes = 8;

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>?> ReadAsync(LaneStart start, CancellationToken ct)
    {
        LaneConfig lane = config.For(Lane.Invites);
        string runFolder = share.Full(RunSlot.RunFolder(start.Day, start.Lane, lane.Model, start.Dry, start.Slot));
        var request = new ClaudeRequest(ClaudeArguments.SentPage(lane, share.Root), runFolder, $"{runFolder}/sentpage.jsonl", TimeSpan.FromMinutes(Minutes));
        LaneResult? result = LaneResult.FromLine((await claude.RunAsync(request, ct)).ResultLine);
        return result is null || result.StopCondition != "none"
            ? null
            : [.. result.Rows.Where(row => row.Evidence?.Pending == true && row.Person is { Length: > 0 }).Select(row => row.Person!)];
    }
}

/// <summary>
/// Reads the sent page at most once a run, and only for a live invite send whose person is the worklist's and whose
/// evidence fell short (<see cref="SentPageProof"/>) or that is RULE 87's paired touch: the Function's OutreachArms counts
/// a paired invite only as "Verified on the sent page", so whole evidence alone leaves the application "applied only".
/// A paired send the page does not show yet stands on its own evidence. A wrong person is never settled by a name on the page.
/// </summary>
/// <param name="sent">The sent page, or null where none is bound.</param>
/// <param name="start">The lane.</param>
/// <param name="lines">The DONE note's lines.</param>
internal sealed class SentPageCheck(ISentInvites? sent, LaneStart start, List<string> lines)
{
    private IReadOnlyList<string>? cards;
    private bool read;

    /// <summary>What the send still lacks, and whether the page proved it.</summary>
    /// <param name="row">The worklist row.</param>
    /// <param name="person">The person the send names.</param>
    /// <param name="missing">What the evidence check found missing, the person already held to the row.</param>
    /// <param name="wrongPerson">True when the send names someone the worklist does not.</param>
    /// <param name="ct">Stops the read.</param>
    public async Task<(IReadOnlyList<string> Missing, bool OnPage)> SettleAsync(WorkRow row, string? person, IReadOnlyList<string> missing, bool wrongPerson, CancellationToken ct)
    {
        if (sent is null || start.Dry || row.Action != WorkAction.Invite || wrongPerson || (missing.Count == 0 && row.Pair.Length == 0))
        {
            return (missing, false);
        }
        if (!read)
        {
            read = true;
            cards = await sent.ReadAsync(start, ct);
            lines.Add(cards is null ? "Sent page not read; the evidence check stands." : $"Sent page read for the paired touches and the sends the evidence check could not prove: {cards.Count} Pending cards.");
        }
        if (missing.Count == 0)
        {
            return (missing, cards is not null && SentPageProof.Holds(person, cards));
        }
        IReadOnlyList<string> settled = SentPageProof.Settle(missing, person, cards);
        return (settled, settled.Count == 0);
    }
}
