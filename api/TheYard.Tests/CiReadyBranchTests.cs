using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// A pull request from a ready branch runs no CI job (ADR: The five-minute gate, the addendum on the ready branch's
/// pull request). A ready branch carries the version, date and record placeholders unfilled; the Gate's cop fills them
/// and every Gate job tests the filled commit, on the same push. CI's pull request run could only test the unfilled
/// commit, so it went red on every ready branch and told the lane nothing the Gate did not. The pull request exists for
/// CodeRabbit (ADR-129). So the style job skips on a pull request from ready/**, every other job needs it, and none of
/// them can run after it is skipped. A push to main, a run started by hand and a pull request from any other branch run
/// as before; <see cref="CiTriggerTests"/> holds the triggers themselves.
/// </summary>
public class CiReadyBranchTests
{
    private static readonly Regex JobKey = new(@"^  ([a-z0-9-]+):$", RegexOptions.Multiline);

    /// <summary>Each job of ci.yml by its key, from its key's line to the next job's key or the end.</summary>
    internal static Dictionary<string, string> Jobs()
    {
        string text = File.ReadAllText(Path.Combine(Repo.Root(), ".github", "workflows", "ci.yml")).ReplaceLineEndings("\n");
        int start = text.IndexOf("\njobs:\n", StringComparison.Ordinal);
        Assert.True(start >= 0, "ci.yml should have a jobs: block");
        string jobs = text[(start + "\njobs:\n".Length)..];
        var keys = JobKey.Matches(jobs).ToList();
        return keys.Select((key, i) => (key.Groups[1].Value, jobs[key.Index..(i + 1 < keys.Count ? keys[i + 1].Index : jobs.Length)]))
            .ToDictionary(job => job.Item1, job => job.Item2);
    }

    /// <summary>A job's own keys, the lines four spaces in; a step's keys sit deeper.</summary>
    internal static IEnumerable<string> OwnLines(string job, string key) =>
        job.Split('\n').Where(line => line.StartsWith($"    {key}:", StringComparison.Ordinal));

    [Fact]
    public void The_style_job_skips_a_pull_request_from_a_ready_branch()
    {
        string condition = Assert.Single(OwnLines(Jobs()["style"], "if"));

        Assert.Contains("github.event_name != 'pull_request'", condition, StringComparison.Ordinal);
        Assert.Contains("!startsWith(github.head_ref, 'ready/')", condition, StringComparison.Ordinal);
    }

    [Fact]
    public void Every_other_job_needs_style_so_none_runs_when_it_is_skipped()
    {
        var others = Jobs().Where(job => job.Key != "style").ToList();

        Assert.True(others.Count >= 6, $"ci.yml should hold six jobs beside style; it holds {others.Count}");
        foreach (var (name, job) in others)
        {
            string needs = Assert.Single(OwnLines(job, "needs"));
            Assert.True(Regex.IsMatch(needs, @"\bstyle\b"), $"ci.yml's {name} job should need style: {needs.Trim()}");
        }
    }

    /// <summary>
    /// A job-level status function (always(), cancelled(), failure()) runs a job whose need was skipped, which is the
    /// one way a job could start on a ready branch's pull request anyway. A step's <c>if: always()</c> is not that: it
    /// only runs inside a job that already started.
    /// </summary>
    [Fact]
    public void No_job_in_ci_runs_after_a_skipped_need()
    {
        foreach (var (name, job) in Jobs())
        {
            foreach (string condition in OwnLines(job, "if"))
            {
                Assert.DoesNotContain("always()", condition, StringComparison.Ordinal);
                Assert.DoesNotContain("cancelled()", condition, StringComparison.Ordinal);
                Assert.False(condition.Contains("failure()", StringComparison.Ordinal), $"ci.yml's {name} job: {condition.Trim()}");
            }
        }
    }
}
