// The Evaluated tile (ADR: The Foreman gets a model): the score the eval workflow made before the push and the floor it
// is held to, both data files this build carries, read once.
using TheYard.Application.Features.Admin.Foreman;
using TheYard.Infrastructure.Features.Admin.Foreman;

namespace TheYard.Api.Features.Admin.Foreman;

/// <summary>data/foreman-score.json and data/foreman-floor.json, beside the dataset.</summary>
/// <param name="dataDirectory">The data folder this build carries.</param>
public sealed class ScoreFiles(string dataDirectory) : IForemanEvaluated
{
    private readonly Lazy<ForemanEvaluated?> _read = new(() => Read(dataDirectory));

    /// <inheritdoc />
    public ForemanEvaluated? Evaluated() => _read.Value;

    /// <summary>The tile from the two files, or null when either is missing: fine at or over the floor, red under it.</summary>
    /// <param name="dataDirectory">The data folder.</param>
    public static ForemanEvaluated? Read(string dataDirectory)
    {
        var score = ForemanEval.Read<ForemanScore>(Path.Combine(dataDirectory, "foreman-score.json"));
        var floor = ForemanEval.Read<ForemanFloor>(Path.Combine(dataDirectory, "foreman-floor.json"));
        if (score is null || floor is null || ForemanEval.Newest(floor) is not { } newest)
        {
            return null;
        }
        return new ForemanEvaluated(score.Passed, score.Total, newest, score.RunId, score.RunUrl, score.Date, score.Passed >= newest ? "fine" : "red");
    }
}
