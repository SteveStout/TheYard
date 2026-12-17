namespace JobHunt.Server.Application.Features.Run;

/// <summary>
/// The stop a lane that ran leaves for the rest of the morning. A hard stop it met on the page (a checkpoint, a CAPTCHA, a
/// sign-in, a restriction, the weekly limit) closes LinkedIn for the day from any lane, and a sending lane on LinkedIn that
/// did not finish clean closes it too, because a run that ended badly may have ended on a checkpoint. Two cases close
/// only the lane that met them. A freeze (<see cref="LaneReport.IsFreeze"/>) on a live run is followed by the browser
/// check, and when that passes the next LinkedIn lanes run, because a page that stopped answering sent LinkedIn nothing
/// and the next lane starts behind a browser that answered again. The check is spent once a run, so a second freeze, a
/// check that fails, a dry run or a run with no check ends the run, as a down browser and never as a closed day. A live invites run that was
/// cut short or gave no result, and named no stop, is followed by one read of the feed (<see cref="FeedCheck"/>): a
/// clean read tells a model that exited from a checkpoint, so the messages lane runs; any other read closes the day. A
/// CAPTCHA or sign-in page the apply lane met on an employer's form, with no LinkedIn posting on its worklist, closes
/// nothing. A down browser is never LinkedIn's stop: a LinkedIn lane that answered browser_down with no row blocked and
/// no send off its list, and a feed read that met browser_down, end the run with a <see cref="BrowserStop"/> line, which
/// holds the rest of the run and writes no closed mark. One instance serves one run.
/// </summary>
/// <param name="browser">The browser check, or null where none is bound.</param>
/// <param name="feed">The feed read after an invites run with no result, or null where none is bound.</param>
public sealed class LaneStops(IBrowserCheck? browser, FeedCheck? feed = null)
{
    private bool recovered;

    /// <summary>
    /// Reads the lane's report and answers the report to keep, with the card's note when a freeze or a run with no result
    /// was recovered, and the line the day's LinkedIn stop file is written with, or null when the next lanes may run.
    /// </summary>
    /// <param name="start">The lane that ran, with its day, slot and whether it was dry, which never runs a check.</param>
    /// <param name="report">Its report.</param>
    /// <param name="ct">Stops the check.</param>
    public async Task<(LaneReport Report, string? Stop)> AfterAsync(LaneStart start, LaneReport report, CancellationToken ct)
    {
        (Lane lane, bool dry) = (start.Lane, start.Dry);
        string word = RunSlot.Word(lane);
        if (RunSlot.OnLinkedIn(lane) && report.IsFreeze && !dry && !recovered && browser is not null)
        {
            (bool ok, string line) = await browser.CheckAsync(ct);
            if (!ok)
            {
                return (report, $"{word} lane {BrowserStop.ProbeFailed}: {line}");
            }
            recovered = true;
            return (report with { Recovery = $"{word} froze; {line}, the next LinkedIn lanes run" }, null);
        }
        bool closes = (RunSlot.OnLinkedIn(lane) && report.ClosesLinkedIn) || (report.Answer?.StopsLinkedIn == true && !OnABoard(lane, report));
        string unclean = BrowserStop.Unclean(lane);
        if (closes && lane == Lane.Invites && !dry && feed is not null && NoResult(report))
        {
            string? problem = await feed.ProblemAsync(start, report.NamesLinkedIn, ct);
            // A blocked row or a send off the list closes the day even when the feed read met a down browser.
            return problem is null ? (report with { Recovery = FeedCheck.Clean }, null)
                : (report, problem == BrowserStop.FeedDown && report.NamesLinkedIn ? unclean : $"{unclean}; {problem}");
        }
        if (closes && RunSlot.OnLinkedIn(lane) && report.BrowserDown)
        {
            return (report, $"{word} lane {BrowserStop.Down}");
        }
        return (report, closes ? unclean : null);
    }

    /// <summary>True when the run was cut short or gave no result, and named no stop of its own.</summary>
    private static bool NoResult(LaneReport report) =>
        (report.CutShort || report.Answer is null) && report.Answer?.StopCondition is null or "none" && report.Rows.Count > 0;

    /// <summary>
    /// True when the stop is one an employer's own form puts up (a CAPTCHA or a sign-in page) and the apply lane met it with
    /// no linkedin.com posting on its worklist: the lane parks that form and LinkedIn never saw it (APPLY-LANE.md). Every
    /// other stop, and either one on a worklist that held a LinkedIn posting, still closes the day.
    /// </summary>
    private static bool OnABoard(Lane lane, LaneReport report) =>
        lane == Lane.Apply && report.Answer?.StopCondition is "captcha" or "sign_in"
        && !report.Rows.Any(row => row.Url.Contains("linkedin.com", StringComparison.OrdinalIgnoreCase));
}
