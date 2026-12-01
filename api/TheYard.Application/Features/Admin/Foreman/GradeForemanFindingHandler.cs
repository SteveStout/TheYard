using TheYard.Application.Shared;

namespace TheYard.Application.Features.Admin.Foreman;

/// <summary>A person's grade of one sentence the agent wrote.</summary>
/// <param name="FindingId">The finding.</param>
/// <param name="Verdict">agree, wrong or not_incident.</param>
/// <param name="RealCause">The real cause, required for wrong, at most 400 characters.</param>
public sealed record GradeForemanFindingCommand(int FindingId, string? Verdict, string? RealCause);

/// <summary>What a grade did: kept, or why not.</summary>
/// <param name="Kept">True when the grade was kept.</param>
/// <param name="Problem">Why not: "verdict", "cause" or "finding"; null when kept.</param>
public sealed record GradeResult(bool Kept, string? Problem);

// #region foreman-grade
/// <summary>
/// Keeps a person's grade of a kept sentence (ADR: The Foreman gets a model, rung 4): agree, wrong with the real cause,
/// or not an incident. A grade only ever adds a row; the newest grade of a finding is the one counted.
/// </summary>
/// <param name="grades">The grades.</param>
/// <param name="clock">The clock a grade is stamped by.</param>
public sealed class GradeForemanFindingHandler(IForemanGrades grades, TimeProvider clock) : ICommandHandler<GradeForemanFindingCommand, GradeResult>
{
    /// <summary>The three verdicts.</summary>
    public static readonly IReadOnlyList<string> Verdicts = ["agree", "wrong", "not_incident"];

    /// <summary>Keeps the grade, or says what was wrong with it.</summary>
    /// <param name="command">The finding and the grade.</param>
    /// <param name="cancellation">The request's cancellation.</param>
    public async Task<GradeResult> HandleAsync(GradeForemanFindingCommand command, CancellationToken cancellation)
    {
        if (command.Verdict is not { } verdict || !Verdicts.Contains(verdict))
        {
            return new GradeResult(false, "verdict");
        }
        string? cause = command.RealCause?.Trim();
        if (verdict == "wrong" ? cause is not { Length: > 0 and <= 400 } : cause is { Length: > 400 })
        {
            return new GradeResult(false, "cause");
        }
        bool kept = await grades.GradeAsync(command.FindingId, verdict, verdict == "wrong" ? cause : null, clock.GetUtcNow().ToUnixTimeMilliseconds(), cancellation);
        return new GradeResult(kept, kept ? null : "finding");
    }
}
// #endregion foreman-grade
