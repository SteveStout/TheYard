using TheYard.Infrastructure.Features.Admin.Foreman;

namespace TheYard.Tests;

/// <summary>
/// The eval's score, held to the tree (ADR: The Foreman gets a model): data/foreman-score.json was made by the eval
/// workflow before the push, and its inputs hash must be the hash of this tree's instructions, tools, golden files and
/// check, so a change to the agent with no fresh eval is red; its score must be at or over the newest floor; and the
/// floor's history never goes down. Reads files, never the model or the workflow.
/// </summary>
public sealed class ForemanScoreTests
{
    private static ForemanScore Score() => ForemanEval.Read<ForemanScore>(Repo.DataFile("foreman-score.json")) ?? throw new FileNotFoundException("data/foreman-score.json");

    private static ForemanFloor Floor() => ForemanEval.Read<ForemanFloor>(Repo.DataFile("foreman-floor.json")) ?? throw new FileNotFoundException("data/foreman-floor.json");

    [Fact]
    public void The_score_was_made_on_this_trees_instructions_tools_golden_files_and_check() =>
        Assert.True(Score().InputsHash == ForemanEval.InputsHash(Repo.Root()),
            "the agent's inputs changed since the last eval: push eval/<lane>-<sha8>, read the foreman-eval run green, and commit its foreman-score.json");

    [Fact]
    public void The_score_is_at_or_over_the_newest_floor()
    {
        int? floor = ForemanEval.Newest(Floor());
        Assert.NotNull(floor);
        Assert.True(Score().Passed >= floor, $"the eval passed {Score().Passed} of {Score().Total} and the floor is {floor}");
    }

    [Fact]
    public void The_floor_never_goes_down()
    {
        var history = Floor().History;
        Assert.NotEmpty(history);
        Assert.All(history.Zip(history.Skip(1)), pair => Assert.True(pair.Second.Floor >= pair.First.Floor, $"the floor fell from {pair.First.Floor} to {pair.Second.Floor} on {pair.Second.Date}"));
    }

    [Fact]
    public void The_score_names_its_run_every_case_and_the_model()
    {
        var score = Score();
        Assert.True(score.RunId > 0);
        Assert.EndsWith($"/actions/runs/{score.RunId}", score.RunUrl, StringComparison.Ordinal);
        Assert.Equal(ForemanEval.Cases(Repo.Root()).Count, score.Total);
        Assert.Equal(score.Total, score.Cases.Count);
        Assert.Equal(score.Passed, score.Cases.Count(item => item.Passed));
        Assert.Equal("gpt-5-mini 2025-08-07", score.Model);
    }
}
