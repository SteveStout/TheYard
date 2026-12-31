using JobHunt.Domain.Features.Campaign;

namespace JobHunt.Application.Features.Campaign;

/// <summary>One Central day's real sends as the campaign card reads them: inside the cap and outside it.</summary>
/// <param name="Day">The Central day.</param>
/// <param name="Capped">The emails that counted against the day's cap: first emails, and follow-ups while cold follow-ups are off.</param>
/// <param name="OutsideCap">The cold follow-ups, which go outside the cap (CampaignRules.Capped).</param>
public sealed record SentDay(DateOnly Day, int Capped, int OutsideCap);

/// <summary>
/// The health route's sent_days (ADR-118, the addendum on first emails against the cap): the last sixty Central days that
/// carried a real send, each counted inside and outside the cap by the same rule the send pass keeps. A read; it sends
/// nothing and changes no switch.
/// </summary>
public static class SentDays
{
    /// <summary>How many Central days back the route counts.</summary>
    public const int Window = 60;

    /// <summary>The days that carried a real send, oldest first, each split by <see cref="CampaignRules.Capped"/>; shadow rows are left out.</summary>
    /// <param name="sends">The logged emails.</param>
    /// <param name="coldMode">COLDFOLLOWUP as the send pass reads it.</param>
    public static IReadOnlyList<SentDay> Of(IEnumerable<LoggedEmail> sends, string coldMode) =>
        [.. sends.Where(e => !e.Shadow)
            .GroupBy(e => e.CentralDay)
            .OrderBy(day => day.Key)
            .Select(day => new SentDay(day.Key, day.Count(e => CampaignRules.Capped(e.Touch, coldMode)), day.Count(e => !CampaignRules.Capped(e.Touch, coldMode))))];

    /// <summary>The last <see cref="Window"/> days' split, today included, read from the send log.</summary>
    /// <param name="since">The send log's read from a Central day on (IEmailLog.SinceAsync).</param>
    /// <param name="coldMode">COLDFOLLOWUP as the send pass reads it.</param>
    /// <param name="today">The Central day.</param>
    /// <param name="ct">Stops the read.</param>
    public static async Task<IReadOnlyList<SentDay>> ReadAsync(Func<DateOnly, CancellationToken, Task<IReadOnlyList<LoggedEmail>>> since, string coldMode, DateOnly today, CancellationToken ct) =>
        Of((await since(today.AddDays(-(Window - 1)), ct)).Where(e => e.CentralDay <= today), coldMode);
}
