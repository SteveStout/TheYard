using System.Globalization;

namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// The day's LinkedIn-closed mark, as a run finds it at its start. The mark says LinkedIn may have stopped the account,
/// so every LinkedIn lane that day is held by it. One kind of mark says less than that: an invites run ended with no
/// result, and the feed read that tells a checkpoint from a model that exited (<see cref="FeedCheck"/>) never reached
/// LinkedIn, because the browser was down or the read itself gave no result. Nothing had answered the question, so a live run asks it
/// again before its first lane, behind a browser the ladder calls up and with no other lane on LinkedIn. The same clean
/// feed opens the day, and the mark then says so and keeps its first reason; anything the page put up becomes the mark's
/// reason and is never read again; a browser still down leaves the mark for the next run. Every other mark is final, and
/// a dry run or a run with no feed read bound takes the mark as it stands.
/// </summary>
/// <param name="share">The share.</param>
/// <param name="feed">The feed read, or null where none is bound.</param>
/// <param name="time">The clock, for the time the day opened again.</param>
public sealed class ClosedDay(IShare share, FeedCheck? feed, TimeProvider time)
{
    private const string Opened = "LinkedIn open again at ";

    /// <summary>The line the LinkedIn lanes are held with, or null when the day is open.</summary>
    /// <param name="run">The run, before its first lane.</param>
    /// <param name="holds">What already holds the browser: a run that could not start, a second driver or the ladder. With a line, the feed is not read.</param>
    /// <param name="ct">Stops the read.</param>
    public async Task<string?> StopAsync(LaneStart run, Func<CancellationToken, Task<string?>> holds, CancellationToken ct)
    {
        string path = RunSlot.LinkedInClosed(run.Day);
        string? mark = await share.ExistsAsync(path, ct) ? (await share.ReadAsync(path, ct)).Trim() : null;
        if (mark is null || mark.StartsWith(Opened, StringComparison.Ordinal))
        {
            return null;
        }
        string? unread = FeedCheck.Unread.FirstOrDefault(words => mark.EndsWith("; " + words, StringComparison.Ordinal));
        if (unread is null || feed is null || run.Dry || await holds(ct) is not null)
        {
            return mark;
        }
        string? problem = await feed.AgainAsync(run, ct);
        if (problem is null)
        {
            string at = RunSlot.Local(time.GetUtcNow()).ToString("HH:mm", CultureInfo.InvariantCulture);
            await share.WriteAsync(path, $"{Opened}{at}: the feed read clean. Closed before by: {mark}\n", ct);
            return null;
        }
        if (FeedCheck.Unread.Contains(problem))
        {
            return mark;
        }
        string met = mark[..^unread.Length] + problem;
        await share.WriteAsync(path, met + "\n", ct);
        return met;
    }
}
