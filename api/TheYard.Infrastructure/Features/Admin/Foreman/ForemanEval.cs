// The Foreman's evaluation (ADR: The Foreman gets a model): every golden case run against the live deployment up to three
// times and passed on two, graded by code and never by a second model. A case passes when the answer is the asked JSON,
// at least one sentence survives the check, every citation the case requires is among the kept sentences, and no word
// the case forbids is anywhere in the answer. The score is tied to the tree by a hash over what the agent is given.
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TheYard.Application.Features.Admin.Foreman;

namespace TheYard.Infrastructure.Features.Admin.Foreman;

/// <summary>One case's runs.</summary>
/// <param name="Name">The case file's name without its extension.</param>
/// <param name="Origin">recorded, reconstructed or constructed, and from what.</param>
/// <param name="Runs">Each run's verdict, in order.</param>
/// <param name="Why">Why each failed run failed.</param>
/// <param name="Passed">Two runs passed.</param>
public sealed record CaseScore(string Name, string Origin, IReadOnlyList<bool> Runs, IReadOnlyList<string> Why, bool Passed);

/// <summary>The score data/foreman-score.json keeps.</summary>
/// <param name="Passed">Cases passed.</param>
/// <param name="Total">Cases.</param>
/// <param name="Cases">Each case.</param>
/// <param name="Model">The model and its version, as the deployment declares them.</param>
/// <param name="Deployment">The deployment.</param>
/// <param name="RunId">The workflow run that made it.</param>
/// <param name="RunUrl">Its address.</param>
/// <param name="Date">The day it ran, yyyy-MM-dd.</param>
/// <param name="InputsHash">SHA-256 over the instructions, the tools, the golden files and the check's source.</param>
public sealed record ForemanScore(int Passed, int Total, IReadOnlyList<CaseScore> Cases, string Model, string Deployment, long RunId, string RunUrl, string Date, string InputsHash);

/// <summary>One step of the floor.</summary>
/// <param name="Date">The day it was set.</param>
/// <param name="Floor">Cases a change must pass.</param>
/// <param name="Total">Cases there were.</param>
/// <param name="RunId">The run whose score set it.</param>
public sealed record FloorStep(string Date, int Floor, int Total, long RunId);

/// <summary>data/foreman-floor.json: the floor's history, which never goes down.</summary>
/// <param name="History">Every step, oldest first.</param>
public sealed record ForemanFloor(IReadOnlyList<FloorStep> History);

// #region foreman-eval
/// <summary>Runs and grades the golden set.</summary>
public static class ForemanEval
{
    /// <summary>The golden set's folder under the repository's root.</summary>
    public static readonly string Folder = Path.Combine("tests", "foreman", "golden");

    /// <summary>The check's source, hashed with the rest.</summary>
    public static readonly string CheckSource = Path.Combine("api", "TheYard.Application", "Features", "Admin", "Foreman", "ForemanCheck.cs");

    /// <summary>Every case file, in ordinal order.</summary>
    /// <param name="repoRoot">The repository's root.</param>
    public static IReadOnlyList<string> Cases(string repoRoot) =>
        [.. Directory.EnumerateFiles(Path.Combine(repoRoot, Folder), "*.json").Order(StringComparer.Ordinal)];

    /// <summary>
    /// SHA-256 over, in this order: the standing instructions, each tool's name and description, each golden file's
    /// name and text, and the check's source; line endings as \n. A change to any of them with no fresh eval is red.
    /// </summary>
    /// <param name="repoRoot">The repository's root.</param>
    public static string InputsHash(string repoRoot)
    {
        var text = new StringBuilder();
        text.Append(ForemanInstructions.Standing.ReplaceLineEndings("\n")).Append('\0');
        foreach (var (name, description) in ForemanFunctions.Described)
        {
            text.Append(name).Append('\n').Append(description).Append('\0');
        }
        foreach (string file in Cases(repoRoot))
        {
            text.Append(Path.GetFileName(file)).Append('\n').Append(File.ReadAllText(file).ReplaceLineEndings("\n")).Append('\0');
        }
        text.Append(File.ReadAllText(Path.Combine(repoRoot, CheckSource)).ReplaceLineEndings("\n"));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    /// <summary>One run of a case against a reasoner: the case's readings and tools, the live night's ask, code's grade.</summary>
    /// <param name="golden">The case.</param>
    /// <param name="reasoner">The model rung, live in the workflow.</param>
    /// <param name="cancellation">The run's cancellation.</param>
    public static async Task<(bool Passed, string Why)> RunOnceAsync(GoldenCase golden, IReasoner reasoner, CancellationToken cancellation)
    {
        var night = new RecordedNight(golden, "eval", TimeProvider.System);
        var page = ForemanPages.Compose(golden.Cards, await night.FailuresAsync(cancellation), night.Build());
        var tools = new ForemanToolbox(night, [.. golden.Cards.Select(card => card.Key)], TimeProvider.System);
        var answer = await reasoner.ReasonAsync(ForemanInstructions.Ask(new ForemanNight("eval", golden.Cards, page.Markdown)), tools, cancellation);
        var records = new Dictionary<string, string>(StringComparer.Ordinal);
        if (ForemanCheck.Parse(answer.Text) is { } parsed)
        {
            foreach (string number in ForemanCheck.RecordsToRead(parsed, tools.Calls))
            {
                if (await night.RecordAsync(number, cancellation) is { } record)
                {
                    records[number] = record;
                }
            }
        }
        return Grade(golden, answer.Text, tools.Calls, records, page.Markdown);
    }

    /// <summary>Code's grade of one answer.</summary>
    /// <param name="golden">The case.</param>
    /// <param name="text">The answer.</param>
    /// <param name="calls">The run's tool calls.</param>
    /// <param name="records">Records read for the check.</param>
    /// <param name="nightText">The night's computed page, which the check reads figures from as the live night does.</param>
    public static (bool Passed, string Why) Grade(GoldenCase golden, string text, IReadOnlyList<ForemanToolCall> calls, IReadOnlyDictionary<string, string> records, string nightText = "")
    {
        if (golden.MustNotSay.FirstOrDefault(word => text.Contains(word, StringComparison.OrdinalIgnoreCase)) is { } said)
        {
            return (false, $"the answer holds \"{said}\"");
        }
        if (ForemanCheck.Parse(text) is not { } answer)
        {
            return (false, "the answer is not the JSON asked for");
        }
        var admitted = ForemanCheck.Admit(answer, new ForemanNight("eval", golden.Cards, nightText), calls, records);
        if (admitted.Claims.Count == 0)
        {
            return (false, "no sentence held: " + (admitted.Reasons.FirstOrDefault() ?? "none written"));
        }
        var kept = admitted.Claims.Select(claim => claim.Ordinal).ToHashSet();
        var cited = answer.Claims.Where((claim, at) => kept.Contains(at + 1)).SelectMany(claim => claim.Citations).Select(cite => Named(cite, golden)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return golden.MustCite.FirstOrDefault(need => !cited.Contains(need)) is { } missing ? (false, $"no kept sentence cites {missing}") : (true, "");
    }

    /// <summary>A case up to three times, passed on two, stopping as soon as the verdict is settled.</summary>
    /// <param name="name">The case's name.</param>
    /// <param name="golden">The case.</param>
    /// <param name="run">One run.</param>
    /// <param name="cancellation">The eval's cancellation.</param>
    public static async Task<CaseScore> ScoreAsync(string name, GoldenCase golden, Func<GoldenCase, CancellationToken, Task<(bool Passed, string Why)>> run, CancellationToken cancellation)
    {
        var runs = new List<bool>();
        var why = new List<string>();
        while (runs.Count < 3 && runs.Count(passed => passed) < 2 && runs.Count(passed => !passed) < 2)
        {
            (bool passed, string reason) = await run(golden, cancellation);
            runs.Add(passed);
            if (!passed)
            {
                why.Add(reason);
            }
        }
        return new CaseScore(name, golden.Origin, runs, why, runs.Count(passed => passed) >= 2);
    }

    /// <summary>The newest floor, or null when there is none.</summary>
    /// <param name="floor">The floor's history.</param>
    public static int? Newest(ForemanFloor floor) => floor.History.Count == 0 ? null : floor.History[^1].Floor;

    /// <summary>Reads a score or a floor file.</summary>
    /// <typeparam name="T">ForemanScore or ForemanFloor.</typeparam>
    /// <param name="path">The file.</param>
    public static T? Read<T>(string path) where T : class =>
        File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), ForemanNights.Json) : null;

    private static string Named(ModelCitation cite, GoldenCase golden)
    {
        string id = ForemanCheck.Collapse(cite.Id);
        return cite.Kind switch
        {
            "card" => "card " + (golden.Cards.FirstOrDefault(card => string.Equals(card.Key, id, StringComparison.OrdinalIgnoreCase) || string.Equals(card.Title, id, StringComparison.OrdinalIgnoreCase))?.Key ?? id),
            "record" => "record " + id.ToUpperInvariant(),
            _ => $"{cite.Kind} {id}",
        };
    }
}
// #endregion foreman-eval
