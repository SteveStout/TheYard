namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// The stop a lane that ran leaves for the rest of the morning. A hard stop it met on the page (a checkpoint, a CAPTCHA, a
/// sign-in, a restriction, the weekly limit) closes LinkedIn for the day from any lane, and a sending lane on LinkedIn that
/// did not finish clean closes it too, because a run that ended badly may have ended on a checkpoint. One case closes only
/// the lane that met it: a freeze (<see cref="LaneReport.IsFreeze"/>) on a live run is followed by the browser check, and
/// when that passes the next LinkedIn lanes run, because a page that stopped answering sent LinkedIn nothing and the next
/// lane starts behind a browser that answered again. The check is spent once a run, so a second freeze, a check that
/// fails, a dry run or a run with no check closes the day as any other stop does. One instance serves one run.
/// </summary>
/// <param name="browser">The browser check, or null where none is bound.</param>
public sealed class LaneStops(IBrowserCheck? browser)
{
    private bool recovered;

    /// <summary>
    /// Reads the lane's report and answers the report to keep, with the card's note when a freeze was recovered, and the
    /// line the day's LinkedIn stop file is written with, or null when the next lanes may run.
    /// </summary>
    /// <param name="lane">The lane that ran.</param>
    /// <param name="report">Its report.</param>
    /// <param name="dry">True for a dry run, which never runs the check.</param>
    /// <param name="ct">Stops the check.</param>
    public async Task<(LaneReport Report, string? Stop)> AfterAsync(Lane lane, LaneReport report, bool dry, CancellationToken ct)
    {
        string word = RunSlot.Word(lane);
        if (RunSlot.OnLinkedIn(lane) && report.IsFreeze && !dry && !recovered && browser is not null)
        {
            (bool ok, string line) = await browser.CheckAsync(ct);
            if (!ok)
            {
                return (report, $"{word} lane froze and the browser probe after it failed: {line}");
            }
            recovered = true;
            return (report with { Recovery = $"{word} froze; {line}, the next LinkedIn lanes run" }, null);
        }
        bool closes = (RunSlot.OnLinkedIn(lane) && report.ClosesLinkedIn) || report.Answer?.StopsLinkedIn == true;
        return (report, closes ? $"{word} lane did not finish clean, read its DONE note" : null);
    }
}
