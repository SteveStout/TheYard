namespace TheYard.Application.Features.Admin.Foreman;

// #region foreman-proofs
/// <summary>Port: the Hosted tile's reading, the Foundry resource as Azure describes it this hour.</summary>
public interface IForemanHosted
{
    /// <summary>The model, the account, the deployment and the roles the site's identity holds on it, or null when Azure did not answer.</summary>
    /// <param name="cancellation">The caller's cancellation.</param>
    Task<ForemanHosted?> HostedAsync(CancellationToken cancellation);
}

/// <summary>Port: the Evaluated tile's reading, the score the eval workflow made and the floor it is held to.</summary>
public interface IForemanEvaluated
{
    /// <summary>The last eval's score and the newest floor, or null when this build carries no score.</summary>
    ForemanEvaluated? Evaluated();
}

/// <summary>
/// The three proofs (ADR: The Foreman gets a model): Hosted from Azure, Evaluated from the score the workflow made before
/// the push, Monitored from the kept nights. The tiles are drawn only when all three have a reading.
/// </summary>
public static class ForemanProofs
{
    /// <summary>Nights without a run after which Monitored reads red.</summary>
    public const int SilentNights = 3;

    /// <summary>The Monitored tile from the kept nights, newest first, or null when no night has run.</summary>
    /// <param name="recent">The kept nights, newest first.</param>
    /// <param name="tonight">The night the clock is in.</param>
    public static ForemanMonitored? Monitored(IReadOnlyList<ForemanRun> recent, DateOnly tonight)
    {
        var last = recent.FirstOrDefault(run => run.Status is "done" or "skipped");
        if (last is null)
        {
            return null;
        }
        decimal month = ForemanNights.MonthCost(recent, tonight);
        var newest = recent[0];
        string tone = month >= ForemanNights.MonthBudget || tonight.DayNumber - last.Night.DayNumber >= SilentNights ? "red"
            : month >= ForemanNights.MonthStop || newest.Status == "failed" || newest.Status == "skipped" ? "amber"
            : "fine";
        var nights = recent.Where(run => run.Status is "done" or "skipped").Take(30).Reverse().Select(run => Math.Round(run.Cost, 4)).ToList();
        return new ForemanMonitored(Math.Round(last.Seconds, 1), Math.Round(last.Cost, 4), last.TokensIn + last.TokensOut, last.ToolCalls, last.Retries, nights, tone);
    }

    /// <summary>The proofs when all three read, else null.</summary>
    /// <param name="hosted">The Hosted reading.</param>
    /// <param name="evaluated">The Evaluated reading.</param>
    /// <param name="monitored">The Monitored reading.</param>
    public static ForemanProof? All(ForemanHosted? hosted, ForemanEvaluated? evaluated, ForemanMonitored? monitored) =>
        hosted is not null && evaluated is not null && monitored is not null ? new ForemanProof(hosted, evaluated, monitored) : null;
}
// #endregion foreman-proofs
