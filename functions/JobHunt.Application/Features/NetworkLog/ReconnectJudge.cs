namespace JobHunt.Application.Features.NetworkLog;

/// <summary>The threads one row's guards read: the newest, which a send goes into, and the messages of all of them together.</summary>
/// <param name="First">The row's newest thread, the one a send replies in.</param>
/// <param name="All">Every message of the threads read, oldest first, under the newest thread's id and subject.</param>
/// <param name="Subjects">Each thread's subject.</param>
/// <param name="Unread">True when a thread would not read.</param>
public sealed record RowThreads(ThreadSummary First, ThreadSummary All, IReadOnlyList<string> Subjects, bool Unread);

/// <summary>
/// What the reconnect guards are handed for one row, built the same way for the Monday pass, the daily retry and the
/// dry run: the row's newest threads read together, and whether a reconnect already went to its company that day.
/// </summary>
public static class ReconnectJudge
{
    /// <summary>
    /// The row's newest threads, at most <see cref="ReconnectGuards.MaxThreads"/>, read and judged together. A thread that
    /// will not read marks the row unread, so it is held: mailing someone twice is worse than waiting a week.
    /// </summary>
    /// <param name="gmail">The thread reader.</param>
    /// <param name="row">The row.</param>
    /// <param name="asOf">When given, messages after it are left out, as a pass at that time would have read them.</param>
    /// <param name="ct">The cancellation.</param>
    public static async Task<RowThreads> ReadAsync(IThreadReader gmail, Conversation row, DateTimeOffset? asOf, CancellationToken ct)
    {
        var read = new List<ThreadSummary>();
        ThreadSummary? first = null;
        bool unread = row.ThreadIds.Count == 0;
        foreach (string id in row.ThreadIds.Take(ReconnectGuards.MaxThreads))
        {
            try
            {
                var thread = await gmail.ReadSummaryAsync(id, ct);
                read.Add(asOf is { } cut ? thread with { Messages = [.. thread.Messages.Where(m => m.At <= cut)] } : thread);
                first ??= id == row.ThreadIds[0] ? read[^1] : null;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                unread = true;
            }
        }
        first ??= new ThreadSummary(row.ThreadIds.Count > 0 ? row.ThreadIds[0] : string.Empty, row.LastSubject ?? string.Empty, []);
        var all = new ThreadSummary(first.ThreadId, first.Subject, [.. read.SelectMany(t => t.Messages).OrderBy(m => m.At)]);
        return new RowThreads(first, all, [.. read.Select(t => t.Subject)], unread);
    }

    /// <summary>
    /// True when a reconnect already went to the row's company on the Central day: one this pass sent or drafted, a row
    /// of the company stamped sent that day, or a row of the company whose last message from Steve is of that day, so a
    /// note he sent by hand that morning counts. The row itself is not counted.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="day">The pass's Central day.</param>
    /// <param name="all">Every open and drafted row.</param>
    /// <param name="goneTo">The companies this pass already sent or drafted to.</param>
    /// <param name="asOf">When given, a send or a message after it does not count.</param>
    public static bool CompanyToday(Conversation row, DateOnly day, IEnumerable<Conversation> all, IEnumerable<string> goneTo, DateTimeOffset? asOf)
    {
        string company = Reconnects.Company(row);
        if (company.Length == 0)
        {
            return false;
        }
        bool On(DateTimeOffset? at) => at is { } t && (asOf is null || t <= asOf) && DateOnly.FromDateTime(CentralClock.Local(t)) == day;
        return goneTo.Contains(company, StringComparer.Ordinal)
            || all.Any(r => r.PersonKey != row.PersonKey && Reconnects.Company(r) == company
                && ((r.DraftId?.StartsWith(Reconnects.SentPrefix, StringComparison.Ordinal) == true && On(r.DraftedAt)) || On(r.LastOutboundAt)));
    }
}
