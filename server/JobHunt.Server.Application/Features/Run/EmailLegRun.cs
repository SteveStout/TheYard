namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// RULE 87's email leg, run by the apply lane after its records and before the invites lane (answer A12): the poster of
/// each verified tier 1 or 2 application the feed read live today gets one Track A row through the helpers, and every
/// application gets one "EMAIL LEG:" line in the apply lane's DONE note, the row's answer or why none. A row written after
/// 07:55 Central is said to be late: the next day's 08:00 pass sends it. A dry run writes nothing and calls no helper.
/// </summary>
public static class EmailLegRun
{
    /// <summary>How long one poster's two helpers may run.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromMinutes(4);

    /// <summary>Writes the rows and the lines.</summary>
    /// <param name="share">The share, for the day's queue blocks.</param>
    /// <param name="emails">The helpers.</param>
    /// <param name="start">The apply lane's run.</param>
    /// <param name="sends">The application rows recorded this run.</param>
    /// <param name="lines">The DONE note's lines.</param>
    /// <param name="time">The clock.</param>
    /// <param name="ct">Stops the leg.</param>
    public static async Task WriteAsync(IShare share, IPairedEmail emails, LaneStart start, IReadOnlyList<SendRecord> sends, List<string> lines, TimeProvider time, CancellationToken ct)
    {
        if (start.Dry || sends.Count == 0)
        {
            return;
        }
        IReadOnlyList<QueueBlock> blocks;
        RejectedPostings rejected;
        try
        {
            blocks = (await new DayReader(share).ReadAsync(start.Day, ct)).Queues;
        }
        catch (Exception failure) when (failure is IOException or FormatException)
        {
            lines.Add($"EMAIL LEG: not run, the day's queues would not read: {failure.Message}");
            return;
        }
        try
        {
            rejected = await ApplyPostings.RejectedAsync(share, start.Day, ct);
        }
        catch (Exception failure) when (failure is IOException or FormatException)
        {
            lines.Add($"EMAIL LEG: not run, the jobs lane's rejected list would not read: {failure.Message}");
            return;
        }
        foreach (EmailLegStep step in EmailLeg.Plan(sends.Select(send => (send.Row, send.Missing.Count == 0)), blocks, start.Day, rejected))
        {
            if (step.Contact is not { } contact)
            {
                lines.Add($"EMAIL LEG: {step.Company}: no row, {step.Reason}.");
                continue;
            }
            string answer;
            using (var limit = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                limit.CancelAfter(Limit);
                try
                {
                    answer = await emails.WriteAsync(contact, limit.Token);
                }
                catch (Exception failure) when (failure is OperationCanceledException or IOException or InvalidOperationException)
                {
                    answer = $"the helpers stopped: {failure.GetType().Name}";
                }
            }
            bool late = RunSlot.Local(time.GetUtcNow()).TimeOfDay > EmailLeg.SameDay;
            lines.Add($"EMAIL LEG: {step.Company}: {contact.Person} ({contact.Title}), {answer.Trim()}{(late ? "; late, written after 07:55 Central, so the next day's 08:00 pass sends it" : string.Empty)}.");
        }
    }
}
